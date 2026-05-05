using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.Collections;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class GameplayLoop : MonoBehaviour
{
    [Header("Spawn")]
    [SerializeField] private GameObject leafPrefab;
    [SerializeField] private GameObject leafWithLadybugPrefab;
    [SerializeField] private GameObject leafWithBeePrefab;
    [SerializeField] private int leavesPerPoint = 1;
    [SerializeField] private float viewportPadding = 0.06f;
    [SerializeField] private float spawnJitter = 0.25f;
    [SerializeField] private float leafHitPoints = 1.5f;
    [SerializeField, Range(0.5f, 1f)] private float leafSizeMultiplier = 0.7f;
    [SerializeField] private float verticalLeafSpawnOffset = -0.30f;
    [SerializeField] private float horizontalLeafSpawnOffset = 0.02f;

    [Header("Feedback")]
    [SerializeField] private float wrongSwipeVibrationAmplitude = 0.08f;
    [SerializeField] private float wrongSwipeVibrationFrequency = 22f;
    [SerializeField] private float correctSwipeFollowDistanceCm = 2.5f;
    [SerializeField] private float successGlideDuration = 0.28f;
    [SerializeField] private float successGlideDistanceMultiplier = 2.4f;
    [SerializeField] private float ladybugRubDistanceCm = 6f;
    [SerializeField] private float ladybugVisualFollowDistanceCm = 0.35f;
    [SerializeField] private float ladybugMinRubPixelDistance = 20f;
    [SerializeField, Range(0.005f, 5f)] private float ladybugRubProgressMultiplier = 0.05f;
    [SerializeField] private float beeIdleConversionDelay = 2f;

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
    [SerializeField] private int inactiveLeafSortingOrderStep = 5;

    [Header("Insects")]
    [SerializeField] private float insectSlideOffDuration = 0.28f;
    [SerializeField] private float insectSlideOffDistanceMultiplier = 1.2f;
    [SerializeField] private float insectInteractionUnlockDelay = 0.25f;

    [Header("Timer")]
    [SerializeField] private bool showCompletionTimer = true;
    [SerializeField] private string completionTimerLabel = "Temps";
    [SerializeField] private Vector2 completionTimerScreenPosition = new Vector2(20f, 20f);
    [SerializeField] private int completionTimerFontSize = 26;
    [Header("End of Run UI")]
    [SerializeField] private float endRunPanelDelay = 1.5f;
    [SerializeField] private GameObject celebrationPanel;
    [SerializeField] private ParticleSystem confettiSystem;
    [SerializeField] private GameObject endRunPanel;
    [SerializeField] private GameObject nameEntrySection;
    [SerializeField] private GameObject leaderboardSection;
    [SerializeField] private TMP_InputField nameInputField;
    [SerializeField] private TMP_Text runTimeDisplayText;
    [SerializeField] private TMP_Text rankDisplayText;
    [SerializeField] private LeaderboardUIManager leaderboardUIManager;

    [Header("UI")]
    [SerializeField] private DamageVignette damageVignette;

    private readonly Dictionary<GameObject, float> spawnedLeaves = new();
    private readonly Dictionary<GameObject, SpriteRenderer[]> leafRenderers = new();
    private readonly Dictionary<GameObject, Vector3> leafBasePositions = new();
    private readonly Dictionary<GameObject, Vector3> leafFeedbackOffsets = new();
    private readonly Dictionary<GameObject, float> leafInteractionProgressDistances = new();
    private readonly Dictionary<GameObject, float> leafCorrectSwipeDistances = new();
    private readonly Dictionary<GameObject, bool> leafRequiresRubbing = new();
    private readonly Dictionary<GameObject, float> leafBeeLastTouchTimes = new();
    private readonly Dictionary<GameObject, bool> leafIsBee = new();
    private readonly Dictionary<GameObject, Transform> leafInsectTransforms = new();
    private readonly Dictionary<GameObject, SpriteRenderer> leafInsectRenderers = new();
    private readonly Dictionary<GameObject, int> leafLadybugShakeCounts = new();
    private readonly Dictionary<GameObject, float> leafLadybugLastShakeTime = new();
    private readonly HashSet<GameObject> leavesInBeeDeparture = new();
    private readonly Dictionary<SpriteRenderer, Color> originalRendererColors = new();
    private readonly Dictionary<SpriteRenderer, int> originalRendererSortingOrders = new();
    private readonly List<GameObject> leafScratchOrder = new();
    private readonly Dictionary<int, Vector2> lastTouchPositions = new();
    private readonly HashSet<int> blockedPointerIds = new();
    private readonly HashSet<GameObject> leavesInSuccessAnimation = new();
    private static readonly System.Random ladybugRandom = new System.Random(System.Guid.NewGuid().GetHashCode());
    private Camera mainCam;
    private int currentScratchIndex;
    private GameObject currentActiveLeaf;
    private float runStartTime;
    private float completionTime;
    private bool isRunCompleted;
    private LeaderboardEntry currentRunEntry;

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

        // Block all game input once the run is over
        if (isRunCompleted)
        {
            return;
        }

        HandleTouchInput();
        HandleMouseInput();
        UpdateBeeLeafTimers();
    }

    private void SpawnLeavesOnScreenEdges()
    {
        spawnedLeaves.Clear();
        leafRenderers.Clear();
        leafBasePositions.Clear();
        leafFeedbackOffsets.Clear();
        leafInteractionProgressDistances.Clear();
        leafCorrectSwipeDistances.Clear();
        leafRequiresRubbing.Clear();
        leafBeeLastTouchTimes.Clear();
        leafIsBee.Clear();
        leavesInBeeDeparture.Clear();
        originalRendererColors.Clear();
        originalRendererSortingOrders.Clear();
        leafScratchOrder.Clear();
        currentScratchIndex = 0;
        currentActiveLeaf = null;

        float worldDepth = Mathf.Abs(mainCam.transform.position.z);
        Vector3 screenCenterWorld = mainCam.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, worldDepth));
        screenCenterWorld.z = 0f;

        int totalLeavesToSpawn = EdgeViewportPoints.Length * Mathf.Max(1, leavesPerPoint);
        int ladybugLeafIndex = leafWithLadybugPrefab != null && totalLeavesToSpawn > 0
            ? ladybugRandom.Next(totalLeavesToSpawn)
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

            for (int j = 0; j < Mathf.Max(1, leavesPerPoint); j++)
            {
                Vector3 randomOffset = (Vector3)Random.insideUnitCircle * spawnJitter;
                randomOffset.z = 0f;

                Vector3 spawnPosition = baseWorld + randomOffset;
                Vector2 toCenter = (screenCenterWorld - spawnPosition);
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
                GameObject leaf = Instantiate(selectedPrefab, spawnPosition, rotation);
                leafBasePositions[leaf] = spawnPosition;
                leafFeedbackOffsets[leaf] = Vector3.zero;
                leafInteractionProgressDistances[leaf] = 0f;
                leafCorrectSwipeDistances[leaf] = 0f;
                leafRequiresRubbing[leaf] = isLadybugLeaf;
                leafIsBee[leaf] = isBeeLeaf;
                if (isBeeLeaf)
                {
                    leafBeeLastTouchTimes[leaf] = Time.time;
                }
                ApplyLeafSpawnTuning(leaf);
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

                // detect insect child (ladybug or bee) if present
                Transform foundInsect = null;
                SpriteRenderer insectRenderer = null;
                foreach (Transform t in leaf.GetComponentsInChildren<Transform>(true))
                {
                    if (t == leaf.transform)
                    {
                        continue;
                    }

                    string tn = t.name != null ? t.name.ToLower() : string.Empty;
                    if (isLadybugLeaf && tn.Contains("lady"))
                    {
                        foundInsect = t;
                        insectRenderer = t.GetComponent<SpriteRenderer>();
                        break;
                    }

                    if (isBeeLeaf && tn.Contains("bee"))
                    {
                        foundInsect = t;
                        insectRenderer = t.GetComponent<SpriteRenderer>();
                        break;
                    }
                }

                if (foundInsect != null)
                {
                    leafInsectTransforms[leaf] = foundInsect;
                    if (insectRenderer != null)
                    {
                        leafInsectRenderers[leaf] = insectRenderer;
                    }
                }

                spawnIndex++;
            }
        }

        SortScratchOrderByHeight();
        UpdateCurrentActiveLeaf();
        RefreshLeafVisualStates();
    }

    private void ApplyLeafSpawnTuning(GameObject leaf)
    {
        if (leaf == null)
        {
            return;
        }

        float size = Mathf.Clamp(leafSizeMultiplier, 0.01f, 10f);
        leaf.transform.localScale *= size;

        ApplyLeafOrientationOffset(leaf);
    }

    private void ApplyLeafOrientationOffset(GameObject leaf)
    {
        if (leaf == null || !leafBasePositions.TryGetValue(leaf, out Vector3 basePosition) || mainCam == null)
        {
            return;
        }

        float worldDepth = Mathf.Abs(mainCam.transform.position.z);
        Vector3 screenCenterWorld = mainCam.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, worldDepth));
        screenCenterWorld.z = 0f;

        Vector2 toCenter = (Vector2)(screenCenterWorld - basePosition);
        if (toCenter.sqrMagnitude <= 0.0001f)
        {
            leaf.transform.position = basePosition + GetLeafFeedbackOffset(leaf);
            return;
        }

        float offset = GetDirectionWeightedOffset(toCenter.normalized);
        leaf.transform.position = basePosition + (Vector3)toCenter.normalized * offset + GetLeafFeedbackOffset(leaf);
    }

    private Vector3 GetLeafFeedbackOffset(GameObject leaf)
    {
        if (leaf == null || !leafFeedbackOffsets.TryGetValue(leaf, out Vector3 feedbackOffset))
        {
            return Vector3.zero;
        }

        return feedbackOffset;
    }

    private void SetLeafFeedbackOffset(GameObject leaf, Vector3 feedbackOffset)
    {
        if (leaf == null)
        {
            return;
        }

        leafFeedbackOffsets[leaf] = feedbackOffset;
        ApplyLeafOrientationOffset(leaf);
    }

    private void ResetLeafFeedbackOffset(GameObject leaf)
    {
        if (leaf == null)
        {
            return;
        }

        leafFeedbackOffsets[leaf] = Vector3.zero;
        ApplyLeafOrientationOffset(leaf);
    }

    private void ResetAllLeafFeedbackOffsets()
    {
        foreach (KeyValuePair<GameObject, float> kvp in spawnedLeaves)
        {
            GameObject leaf = kvp.Key;
            if (leaf != null)
            {
                leafFeedbackOffsets[leaf] = Vector3.zero;
                ApplyLeafOrientationOffset(leaf);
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
                RegisterBeeLeafTouch(touch.position);
                continue;
            }

            if (blockedPointerIds.Contains(fingerId))
            {
                if (touch.phase == UnityEngine.TouchPhase.Ended || touch.phase == UnityEngine.TouchPhase.Canceled)
                {
                    blockedPointerIds.Remove(fingerId);
                    lastTouchPositions.Remove(fingerId);
                    ResetLeafFeedbackOffset(currentActiveLeaf);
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
                RegisterBeeLeafTouch(touch.position);
                TrySlideOnActiveLeaf(lastPos, touch.position, fingerId);

                lastTouchPositions[fingerId] = touch.position;
            }

            if (touch.phase == UnityEngine.TouchPhase.Ended || touch.phase == UnityEngine.TouchPhase.Canceled)
            {
                lastTouchPositions.Remove(fingerId);
                ResetLeafFeedbackOffset(currentActiveLeaf);
            }
        }
    }

    private void HandleMouseInput()
    {
        bool mouseDown = IsPrimaryMouseDown();
        bool mouseHeld = IsPrimaryMouseHeld();
        bool mouseUp = IsPrimaryMouseUp();
        Vector2 mousePos = GetMouseScreenPosition();

        if (mouseDown)
        {
            lastTouchPositions[-1] = mousePos;
            RegisterBeeLeafTouch(mousePos);
        }

        if (mouseHeld && lastTouchPositions.TryGetValue(-1, out Vector2 lastMousePos))
        {
            RegisterBeeLeafTouch(mousePos);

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
            ResetLeafFeedbackOffset(currentActiveLeaf);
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

        GameObject activeLeaf = currentActiveLeaf;
        if (activeLeaf == null)
        {
            return;
        }

        if (leavesInSuccessAnimation.Contains(activeLeaf))
        {
            return;
        }

        if (IsBeeLeaf(activeLeaf))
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

        if (leafRequiresRubbing.TryGetValue(activeLeaf, out bool requiresRubbing) && requiresRubbing)
        {
            float minRubPixels = Mathf.Max(minSwipePixelDistance, ladybugMinRubPixelDistance);
            if (pixelDistance < minRubPixels)
            {
                return;
            }

            float rubProgressMultiplier = Mathf.Max(0.005f, ladybugRubProgressMultiplier);
            float rubProgress = worldDelta.magnitude * rubProgressMultiplier;
            ApplyCorrectDirectionFeedback(activeLeaf, worldDelta.normalized, rubProgress);

            if (ShouldTriggerSuccessAnimation(activeLeaf))
            {
                bool hasInsect = leafInsectTransforms.TryGetValue(activeLeaf, out Transform _);
                if (hasInsect)
                {
                    StartCoroutine(AnimateInsectSlideOffForLeaf(activeLeaf, GetLeafForwardDirection(activeLeaf)));
                    leafRequiresRubbing[activeLeaf] = false;
                }
                else
                {
                    StartCoroutine(AnimateSuccessfulSwipe(activeLeaf, worldDelta.normalized, pointerId));
                }
            }

            return;
        }

        float alignment = Vector2.Dot(worldDelta.normalized, expectedDirection);
        if (alignment < Mathf.Clamp01(minSwipeAlignment))
        {
            ApplyWrongDirectionFeedback(activeLeaf, worldDelta.normalized);
            leafCorrectSwipeDistances[activeLeaf] = 0f;
            return;
        }

        float progress = pixelDistance * swipeProgressPerPixel * alignment;
        ApplyCorrectDirectionFeedback(activeLeaf, expectedDirection, progress);

        if (ShouldTriggerSuccessAnimation(activeLeaf))
        {
            bool hasInsect = leafInsectTransforms.TryGetValue(activeLeaf, out Transform _);
            if (hasInsect)
            {
                StartCoroutine(AnimateInsectSlideOffForLeaf(activeLeaf, GetLeafForwardDirection(activeLeaf)));
                leafRequiresRubbing[activeLeaf] = false;
            }
            else
            {
                StartCoroutine(AnimateSuccessfulSwipe(activeLeaf, expectedDirection, pointerId));
            }
        }
    }

    private void ApplyWrongDirectionFeedback(GameObject leaf, Vector2 swipeDirection)
    {
        float amplitude = Mathf.Max(0f, wrongSwipeVibrationAmplitude);
        float frequency = Mathf.Max(0f, wrongSwipeVibrationFrequency);
        float vibration = Mathf.Sin(Time.time * frequency) * amplitude;
        Vector3 feedbackOffset = (Vector3)swipeDirection * vibration;
        feedbackOffset.z = 0f;
        SetLeafFeedbackOffset(leaf, feedbackOffset);
    }

    private void ApplyCorrectDirectionFeedback(GameObject leaf, Vector2 expectedDirection, float progressDistance)
    {
        if (leaf == null)
        {
            return;
        }

        float currentDistance = 0f;
        leafInteractionProgressDistances.TryGetValue(leaf, out currentDistance);
        currentDistance += Mathf.Max(0f, progressDistance);
        leafInteractionProgressDistances[leaf] = currentDistance;

        float targetDistance = GetVisualFollowDistanceWorldUnits(leaf);
        float clampedDistance = Mathf.Min(targetDistance, leafInteractionProgressDistances[leaf]);
        leafCorrectSwipeDistances[leaf] = clampedDistance;

        Vector3 feedbackOffset = (Vector3)expectedDirection * clampedDistance;
        feedbackOffset.z = 0f;
        SetLeafFeedbackOffset(leaf, feedbackOffset);
    }

    private bool ShouldTriggerSuccessAnimation(GameObject leaf)
    {
        if (leaf == null || leavesInSuccessAnimation.Contains(leaf))
        {
            return false;
        }

        if (!leafInteractionProgressDistances.TryGetValue(leaf, out float currentDistance))
        {
            return false;
        }

        float requiredDistance = GetRequiredInteractionDistanceWorldUnits(leaf);
        return currentDistance >= requiredDistance;
    }

    private float GetRequiredInteractionDistanceWorldUnits(GameObject leaf)
    {
        if (leaf != null && leafRequiresRubbing.TryGetValue(leaf, out bool requiresRubbing) && requiresRubbing)
        {
            return GetDistanceWorldUnitsFromCentimeters(Mathf.Max(0f, ladybugRubDistanceCm));
        }

        return GetFollowDistanceWorldUnits();
    }

    private float GetVisualFollowDistanceWorldUnits(GameObject leaf)
    {
        if (leaf != null && leafRequiresRubbing.TryGetValue(leaf, out bool requiresRubbing) && requiresRubbing)
        {
            return GetDistanceWorldUnitsFromCentimeters(Mathf.Max(0f, ladybugVisualFollowDistanceCm));
        }

        return GetFollowDistanceWorldUnits();
    }

    private float GetFollowDistanceWorldUnits()
    {
        return GetDistanceWorldUnitsFromCentimeters(correctSwipeFollowDistanceCm);
    }

    private float GetDistanceWorldUnitsFromCentimeters(float centimeters)
    {
        float clampedCm = Mathf.Max(0f, centimeters);
        float dpi = Screen.dpi > 0f ? Screen.dpi : 96f;
        float pixels = clampedCm * (dpi / 2.54f);

        float worldDepth = Mathf.Abs(mainCam.transform.position.z);
        Vector3 p0 = mainCam.ScreenToWorldPoint(new Vector3(0f, 0f, worldDepth));
        Vector3 p1 = mainCam.ScreenToWorldPoint(new Vector3(1f, 0f, worldDepth));
        float worldPerPixel = Vector3.Distance(p0, p1);

        return pixels * worldPerPixel;
    }

    private IEnumerator AnimateSuccessfulSwipe(GameObject leaf, Vector2 direction, int pointerId)
    {
        if (leaf == null || !spawnedLeaves.ContainsKey(leaf))
        {
            yield break;
        }

        leavesInSuccessAnimation.Add(leaf);

        float worldDepth = Mathf.Abs(mainCam.transform.position.z);
        Vector3 minWorld = mainCam.ViewportToWorldPoint(new Vector3(0f, 0f, worldDepth));
        Vector3 maxWorld = mainCam.ViewportToWorldPoint(new Vector3(1f, 1f, worldDepth));
        float worldDiagonal = Vector2.Distance(new Vector2(minWorld.x, minWorld.y), new Vector2(maxWorld.x, maxWorld.y));
        float glideDistance = worldDiagonal * Mathf.Max(1f, successGlideDistanceMultiplier);

        Vector3 fromOffset = GetLeafFeedbackOffset(leaf);
        Vector3 toOffset = fromOffset + (Vector3)direction.normalized * glideDistance;
        toOffset.z = 0f;

        float duration = Mathf.Max(0.05f, successGlideDuration);
        float elapsed = 0f;

        while (elapsed < duration && leaf != null && spawnedLeaves.ContainsKey(leaf))
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            Vector3 feedbackOffset = Vector3.Lerp(fromOffset, toOffset, eased);
            SetLeafFeedbackOffset(leaf, feedbackOffset);
            yield return null;
        }

        CompleteLeafSuccess(leaf, pointerId);
    }

    private IEnumerator AnimateInsectSlideOffForLeaf(GameObject leaf, Vector2 direction)
    {
        if (leaf == null)
        {
            yield break;
        }

        if (!leafInsectTransforms.TryGetValue(leaf, out Transform insect))
        {
            yield break;
        }

        bool isLadybug = leafRequiresRubbing.TryGetValue(leaf, out bool requiresRubbing) && requiresRubbing;
        if (isLadybug && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayLadybugSlide();
        }

        // block interactions while insect animates
        leavesInSuccessAnimation.Add(leaf);
        StartCoroutine(UnlockLeafInteractionAfterDelay(leaf));

        SpriteRenderer sr = leafInsectRenderers.TryGetValue(leaf, out SpriteRenderer r)
            ? r
            : insect.GetComponent<SpriteRenderer>();

        float worldDepth = Mathf.Abs(mainCam.transform.position.z);
        Vector3 minWorld = mainCam.ViewportToWorldPoint(new Vector3(0f, 0f, worldDepth));
        Vector3 maxWorld = mainCam.ViewportToWorldPoint(new Vector3(1f, 1f, worldDepth));
        float worldDiagonal = Vector2.Distance(new Vector2(minWorld.x, minWorld.y), new Vector2(maxWorld.x, maxWorld.y));
        float glideDistance = worldDiagonal * Mathf.Max(0.5f, insectSlideOffDistanceMultiplier);

        Vector3 from = insect.position;
        Vector3 to = from + (Vector3)direction.normalized * glideDistance;
        to.z = from.z - 0.2f;

        float dur = Mathf.Max(0.05f, insectSlideOffDuration) * 1.5f;
        float elapsed = 0f;

        Collider2D insectCollider = insect.GetComponent<Collider2D>();
        if (insectCollider != null)
        {
            insectCollider.enabled = false;
        }

        while (elapsed < dur && insect != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            insect.position = Vector3.Lerp(from, to, eased);
            if (sr != null)
            {
                Color c = sr.color;
                c.a = Mathf.Lerp(1f, 0f, eased);
                sr.color = c;
            }
            yield return null;
        }

        if (insect != null)
        {
            Destroy(insect.gameObject);
        }

        leafInsectTransforms.Remove(leaf);
        leafInsectRenderers.Remove(leaf);

        // interactions are unblocked via delay coroutine
    }

    private IEnumerator UnlockLeafInteractionAfterDelay(GameObject leaf)
    {
        float delay = Mathf.Max(0f, insectInteractionUnlockDelay);
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        leavesInSuccessAnimation.Remove(leaf);
    }

    private void CompleteLeafSuccess(GameObject leaf, int pointerId)
    {
        if (leaf == null || !spawnedLeaves.ContainsKey(leaf))
        {
            return;
        }

        leavesInSuccessAnimation.Remove(leaf);
        spawnedLeaves.Remove(leaf);
        leafRenderers.Remove(leaf);
        leafBasePositions.Remove(leaf);
        leafFeedbackOffsets.Remove(leaf);
        leafInteractionProgressDistances.Remove(leaf);
        leafCorrectSwipeDistances.Remove(leaf);
        leafRequiresRubbing.Remove(leaf);
        leafBeeLastTouchTimes.Remove(leaf);
        leafIsBee.Remove(leaf);
        leavesInBeeDeparture.Remove(leaf);
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayLeafDepart();
        }
        Destroy(leaf);
        AdvanceScratchOrder();


        if (!isRunCompleted && spawnedLeaves.Count == 0)
        {
            isRunCompleted = true;
            completionTime = Time.time - runStartTime;
            StartCoroutine(ShowEndRunPanelDelayed());
        }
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
            leavesInSuccessAnimation.Remove(leaf);
            spawnedLeaves.Remove(leaf);
            leafRenderers.Remove(leaf);
            leafBasePositions.Remove(leaf);
            leafFeedbackOffsets.Remove(leaf);
            leafInteractionProgressDistances.Remove(leaf);
            leafCorrectSwipeDistances.Remove(leaf);
            leafRequiresRubbing.Remove(leaf);
            leafBeeLastTouchTimes.Remove(leaf);
            leafIsBee.Remove(leaf);
            leavesInBeeDeparture.Remove(leaf);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayLeafDepart();
            }
            Destroy(leaf);
            AdvanceScratchOrder();

            TryCompleteRun();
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

    private int GetRandomLeafIndexExcluding(int totalLeaves, int excludedIndex)
    {
        if (totalLeaves <= 0)
        {
            return -1;
        }

        if (excludedIndex < 0 || excludedIndex >= totalLeaves)
        {
            return ladybugRandom.Next(totalLeaves);
        }

        if (totalLeaves == 1)
        {
            return 0;
        }

        int randomIndex = ladybugRandom.Next(totalLeaves - 1);
        return randomIndex >= excludedIndex ? randomIndex + 1 : randomIndex;
    }

    private bool IsBeeLeaf(GameObject leaf)
    {
        return leaf != null && leafIsBee.TryGetValue(leaf, out bool isBee) && isBee;
    }

    private bool RegisterBeeLeafTouch(Vector2 screenPosition)
    {
        GameObject activeLeaf = currentActiveLeaf;
        if (!IsBeeLeaf(activeLeaf) || leavesInBeeDeparture.Contains(activeLeaf))
        {
            return false;
        }

        Vector2 worldPosition = ScreenToWorld2D(screenPosition);
        if (!IsPointOnLeaf(activeLeaf, worldPosition))
        {
            return false;
        }

        if (damageVignette != null)
        {
            damageVignette.TriggerFlash();
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBeeTouch();
        }

        leafBeeLastTouchTimes[activeLeaf] = Time.time;
        return true;
    }

    private void UpdateBeeLeafTimers()
    {
        GameObject activeLeaf = currentActiveLeaf;
        if (!IsBeeLeaf(activeLeaf))
        {
            return;
        }

        if (!leafBeeLastTouchTimes.TryGetValue(activeLeaf, out float activationTime))
        {
            return;
        }

        float delay = Mathf.Max(0.01f, beeIdleConversionDelay);
        if (Time.time - activationTime >= delay)
        {
            ConvertBeeLeafToNormalLeaf(activeLeaf);
        }
    }

    private void ConvertBeeLeafToNormalLeaf(GameObject beeLeaf)
    {
        if (!IsBeeLeaf(beeLeaf) || leavesInBeeDeparture.Contains(beeLeaf))
        {
            return;
        }

        StartCoroutine(AnimateBeeDeparture(beeLeaf));
    }

    private IEnumerator AnimateBeeDeparture(GameObject beeLeaf)
    {
        if (beeLeaf == null || !IsBeeLeaf(beeLeaf))
        {
            yield break;
        }

        leavesInBeeDeparture.Add(beeLeaf);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBeeFlyAway();
        }

        Vector2 direction = GetLeafForwardDirection(beeLeaf);
        if (leafInsectTransforms.TryGetValue(beeLeaf, out Transform _))
        {
            yield return AnimateInsectSlideOffForLeaf(beeLeaf, direction);
        }

        leafBeeLastTouchTimes.Remove(beeLeaf);
        leafIsBee.Remove(beeLeaf);
        leafRequiresRubbing.Remove(beeLeaf);
        leavesInBeeDeparture.Remove(beeLeaf);
        RefreshLeafVisualStates();
    }

    private void TryCompleteRun()
    {
        if (!isRunCompleted && spawnedLeaves.Count == 0)
        {
            isRunCompleted = true;
            completionTime = Time.time - runStartTime;
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayVictory();
            }
        }
    }

    private Vector2 GetLeafForwardDirection(GameObject leaf)
    {
        if (leaf == null)
        {
            return Vector2.up;
        }

        Vector2 forward = (Vector2)leaf.transform.up;
        if (forward.sqrMagnitude <= 0.0001f)
        {
            return Vector2.up;
        }

        return forward.normalized;
    }

    private GameObject UpdateCurrentActiveLeaf()
    {
        while (currentScratchIndex < leafScratchOrder.Count)
        {
            GameObject candidate = leafScratchOrder[currentScratchIndex];
            if (candidate != null && spawnedLeaves.ContainsKey(candidate))
            {
                currentActiveLeaf = candidate;
                return currentActiveLeaf;
            }

            currentScratchIndex++;
        }

        currentActiveLeaf = null;
        return null;
    }

    private void AdvanceScratchOrder()
    {
        currentScratchIndex++;
        ResetAllLeafFeedbackOffsets();
        UpdateCurrentActiveLeaf();
        RefreshLeafVisualStates();
    }

    private void RefreshLeafVisualStates()
    {
        if (currentActiveLeaf == null || !spawnedLeaves.ContainsKey(currentActiveLeaf))
        {
            UpdateCurrentActiveLeaf();
        }

        Dictionary<GameObject, int> leafRanks = new();
        int rank = 0;
        for (int i = 0; i < leafScratchOrder.Count; i++)
        {
            GameObject candidate = leafScratchOrder[i];
            if (candidate != null && spawnedLeaves.ContainsKey(candidate) && !leafRanks.ContainsKey(candidate))
            {
                leafRanks[candidate] = rank;
                rank++;
            }
        }

        foreach (KeyValuePair<GameObject, float> kvp in spawnedLeaves)
        {
            GameObject leaf = kvp.Key;
            ApplyLeafOrientationOffset(leaf);
            bool isActive = leaf == currentActiveLeaf;
            int scratchRank = leafRanks.TryGetValue(leaf, out int value) ? value : int.MaxValue;
            SetLeafVisualState(leaf, isActive, scratchRank);
        }
    }

    private void SetLeafVisualState(GameObject leaf, bool isActive, int scratchRank)
    {
        if (leaf == null || !leafRenderers.TryGetValue(leaf, out SpriteRenderer[] renderers))
        {
            return;
        }

        if (IsBeeLeaf(leaf))
        {
            if (isActive)
            {
                if (!leafBeeLastTouchTimes.ContainsKey(leaf))
                {
                    leafBeeLastTouchTimes[leaf] = Time.time;
                }
            }
            else
            {
                leafBeeLastTouchTimes.Remove(leaf);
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

        float brightness = isActive ? 1f : nonScratchableBrightness;
        float clampedBrightness = Mathf.Clamp01(brightness);
        int activeBoost = Mathf.Max(10000, activeLeafSortingOrderBoost);
        int inactiveStep = Mathf.Max(0, inactiveLeafSortingOrderStep);
        int rankBoost = scratchRank == int.MaxValue ? 0 : Mathf.Max(0, (leafScratchOrder.Count - scratchRank) * inactiveStep);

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
                renderer.sortingOrder = isActive
                    ? baseOrder + rankBoost + activeBoost
                    : baseOrder + rankBoost;
            }
        }
    }

    // ─── End-of-Run Panel ────────────────────────────────────────────

    private IEnumerator ShowEndRunPanelDelayed()
    {
        if (celebrationPanel != null) celebrationPanel.SetActive(true);
        if (confettiSystem != null) { confettiSystem.Clear(); confettiSystem.Play(); }

        if (endRunPanelDelay > 0f)
        {
            yield return new WaitForSeconds(endRunPanelDelay);
        }

        if (celebrationPanel != null) celebrationPanel.SetActive(false);
        if (confettiSystem != null) { confettiSystem.Stop(); confettiSystem.Clear(); }


        if (endRunPanel == null)
        {
            yield break;
        }

        endRunPanel.SetActive(true);

        // Show name-entry section first, hide leaderboard section
        if (nameEntrySection != null) nameEntrySection.SetActive(true);
        if (leaderboardSection != null) leaderboardSection.SetActive(false);

        if (runTimeDisplayText != null)
        {
            runTimeDisplayText.text = string.Format("Temps : {0:F2}s", completionTime);
        }

        if (nameInputField != null)
        {
            nameInputField.text = string.Empty;
        }
    }

    /// <summary>
    /// Called by the Confirm button. Registers the entry and switches to the leaderboard view.
    /// </summary>
    public void OnConfirmName()
    {
        string playerName = nameInputField != null ? nameInputField.text : string.Empty;
        currentRunEntry = LeaderboardManager.AddEntry(playerName, completionTime);

        // Hide name entry, show leaderboard
        if (nameEntrySection != null) nameEntrySection.SetActive(false);
        if (leaderboardSection != null) leaderboardSection.SetActive(true);

        // Show rank label
        if (rankDisplayText != null)
        {
            int rank = LeaderboardManager.GetRank(currentRunEntry);
            rankDisplayText.text = string.Format("#{0} — {1}", rank, currentRunEntry.playerName);
        }

        // Populate scroll list with the current player highlighted in gold
        if (leaderboardUIManager != null)
        {
            leaderboardUIManager.Refresh(currentRunEntry);
        }
    }

    /// <summary>Replay button — reloads the current scene.</summary>
    public void OnReplay()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>Back to Menu button — loads the MainMenu scene.</summary>
    public void OnBackToMenu()
    {
        SceneManager.LoadScene("MainMenu");
    }

    /// <summary>Quit button.</summary>
    public void OnQuitGame()
    {
        Application.Quit();
    }
}
