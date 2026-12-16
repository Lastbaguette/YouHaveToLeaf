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
    /// Handles tap (scarab), shake (papillon), scream (cafard), hold (chenille), and pinch (sauterelle) insects.
    /// </summary>
    public sealed class SpecialInsectBehaviorController
    {
        private const int MicSampleWindow = 128;

        private readonly MonoBehaviour coroutineRunner;
        private readonly LeafRegistry registry;
        private readonly LeafVisualController visualController;
        private readonly LeafInteractionController interactionController;

        private readonly int scarabRequiredTaps;
        private readonly float papillonShakeThreshold;
        private readonly float papillonRequiredShakeEnergy;
        private readonly float cafardScreamThreshold;
        private readonly float chenilleHoldDuration;
        private readonly float sauterelleRequiredPinchPixels;

        private GameObject trackedLeaf;
        private Vector3 trackedInsectBaseScale;
        private float gestureProgress;
        private bool hasPrevSample;
        private Vector3 prevAccel;
        private float prevPinchDist;
        private Coroutine tapPunchCoroutine;

        private AudioClip micClip;
        private string micDeviceName;
        private bool micPermissionRequested;
        private readonly float[] micSamples = new float[MicSampleWindow];

        public SpecialInsectBehaviorController(
            MonoBehaviour coroutineRunner,
            LeafRegistry registry,
            LeafVisualController visualController,
            LeafInteractionController interactionController,
            int scarabRequiredTaps,
            float papillonShakeThreshold,
            float papillonRequiredShakeEnergy,
            float cafardScreamThreshold,
            float chenilleHoldDuration,
            float sauterelleRequiredPinchPixels)
        {
            this.coroutineRunner = coroutineRunner;
            this.registry = registry;
            this.visualController = visualController;
            this.interactionController = interactionController;
            this.scarabRequiredTaps = Mathf.Max(1, scarabRequiredTaps);
            this.papillonShakeThreshold = Mathf.Max(0.1f, papillonShakeThreshold);
            this.papillonRequiredShakeEnergy = Mathf.Max(0.1f, papillonRequiredShakeEnergy);
            this.cafardScreamThreshold = Mathf.Clamp(cafardScreamThreshold, 0.01f, 1f);
            this.chenilleHoldDuration = Mathf.Max(0.1f, chenilleHoldDuration);
            this.sauterelleRequiredPinchPixels = Mathf.Max(10f, sauterelleRequiredPinchPixels);
        }

        public void RegisterTap(Vector2 screenPosition)
        {
            if (!TryGetActiveSpecialLeaf(out LeafState state) || state.ActiveInsect != InsectType.Scarab)
            {
                return;
            }

            if (!interactionController.IsPointOnLeaf(state.GameObject, interactionController.ScreenToWorld2D(screenPosition)))
            {
                return;
            }

            EnsureTrackedLeaf(state);
            state.ScarabTapCount++;

            if (tapPunchCoroutine != null)
            {
                coroutineRunner.StopCoroutine(tapPunchCoroutine);
            }
            tapPunchCoroutine = coroutineRunner.StartCoroutine(AnimateTapPunch(state.InsectTransform));

            if (state.ScarabTapCount >= scarabRequiredTaps)
            {
                Depart(state);
            }
        }

        public void Update()
        {
            if (!TryGetActiveSpecialLeaf(out LeafState state))
            {
                ResetTracking();
                return;
            }

            EnsureTrackedLeaf(state);

            switch (state.ActiveInsect)
            {
                case InsectType.Papillon:
                    UpdateShake(state);
                    break;
                case InsectType.Cafard:
                    UpdateScream(state);
                    break;
                case InsectType.Chenille:
                    UpdateHold(state);
                    break;
                case InsectType.Sauterelle:
                    UpdatePinch(state);
                    break;
            }
        }

        public void Dispose()
        {
            if (micClip != null && !string.IsNullOrEmpty(micDeviceName))
            {
                Microphone.End(micDeviceName);
            }

            micClip = null;
        }

        private bool TryGetActiveSpecialLeaf(out LeafState state)
        {
            return registry.TryGetState(registry.CurrentActiveLeaf, out state)
                && !state.IsInInsectDeparture
                && !state.IsInSuccessAnimation;
        }

        private void EnsureTrackedLeaf(LeafState state)
        {
            if (trackedLeaf == state.GameObject)
            {
                return;
            }

            ResetTracking();
            trackedLeaf = state.GameObject;
            if (state.InsectTransform != null)
            {
                trackedInsectBaseScale = state.InsectTransform.localScale;
            }
        }

        private void ResetTracking()
        {
            if (trackedLeaf != null && registry.TryGetState(trackedLeaf, out LeafState prev) && prev.InsectTransform != null)
            {
                prev.InsectTransform.localScale = trackedInsectBaseScale;
            }

            trackedLeaf = null;
            gestureProgress = 0f;
            hasPrevSample = false;
            prevPinchDist = 0f;
        }

        private void UpdateShake(LeafState state)
        {
            Vector3 accel = ReadAcceleration();
            if (!hasPrevSample)
            {
                prevAccel = accel;
                hasPrevSample = true;
            }
            else
            {
                float delta = (accel - prevAccel).magnitude;
                prevAccel = accel;
                gestureProgress = delta >= papillonShakeThreshold
                    ? gestureProgress + delta
                    : Mathf.Max(0f, gestureProgress - Time.deltaTime * 2f);

                if (gestureProgress >= papillonRequiredShakeEnergy)
                {
                    Depart(state);
                    return;
                }
            }

#if UNITY_EDITOR
            if (IsEditorKeyDown(Key.Space, KeyCode.Space)) Depart(state);
#endif
        }

        private void UpdateScream(LeafState state)
        {
            if (micClip == null)
            {
                StartMicrophone();
            }

            if (micClip != null && Microphone.IsRecording(micDeviceName))
            {
                int offset = Microphone.GetPosition(micDeviceName) - MicSampleWindow;
                if (offset >= 0)
                {
                    micClip.GetData(micSamples, offset);
                    for (int i = 0; i < MicSampleWindow; i++)
                    {
                        if (Mathf.Abs(micSamples[i]) >= cafardScreamThreshold)
                        {
                            Depart(state);
                            return;
                        }
                    }
                }
            }

#if UNITY_EDITOR
            if (IsEditorKeyDown(Key.C, KeyCode.C)) Depart(state);
#endif
        }

        private void UpdateHold(LeafState state)
        {
            bool holding = TryGetPointerScreenPos(out Vector2 screenPos)
                && interactionController.IsPointOnLeaf(state.GameObject, interactionController.ScreenToWorld2D(screenPos));

            if (!holding)
            {
                gestureProgress = 0f;
                if (state.InsectTransform != null) state.InsectTransform.localScale = trackedInsectBaseScale;
                return;
            }

            gestureProgress += Time.deltaTime;
            float t = Mathf.Clamp01(gestureProgress / chenilleHoldDuration);
            if (state.InsectTransform != null)
            {
                state.InsectTransform.localScale = new Vector3(
                    trackedInsectBaseScale.x * (1f + 0.15f * t),
                    trackedInsectBaseScale.y * (1f - 0.15f * t),
                    trackedInsectBaseScale.z);
            }

            if (gestureProgress >= chenilleHoldDuration)
            {
                Depart(state);
            }
        }

        private void UpdatePinch(LeafState state)
        {
            if (TryGetTwoTouchPositions(out Vector2 p0, out Vector2 p1))
            {
                float dist = Vector2.Distance(p0, p1);
                if (!hasPrevSample)
                {
                    prevPinchDist = dist;
                    hasPrevSample = true;
                }
                else
                {
                    gestureProgress += Mathf.Max(0f, prevPinchDist - dist);
                    prevPinchDist = dist;
                    if (gestureProgress >= sauterelleRequiredPinchPixels)
                    {
                        Depart(state);
                        return;
                    }
                }
            }
            else
            {
                hasPrevSample = false;
                gestureProgress = 0f;
            }

#if UNITY_EDITOR
            if (IsEditorKeyDown(Key.P, KeyCode.P)) Depart(state);
#endif
        }

        private void StartMicrophone()
        {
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
            micClip = Microphone.Start(micDeviceName, true, 1, 44100);
        }

        private void Depart(LeafState state)
        {
            if (state == null || state.IsInInsectDeparture)
            {
                return;
            }

            ResetTracking();
            coroutineRunner.StartCoroutine(AnimateDeparture(state));
        }

        private IEnumerator AnimateDeparture(LeafState state)
        {
            state.IsInInsectDeparture = true;

            if (AudioManager.Instance != null)
            {
                if (state.ActiveInsect == InsectType.Papillon) AudioManager.Instance.PlayBeeFlyAway();
                else AudioManager.Instance.PlayLadybugSlide();
            }

            if (state.InsectTransform != null)
            {
                yield return interactionController.AnimateInsectSlideOffForLeaf(
                    state, LeafInteractionController.GetLeafForwardDirection(state.GameObject));
            }

            state.ActiveInsect = InsectType.None;
            state.ScarabTapCount = 0;
            state.IsInInsectDeparture = false;
            visualController.RefreshLeafVisualStates();
        }

        private IEnumerator AnimateTapPunch(Transform target)
        {
            if (target == null) yield break;
            target.localScale = trackedInsectBaseScale * 1.15f;
            yield return new WaitForSeconds(0.06f);
            if (target != null) target.localScale = trackedInsectBaseScale;
            tapPunchCoroutine = null;
        }

        private static Vector3 ReadAcceleration()
        {
#if ENABLE_INPUT_SYSTEM
            if (Accelerometer.current != null)
            {
                if (!Accelerometer.current.enabled) InputSystem.EnableDevice(Accelerometer.current);
                return Accelerometer.current.acceleration.ReadValue();
            }
#endif
            return UnityEngine.Input.acceleration;
        }

        private static bool TryGetPointerScreenPos(out Vector2 pos)
        {
            if (UnityEngine.Input.touchCount > 0)
            {
                UnityEngine.Touch t = UnityEngine.Input.GetTouch(0);
                if (t.phase != UnityEngine.TouchPhase.Ended && t.phase != UnityEngine.TouchPhase.Canceled)
                {
                    pos = t.position;
                    return true;
                }
            }
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                pos = Mouse.current.position.ReadValue();
                return true;
            }
#endif
            if (UnityEngine.Input.GetMouseButton(0))
            {
                pos = UnityEngine.Input.mousePosition;
                return true;
            }
            pos = Vector2.zero;
            return false;
        }

        private static bool TryGetTwoTouchPositions(out Vector2 p0, out Vector2 p1)
        {
            if (UnityEngine.Input.touchCount >= 2)
            {
                p0 = UnityEngine.Input.GetTouch(0).position;
                p1 = UnityEngine.Input.GetTouch(1).position;
                return true;
            }
#if ENABLE_INPUT_SYSTEM
            if (Touchscreen.current != null)
            {
                var touches = Touchscreen.current.touches;
                int count = 0;
                p0 = Vector2.zero;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (!touches[i].press.isPressed) continue;
                    if (count++ == 0) p0 = touches[i].position.ReadValue();
                    else { p1 = touches[i].position.ReadValue(); return true; }
                }
            }
#endif
            p0 = p1 = Vector2.zero;
            return false;
        }

#if UNITY_EDITOR
        private static bool IsEditorKeyDown(Key newKey, KeyCode legacyKey)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current[newKey].wasPressedThisFrame) return true;
#endif
            return UnityEngine.Input.GetKeyDown(legacyKey);
        }
#endif
    }
}
