using System.Collections.Generic;
using UnityEngine;

namespace YouHaveToLeaf.Gameplay.Leaves
{
    /// <summary>
    /// Manages leaf positioning offsets, sorting orders, brightness, and collider states.
    /// </summary>
    public sealed class LeafVisualController
    {
        private readonly LeafRegistry registry;
        private readonly Vector3 screenCenterWorld;
        private readonly bool hasCamera;
        private readonly float verticalLeafSpawnOffset;
        private readonly float horizontalLeafSpawnOffset;
        private readonly float nonScratchableBrightness;
        private readonly int activeLeafSortingOrderBoost;
        private readonly int inactiveLeafSortingOrderStep;
        private readonly Dictionary<GameObject, int> leafRanksBuffer = new();

        public LeafVisualController(
            LeafRegistry registry,
            Camera mainCam,
            float verticalLeafSpawnOffset,
            float horizontalLeafSpawnOffset,
            float nonScratchableBrightness,
            int activeLeafSortingOrderBoost,
            int inactiveLeafSortingOrderStep)
        {
            this.registry = registry;
            this.verticalLeafSpawnOffset = verticalLeafSpawnOffset;
            this.horizontalLeafSpawnOffset = horizontalLeafSpawnOffset;
            this.nonScratchableBrightness = nonScratchableBrightness;
            this.activeLeafSortingOrderBoost = activeLeafSortingOrderBoost;
            this.inactiveLeafSortingOrderStep = inactiveLeafSortingOrderStep;

            if (mainCam != null)
            {
                hasCamera = true;
                float worldDepth = Mathf.Abs(mainCam.transform.position.z);
                screenCenterWorld = mainCam.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, worldDepth));
                screenCenterWorld.z = 0f;
            }
        }

        public void ApplyLeafOrientationOffset(GameObject leaf)
        {
            if (!hasCamera || !registry.TryGetState(leaf, out LeafState state))
            {
                return;
            }

            Vector2 toCenter = (Vector2)(screenCenterWorld - state.BasePosition);
            if (toCenter.sqrMagnitude <= 0.0001f)
            {
                state.RestingPosition = state.BasePosition;
            }
            else
            {
                Vector2 dir = toCenter.normalized;
                float offset = GetDirectionWeightedOffset(dir);
                state.RestingPosition = state.BasePosition + (Vector3)dir * offset;
            }

            leaf.transform.position = state.RestingPosition + state.FeedbackOffset;
        }

        public Vector3 GetLeafFeedbackOffset(GameObject leaf)
        {
            return registry.TryGetState(leaf, out LeafState state) ? state.FeedbackOffset : Vector3.zero;
        }

        public void SetLeafFeedbackOffset(GameObject leaf, Vector3 feedbackOffset)
        {
            if (!registry.TryGetState(leaf, out LeafState state))
            {
                return;
            }

            state.FeedbackOffset = feedbackOffset;
            leaf.transform.position = state.RestingPosition + feedbackOffset;
        }

        public void ResetLeafFeedbackOffset(GameObject leaf)
        {
            if (!registry.TryGetState(leaf, out LeafState state))
            {
                return;
            }

            state.FeedbackOffset = Vector3.zero;
            leaf.transform.position = state.RestingPosition;
        }

        public void ResetAllLeafFeedbackOffsets()
        {
            foreach (LeafState state in registry.AllLeaves)
            {
                if (state.GameObject != null)
                {
                    state.FeedbackOffset = Vector3.zero;
                    state.GameObject.transform.position = state.RestingPosition;
                }
            }
        }

        public void RefreshLeafVisualStates()
        {
            if (registry.CurrentActiveLeaf == null || !registry.Contains(registry.CurrentActiveLeaf))
            {
                registry.UpdateCurrentActiveLeaf();
            }

            leafRanksBuffer.Clear();
            int rank = 0;
            IReadOnlyList<GameObject> scratchOrder = registry.ScratchOrder;
            for (int i = 0; i < scratchOrder.Count; i++)
            {
                GameObject candidate = scratchOrder[i];
                if (candidate != null && registry.Contains(candidate) && !leafRanksBuffer.ContainsKey(candidate))
                {
                    leafRanksBuffer[candidate] = rank;
                    rank++;
                }
            }

            foreach (LeafState state in registry.AllLeaves)
            {
                GameObject leaf = state.GameObject;
                leaf.transform.position = state.RestingPosition + state.FeedbackOffset;
                bool isActive = leaf == registry.CurrentActiveLeaf;
                int scratchRank = leafRanksBuffer.TryGetValue(leaf, out int value) ? value : int.MaxValue;
                SetLeafVisualState(state, isActive, scratchRank);
            }
        }

        private void SetLeafVisualState(LeafState state, bool isActive, int scratchRank)
        {
            GameObject leaf = state.GameObject;
            if (leaf == null || state.Renderers == null)
            {
                return;
            }

            if (state.IsBee)
            {
                if (isActive)
                {
                    if (!state.BeeLastTouchTime.HasValue)
                    {
                        state.BeeLastTouchTime = Time.time;
                    }
                }
                else
                {
                    state.BeeLastTouchTime = null;
                }
            }

            if (state.Colliders != null)
            {
                for (int i = 0; i < state.Colliders.Length; i++)
                {
                    if (state.Colliders[i] != null)
                    {
                        state.Colliders[i].enabled = isActive;
                    }
                }
            }

            float clampedBrightness = Mathf.Clamp01(isActive ? 1f : nonScratchableBrightness);
            int activeBoost = Mathf.Max(10000, activeLeafSortingOrderBoost);
            int inactiveStep = Mathf.Max(0, inactiveLeafSortingOrderStep);
            int rankBoost = scratchRank == int.MaxValue
                ? 0
                : Mathf.Max(0, (registry.ScratchOrder.Count - scratchRank) * inactiveStep);

            for (int i = 0; i < state.Renderers.Length; i++)
            {
                SpriteRenderer renderer = state.Renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                if (state.OriginalColors.TryGetValue(renderer, out Color baseColor))
                {
                    renderer.color = new Color(
                        baseColor.r * clampedBrightness,
                        baseColor.g * clampedBrightness,
                        baseColor.b * clampedBrightness,
                        baseColor.a
                    );
                }

                if (state.OriginalSortingOrders.TryGetValue(renderer, out int baseOrder))
                {
                    renderer.sortingOrder = isActive
                        ? baseOrder + rankBoost + activeBoost
                        : baseOrder + rankBoost;
                }
            }
        }

        private float GetDirectionWeightedOffset(Vector2 toCenterDirection)
        {
            float xInfluence = Mathf.Abs(toCenterDirection.x);
            float yInfluence = Mathf.Abs(toCenterDirection.y);
            float influenceSum = xInfluence + yInfluence;

            if (influenceSum <= 0.0001f)
            {
                return verticalLeafSpawnOffset;
            }

            float verticalWeight = yInfluence / influenceSum;
            float horizontalWeight = xInfluence / influenceSum;

            return (verticalLeafSpawnOffset * verticalWeight) + (horizontalLeafSpawnOffset * horizontalWeight);
        }
    }
}
