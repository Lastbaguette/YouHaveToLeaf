using UnityEngine;
using System.Collections.Generic;

public class GameplayLoop : MonoBehaviour
{
    [Header("Spawn")]
    [SerializeField] private GameObject leafPrefab;
    [SerializeField] private int leavesPerPoint = 1;
    [SerializeField] private float viewportPadding = 0.06f;
    [SerializeField] private float spawnJitter = 0.25f;
    [SerializeField] private float leafHitPoints = 1.5f;

    [Header("Frottement")]
    [SerializeField] private float rubRadius = 0.35f;
    [SerializeField] private float rubDamagePerPixel = 0.03f;
    [SerializeField] private float minRubPixelDistance = 1f;
    [SerializeField] private LayerMask leafLayerMask = ~0;

    private readonly Dictionary<GameObject, float> spawnedLeaves = new();
    private readonly Dictionary<int, Vector2> lastTouchPositions = new();
    private Camera mainCam;

    private static readonly Vector2[] EdgeViewportPoints =
    {
        new Vector2(0f, 0f),   // Bas gauche
        new Vector2(0.5f, 0f), // Bas centre
        new Vector2(1f, 0f),   // Bas droite
        new Vector2(0f, 0.5f), // Milieu gauche
        new Vector2(1f, 0.5f), // Milieu droite
        new Vector2(0f, 1f),   // Haut gauche
        new Vector2(0.5f, 1f), // Haut centre
        new Vector2(1f, 1f)    // Haut droite
    };

    private void Start()
    {
        mainCam = Camera.main;

        if (mainCam == null || leafPrefab == null)
        {
            return;
        }

        SpawnLeavesOnScreenEdges();
    }

    private void Update()
    {
        if (mainCam == null)
        {
            return;
        }

        HandleTouchInput();
        HandleMouseInput();
    }

    private void SpawnLeavesOnScreenEdges()
    {
        float worldDepth = Mathf.Abs(mainCam.transform.position.z);

        for (int i = 0; i < EdgeViewportPoints.Length; i++)
        {
            Vector2 basePoint = ClampViewportPoint(EdgeViewportPoints[i]);
            Vector3 baseWorld = mainCam.ViewportToWorldPoint(new Vector3(basePoint.x, basePoint.y, worldDepth));
            baseWorld.z = 0f;

            for (int j = 0; j < Mathf.Max(1, leavesPerPoint); j++)
            {
                Vector3 randomOffset = (Vector3)Random.insideUnitCircle * spawnJitter;
                randomOffset.z = 0f;

                GameObject leaf = Instantiate(leafPrefab, baseWorld + randomOffset, Quaternion.identity);
                spawnedLeaves[leaf] = leafHitPoints;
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

    private void HandleTouchInput()
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            int fingerId = touch.fingerId;

            if (touch.phase == TouchPhase.Began)
            {
                lastTouchPositions[fingerId] = touch.position;
                continue;
            }

            if (!lastTouchPositions.TryGetValue(fingerId, out Vector2 lastPos))
            {
                lastTouchPositions[fingerId] = touch.position;
                continue;
            }

            if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
            {
                float pixelDistance = Vector2.Distance(lastPos, touch.position);

                if (pixelDistance >= minRubPixelDistance)
                {
                    Vector2 worldPoint = ScreenToWorld2D(touch.position);
                    float damage = pixelDistance * rubDamagePerPixel;
                    RubLeavesAlongPath(ScreenToWorld2D(lastPos), worldPoint, damage);
                }

                lastTouchPositions[fingerId] = touch.position;
            }

            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                lastTouchPositions.Remove(fingerId);
            }
        }
    }

    private void HandleMouseInput()
    {
        if (Input.GetMouseButtonDown(0))
        {
            lastTouchPositions[-1] = Input.mousePosition;
            return;
        }

        if (Input.GetMouseButton(0) && lastTouchPositions.TryGetValue(-1, out Vector2 lastMousePos))
        {
            Vector2 mousePos = Input.mousePosition;
            float pixelDistance = Vector2.Distance(lastMousePos, mousePos);

            if (pixelDistance >= minRubPixelDistance)
            {
                Vector2 worldPoint = ScreenToWorld2D(mousePos);
                float damage = pixelDistance * rubDamagePerPixel;
                RubLeavesAlongPath(ScreenToWorld2D(lastMousePos), worldPoint, damage);
            }

            lastTouchPositions[-1] = mousePos;
        }

        if (Input.GetMouseButtonUp(0))
        {
            lastTouchPositions.Remove(-1);
        }
    }

    private void RubLeavesAt(Vector2 worldPosition, float damage)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(worldPosition, rubRadius, leafLayerMask);

        for (int i = 0; i < hits.Length; i++)
        {
            GameObject leaf = ResolveSpawnedLeaf(hits[i]);

            if (leaf == null)
            {
                continue;
            }

            if (!spawnedLeaves.TryGetValue(leaf, out float hp))
            {
                continue;
            }

            hp -= damage;

            if (hp <= 0f)
            {
                spawnedLeaves.Remove(leaf);
                Destroy(leaf);
            }
            else
            {
                spawnedLeaves[leaf] = hp;
            }
        }
    }

    private void RubLeavesAlongPath(Vector2 from, Vector2 to, float totalDamage)
    {
        float distance = Vector2.Distance(from, to);
        if (distance <= 0.0001f)
        {
            RubLeavesAt(to, totalDamage);
            return;
        }

        int steps = Mathf.Max(1, Mathf.CeilToInt(distance / (rubRadius * 0.5f)));
        float damagePerStep = totalDamage / steps;

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector2 p = Vector2.Lerp(from, to, t);
            RubLeavesAt(p, damagePerStep);
        }
    }

    private Vector2 ScreenToWorld2D(Vector2 screenPosition)
    {
        float depth = Mathf.Abs(mainCam.transform.position.z);
        Vector3 world = mainCam.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, depth));
        return new Vector2(world.x, world.y);
    }

    private GameObject ResolveSpawnedLeaf(Collider2D hit)
    {
        if (hit == null)
        {
            return null;
        }

        if (spawnedLeaves.ContainsKey(hit.gameObject))
        {
            return hit.gameObject;
        }

        Transform current = hit.transform;
        while (current != null)
        {
            if (spawnedLeaves.ContainsKey(current.gameObject))
            {
                return current.gameObject;
            }
            current = current.parent;
        }

        return null;
    }
}
