using TMPro;
using UnityEngine;
using YouHaveToLeaf.Gameplay.Input;
using YouHaveToLeaf.Gameplay.Insects;
using YouHaveToLeaf.Gameplay.Interaction;
using YouHaveToLeaf.Gameplay.Leaves;
using YouHaveToLeaf.Gameplay.Spawning;
using YouHaveToLeaf.Gameplay.UI;

/// <summary>
/// Coordinates the gameplay loop by wiring spawning, input, leaf interaction, insect behavior, and end-of-run UI.
/// </summary>
public class GameplayLoop : MonoBehaviour
{
    [Header("Spawn")]
    [SerializeField] private GameObject leafPrefab;
    [SerializeField] private GameObject leafWithLadybugPrefab;
    [SerializeField] private GameObject leafWithBeePrefab;
    [SerializeField] private GameObject leafWithScarabPrefab;
    [SerializeField] private GameObject leafWithPapillonPrefab;
    [SerializeField] private GameObject leafWithCafardPrefab;
    [SerializeField] private GameObject leafWithChenillePrefab;
    [SerializeField] private GameObject leafWithSauterellePrefab;

    [Header("Insectes de la run")]
    [SerializeField] private bool enableLadybug = true;
    [SerializeField] private bool enableBee = true;
    [SerializeField] private bool enableScarab = true;
    [SerializeField] private bool enablePapillon = true;
    [SerializeField] private bool enableCafard = true;
    [SerializeField] private bool enableChenille = true;
    [SerializeField] private bool enableSauterelle = true;
    [SerializeField] private int leavesPerPoint = 1;
    [SerializeField] private float viewportPadding = 0.06f;
    [SerializeField] private float spawnJitter = 0.25f;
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
    [SerializeField] private int scarabRequiredTaps = 5;
    [SerializeField] private float papillonShakeThreshold = 1.2f;
    [SerializeField] private float papillonRequiredShakeEnergy = 2.4f;
    [SerializeField, Range(0.01f, 1f)] private float cafardScreamThreshold = 0.2f;
    [SerializeField] private float chenilleHoldDuration = 1.0f;
    [SerializeField] private float sauterelleRequiredPinchPixels = 80f;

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
    [SerializeField] private GameObject player1Icon;
    [SerializeField] private GameObject botIcon;

    private Camera mainCam;
    private float runStartTime;
    private bool isRunCompleted;

    private LeafRegistry leafRegistry;
    private LeafVisualController visualController;
    private LeafSpawner spawner;
    private LeafInteractionController interactionController;
    private BeeBehaviorController beeController;
    private SpecialInsectBehaviorController specialInsectController;
    private PointerInputHandler inputHandler;
    private EndRunController endRunController;
    private TrackBarManager trackBarManager;

    private void Start()
    {
        mainCam = Camera.main;
        runStartTime = Time.time;
        isRunCompleted = false;

        endRunController = new EndRunController(
            this,
            endRunPanelDelay,
            celebrationPanel,
            confettiSystem,
            endRunPanel,
            nameEntrySection,
            leaderboardSection,
            nameInputField,
            runTimeDisplayText,
            rankDisplayText,
            leaderboardUIManager,
            () => trackBarManager?.Hide());

        if (mainCam == null || leafPrefab == null)
        {
            return;
        }

        leafRegistry = new LeafRegistry();
        visualController = new LeafVisualController(
            leafRegistry,
            mainCam,
            verticalLeafSpawnOffset,
            horizontalLeafSpawnOffset,
            nonScratchableBrightness,
            activeLeafSortingOrderBoost,
            inactiveLeafSortingOrderStep);

        spawner = new LeafSpawner(
            leafRegistry,
            visualController,
            mainCam,
            leafPrefab,
            leafWithLadybugPrefab,
            leafWithBeePrefab,
            leafWithScarabPrefab,
            leafWithPapillonPrefab,
            leafWithCafardPrefab,
            leafWithChenillePrefab,
            leafWithSauterellePrefab,
            IsInsectEnabled,
            leavesPerPoint,
            viewportPadding,
            spawnJitter,
            leafSizeMultiplier);

        interactionController = new LeafInteractionController(
            this,
            leafRegistry,
            visualController,
            mainCam,
            HandleAllLeavesCleared,
            wrongSwipeVibrationAmplitude,
            wrongSwipeVibrationFrequency,
            correctSwipeFollowDistanceCm,
            successGlideDuration,
            successGlideDistanceMultiplier,
            ladybugRubDistanceCm,
            ladybugVisualFollowDistanceCm,
            ladybugMinRubPixelDistance,
            ladybugRubProgressMultiplier,
            swipeDetectionRadius,
            swipeProgressPerPixel,
            minSwipePixelDistance,
            minSwipeAlignment,
            useLayerMask,
            leafLayerMask,
            insectSlideOffDuration,
            insectSlideOffDistanceMultiplier,
            insectInteractionUnlockDelay);

        beeController = new BeeBehaviorController(
            this,
            leafRegistry,
            visualController,
            interactionController,
            damageVignette,
            beeIdleConversionDelay);

        specialInsectController = new SpecialInsectBehaviorController(
            this,
            leafRegistry,
            visualController,
            interactionController,
            scarabRequiredTaps,
            papillonShakeThreshold,
            papillonRequiredShakeEnergy,
            cafardScreamThreshold,
            chenilleHoldDuration,
            sauterelleRequiredPinchPixels);

        inputHandler = new PointerInputHandler(
            onPointerDownOrMove: beeController.RegisterBeeLeafTouch,
            onPointerSlide: interactionController.TrySlideOnActiveLeaf,
            onPointerReleased: () => visualController.ResetLeafFeedbackOffset(leafRegistry.CurrentActiveLeaf),
            onPointerDown: specialInsectController.RegisterTap);

        spawner.SpawnLeavesOnScreenEdges();
        trackBarManager = new TrackBarManager(
            leafRegistry,
            player1Icon,
            botIcon,
            beeIdleConversionDelay,
            insectSlideOffDuration);
        trackBarManager.Start();
    }

    private void Update()
    {
        trackBarManager?.Update();

        if (mainCam == null || isRunCompleted || inputHandler == null)
        {
            return;
        }

        inputHandler.ProcessInput();
        beeController.UpdateBeeLeafTimers();
        specialInsectController.Update();
    }

    private bool IsInsectEnabled(InsectType type)
    {
        bool inspectorDefault = type switch
        {
            InsectType.Ladybug => enableLadybug,
            InsectType.Bee => enableBee,
            InsectType.Scarab => enableScarab,
            InsectType.Papillon => enablePapillon,
            InsectType.Cafard => enableCafard,
            InsectType.Chenille => enableChenille,
            InsectType.Sauterelle => enableSauterelle,
            _ => false
        };

        return RunInsectSelection.IsEnabled(type, inspectorDefault);
    }

    private void OnDestroy()
    {
        specialInsectController?.Dispose();
    }

    private void HandleAllLeavesCleared()
    {
        if (isRunCompleted)
        {
            return;
        }

        isRunCompleted = true;
        float completionTime = Time.time - runStartTime;
        endRunController?.BeginEndRunSequence(completionTime);
    }

    /// <summary>
    /// Called by the Confirm button. Registers the entry and switches to the leaderboard view.
    /// </summary>
    public void OnConfirmName()
    {
        endRunController?.OnConfirmName();
    }

    /// <summary>Replay button — reloads the current scene.</summary>
    public void OnReplay()
    {
        endRunController?.OnReplay();
    }

    /// <summary>Back to Menu button — loads the MainMenu scene.</summary>
    public void OnBackToMenu()
    {
        endRunController?.OnBackToMenu();
    }

    /// <summary>Quit button.</summary>
    public void OnQuitGame()
    {
        endRunController?.OnQuitGame();
    }
}
