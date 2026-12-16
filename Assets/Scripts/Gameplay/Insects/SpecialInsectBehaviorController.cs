using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_ANDROID
using UnityEngine.Android;
#endif
using YouHaveToLeaf.Gameplay.Interaction;
using YouHaveToLeaf.Gameplay.Leaves;

namespace YouHaveToLeaf.Gameplay.Insects
{
    /// <summary>
    /// Handles tap (scarab), shake (papillon), and scream/microphone (cafard) insect behaviors.
    /// </summary>
    public sealed class SpecialInsectBehaviorController
    {
        private const int MicSampleWindow = 128;
        private const int MicFrequency = 44100;

        private readonly MonoBehaviour coroutineRunner;
        private readonly LeafRegistry registry;
        private readonly LeafVisualController visualController;
        private readonly LeafInteractionController interactionController;

        private readonly int scarabRequiredTaps;
        private readonly float papillonShakeThreshold;
        private readonly float papillonRequiredShakeEnergy;
        private readonly float cafardScreamThreshold;

        private bool hasLastAcceleration;
        private Vector3 lastAcceleration;
        private float currentShakeEnergy;
        private GameObject lastPapillonLeaf;

        private AudioClip micClip;
        private string micDeviceName;
        private bool micInitialized;
        private bool micPermissionRequested;
        private readonly float[] micSamples = new float[MicSampleWindow];
        private Coroutine tapPunchCoroutine;
        private Transform tapPunchTarget;
        private Vector3 tapPunchBaseScale;

        public SpecialInsectBehaviorController(
            MonoBehaviour coroutineRunner,
            LeafRegistry registry,
            LeafVisualController visualController,
            LeafInteractionController interactionController,
            int scarabRequiredTaps,
            float papillonShakeThreshold,
            float papillonRequiredShakeEnergy,
            float cafardScreamThreshold)
        {
            this.coroutineRunner = coroutineRunner;
            this.registry = registry;
            this.visualController = visualController;
            this.interactionController = interactionController;
            this.scarabRequiredTaps = Mathf.Max(1, scarabRequiredTaps);
            this.papillonShakeThreshold = Mathf.Max(0.1f, papillonShakeThreshold);
            this.papillonRequiredShakeEnergy = Mathf.Max(0.1f, papillonRequiredShakeEnergy);
            this.cafardScreamThreshold = Mathf.Clamp(cafardScreamThreshold, 0.01f, 1f);
        }

        public void RegisterTap(Vector2 screenPosition)
        {
            GameObject activeLeaf = registry.CurrentActiveLeaf;
            if (!registry.TryGetState(activeLeaf, out LeafState state) ||
                state.ActiveInsect != InsectType.Scarab ||
                state.IsInInsectDeparture ||
                state.IsInSuccessAnimation)
            {
                return;
            }

            Vector2 worldPosition = interactionController.ScreenToWorld2D(screenPosition);
            if (!interactionController.IsPointOnLeaf(activeLeaf, worldPosition))
            {
                return;
            }

            state.ScarabTapCount++;
            TriggerTapPunch(state.InsectTransform);

            if (state.ScarabTapCount >= scarabRequiredTaps)
            {
                TriggerInsectDeparture(state);
            }
        }

        public void Update()
        {
            GameObject activeLeaf = registry.CurrentActiveLeaf;
            if (!registry.TryGetState(activeLeaf, out LeafState state) ||
                state.IsInInsectDeparture ||
                state.IsInSuccessAnimation)
            {
                ResetShakeTracking();
                return;
            }

            if (state.ActiveInsect == InsectType.Papillon)
            {
                UpdatePapillonShake(state);
            }
            else
            {
                ResetShakeTracking();
            }

            if (state.ActiveInsect == InsectType.Cafard)
            {
                UpdateCafardScream(state);
            }
        }

        public void Dispose()
        {
            if (micInitialized && !string.IsNullOrEmpty(micDeviceName))
            {
                Microphone.End(micDeviceName);
            }

            micInitialized = false;
            micClip = null;
        }

        private void UpdatePapillonShake(LeafState state)
        {
            if (lastPapillonLeaf != state.GameObject)
            {
                lastPapillonLeaf = state.GameObject;
                currentShakeEnergy = 0f;
                hasLastAcceleration = false;
            }

            Vector3 accel = ReadAcceleration();
            if (!hasLastAcceleration)
            {
                lastAcceleration = accel;
                hasLastAcceleration = true;
            }
            else
            {
                float delta = (accel - lastAcceleration).magnitude;
                lastAcceleration = accel;

                if (delta >= papillonShakeThreshold)
                {
                    currentShakeEnergy += delta;
                }
                else
                {
                    currentShakeEnergy = Mathf.Max(0f, currentShakeEnergy - Time.deltaTime * 2f);
                }

                if (currentShakeEnergy >= papillonRequiredShakeEnergy)
                {
                    ResetShakeTracking();
                    TriggerInsectDeparture(state);
                    return;
                }
            }

#if UNITY_EDITOR
            if (IsEditorKeyPressed(Key.Space, KeyCode.Space))
            {
                ResetShakeTracking();
                TriggerInsectDeparture(state);
            }
#endif
        }

        private void UpdateCafardScream(LeafState state)
        {
            EnsureMicrophoneStarted();

            if (micInitialized && micClip != null && Microphone.IsRecording(micDeviceName))
            {
                float loudness = GetMicrophonePeakLoudness();
                if (loudness >= cafardScreamThreshold)
                {
                    TriggerInsectDeparture(state);
                    return;
                }
            }

#if UNITY_EDITOR
            if (IsEditorKeyPressed(Key.C, KeyCode.C))
            {
                TriggerInsectDeparture(state);
            }
#endif
        }

        private void EnsureMicrophoneStarted()
        {
            if (micInitialized)
            {
                return;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                if (!micPermissionRequested)
                {
                    micPermissionRequested = true;
                    Permission.RequestUserPermission(Permission.Microphone);
                }
                return;
            }
#endif

            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                return;
            }

            micDeviceName = Microphone.devices[0];
            micClip = Microphone.Start(micDeviceName, true, 1, MicFrequency);
            micInitialized = micClip != null;
        }

        private float GetMicrophonePeakLoudness()
        {
            int micPosition = Microphone.GetPosition(micDeviceName);
            int sampleOffset = micPosition - MicSampleWindow;
            if (sampleOffset < 0)
            {
                return 0f;
            }

            micClip.GetData(micSamples, sampleOffset);

            float peak = 0f;
            for (int i = 0; i < MicSampleWindow; i++)
            {
                float absSample = Mathf.Abs(micSamples[i]);
                if (absSample > peak)
                {
                    peak = absSample;
                }
            }

            return peak;
        }

        private void TriggerInsectDeparture(LeafState state)
        {
            if (state == null || state.IsInInsectDeparture)
            {
                return;
            }

            coroutineRunner.StartCoroutine(AnimateInsectDeparture(state));
        }

        private IEnumerator AnimateInsectDeparture(LeafState state)
        {
            if (state == null || state.GameObject == null)
            {
                yield break;
            }

            state.IsInInsectDeparture = true;

            if (AudioManager.Instance != null)
            {
                if (state.ActiveInsect == InsectType.Papillon)
                {
                    AudioManager.Instance.PlayBeeFlyAway();
                }
                else
                {
                    AudioManager.Instance.PlayLadybugSlide();
                }
            }

            Vector2 direction = LeafInteractionController.GetLeafForwardDirection(state.GameObject);
            if (state.InsectTransform != null)
            {
                yield return interactionController.AnimateInsectSlideOffForLeaf(state, direction);
            }

            state.ActiveInsect = InsectType.None;
            state.ScarabTapCount = 0;
            state.IsInInsectDeparture = false;
            visualController.RefreshLeafVisualStates();
        }

        private void TriggerTapPunch(Transform target)
        {
            if (target == null)
            {
                return;
            }

            if (tapPunchTarget != target)
            {
                if (tapPunchTarget != null)
                {
                    tapPunchTarget.localScale = tapPunchBaseScale;
                }

                tapPunchTarget = target;
                tapPunchBaseScale = target.localScale;
            }

            if (tapPunchCoroutine != null)
            {
                coroutineRunner.StopCoroutine(tapPunchCoroutine);
            }

            tapPunchCoroutine = coroutineRunner.StartCoroutine(AnimateTapPunch());
        }

        private IEnumerator AnimateTapPunch()
        {
            if (tapPunchTarget == null)
            {
                yield break;
            }

            tapPunchTarget.localScale = tapPunchBaseScale * 1.15f;
            yield return new WaitForSeconds(0.06f);
            if (tapPunchTarget != null)
            {
                tapPunchTarget.localScale = tapPunchBaseScale;
            }

            tapPunchCoroutine = null;
        }

        private void ResetShakeTracking()
        {
            lastPapillonLeaf = null;
            currentShakeEnergy = 0f;
            hasLastAcceleration = false;
        }

        private static Vector3 ReadAcceleration()
        {
#if ENABLE_INPUT_SYSTEM
            if (Accelerometer.current != null)
            {
                if (!Accelerometer.current.enabled)
                {
                    InputSystem.EnableDevice(Accelerometer.current);
                }
                return Accelerometer.current.acceleration.ReadValue();
            }
#endif
            return UnityEngine.Input.acceleration;
        }

#if UNITY_EDITOR
        private static bool IsEditorKeyPressed(Key newInputKey, KeyCode legacyKey)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current[newInputKey].wasPressedThisFrame)
            {
                return true;
            }
#endif
            return UnityEngine.Input.GetKeyDown(legacyKey);
        }
#endif
    }
}
