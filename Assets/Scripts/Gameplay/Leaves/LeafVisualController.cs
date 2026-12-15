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
        private readonly Camera mainCam;
        private readonly float verticalLeafSpawnOffset;
        private readonly float horizontalLeafSpawnOffset;
        private readonly float nonScratchableBrightness;
        private readonly int activeLeafSortingOrderBoost;
        private readonly int inactiveLeafSortingOrderStep;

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
            this.mainCam = mainCam;
            this.verticalLeafSpawnOffset = verticalLeafSpawnOffset;
            this.horizontalLeafSpawnOffset = horizontalLeafSpawnOffset;
            this.nonScratchableBrightness = nonScratchableBrightness;
            this.activeLeafSortingOrderBoost = activeLeafSortingOrderBoost;
            this.inactiveLeafSortingOrderStep = inactiveLeafSortingOrderStep;
        }

        public void ApplyLeafOrientationOffset(GameObject leaf)
        {
            if (!registry.TryGetState(leaf, out LeafState state) || mainCam == null)
            {
                return;
            }

            float worldDepth = Mathf.Abs(mainCam.transform.position.z);
            Vector3 screenCenterWorld = mainCam.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, worldDepth));
            screenCenterWorld.z = 0f;

            Vector2 toCenter = (Vector2)(screenCenterWorld - state.BasePosition);
            if (toCenter.sqrMagnitude <= 0.0001f)
            {
                leaf.transform.position = state.BasePosition + state.FeedbackOffset;
                return;
            }

            float offset = GetDirectionWeightedOffset(toCenter.normalized);
            leaf.transform.position = state.BasePosition + (Vector3)toCenter.normalized * offset + state.FeedbackOffset;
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
            ApplyLeafOrientationOffset(leaf);
        }

        public void ResetLeafFeedbackOffset(GameObject leaf)
        {
            if (!registry.TryGetState(leaf, out LeafState state))
            {
                return;
            }

            state.FeedbackOffset = Vector3.zero;
            ApplyLeafOrientationOffset(leaf);
        }

        public void ResetAllLeafFeedbackOffsets()
        {
            foreach (LeafState state in registry.AllLeaves)
            {
                if (state.GameObject != null)
                {
                    state.FeedbackOffset = Vector3.zero;
                    ApplyLeafOrientationOffset(state.GameObject);
                }
            }
        }

        public void RefreshLeafVisualStates()
        {
            if (registry.CurrentActiveLeaf == null || !registry.Contains(registry.CurrentActiveLeaf))
            {
                registry.UpdateCurrentActiveLeaf();
            }

            Dictionary<GameObject, int> leafRanks = new();
            int rank = 0;
            IReadOnlyList<GameObject> scratchOrder = registry.ScratchOrder;
            for (int i = 0; i < scratchOrder.Count; i++)
            {
                GameObject candidate = scratchOrder[i];
                if (candidate != null && registry.Contains(candidate) && !leafRanks.ContainsKey(candidate))
                {
                    leafRanks[candidate] = rank;
                    rank++;
                }
            }

            foreach (LeafState state in registry.AllLeaves)
            {
                GameObject leaf = state.GameObject;
                ApplyLeafOrientationOffset(leaf);
                bool isActive = leaf == registry.CurrentActiveLeaf;
                int scratchRank = leafRanks.TryGetValue(leaf, out int value) ? value : int.MaxValue;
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

            Collider2D[] colliders = leaf.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].enabled = isActive;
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
