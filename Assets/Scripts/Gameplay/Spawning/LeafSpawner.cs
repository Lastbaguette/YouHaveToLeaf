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
            int ladybugLeafIndex = leafWithLadybugPrefab != null && totalLeavesToSpawn > 0
                ? InsectRandom.Next(totalLeavesToSpawn)
                : -1;
            int beeLeafIndex = leafWithBeePrefab != null && totalLeavesToSpawn > 0
                ? GetRandomLeafIndexExcluding(totalLeavesToSpawn, ladybugLeafIndex)
                : -1;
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

                    bool isLadybugLeaf = spawnIndex == ladybugLeafIndex;
                    bool isBeeLeaf = spawnIndex == beeLeafIndex;
                    GameObject selectedPrefab = isLadybugLeaf && leafWithLadybugPrefab != null
                        ? leafWithLadybugPrefab
                        : isBeeLeaf && leafWithBeePrefab != null
                            ? leafWithBeePrefab
                            : leafPrefab;

                    GameObject leaf = Object.Instantiate(selectedPrefab, spawnPosition, rotation);
                    LeafState state = new LeafState(leaf, spawnPosition, isLadybugLeaf, isBeeLeaf);
                    if (isBeeLeaf)
                    {
                        state.BeeLastTouchTime = Time.time;
                    }

                    AssignInsectReferences(state, isLadybugLeaf, isBeeLeaf);
                    registry.Register(state);
                    ApplyLeafSpawnTuning(leaf);

                    spawnIndex++;
                }
            }

            registry.SortScratchOrderByHeight();
            registry.UpdateCurrentActiveLeaf();
            visualController.RefreshLeafVisualStates();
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

        private static void AssignInsectReferences(LeafState state, bool isLadybugLeaf, bool isBeeLeaf)
        {
            if (!isLadybugLeaf && !isBeeLeaf)
            {
                return;
            }

            foreach (Transform t in state.GameObject.GetComponentsInChildren<Transform>(true))
            {
                if (t == state.GameObject.transform)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(t.name))
                {
                    continue;
                }

                bool matches = (isLadybugLeaf && t.name.IndexOf("lady", System.StringComparison.OrdinalIgnoreCase) >= 0) ||
                               (isBeeLeaf && t.name.IndexOf("bee", System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (matches)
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

        private static int GetRandomLeafIndexExcluding(int totalLeaves, int excludedIndex)
        {
            if (totalLeaves <= 0)
            {
                return -1;
            }

            if (excludedIndex < 0 || excludedIndex >= totalLeaves)
            {
                return InsectRandom.Next(totalLeaves);
            }

            if (totalLeaves == 1)
            {
                return 0;
            }

            int randomIndex = InsectRandom.Next(totalLeaves - 1);
            return randomIndex >= excludedIndex ? randomIndex + 1 : randomIndex;
        }
    }
}
