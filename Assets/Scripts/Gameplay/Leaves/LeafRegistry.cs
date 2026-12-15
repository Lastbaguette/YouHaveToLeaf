using System.Collections.Generic;
using UnityEngine;

namespace YouHaveToLeaf.Gameplay.Leaves
{
    /// <summary>
    /// Tracks all active leaves, their scratch order, and the currently active leaf.
    /// </summary>
    public sealed class LeafRegistry
    {
        private readonly Dictionary<GameObject, LeafState> leaves = new();
        private readonly List<GameObject> scratchOrder = new();
        private int currentScratchIndex;

        public GameObject CurrentActiveLeaf { get; private set; }
        public int ActiveLeafCount => leaves.Count;
        public IReadOnlyList<GameObject> ScratchOrder => scratchOrder;
        public IEnumerable<LeafState> AllLeaves => leaves.Values;

        public void Clear()
        {
            leaves.Clear();
            scratchOrder.Clear();
            currentScratchIndex = 0;
            CurrentActiveLeaf = null;
        }

        public void Register(LeafState state)
        {
            if (state == null || state.GameObject == null)
            {
                return;
            }

            leaves[state.GameObject] = state;
            scratchOrder.Add(state.GameObject);
        }

        public bool Contains(GameObject leaf)
        {
            return leaf != null && leaves.ContainsKey(leaf);
        }

        public bool TryGetState(GameObject leaf, out LeafState state)
        {
            if (leaf == null)
            {
                state = null;
                return false;
            }

            return leaves.TryGetValue(leaf, out state);
        }

        public void Remove(GameObject leaf)
        {
            if (leaf != null)
            {
                leaves.Remove(leaf);
            }
        }

        public GameObject ResolveSpawnedLeaf(Collider2D hit)
        {
            if (hit == null)
            {
                return null;
            }

            if (leaves.ContainsKey(hit.gameObject))
            {
                return hit.gameObject;
            }

            Transform current = hit.transform;
            while (current != null)
            {
                if (leaves.ContainsKey(current.gameObject))
                {
                    return current.gameObject;
                }

                current = current.parent;
            }

            return null;
        }

        public void SortScratchOrderByHeight()
        {
            scratchOrder.Sort((a, b) =>
            {
                if (a == null && b == null) return 0;
                if (a == null) return 1;
                if (b == null) return -1;

                int byY = b.transform.position.y.CompareTo(a.transform.position.y);
                if (byY != 0)
                {
                    return byY;
                }

                return a.transform.position.x.CompareTo(b.transform.position.x);
            });
        }

        public GameObject UpdateCurrentActiveLeaf()
        {
            while (currentScratchIndex < scratchOrder.Count)
            {
                GameObject candidate = scratchOrder[currentScratchIndex];
                if (candidate != null && leaves.ContainsKey(candidate))
                {
                    CurrentActiveLeaf = candidate;
                    return CurrentActiveLeaf;
                }

                currentScratchIndex++;
            }

            CurrentActiveLeaf = null;
            return null;
        }

        public void AdvanceScratchIndex()
        {
            currentScratchIndex++;
            UpdateCurrentActiveLeaf();
        }
    }
}
