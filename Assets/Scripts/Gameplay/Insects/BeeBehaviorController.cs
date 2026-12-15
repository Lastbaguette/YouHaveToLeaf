using System.Collections;
using UnityEngine;
using YouHaveToLeaf.Gameplay.Interaction;
using YouHaveToLeaf.Gameplay.Leaves;

namespace YouHaveToLeaf.Gameplay.Insects
{
    /// <summary>
    /// Handles bee leaf touch penalties and idle-based bee departure.
    /// </summary>
    public sealed class BeeBehaviorController
    {
        private readonly MonoBehaviour coroutineRunner;
        private readonly LeafRegistry registry;
        private readonly LeafVisualController visualController;
        private readonly LeafInteractionController interactionController;
        private readonly DamageVignette damageVignette;
        private readonly float beeIdleConversionDelay;

        public BeeBehaviorController(
            MonoBehaviour coroutineRunner,
            LeafRegistry registry,
            LeafVisualController visualController,
            LeafInteractionController interactionController,
            DamageVignette damageVignette,
            float beeIdleConversionDelay)
        {
            this.coroutineRunner = coroutineRunner;
            this.registry = registry;
            this.visualController = visualController;
            this.interactionController = interactionController;
            this.damageVignette = damageVignette;
            this.beeIdleConversionDelay = beeIdleConversionDelay;
        }

        public void RegisterBeeLeafTouch(Vector2 screenPosition)
        {
            GameObject activeLeaf = registry.CurrentActiveLeaf;
            if (!registry.TryGetState(activeLeaf, out LeafState state) || !state.IsBee || state.IsInBeeDeparture)
            {
                return;
            }

            Vector2 worldPosition = interactionController.ScreenToWorld2D(screenPosition);
            if (!interactionController.IsPointOnLeaf(activeLeaf, worldPosition))
            {
                return;
            }

            if (damageVignette != null)
            {
                damageVignette.TriggerFlash();
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayBeeTouch();
            }

            state.BeeLastTouchTime = Time.time;
        }

        public void UpdateBeeLeafTimers()
        {
            GameObject activeLeaf = registry.CurrentActiveLeaf;
            if (!registry.TryGetState(activeLeaf, out LeafState state) || !state.IsBee || !state.BeeLastTouchTime.HasValue)
            {
                return;
            }

            float delay = Mathf.Max(0.01f, beeIdleConversionDelay);
            if (Time.time - state.BeeLastTouchTime.Value >= delay)
            {
                ConvertBeeLeafToNormalLeaf(state);
            }
        }

        private void ConvertBeeLeafToNormalLeaf(LeafState state)
        {
            if (state == null || !state.IsBee || state.IsInBeeDeparture)
            {
                return;
            }

            coroutineRunner.StartCoroutine(AnimateBeeDeparture(state));
        }

        private IEnumerator AnimateBeeDeparture(LeafState state)
        {
            if (state == null || state.GameObject == null || !state.IsBee)
            {
                yield break;
            }

            state.IsInBeeDeparture = true;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayBeeFlyAway();
            }

            Vector2 direction = LeafInteractionController.GetLeafForwardDirection(state.GameObject);
            if (state.InsectTransform != null)
            {
                yield return interactionController.AnimateInsectSlideOffForLeaf(state, direction);
            }

            state.BeeLastTouchTime = null;
            state.IsBee = false;
            state.RequiresRubbing = false;
            state.IsInBeeDeparture = false;
            visualController.RefreshLeafVisualStates();
        }
    }
}
