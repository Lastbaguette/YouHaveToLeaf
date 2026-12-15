using System.Collections.Generic;
using UnityEngine;

namespace YouHaveToLeaf.Gameplay.Leaves
{
    /// <summary>
    /// Holds all runtime state and cached components for a single spawned leaf.
    /// </summary>
    public sealed class LeafState
    {
        public GameObject GameObject { get; }
        public Vector3 BasePosition { get; }
        public Vector3 RestingPosition { get; set; }
        public Vector3 FeedbackOffset { get; set; }
        public float InteractionProgressDistance { get; set; }
        public bool RequiresRubbing { get; set; }
        public bool IsBee { get; set; }
        public float? BeeLastTouchTime { get; set; }
        public bool IsInBeeDeparture { get; set; }
        public bool IsInSuccessAnimation { get; set; }

        public Transform InsectTransform { get; set; }
        public SpriteRenderer InsectRenderer { get; set; }
        public SpriteRenderer[] Renderers { get; }
        public Collider2D[] Colliders { get; }
        public Dictionary<SpriteRenderer, Color> OriginalColors { get; } = new();
        public Dictionary<SpriteRenderer, int> OriginalSortingOrders { get; } = new();

        public LeafState(GameObject gameObject, Vector3 basePosition, bool requiresRubbing, bool isBee)
        {
            GameObject = gameObject;
            BasePosition = basePosition;
            RestingPosition = basePosition;
            RequiresRubbing = requiresRubbing;
            IsBee = isBee;

            Colliders = gameObject.GetComponentsInChildren<Collider2D>(true);
            Renderers = gameObject.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < Renderers.Length; i++)
            {
                SpriteRenderer renderer = Renderers[i];
                if (renderer != null)
                {
                    OriginalColors[renderer] = renderer.color;
                    OriginalSortingOrders[renderer] = renderer.sortingOrder;
                }
            }
        }
    }
}
