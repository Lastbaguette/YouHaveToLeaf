using System.Collections.Generic;
using UnityEngine;

namespace YouHaveToLeaf.Gameplay.Leaves
{
    /// <summary>
    /// Identifies the type of insect currently on a leaf.
    /// </summary>
    public enum InsectType
    {
        None = 0,
        Ladybug,
        Bee,
        Scarab,
        Papillon,
        Cafard,
        Chenille,
        Sauterelle
    }

    /// <summary>
    /// Holds all runtime state and cached components for a single spawned leaf.
    /// </summary>
    public sealed class LeafState
    {
        public GameObject GameObject { get; }
        public Vector3 BasePosition { get; }
        public Vector3 FeedbackOffset { get; set; }
        public float InteractionProgressDistance { get; set; }
        public InsectType ActiveInsect { get; set; }
        public bool RequiresRubbing
        {
            get => ActiveInsect == InsectType.Ladybug;
            set
            {
                if (!value && ActiveInsect == InsectType.Ladybug)
                {
                    ActiveInsect = InsectType.None;
                }
                else if (value)
                {
                    ActiveInsect = InsectType.Ladybug;
                }
            }
        }
        public bool IsBee
        {
            get => ActiveInsect == InsectType.Bee;
            set
            {
                if (!value && ActiveInsect == InsectType.Bee)
                {
                    ActiveInsect = InsectType.None;
                }
                else if (value)
                {
                    ActiveInsect = InsectType.Bee;
                }
            }
        }
        public int ScarabTapCount { get; set; }
        public float? BeeLastTouchTime { get; set; }
        public bool IsInBeeDeparture { get; set; }
        public bool IsInInsectDeparture { get; set; }
        public bool IsInSuccessAnimation { get; set; }

        public Transform InsectTransform { get; set; }
        public SpriteRenderer InsectRenderer { get; set; }
        public SpriteRenderer[] Renderers { get; }
        public Dictionary<SpriteRenderer, Color> OriginalColors { get; } = new();
        public Dictionary<SpriteRenderer, int> OriginalSortingOrders { get; } = new();

        public LeafState(GameObject gameObject, Vector3 basePosition, InsectType activeInsect)
        {
            GameObject = gameObject;
            BasePosition = basePosition;
            ActiveInsect = activeInsect;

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
