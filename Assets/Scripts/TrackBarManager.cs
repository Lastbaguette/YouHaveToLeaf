using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YouHaveToLeaf.Gameplay.Leaves;

public sealed class TrackBarManager
{
    private const float TrackHeight = 8f;
    private const float TrackWidthRatio = 0.7f;
    private const float BottomMarginRatio = 0.12f;
    private const float IconLaneOffsetRatio = 0.45f;
    private const float LadybugWaitDuration = 1.5f;

    private readonly GameObject player1Icon;
    private readonly GameObject botIcon;
    private readonly RectTransform playerIconRect;
    private readonly RectTransform botIconRect;
    private readonly LeafRegistry leafRegistry;
    private readonly RectTransform canvasRect;
    private readonly float beeIdleConversionDelay;
    private readonly float insectSlideOffDuration;

    private RectTransform trackBarRect;
    private Vector2 trackStart;
    private Vector2 trackEnd;
    private int totalLeafCount;
    private float[] botWaitDurations;
    private float botStepDuration;
    private float botStepElapsed;
    private float botWaitRemaining;
    private bool botIsWaiting;
    private float botProgress;
    private int botCompletedSteps;
    private bool isHidden;

    public TrackBarManager(
        LeafRegistry leafRegistry,
        GameObject player1Icon,
        GameObject botIcon,
        float beeIdleConversionDelay,
        float insectSlideOffDuration)
    {
        this.leafRegistry = leafRegistry ?? throw new ArgumentNullException(nameof(leafRegistry));
        this.player1Icon = player1Icon != null ? player1Icon : throw new ArgumentNullException(nameof(player1Icon));
        this.botIcon = botIcon != null ? botIcon : throw new ArgumentNullException(nameof(botIcon));
        this.beeIdleConversionDelay = beeIdleConversionDelay;
        this.insectSlideOffDuration = insectSlideOffDuration;

        playerIconRect = player1Icon.GetComponent<RectTransform>();
        botIconRect = botIcon.GetComponent<RectTransform>();
        if (playerIconRect == null || botIconRect == null)
        {
            throw new InvalidOperationException("Les deux icônes doivent avoir un RectTransform.");
        }

        Canvas playerCanvas = player1Icon.GetComponentInParent<Canvas>()?.rootCanvas;
        Canvas botCanvas = botIcon.GetComponentInParent<Canvas>()?.rootCanvas;
        if (playerCanvas == null || botCanvas == null || playerCanvas != botCanvas)
        {
            throw new InvalidOperationException("Les deux icônes doivent appartenir au même Canvas.");
        }

        canvasRect = playerCanvas.GetComponent<RectTransform>();
    }

    public int RemainingLeaves => leafRegistry.ActiveLeafCount;

    public void Start()
    {
        Rect canvasBounds = canvasRect.rect;
        float trackWidth = canvasBounds.width * TrackWidthRatio;
        float trackY = canvasBounds.yMin + canvasBounds.height * BottomMarginRatio;
        trackStart = new Vector2(canvasBounds.center.x - trackWidth * 0.5f, trackY);
        trackEnd = new Vector2(canvasBounds.center.x + trackWidth * 0.5f, trackY);

        GameObject trackBar = new GameObject("TrackBar", typeof(RectTransform), typeof(Image));
        trackBar.transform.SetParent(canvasRect, false);
        trackBar.transform.SetAsFirstSibling();

        trackBarRect = trackBar.GetComponent<RectTransform>();
        trackBarRect.anchorMin = new Vector2(0.5f, 0.5f);
        trackBarRect.anchorMax = new Vector2(0.5f, 0.5f);
        trackBarRect.pivot = new Vector2(0.5f, 0.5f);
        trackBarRect.anchoredPosition = (trackStart + trackEnd) * 0.5f - canvasBounds.center;
        trackBarRect.sizeDelta = new Vector2(trackWidth, TrackHeight);

        Image image = trackBar.GetComponent<Image>();
        image.color = new Color(0.35f, 0.35f, 0.35f, 0.85f);
        image.raycastTarget = false;

        totalLeafCount = leafRegistry.ActiveLeafCount;
        if (totalLeafCount <= 0)
        {
            throw new InvalidOperationException("Impossible de démarrer la progression du bot sans feuille.");
        }

        botStepDuration = UnityEngine.Random.Range(8f, 12f) / totalLeafCount;
        botWaitDurations = GetBotWaitDurations();
        Update();
    }

    public void Update()
    {
        if (trackBarRect == null || isHidden)
        {
            return;
        }

        float playerProgress = totalLeafCount > 0
            ? 1f - (float)leafRegistry.ActiveLeafCount / totalLeafCount
            : 1f;
        UpdateBotProgress();

        float laneOffset = Mathf.Max(playerIconRect.rect.height, botIconRect.rect.height) * IconLaneOffsetRatio;
        SetIconProgress(playerIconRect, playerProgress, laneOffset);
        SetIconProgress(botIconRect, botProgress, -laneOffset);
    }

    public void Hide()
    {
        isHidden = true;
        if (trackBarRect != null)
        {
            trackBarRect.gameObject.SetActive(false);
        }

        player1Icon.SetActive(false);
        botIcon.SetActive(false);
    }

    private void UpdateBotProgress()
    {
        if (botCompletedSteps >= totalLeafCount)
        {
            return;
        }

        if (botIsWaiting)
        {
            botWaitRemaining -= Time.deltaTime;
            if (botWaitRemaining <= 0f)
            {
                botIsWaiting = false;
                CompleteBotStep();
            }

            return;
        }

        botStepElapsed += Time.deltaTime;
        if (botStepElapsed < botStepDuration)
        {
            return;
        }

        botStepElapsed -= botStepDuration;
        botWaitRemaining = botWaitDurations[botCompletedSteps];
        if (botWaitRemaining > 0f)
        {
            botIsWaiting = true;
            return;
        }

        CompleteBotStep();
    }

    private void CompleteBotStep()
    {
        botCompletedSteps++;
        botProgress = (float)botCompletedSteps / totalLeafCount;
    }

    private float[] GetBotWaitDurations()
    {
        IReadOnlyList<GameObject> scratchOrder = leafRegistry.ScratchOrder;
        float[] waitDurations = new float[totalLeafCount];

        for (int i = 0; i < scratchOrder.Count && i < waitDurations.Length; i++)
        {
            if (!leafRegistry.TryGetState(scratchOrder[i], out LeafState state))
            {
                continue;
            }

            switch (state.ActiveInsect)
            {
                case InsectType.None:
                    break;
                case InsectType.Ladybug:
                    waitDurations[i] = LadybugWaitDuration;
                    break;
                case InsectType.Bee:
                    waitDurations[i] = Mathf.Max(0.01f, beeIdleConversionDelay);
                    if (state.InsectTransform != null)
                    {
                        waitDurations[i] += Mathf.Max(0.05f, insectSlideOffDuration) * 1.5f;
                    }
                    break;
                case InsectType.Scarab:
                    waitDurations[i] = 1.5f;
                    break;
                case InsectType.Papillon:
                    waitDurations[i] = 1.5f;
                    break;
                case InsectType.Cafard:
                    waitDurations[i] = 1f;
                    break;
                case InsectType.Chenille:
                    waitDurations[i] = 1.5f;
                    break;
                case InsectType.Sauterelle:
                    waitDurations[i] = 1.5f;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(state.ActiveInsect), state.ActiveInsect, "Type d'insecte inconnu.");
            }
        }

        return waitDurations;
    }

    private void SetIconProgress(RectTransform iconRect, float progress, float verticalOffset)
    {
        Vector2 position = Vector2.Lerp(trackStart, trackEnd, Mathf.Clamp01(progress));
        position.y += verticalOffset;

        Vector3 worldCenter = canvasRect.TransformPoint(position);
        iconRect.position = worldCenter - iconRect.TransformVector(iconRect.rect.center);
    }
}
