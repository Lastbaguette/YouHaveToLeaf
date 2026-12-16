using System;
using System.Collections;
using UnityEngine;
using YouHaveToLeaf.Gameplay.Leaves;

namespace YouHaveToLeaf.Gameplay.Interaction
{
    /// <summary>
    /// Handles swipe/rub detection, feedback motion, insect slide-off animations, and leaf completion.
    /// </summary>
    public sealed class LeafInteractionController
    {
        private readonly MonoBehaviour coroutineRunner;
        private readonly LeafRegistry registry;
        private readonly LeafVisualController visualController;
        private readonly Camera mainCam;
        private readonly Action onAllLeavesCleared;

        private readonly float wrongSwipeVibrationAmplitude;
        private readonly float wrongSwipeVibrationFrequency;
        private readonly float correctSwipeFollowDistanceCm;
        private readonly float successGlideDuration;
        private readonly float successGlideDistanceMultiplier;
        private readonly float ladybugRubDistanceCm;
        private readonly float ladybugVisualFollowDistanceCm;
        private readonly float ladybugMinRubPixelDistance;
        private readonly float ladybugRubProgressMultiplier;
        private readonly float swipeDetectionRadius;
        private readonly float swipeProgressPerPixel;
        private readonly float minSwipePixelDistance;
        private readonly float minSwipeAlignment;
        private readonly bool useLayerMask;
        private readonly LayerMask leafLayerMask;
        private readonly float insectSlideOffDuration;
        private readonly float insectSlideOffDistanceMultiplier;
        private readonly float insectInteractionUnlockDelay;

        public LeafInteractionController(
            MonoBehaviour coroutineRunner,
            LeafRegistry registry,
            LeafVisualController visualController,
            Camera mainCam,
            Action onAllLeavesCleared,
            float wrongSwipeVibrationAmplitude,
            float wrongSwipeVibrationFrequency,
            float correctSwipeFollowDistanceCm,
            float successGlideDuration,
            float successGlideDistanceMultiplier,
            float ladybugRubDistanceCm,
            float ladybugVisualFollowDistanceCm,
            float ladybugMinRubPixelDistance,
            float ladybugRubProgressMultiplier,
            float swipeDetectionRadius,
            float swipeProgressPerPixel,
            float minSwipePixelDistance,
            float minSwipeAlignment,
            bool useLayerMask,
            LayerMask leafLayerMask,
            float insectSlideOffDuration,
            float insectSlideOffDistanceMultiplier,
            float insectInteractionUnlockDelay)
        {
            this.coroutineRunner = coroutineRunner;
            this.registry = registry;
            this.visualController = visualController;
            this.mainCam = mainCam;
            this.onAllLeavesCleared = onAllLeavesCleared;
            this.wrongSwipeVibrationAmplitude = wrongSwipeVibrationAmplitude;
            this.wrongSwipeVibrationFrequency = wrongSwipeVibrationFrequency;
            this.correctSwipeFollowDistanceCm = correctSwipeFollowDistanceCm;
            this.successGlideDuration = successGlideDuration;
            this.successGlideDistanceMultiplier = successGlideDistanceMultiplier;
            this.ladybugRubDistanceCm = ladybugRubDistanceCm;
            this.ladybugVisualFollowDistanceCm = ladybugVisualFollowDistanceCm;
            this.ladybugMinRubPixelDistance = ladybugMinRubPixelDistance;
            this.ladybugRubProgressMultiplier = ladybugRubProgressMultiplier;
            this.swipeDetectionRadius = swipeDetectionRadius;
            this.swipeProgressPerPixel = swipeProgressPerPixel;
            this.minSwipePixelDistance = minSwipePixelDistance;
            this.minSwipeAlignment = minSwipeAlignment;
            this.useLayerMask = useLayerMask;
            this.leafLayerMask = leafLayerMask;
            this.insectSlideOffDuration = insectSlideOffDuration;
            this.insectSlideOffDistanceMultiplier = insectSlideOffDistanceMultiplier;
            this.insectInteractionUnlockDelay = insectInteractionUnlockDelay;
        }

        public void TrySlideOnActiveLeaf(Vector2 fromScreen, Vector2 toScreen)
        {
            float pixelDistance = Vector2.Distance(fromScreen, toScreen);
            if (pixelDistance < minSwipePixelDistance)
            {
                return;
            }

            GameObject activeLeaf = registry.CurrentActiveLeaf;
            if (!registry.TryGetState(activeLeaf, out LeafState state))
            {
                return;
            }

            if (state.IsInSuccessAnimation ||
                state.IsInInsectDeparture ||
                (state.ActiveInsect != InsectType.None && !state.RequiresRubbing))
            {
                return;
            }

            Vector2 fromWorld = ScreenToWorld2D(fromScreen);
            Vector2 toWorld = ScreenToWorld2D(toScreen);
            Vector2 worldDelta = toWorld - fromWorld;
            if (worldDelta.sqrMagnitude <= 0.000001f)
            {
                return;
            }

            if (!IsPointOnLeaf(activeLeaf, fromWorld) && !IsPointOnLeaf(activeLeaf, toWorld))
            {
                return;
            }

            Vector2 expectedDirection = -((Vector2)activeLeaf.transform.up).normalized;

            if (state.RequiresRubbing)
            {
                float minRubPixels = Mathf.Max(minSwipePixelDistance, ladybugMinRubPixelDistance);
                if (pixelDistance < minRubPixels)
                {
                    return;
                }

                float rubProgressMultiplier = Mathf.Max(0.005f, ladybugRubProgressMultiplier);
                float rubProgress = worldDelta.magnitude * rubProgressMultiplier;
                HandleProgressAndCompletion(state, worldDelta.normalized, rubProgress);
                return;
            }

            float alignment = Vector2.Dot(worldDelta.normalized, expectedDirection);
            if (alignment < Mathf.Clamp01(minSwipeAlignment))
            {
                ApplyWrongDirectionFeedback(activeLeaf, worldDelta.normalized);
                return;
            }

            float progress = pixelDistance * swipeProgressPerPixel * alignment;
            HandleProgressAndCompletion(state, expectedDirection, progress);
        }

        public Vector2 ScreenToWorld2D(Vector2 screenPosition)
        {
            float depth = Mathf.Abs(mainCam.transform.position.z);
            Vector3 world = mainCam.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, depth));
            return new Vector2(world.x, world.y);
        }

        public bool IsPointOnLeaf(GameObject leaf, Vector2 worldPosition)
        {
            Collider2D[] hits = useLayerMask
                ? Physics2D.OverlapCircleAll(worldPosition, swipeDetectionRadius, leafLayerMask)
                : Physics2D.OverlapCircleAll(worldPosition, swipeDetectionRadius);

            for (int i = 0; i < hits.Length; i++)
            {
                GameObject hitLeaf = registry.ResolveSpawnedLeaf(hits[i]);
                if (hitLeaf != null && hitLeaf == leaf)
                {
                    return true;
                }
            }

            return false;
        }

        public static Vector2 GetLeafForwardDirection(GameObject leaf)
        {
            if (leaf == null)
            {
                return Vector2.up;
            }

            Vector2 forward = leaf.transform.up;
            return forward.sqrMagnitude <= 0.0001f ? Vector2.up : forward.normalized;
        }

        public IEnumerator AnimateInsectSlideOffForLeaf(LeafState state, Vector2 direction)
        {
            if (state == null || state.InsectTransform == null)
            {
                yield break;
            }

            Transform insect = state.InsectTransform;
            if (state.RequiresRubbing && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayLadybugSlide();
            }

            // Block interactions while insect animates off the leaf.
            state.IsInSuccessAnimation = true;
            coroutineRunner.StartCoroutine(UnlockLeafInteractionAfterDelay(state));

            SpriteRenderer sr = state.InsectRenderer != null
                ? state.InsectRenderer
                : insect.GetComponent<SpriteRenderer>();

            float glideDistance = GetScreenWorldDiagonal() * Mathf.Max(0.5f, insectSlideOffDistanceMultiplier);
            Vector3 from = insect.position;
            Vector3 to = from + (Vector3)direction.normalized * glideDistance;
            to.z = from.z - 0.2f;

            float duration = Mathf.Max(0.05f, insectSlideOffDuration) * 1.5f;
            float elapsed = 0f;

            Collider2D insectCollider = insect.GetComponent<Collider2D>();
            if (insectCollider != null)
            {
                insectCollider.enabled = false;
            }

            while (elapsed < duration && insect != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                insect.position = Vector3.Lerp(from, to, eased);
                if (sr != null)
                {
                    Color c = sr.color;
                    c.a = Mathf.Lerp(1f, 0f, eased);
                    sr.color = c;
                }
                yield return null;
            }

            if (insect != null)
            {
                UnityEngine.Object.Destroy(insect.gameObject);
            }

            state.InsectTransform = null;
            state.InsectRenderer = null;
        }

        private void HandleProgressAndCompletion(LeafState state, Vector2 direction, float progress)
        {
            ApplyCorrectDirectionFeedback(state, direction, progress);

            if (!ShouldTriggerSuccessAnimation(state))
            {
                return;
            }

            if (state.InsectTransform != null)
            {
                coroutineRunner.StartCoroutine(AnimateInsectSlideOffForLeaf(state, GetLeafForwardDirection(state.GameObject)));
                state.RequiresRubbing = false;
            }
            else
            {
                coroutineRunner.StartCoroutine(AnimateSuccessfulSwipe(state, direction));
            }
        }

        private void ApplyWrongDirectionFeedback(GameObject leaf, Vector2 swipeDirection)
        {
            float amplitude = Mathf.Max(0f, wrongSwipeVibrationAmplitude);
            float frequency = Mathf.Max(0f, wrongSwipeVibrationFrequency);
            float vibration = Mathf.Sin(Time.time * frequency) * amplitude;
            Vector3 feedbackOffset = (Vector3)swipeDirection * vibration;
            feedbackOffset.z = 0f;
            visualController.SetLeafFeedbackOffset(leaf, feedbackOffset);
        }

        private void ApplyCorrectDirectionFeedback(LeafState state, Vector2 expectedDirection, float progressDistance)
        {
            if (state == null || state.GameObject == null)
            {
                return;
            }

            state.InteractionProgressDistance += Mathf.Max(0f, progressDistance);

            float targetDistance = GetVisualFollowDistanceWorldUnits(state);
            float clampedDistance = Mathf.Min(targetDistance, state.InteractionProgressDistance);

            Vector3 feedbackOffset = (Vector3)expectedDirection * clampedDistance;
            feedbackOffset.z = 0f;
            visualController.SetLeafFeedbackOffset(state.GameObject, feedbackOffset);
        }

        private bool ShouldTriggerSuccessAnimation(LeafState state)
        {
            if (state == null || state.IsInSuccessAnimation)
            {
                return false;
            }

            float requiredDistance = GetRequiredInteractionDistanceWorldUnits(state);
            return state.InteractionProgressDistance >= requiredDistance;
        }

        private float GetRequiredInteractionDistanceWorldUnits(LeafState state)
        {
            if (state != null && state.RequiresRubbing)
            {
                return GetDistanceWorldUnitsFromCentimeters(Mathf.Max(0f, ladybugRubDistanceCm));
            }

            return GetDistanceWorldUnitsFromCentimeters(correctSwipeFollowDistanceCm);
        }

        private float GetVisualFollowDistanceWorldUnits(LeafState state)
        {
            if (state != null && state.RequiresRubbing)
            {
                return GetDistanceWorldUnitsFromCentimeters(Mathf.Max(0f, ladybugVisualFollowDistanceCm));
            }

            return GetDistanceWorldUnitsFromCentimeters(correctSwipeFollowDistanceCm);
        }

        private float GetDistanceWorldUnitsFromCentimeters(float centimeters)
        {
            float clampedCm = Mathf.Max(0f, centimeters);
            float dpi = Screen.dpi > 0f ? Screen.dpi : 96f;
            float pixels = clampedCm * (dpi / 2.54f);

            float worldDepth = Mathf.Abs(mainCam.transform.position.z);
            Vector3 p0 = mainCam.ScreenToWorldPoint(new Vector3(0f, 0f, worldDepth));
            Vector3 p1 = mainCam.ScreenToWorldPoint(new Vector3(1f, 0f, worldDepth));
            float worldPerPixel = Vector3.Distance(p0, p1);

            return pixels * worldPerPixel;
        }

        private float GetScreenWorldDiagonal()
        {
            float worldDepth = Mathf.Abs(mainCam.transform.position.z);
            Vector3 minWorld = mainCam.ViewportToWorldPoint(new Vector3(0f, 0f, worldDepth));
            Vector3 maxWorld = mainCam.ViewportToWorldPoint(new Vector3(1f, 1f, worldDepth));
            return Vector2.Distance(new Vector2(minWorld.x, minWorld.y), new Vector2(maxWorld.x, maxWorld.y));
        }

        private IEnumerator AnimateSuccessfulSwipe(LeafState state, Vector2 direction)
        {
            GameObject leaf = state?.GameObject;
            if (leaf == null || !registry.Contains(leaf))
            {
                yield break;
            }

            state.IsInSuccessAnimation = true;

            float glideDistance = GetScreenWorldDiagonal() * Mathf.Max(1f, successGlideDistanceMultiplier);
            Vector3 fromOffset = visualController.GetLeafFeedbackOffset(leaf);
            Vector3 toOffset = fromOffset + (Vector3)direction.normalized * glideDistance;
            toOffset.z = 0f;

            float duration = Mathf.Max(0.05f, successGlideDuration);
            float elapsed = 0f;

            while (elapsed < duration && leaf != null && registry.Contains(leaf))
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                visualController.SetLeafFeedbackOffset(leaf, Vector3.Lerp(fromOffset, toOffset, eased));
                yield return null;
            }

            CompleteLeafSuccess(state);
        }

        private IEnumerator UnlockLeafInteractionAfterDelay(LeafState state)
        {
            float delay = Mathf.Max(0f, insectInteractionUnlockDelay);
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            if (state != null)
            {
                state.IsInSuccessAnimation = false;
            }
        }

        private void CompleteLeafSuccess(LeafState state)
        {
            GameObject leaf = state?.GameObject;
            if (leaf == null || !registry.Contains(leaf))
            {
                return;
            }

            state.IsInSuccessAnimation = false;
            registry.Remove(leaf);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayLeafDepart();
            }

            UnityEngine.Object.Destroy(leaf);

            registry.AdvanceScratchIndex();
            visualController.ResetAllLeafFeedbackOffsets();
            visualController.RefreshLeafVisualStates();

            if (registry.ActiveLeafCount == 0)
            {
                onAllLeavesCleared?.Invoke();
            }
        }
    }
}
