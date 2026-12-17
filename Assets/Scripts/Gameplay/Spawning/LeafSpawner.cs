using System.Collections.Generic;
using UnityEngine;
using YouHaveToLeaf.Gameplay.Leaves;

namespace YouHaveToLeaf.Gameplay.Spawning
{
    /// <summary>
    /// Spawns leaves around screen edges, assigns special insects, and initializes scratch order.
    /// </summary>
    public sealed class LeafSpawner
    {
        private static readonly System.Random InsectRandom = new System.Random(System.Guid.NewGuid().GetHashCode());

        private static readonly Vector2[] EdgeViewportPoints =
        {
            new Vector2(0f, 0f),    // Bas gauche
            new Vector2(0.25f, 0f), // Bas entre gauche et centre
            new Vector2(0.5f, 0f),  // Bas centre
            new Vector2(0.75f, 0f), // Bas entre centre et droite
            new Vector2(1f, 0f),    // Bas droite
            new Vector2(0f, 0.5f),  // Milieu gauche
            new Vector2(1f, 0.5f),  // Milieu droite
            new Vector2(0f, 1f),    // Haut gauche
            new Vector2(0.25f, 1f), // Haut entre gauche et centre
            new Vector2(0.5f, 1f),  // Haut centre
            new Vector2(0.75f, 1f), // Haut entre centre et droite
            new Vector2(1f, 1f)     // Haut droite
        };

        private readonly LeafRegistry registry;
        private readonly LeafVisualController visualController;
        private readonly Camera mainCam;
        private readonly GameObject leafPrefab;
        private readonly GameObject leafWithLadybugPrefab;
        private readonly GameObject leafWithBeePrefab;
        private readonly GameObject leafWithScarabPrefab;
        private readonly GameObject leafWithPapillonPrefab;
        private readonly GameObject leafWithCafardPrefab;
        private readonly GameObject leafWithChenillePrefab;
        private readonly GameObject leafWithSauterellePrefab;
        private readonly System.Func<InsectType, bool> isInsectEnabled;
        private readonly int leavesPerPoint;
        private readonly float viewportPadding;
        private readonly float spawnJitter;
        private readonly float leafSizeMultiplier;

        public LeafSpawner(
            LeafRegistry registry,
            LeafVisualController visualController,
            Camera mainCam,
            GameObject leafPrefab,
            GameObject leafWithLadybugPrefab,
            GameObject leafWithBeePrefab,
            GameObject leafWithScarabPrefab,
            GameObject leafWithPapillonPrefab,
            GameObject leafWithCafardPrefab,
            GameObject leafWithChenillePrefab,
            GameObject leafWithSauterellePrefab,
            System.Func<InsectType, bool> isInsectEnabled,
            int leavesPerPoint,
            float viewportPadding,
            float spawnJitter,
            float leafSizeMultiplier)
        {
            this.registry = registry;
            this.visualController = visualController;
            this.mainCam = mainCam;
            this.leafPrefab = leafPrefab;
            this.leafWithLadybugPrefab = leafWithLadybugPrefab;
            this.leafWithBeePrefab = leafWithBeePrefab;
            this.leafWithScarabPrefab = leafWithScarabPrefab;
            this.leafWithPapillonPrefab = leafWithPapillonPrefab;
            this.leafWithCafardPrefab = leafWithCafardPrefab;
            this.leafWithChenillePrefab = leafWithChenillePrefab;
            this.leafWithSauterellePrefab = leafWithSauterellePrefab;
            this.isInsectEnabled = isInsectEnabled;
            this.leavesPerPoint = leavesPerPoint;
            this.viewportPadding = viewportPadding;
            this.spawnJitter = spawnJitter;
            this.leafSizeMultiplier = leafSizeMultiplier;
        }

        public void SpawnLeavesOnScreenEdges()
        {
            registry.Clear();

            float worldDepth = Mathf.Abs(mainCam.transform.position.z);
            Vector3 screenCenterWorld = mainCam.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, worldDepth));
            screenCenterWorld.z = 0f;

            int perPoint = Mathf.Max(1, leavesPerPoint);
            int totalLeavesToSpawn = EdgeViewportPoints.Length * perPoint;
            Dictionary<int, (InsectType type, GameObject prefab)> insectAssignments = BuildInsectAssignments(totalLeavesToSpawn);
            int spawnIndex = 0;

            for (int i = 0; i < EdgeViewportPoints.Length; i++)
            {
                Vector2 basePoint = ClampViewportPoint(EdgeViewportPoints[i]);
                Vector3 baseWorld = mainCam.ViewportToWorldPoint(new Vector3(basePoint.x, basePoint.y, worldDepth));
                baseWorld.z = 0f;

                for (int j = 0; j < perPoint; j++)
                {
                    Vector3 randomOffset = (Vector3)Random.insideUnitCircle * spawnJitter;
                    randomOffset.z = 0f;

                    Vector3 spawnPosition = baseWorld + randomOffset;
                    Vector2 toCenter = screenCenterWorld - spawnPosition;
                    Quaternion rotation = toCenter.sqrMagnitude > 0.0001f
                        ? Quaternion.FromToRotation(Vector3.up, toCenter.normalized)
                        : Quaternion.identity;

                    InsectType insectType = InsectType.None;
                    GameObject selectedPrefab = leafPrefab;
                    if (insectAssignments.TryGetValue(spawnIndex, out var assigned))
                    {
                        insectType = assigned.type;
                        selectedPrefab = assigned.prefab;
                    }

                    GameObject leaf = Object.Instantiate(selectedPrefab, spawnPosition, rotation);
                    LeafState state = new LeafState(leaf, spawnPosition, insectType);
                    if (insectType == InsectType.Bee)
                    {
                        state.BeeLastTouchTime = Time.time;
                    }

                    AssignInsectReferences(state, insectType);
                    registry.Register(state);
                    ApplyLeafSpawnTuning(leaf);

                    spawnIndex++;
                }
            }

            registry.SortScratchOrderByHeight();
            registry.UpdateCurrentActiveLeaf();
            visualController.RefreshLeafVisualStates();
        }

        private Dictionary<int, (InsectType type, GameObject prefab)> BuildInsectAssignments(int totalLeaves)
        {
            var assignments = new Dictionary<int, (InsectType, GameObject)>();
            if (totalLeaves <= 0)
            {
                return assignments;
            }

            var availableIndices = new List<int>(totalLeaves);
            for (int i = 0; i < totalLeaves; i++)
            {
                availableIndices.Add(i);
            }

            var insectPrefabs = new (InsectType type, GameObject prefab)[]
            {
                (InsectType.Ladybug, leafWithLadybugPrefab),
                (InsectType.Bee, leafWithBeePrefab),
                (InsectType.Scarab, leafWithScarabPrefab),
                (InsectType.Papillon, leafWithPapillonPrefab),
                (InsectType.Cafard, leafWithCafardPrefab),
                (InsectType.Chenille, leafWithChenillePrefab),
                (InsectType.Sauterelle, leafWithSauterellePrefab)
            };

            for (int i = 0; i < insectPrefabs.Length; i++)
            {
                if (isInsectEnabled != null && !isInsectEnabled(insectPrefabs[i].type))
                {
                    continue;
                }

                TryAssignRandomInsect(assignments, availableIndices, insectPrefabs[i].type, insectPrefabs[i].prefab);
            }

            return assignments;
        }

        private static void TryAssignRandomInsect(
            Dictionary<int, (InsectType, GameObject)> assignments,
            List<int> availableIndices,
            InsectType type,
            GameObject prefab)
        {
            if (prefab == null || availableIndices.Count == 0)
            {
                return;
            }

            int pickPos = InsectRandom.Next(availableIndices.Count);
            int leafIndex = availableIndices[pickPos];
            availableIndices.RemoveAt(pickPos);
            assignments[leafIndex] = (type, prefab);
        }

        private void ApplyLeafSpawnTuning(GameObject leaf)
        {
            if (leaf == null)
            {
                return;
            }

            float size = Mathf.Clamp(leafSizeMultiplier, 0.01f, 10f);
            leaf.transform.localScale *= size;

            visualController.ApplyLeafOrientationOffset(leaf);
        }

        private static void AssignInsectReferences(LeafState state, InsectType insectType)
        {
            if (insectType == InsectType.None)
            {
                return;
            }

            string keyword = insectType switch
            {
                InsectType.Ladybug => "lady",
                InsectType.Bee => "bee",
                InsectType.Scarab => "scarab",
                InsectType.Papillon => "papillon",
                InsectType.Cafard => "cafard",
                InsectType.Chenille => "chenille",
                InsectType.Sauterelle => "sauterelle",
                _ => string.Empty
            };

            foreach (Transform t in state.GameObject.GetComponentsInChildren<Transform>(true))
            {
                if (t == state.GameObject.transform)
                {
                    continue;
                }

                string tn = t.name != null ? t.name.ToLower() : string.Empty;
                if (!string.IsNullOrEmpty(keyword) && tn.Contains(keyword))
                {
                    state.InsectTransform = t;
                    state.InsectRenderer = t.GetComponent<SpriteRenderer>();
                    break;
                }
            }
        }

        private Vector2 ClampViewportPoint(Vector2 point)
        {
            return new Vector2(
                Mathf.Clamp(point.x, viewportPadding, 1f - viewportPadding),
                Mathf.Clamp(point.y, viewportPadding, 1f - viewportPadding)
            );
        }
    }
}
