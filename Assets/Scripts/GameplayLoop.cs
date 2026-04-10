using UnityEngine;
using System.Collections.Generic;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class GameplayLoop : MonoBehaviour
{
    [Header("Spawn")]
    [SerializeField] private GameObject leafPrefab;
    [SerializeField] private int leavesPerPoint = 1;
    [SerializeField] private float viewportPadding = 0.06f;
    [SerializeField] private float spawnJitter = 0.25f;
    [SerializeField] private float leafHitPoints = 1.5f;

    [Header("Glissement")]
    [SerializeField] private float swipeDetectionRadius = 0.35f;
    [SerializeField] private float swipeProgressPerPixel = 0.03f;
    [SerializeField] private float minSwipePixelDistance = 1f;
    [SerializeField, Range(0f, 1f)] private float minSwipeAlignment = 0.55f;
    [SerializeField] private bool useLayerMask = false;
    [SerializeField] private LayerMask leafLayerMask = ~0;

    [Header("Visuel")]
    [SerializeField, Range(0.4f, 1f)] private float nonScratchableBrightness = 0.75f;
    [SerializeField] private int activeLeafSortingOrderBoost = 200;

    [Header("Timer")]
    [SerializeField] private bool showCompletionTimer = true;
    [SerializeField] private string completionTimerLabel = "Temps";
    [SerializeField] private Vector2 completionTimerScreenPosition = new Vector2(20f, 20f);
    [SerializeField] private int completionTimerFontSize = 26;

    private readonly Dictionary<GameObject, float> spawnedLeaves = new();
    private readonly Dictionary<GameObject, SpriteRenderer[]> leafRenderers = new();
    private readonly Dictionary<SpriteRenderer, Color> originalRendererColors = new();
    private readonly Dictionary<SpriteRenderer, int> originalRendererSortingOrders = new();
    private readonly List<GameObject> leafScratchOrder = new();
    private readonly Dictionary<int, Vector2> lastTouchPositions = new();
    private readonly HashSet<int> blockedPointerIds = new();
    private Camera mainCam;
    private int currentScratchIndex;
    private float runStartTime;
    private float completionTime;
    private bool isRunCompleted;

    private static readonly Vector2[] EdgeViewportPoints =
    {
        new Vector2(0f, 0f),   // Bas gauche
        new Vector2(0.25f, 0f),// Bas entre gauche et centre
        new Vector2(0.5f, 0f), // Bas centre
        new Vector2(0.75f, 0f),// Bas entre centre et droite
        new Vector2(1f, 0f),   // Bas droite
        new Vector2(0f, 0.5f), // Milieu gauche
        new Vector2(1f, 0.5f), // Milieu droite
        new Vector2(0f, 1f),   // Haut gauche
        new Vector2(0.25f, 1f),// Haut entre gauche et centre
        new Vector2(0.5f, 1f), // Haut centre
        new Vector2(0.75f, 1f),// Haut entre centre et droite
        new Vector2(1f, 1f)    // Haut droite
    };

    private void Start()
    {
        mainCam = Camera.main;
        runStartTime = Time.time;
        completionTime = 0f;
        isRunCompleted = false;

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
        spawnedLeaves.Clear();
        leafRenderers.Clear();
        originalRendererColors.Clear();
        originalRendererSortingOrders.Clear();
        leafScratchOrder.Clear();
        currentScratchIndex = 0;

        float worldDepth = Mathf.Abs(mainCam.transform.position.z);
        Vector3 screenCenterWorld = mainCam.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, worldDepth));
        screenCenterWorld.z = 0f;

        for (int i = 0; i < EdgeViewportPoints.Length; i++)
        {
            Vector2 basePoint = ClampViewportPoint(EdgeViewportPoints[i]);
            Vector3 baseWorld = mainCam.ViewportToWorldPoint(new Vector3(basePoint.x, basePoint.y, worldDepth));
            baseWorld.z = 0f;

            for (int j = 0; j < Mathf.Max(1, leavesPerPoint); j++)
            {
                Vector3 randomOffset = (Vector3)Random.insideUnitCircle * spawnJitter;
                randomOffset.z = 0f;

                Vector3 spawnPosition = baseWorld + randomOffset;
                Vector2 toCenter = (screenCenterWorld - spawnPosition);
                Quaternion rotation = toCenter.sqrMagnitude > 0.0001f
                    ? Quaternion.FromToRotation(Vector3.up, toCenter.normalized)
                    : Quaternion.identity;

                GameObject leaf = Instantiate(leafPrefab, spawnPosition, rotation);
                spawnedLeaves[leaf] = leafHitPoints;
                leafScratchOrder.Add(leaf);

                SpriteRenderer[] renderers = leaf.GetComponentsInChildren<SpriteRenderer>(true);
                leafRenderers[leaf] = renderers;
                for (int k = 0; k < renderers.Length; k++)
                {
                    SpriteRenderer renderer = renderers[k];
                    if (renderer != null)
                    {
                        originalRendererColors[renderer] = renderer.color;
                        originalRendererSortingOrders[renderer] = renderer.sortingOrder;
                    }
                }
            }
        }

        SortScratchOrderByHeight();
        RefreshLeafVisualStates();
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
            UnityEngine.Touch touch = Input.GetTouch(i);
            int fingerId = touch.fingerId;

            if (touch.phase == UnityEngine.TouchPhase.Began)
            {
                lastTouchPositions[fingerId] = touch.position;
                continue;
            }

            if (blockedPointerIds.Contains(fingerId))
            {
                if (touch.phase == UnityEngine.TouchPhase.Ended || touch.phase == UnityEngine.TouchPhase.Canceled)
                {
                    blockedPointerIds.Remove(fingerId);
                    lastTouchPositions.Remove(fingerId);
                }
                else
                {
                    lastTouchPositions[fingerId] = touch.position;
                }

                continue;
            }

            if (!lastTouchPositions.TryGetValue(fingerId, out Vector2 lastPos))
            {
                lastTouchPositions[fingerId] = touch.position;
                continue;
            }

            if (touch.phase == UnityEngine.TouchPhase.Moved)
            {
                TrySlideOnActiveLeaf(lastPos, touch.position, fingerId);

                lastTouchPositions[fingerId] = touch.position;
            }

            if (touch.phase == UnityEngine.TouchPhase.Ended || touch.phase == UnityEngine.TouchPhase.Canceled)
            {
                lastTouchPositions.Remove(fingerId);
            }
        }
    }

    private void HandleMouseInput()
    {
        bool mouseDown = IsPrimaryMouseDown();
        bool mouseHeld = IsPrimaryMouseHeld();
        bool mouseUp = IsPrimaryMouseUp();

        if (mouseDown)
        {
            Vector2 mousePos = GetMouseScreenPosition();
            lastTouchPositions[-1] = mousePos;
        }

        if (mouseHeld && lastTouchPositions.TryGetValue(-1, out Vector2 lastMousePos))
        {
            Vector2 mousePos = GetMouseScreenPosition();
            if (!blockedPointerIds.Contains(-1))
            {
                TrySlideOnActiveLeaf(lastMousePos, mousePos, -1);
            }

            lastTouchPositions[-1] = mousePos;
        }

        if (mouseUp)
        {
            blockedPointerIds.Remove(-1);
            lastTouchPositions.Remove(-1);
        }
    }

    private Vector2 GetMouseScreenPosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            return Mouse.current.position.ReadValue();
        }
#endif
        return Input.mousePosition;
    }

    private bool IsPrimaryMouseDown()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            return Mouse.current.leftButton.wasPressedThisFrame;
        }
#endif
        return Input.GetMouseButtonDown(0);
    }

    private bool IsPrimaryMouseHeld()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            return Mouse.current.leftButton.isPressed;
        }
#endif
        return Input.GetMouseButton(0);
    }

    private bool IsPrimaryMouseUp()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            return Mouse.current.leftButton.wasReleasedThisFrame;
        }
#endif
        return Input.GetMouseButtonUp(0);
    }

    private void TrySlideOnActiveLeaf(Vector2 fromScreen, Vector2 toScreen, int pointerId)
    {
        float pixelDistance = Vector2.Distance(fromScreen, toScreen);
        if (pixelDistance < minSwipePixelDistance)
        {
            return;
        }

        GameObject activeLeaf = GetCurrentScratchableLeaf();
        if (activeLeaf == null)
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

        bool touchesActiveLeaf = IsPointOnLeaf(activeLeaf, fromWorld) || IsPointOnLeaf(activeLeaf, toWorld);
        if (!touchesActiveLeaf)
        {
            return;
        }

        Vector2 expectedDirection = -((Vector2)activeLeaf.transform.up).normalized;
        float alignment = Vector2.Dot(worldDelta.normalized, expectedDirection);
        if (alignment < Mathf.Clamp01(minSwipeAlignment))
        {
            return;
        }

        float progress = pixelDistance * swipeProgressPerPixel * alignment;
        ApplyDamageToLeaf(activeLeaf, progress, pointerId);
    }

    private bool IsPointOnLeaf(GameObject leaf, Vector2 worldPosition)
    {
        Collider2D[] hits = useLayerMask
            ? Physics2D.OverlapCircleAll(worldPosition, swipeDetectionRadius, leafLayerMask)
            : Physics2D.OverlapCircleAll(worldPosition, swipeDetectionRadius);

        for (int i = 0; i < hits.Length; i++)
        {
            GameObject hitLeaf = ResolveSpawnedLeaf(hits[i]);

            if (hitLeaf == null)
            {
                continue;
            }

            if (hitLeaf == leaf)
            {
                return true;
            }
        }

        return false;
    }

    private void ApplyDamageToLeaf(GameObject leaf, float damage, int pointerId)
    {
        if (leaf == null || damage <= 0f)
        {
            return;
        }

        if (!spawnedLeaves.TryGetValue(leaf, out float hp))
        {
            return;
        }

        hp -= damage;

        if (hp <= 0f)
        {
            spawnedLeaves.Remove(leaf);
            leafRenderers.Remove(leaf);
            Destroy(leaf);
            blockedPointerIds.Add(pointerId);
            AdvanceScratchOrder();
            RefreshLeafVisualStates();

            if (!isRunCompleted && spawnedLeaves.Count == 0)
            {
                isRunCompleted = true;
                completionTime = Time.time - runStartTime;
            }
        }
        else
        {
            spawnedLeaves[leaf] = hp;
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

    private void SortScratchOrderByHeight()
    {
        leafScratchOrder.Sort((a, b) =>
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

    private GameObject GetCurrentScratchableLeaf()
    {
        while (currentScratchIndex < leafScratchOrder.Count)
        {
            GameObject candidate = leafScratchOrder[currentScratchIndex];
            if (candidate != null && spawnedLeaves.ContainsKey(candidate))
            {
                return candidate;
            }

            currentScratchIndex++;
        }

        return null;
    }

    private void AdvanceScratchOrder()
    {
        currentScratchIndex++;

        // Force a new press/swipe for the next leaf so stacked leaves are not removed in one continuous drag.
        lastTouchPositions.Clear();

        while (currentScratchIndex < leafScratchOrder.Count)
        {
            GameObject candidate = leafScratchOrder[currentScratchIndex];
            if (candidate != null && spawnedLeaves.ContainsKey(candidate))
            {
                break;
            }

            currentScratchIndex++;
        }
    }

    private void RefreshLeafVisualStates()
    {
        GameObject activeLeaf = GetCurrentScratchableLeaf();

        foreach (KeyValuePair<GameObject, float> kvp in spawnedLeaves)
        {
            GameObject leaf = kvp.Key;
            bool isActive = leaf == activeLeaf;
            SetLeafVisualState(leaf, isActive);
        }
    }

    private void SetLeafVisualState(GameObject leaf, bool isActive)
    {
        if (leaf == null || !leafRenderers.TryGetValue(leaf, out SpriteRenderer[] renderers))
        {
            return;
        }

        Collider2D[] colliders = leaf.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = isActive;
            }
        }

        float brightness = isActive ? 1f : nonScratchableBrightness;
        float clampedBrightness = Mathf.Clamp01(brightness);
        int boost = Mathf.Max(0, activeLeafSortingOrderBoost);

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];
            if (renderer == null)
            {
                continue;
            }

            if (originalRendererColors.TryGetValue(renderer, out Color baseColor))
            {
                renderer.color = new Color(
                    baseColor.r * clampedBrightness,
                    baseColor.g * clampedBrightness,
                    baseColor.b * clampedBrightness,
                    baseColor.a
                );
            }

            if (originalRendererSortingOrders.TryGetValue(renderer, out int baseOrder))
            {
                renderer.sortingOrder = isActive ? baseOrder + boost : baseOrder;
            }
        }
    }

    private void OnGUI()
    {
        if (!showCompletionTimer || !isRunCompleted)
        {
            return;
        }

        int fontSize = Mathf.Max(10, completionTimerFontSize);
        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };

        string text = string.Format("{0} : {1:0.00}s", completionTimerLabel, completionTime);
        Vector2 size = style.CalcSize(new GUIContent(text));
        Rect shadowRect = new Rect(
            completionTimerScreenPosition.x + 2f,
            completionTimerScreenPosition.y + 2f,
            size.x,
            size.y);
        Rect textRect = new Rect(
            completionTimerScreenPosition.x,
            completionTimerScreenPosition.y,
            size.x,
            size.y);

        Color previousColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(shadowRect, text, style);
        GUI.color = previousColor;
        GUI.Label(textRect, text, style);
    }
}
