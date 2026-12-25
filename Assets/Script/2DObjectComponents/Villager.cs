using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(VillagerBrain), typeof(VillagerJobController))]
public class Villager : Combatant
{
    private sealed class CarryAnimationPartState
    {
        public Transform transform;
        public SpriteRenderer spriteRenderer;
        public Vector3 originalLocalPosition;
        public Quaternion originalLocalRotation;
        public bool originalFlipX;
        public bool originalFlipY;
    }

    private enum FoodSeekingStage
    {
        CheckInventory,
        SelectNearestSource,
        TravelToHome,
        TravelToDroppedFood,
        Foraging
    }

    private enum FoodSourceType
    {
        None,
        Home,
        CommunityStorage,
        DroppedLoot,
        ResourceObject
    }

    private enum StorageTripPurpose
    {
        None,
        Deposit,
        Food,
        HouseMaterials,
        WorkplaceMaterials,
        JobInputs,
        JobItem
    }

    public const float MaximumHunger = 100f;
    public const float MaximumFatigue = 100f;

    [SerializeField] private VillagerBehaviorStage currentBehavior;
    [SerializeField, Min(0f)] private float behaviorTimer;
    private string currentBehaviorDescription = "Unknown behavior";
    private bool isInPathFailureStuckBehavior;
    private float pathFailureStuckTimer;
    private VillagerBehaviorStage behaviorBeforePathFailureStuck;
    private float behaviorTimerBeforePathFailureStuck;
    private string behaviorDescriptionBeforePathFailureStuck;

    public Person Person { get; private set; }
    public Transform HoverAnchor { get; private set; }
    public VillagerHousingState HousingState { get; private set; }
    public float Hunger { get; private set; }
    public float Fatigue { get; private set; }
    public JobType JobAssignment
    {
        get { return jobController != null ? jobController.JobAssignment : JobType.Explorer; }
    }
    public bool CanChooseForagingAsBoredAction
    {
        get
        {
            return settings != null
                && Hunger > settings.boredFoodSeekingHungerThreshold
                && Hunger <= settings.emergencyFoodHungerThreshold
                && HousingState == VillagerHousingState.Housed
                && !IsCombatEngaged
                && !isSeekingFood;
        }
    }

    public bool HasHome
    {
        get { return HousingState == VillagerHousingState.Housed && housePlot != null; }
    }

    internal HousePlotRecord HomeHousePlot
    {
        get { return housePlot; }
    }

    internal GameObject HomeHouseObject
    {
        get { return claimedSpaceObject; }
    }

    internal HouseDefinition SelectedHouseDefinition
    {
        get { return selectedHouseDefinition; }
    }

    internal float ConstructionProgressSeconds
    {
        get { return constructionTimer; }
    }

    internal float ConstructionHammerTimer
    {
        get { return hammeringTimer; }
    }

    internal bool IsConstructionWorkComplete
    {
        get { return isConstructionWorkComplete; }
    }

    internal bool IsAtHomeAnnexWorkPosition
    {
        get { return isAtHomeAnnexWorkPosition; }
    }

    internal bool IsRestingFromWork
    {
        get { return isRestingFromWork; }
    }

    internal bool IsPreparingJobWorkplace
    {
        get { return jobController != null && jobController.IsPreparingWorkplace; }
    }

    internal bool IsHelpingConstruction
    {
        get { return helpingConstructionSite != null; }
    }

    internal bool IsWaitingForRequiredItem
    {
        get { return jobController != null && jobController.IsWaitingForRequiredItem; }
    }

    internal bool HasRequiredItemAvailable
    {
        get { return jobController != null && jobController.HasRequiredItemAvailable; }
    }

    internal bool IsHammeringConstructionAt(HouseConstructionSite site)
    {
        return site != null
            && constructionWorkSite == site
            && isConstructionWorkHammering;
    }

    internal bool CanStartConstructionAssistance
    {
        get
        {
            return HousingState == VillagerHousingState.Housed
                && !IsCombatEngaged
                && !isSeekingFood
                && storageTripPurpose == StorageTripPurpose.None
                && !isRestingFromWork
                && !isRestingAtHome
                && !IsPreparingJobWorkplace;
        }
    }

    public bool CanChooseCommunityStorageOperation
    {
        get
        {
            if (settings == null
                || HousingState != VillagerHousingState.Housed
                || isSeekingFood
                || storageTripPurpose != StorageTripPurpose.None
                || isRestingFromWork
                || Hunger > settings.boredFoodSeekingHungerThreshold
                || Fatigue >= settings.homeRestStartFatigueThreshold
                || Time.time < nextCommunityStorageAttemptTime
                || (resourceInventory.Count == 0
                    && GetCommunityStorageItemDepositCount() == 0))
            {
                return false;
            }

            MapManager mapManager = MapManager.Instance;
            return mapManager != null
                && (mapManager.HasCommunityStorageDepositCapacity(resourceInventory)
                    || mapManager.HasCommunityStorageItemDepositCapacity(
                        GetCommunityStorageItemDepositCount()));
        }
    }

    internal int CommunityStorageSurplusAmount
    {
        get
        {
            MapManager mapManager = MapManager.Instance;
            return mapManager != null
                ? mapManager.GetCommunityStorageDepositAmount(resourceInventory)
                : 0;
        }
    }

    private int GetCommunityStorageItemDepositCount()
    {
        int depositableAmount = 0;
        foreach (VillagerInventoryEntry entry in inventory)
        {
            if (entry == null)
            {
                continue;
            }

            int equippedAmount = equippedItem == entry.itemType ? 1 : 0;
            depositableAmount += Mathf.Max(0, entry.amount - equippedAmount);
        }

        return depositableAmount;
    }

    private bool HasCommunityStorageDepositInventory()
    {
        foreach (VillagerResourceEntry entry in resourceInventory)
        {
            if (entry != null
                && entry.amount > 0
                && GameData.Instance.IsCommunityStorageResource(entry.resourceType))
            {
                return true;
            }
        }

        return GetCommunityStorageItemDepositCount() > 0;
    }

    public VillagerBehaviorStage CurrentBehavior
    {
        get { return currentBehavior; }
    }

    internal string CurrentBehaviorDescription
    {
        get
        {
            return (IsWaitingForPathfinding || isWaitingForPathfindingDecision)
                && !HasEstablishedPath
                ? "Finding a way."
                : currentBehaviorDescription;
        }
    }

    private bool isWaitingForPathfindingDecision;
    private bool isConstructionAssistanceSearchPending;
    private float nextConstructionAssistanceSearchTime;
    private bool isFoodSourceSearchPending;
    private float nextFoodSourceSearchTime;
    private DroppedLoot selectedFoodLoot;
    private MapManager.PathResult selectedFoodSourcePath;
    private bool isStorageTargetSelectionPending;
    private StorageTripPurpose pendingStorageTargetPurpose;
    private bool pendingStorageSelectionForActiveTrip;

    internal void SetPathfindingDecisionWaiting(bool waiting)
    {
        if (waiting)
        {
            isWaitingForPathfindingDecision = true;
            return;
        }

        MapManager mapManager = MapManager.Instance;
        isWaitingForPathfindingDecision = mapManager != null
            && mapManager.HasQueuedPathfindingRequest(this);
    }

    public float BehaviorTimer
    {
        get { return behaviorTimer; }
    }

    public bool IsLookingForStreet { get; private set; }

    private VillagerSettings settings;
    private VillagerBrain brain;
    private VillagerJobController jobController;
    private VillagerStorageSelector storageSelector;
    private VillagerHandMotion handMotion;
    private bool isPlayingItemCombatAnimation;
    private readonly HashSet<JobType> missingWorkAnimationErrorsLogged = new HashSet<JobType>();
    private Transform villagerRightArm;
    private readonly List<CarryAnimationPartState> carryAnimationParts =
        new List<CarryAnimationPartState>();
    private readonly Dictionary<string, int> carryAnimationPartIndices =
        new Dictionary<string, int>(System.StringComparer.Ordinal);
    private VillagerCarryAnimationSettings playerCarryAnimationSettings;
    private Vector3[][] playerCarryFramePositions;
    private bool[][] playerCarryFrameFlipX;
    private bool[][] playerCarryFrameFlipY;
    private float playerCarryAnimationElapsed;
    private SpriteRenderer resourceHoldingIconRenderer;
    private HouseSettings houseSettings;
    private CommunityStorageSettings communityStorageSettings;
    private ResourceSettings resourceSettings;
    private HouseDefinition[] houseDefinitions;
    private Sprite[] houseBuildStageOneSprites;
    private Sprite[] houseBuildStageTwoSprites;
    private Color[] houseBuildStageOneColors;
    private Color[] houseBuildStageTwoColors;
    private HousePlotRecord housePlot;
    private GameObject claimedSpaceObject;
    private HouseVisual houseVisual;
    private HouseDefinition selectedHouseDefinition;
    private ResourceObject gatheringResource;
    private MapManager.PathResult gatheringPath;
    private readonly List<VillagerInventoryEntry> inventory = new List<VillagerInventoryEntry>();
    private readonly List<VillagerResourceEntry> resourceInventory = new List<VillagerResourceEntry>();
    private readonly HashSet<ResourceObject> unreachableGatheringResources =
        new HashSet<ResourceObject>();
    private VillagerItemType? equippedItem;
    private float movementPhaseTimer;
    private float gatheringTimer;
    private float constructionTimer;
    private float hammeringTimer;
    private float roadReactionTimer;
    private float plotReactionTimer;
    private float resourceReactionTimer;
    private float nextGatheringResourceSearchTime;
    private float nextCommunityStorageAttemptTime;
    private float nextHousingSearchAttemptTime;
    private float behaviorTimerBeforeFoodSeeking;
    private string behaviorDescriptionBeforeFoodSeeking;
    private HouseConstructionSite constructionWorkSite;
    private HousePlotRecord constructionWorkPlot;
    private HousePlotRecord constructionReturnPlot;
    private Vector2Int constructionWorkTargetCell;
    private int constructionWorkCurrentSide;
    private int constructionWorkTargetSide;
    private int constructionWorkQuarterIndex;
    private float constructionWorkQuarterProgressSeconds;
    private int housingSearchAttempts;
    private int observedRoadRevision = -1;
    private int gatheringPathfindingRevision = -1;
    private int gatheringAvailabilityRevision = -1;
    private Vector3 roadTargetPosition;
    private MapManager.PathResult roadTargetPath;
    private VillagerBehaviorStage behaviorBeforeFoodSeeking;
    private FoodSeekingStage foodSeekingStage;
    private bool isInMovementPhase;
    private bool isWaitingToClaimPlot;
    private bool isWaitingForRoadReaction;
    private bool isWaitingToApproachResource;
    private bool hasRoadTarget;
    private bool isRoadSearchPending;
    private bool isGatheringResourceSearchPending;
    private bool isSeekingFood;
    private bool isEmergencyFoodSeeking;
    private bool isRestingAtHome;
    private bool isRestingFromWork;
    private bool isRestingForLowHealth;
    private StorageTripPurpose storageTripPurpose;
    private CommunityStorage storageTripTarget;
    private MapManager.PathResult storageTripPath;
    private HouseConstructionSite helpingConstructionSite;
    private MapManager.PathResult constructionAssistancePath;
    private ResourceType storageTripResourceType;
    private VillagerItemType storageTripItemType;
    private int storageTripRequestedAmount;
    private bool storageTripMadeProgress;
    private bool isIdlingWithoutHome;
    private bool isStayingHomeWithoutWork;
    private bool isAtHomeWithoutWork;
    private bool isConstructionWorkCycleActive;
    private bool isConstructionWorkMoving;
    private bool isConstructionWorkReturning;
    private bool isConstructionWorkComplete;
    private bool isConstructionWorkHammering;
    private bool isReturningFromConstruction;
    private bool isAtHomeAnnexWorkPosition;
    private Vector3 homeAnnexEntrancePosition;
    private bool hasExplorerTarget;
    private Vector3 explorerTargetPosition;
    private bool isWaitingForRoadChange;
    private bool loggedMissingMapManager;
    private bool loggedMissingPlayer;
    private bool loggedMissingResourceHoldingIconManager;
    private ResourceType? resourceHoldingIconType;
    private bool isResourceHoldingPoseActive;
    private GameSaveVillager pendingSavedState;
    private HousePlotRecord pendingJobWorkplacePlot;
    private GameObject pendingJobWorkplaceHouse;
    private HouseDefinition pendingJobWorkplaceDefinition;
    private GameSaveVillager pendingJobWorkplaceState;

    public IReadOnlyList<VillagerInventoryEntry> Inventory
    {
        get { return inventory; }
    }

    public bool IsPlayerCarried { get; private set; }

    public IReadOnlyList<VillagerResourceEntry> ResourceInventory
    {
        get { return resourceInventory; }
    }

    internal bool TryBeginPlayerCarry()
    {
        if (IsPlayerCarried || !isActiveAndEnabled || !IsAlive)
        {
            return false;
        }

        StopConstructionAssistance();
        CancelConstructionReturn();
        if (jobController != null)
        {
            jobController.ReleaseForagingResource();
        }

        StopMoving();
        if (handMotion != null)
        {
            handMotion.SetPaused(true);
        }

        IsPlayerCarried = true;
        SetCurrentBehaviorDescription("Being carried by the player");
        BeginPlayerCarryAnimation();
        enabled = false;
        return true;
    }

    private bool TryConsumeHouseStoredFood()
    {
        HouseWorkplace home = HomeHouseObject != null
            ? HomeHouseObject.GetComponent<HouseWorkplace>()
            : null;
        if (home == null
            || !home.TryWithdrawStoredResource(ResourceType.Food, 1, out int withdrawnAmount)
            || withdrawnAmount != 1)
        {
            return false;
        }

        Hunger = Mathf.Max(0f, Hunger - settings.hungerRestoredPerFoodUnit);
        return true;
    }

    internal bool TryEndPlayerCarry(Vector3 position)
    {
        if (!IsPlayerCarried)
        {
            return false;
        }

        transform.position = position;
        RestorePlayerCarryAnimationPose();
        if (handMotion != null)
        {
            handMotion.SetPaused(false);
        }

        IsPlayerCarried = false;
        enabled = true;
        if (currentBehavior != null)
        {
            SetCurrentBehaviorDescription(GetBehaviorModeDescription(currentBehavior.mode));
        }
        else
        {
            SetCurrentBehaviorDescription(GetBehaviorModeDescription(VillagerBehaviorMode.Idle));
        }

        return true;
    }

    public VillagerItemType? EquippedItem
    {
        get { return equippedItem; }
    }

    public override float AttackDamage
    {
        get
        {
            return TryGetEquippedItemDefinition(out ItemDefinition definition)
                ? definition.attackDamage
                : base.AttackDamage;
        }
    }

    public override float AttackRange
    {
        get
        {
            return TryGetEquippedItemDefinition(out ItemDefinition definition)
                ? definition.attackRange
                : base.AttackRange;
        }
    }

    protected override bool PrioritizeRoadPaths
    {
        get { return !IsCombatEngaged; }
    }

    private bool TryGetEquippedItemDefinition(out ItemDefinition definition)
    {
        if (equippedItem.HasValue)
        {
            return GameData.Instance.TryGetItemDefinition(equippedItem.Value, out definition);
        }

        definition = null;
        return false;
    }

    public bool TryGetHomeCoordinates(out Vector2Int coordinates)
    {
        if (HasHome)
        {
            coordinates = housePlot.originCell;
            return true;
        }

        coordinates = Vector2Int.zero;
        return false;
    }

    internal bool TryRunConstructionAssistance()
    {
        if (isReturningFromConstruction)
        {
            UpdateConstructionReturn();
            return true;
        }

        if (helpingConstructionSite == null)
        {
            if (!HasPersonality(VillagerPersonalityType.Helpful)
                || !CanStartConstructionAssistance)
            {
                return false;
            }

            MapManager mapManager = MapManager.Instance;
            if (mapManager == null)
            {
                return false;
            }

            if (Time.time >= nextConstructionAssistanceSearchTime
                && !isConstructionAssistanceSearchPending)
            {
                isConstructionAssistanceSearchPending = true;
                SetPathfindingDecisionWaiting(true);
                mapManager.EnqueuePathfindingRequest(
                    this,
                    "construction-assistance-target",
                    () =>
                    {
                        isConstructionAssistanceSearchPending = false;
                        if (!isActiveAndEnabled)
                        {
                            return;
                        }

                        SetPathfindingDecisionWaiting(false);
                        if (helpingConstructionSite != null
                            || !CanStartConstructionAssistance
                            || !mapManager.TryGetNearestActiveConstructionSite(
                                this,
                                out HouseConstructionSite constructionSite,
                                out MapManager.PathResult path)
                            || !constructionSite.TryJoin(this))
                        {
                            nextConstructionAssistanceSearchTime =
                                Time.time + settings.resourceSearchRetrySeconds;
                            return;
                        }

                        helpingConstructionSite = constructionSite;
                        constructionAssistancePath = path;
                        constructionWorkPlot = constructionSite.Plot;
                        if (jobController != null)
                        {
                            jobController.ReleaseForagingResource();
                        }

                        ClearNoWorkBehavior();
                        EnterBehavior(
                            VillagerBehaviorMode.Building,
                            settings.idleBehaviorDuration);
                        SetCurrentBehaviorDescription("Going to help build a house");
                    });
            }

            return isConstructionAssistanceSearchPending;
        }

        if (helpingConstructionSite == null)
        {
            return false;
        }

        if (!helpingConstructionSite.IsActive
            || !helpingConstructionSite.HasHelper(this))
        {
            StopConstructionAssistance(helpingConstructionSite);
            if (isReturningFromConstruction)
            {
                UpdateConstructionReturn();
                return true;
            }

            return false;
        }

        SetMovementSpeed(DefaultMovementSpeed);
        if (isConstructionWorkCycleActive
            && constructionWorkSite == helpingConstructionSite)
        {
            SetCurrentBehaviorDescription("Helping build a house");
            UpdateConstructionWorkCycle(
                helpingConstructionSite,
                helpingConstructionSite.StageDurationSeconds,
                helpingConstructionSite.HammeringWorkerCount);
            return true;
        }

        if (Vector2.Distance(transform.position, helpingConstructionSite.WorkPosition) > 0.1f)
        {
            SetCurrentBehaviorDescription("Going to help build a house");
            if (constructionAssistancePath == null)
            {
                MoveTo(helpingConstructionSite.WorkPosition, 0.1f);
            }
            else
            {
                MoveToPrecomputedPath(constructionAssistancePath);
                constructionAssistancePath = null;
            }

            return true;
        }

        StopMoving();
        SetCurrentBehaviorDescription("Helping build a house");
        BeginConstructionWorkCycle(
            helpingConstructionSite,
            helpingConstructionSite.Plot,
            helpingConstructionSite.StageDurationSeconds);
        UpdateConstructionWorkCycle(
            helpingConstructionSite,
            helpingConstructionSite.StageDurationSeconds,
            helpingConstructionSite.HammeringWorkerCount);
        return true;
    }

    internal void StopConstructionAssistance()
    {
        StopConstructionAssistance(helpingConstructionSite);
    }

    internal void StopConstructionAssistance(HouseConstructionSite site)
    {
        if (site == null || helpingConstructionSite == site)
        {
            MapManager mapManager = MapManager.Instance;
            if (mapManager != null)
            {
                mapManager.CancelPathfindingRequest(this, "construction-assistance-target");
            }

            if (isConstructionAssistanceSearchPending)
            {
                isConstructionAssistanceSearchPending = false;
                SetPathfindingDecisionWaiting(false);
            }
        }

        if (helpingConstructionSite == null
            || (site != null && helpingConstructionSite != site))
        {
            return;
        }

        HouseConstructionSite currentSite = helpingConstructionSite;
        bool shouldReturnToEntrance = isConstructionWorkCycleActive
            && constructionWorkSite == currentSite
            && constructionWorkPlot != null;
        helpingConstructionSite = null;
        if (currentSite != null)
        {
            currentSite.Leave(this);
        }

        if (shouldReturnToEntrance)
        {
            BeginConstructionReturn(constructionWorkPlot);
        }
        else
        {
            StopMoving();
            constructionWorkSite = null;
            constructionWorkPlot = null;
        }

        constructionAssistancePath = null;
        EnterBehavior(
            VillagerBehaviorMode.Idle,
            settings != null ? settings.idleBehaviorDuration : 0.1f);
    }

    public bool AssignJob(JobType job)
    {
        return jobController != null && jobController.AssignJob(job);
    }

    public void ConfigureIdentity(Person person, Transform hoverAnchor)
    {
        if (person == null)
        {
            Debug.LogError("Cannot configure a villager without Person data.", this);
            return;
        }

        if (hoverAnchor == null)
        {
            Debug.LogError("Cannot configure a villager without a hover anchor.", this);
            return;
        }

        Person = person;
        HoverAnchor = hoverAnchor;
        RefreshHeldItemVisual();
    }

    private void Start()
    {
        GameData gameData = GameData.Instance;
        settings = gameData.villagerSettings;
        brain = GetComponent<VillagerBrain>();
        jobController = GetComponent<VillagerJobController>();
        storageSelector = GetComponent<VillagerStorageSelector>();
        if (storageSelector == null)
        {
            storageSelector = gameObject.AddComponent<VillagerStorageSelector>();
        }

        houseSettings = gameData.houseSettings;
        communityStorageSettings = gameData.communityStorageSettings;
        resourceSettings = gameData.resourceSettings;
        houseDefinitions = gameData.houseDefinitions;
        houseBuildStageOneSprites = gameData.houseBuildStageOneSprites;
        houseBuildStageTwoSprites = gameData.houseBuildStageTwoSprites;
        houseBuildStageOneColors = gameData.houseBuildStageOneColors;
        houseBuildStageTwoColors = gameData.houseBuildStageTwoColors;
        if (settings == null
            || houseSettings == null
            || communityStorageSettings == null
            || resourceSettings == null
            || houseDefinitions == null
            || houseDefinitions.Length == 0
            || houseBuildStageOneSprites == null
            || houseBuildStageOneSprites.Length == 0
            || houseBuildStageOneColors == null
            || houseBuildStageOneColors.Length == 0
            || houseBuildStageTwoSprites == null
            || houseBuildStageTwoSprites.Length == 0
            || houseBuildStageTwoColors == null
            || houseBuildStageTwoColors.Length == 0)
        {
            Debug.LogError(
                "Villager settings, house settings, and house definitions could not be loaded from GameData.",
                this);
            enabled = false;
            return;
        }

        brain.Initialize(this, settings);
        jobController.Initialize(this, settings, resourceSettings);
        storageSelector.Initialize(this);
        Hunger = 0f;
        Fatigue = 0f;
        HousingState = VillagerHousingState.FindingRoad;
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            observedRoadRevision = mapManager.RoadRevision;
        }

        EnterBehavior(VillagerBehaviorMode.Wander, settings.idleBehaviorDuration);
        InitializeResourceHoldingVisual();
        if (pendingSavedState != null)
        {
            GameSaveVillager savedState = pendingSavedState;
            pendingSavedState = null;
            ApplySavedState(savedState);
        }
        else
        {
            SetCurrentBehaviorDescription(GetHousingBehaviorDescription());
        }

        if (pendingJobWorkplaceHouse != null)
        {
            HousePlotRecord plot = pendingJobWorkplacePlot;
            GameObject houseObject = pendingJobWorkplaceHouse;
            HouseDefinition definition = pendingJobWorkplaceDefinition;
            GameSaveVillager savedState = pendingJobWorkplaceState;
            pendingJobWorkplacePlot = null;
            pendingJobWorkplaceHouse = null;
            pendingJobWorkplaceDefinition = null;
            pendingJobWorkplaceState = null;
            if (!jobController.RestoreSavedWorkplace(plot, houseObject, definition, savedState))
            {
                Debug.LogError("Could not restore a saved villager job workplace.", this);
            }
        }
    }

    internal bool RestoreSavedState(GameSaveVillager savedState)
    {
        if (savedState == null)
        {
            Debug.LogError("Cannot restore a villager from a missing save record.", this);
            return false;
        }

        pendingSavedState = savedState;
        if (settings == null || jobController == null)
        {
            return true;
        }

        pendingSavedState = null;
        return ApplySavedState(savedState);
    }

    internal GameSaveAmount[] CaptureJobInputStock()
    {
        return jobController != null
            ? jobController.CaptureJobInputStock()
            : new GameSaveAmount[0];
    }

    internal void CaptureHaulerState(GameSaveVillager savedVillager)
    {
        if (jobController != null)
        {
            jobController.CaptureHaulerState(savedVillager);
        }
    }

    internal GameObject JobWorkplaceHouse
    {
        get { return jobController != null ? jobController.WorkplaceHouse : null; }
    }

    internal HousePlotRecord JobWorkplacePlot
    {
        get { return jobController != null ? jobController.WorkplacePlot : null; }
    }

    internal HouseDefinition JobWorkplaceDefinition
    {
        get { return jobController != null ? jobController.WorkplaceHouseDefinition : null; }
    }

    internal bool IsSeparateJobWorkplace
    {
        get { return jobController != null && jobController.IsSeparateWorkplace; }
    }

    internal bool IsBuildingNewJobWorkplaceHouse
    {
        get { return jobController != null && jobController.IsBuildingNewWorkplaceHouse; }
    }

    internal bool RestoreJobWorkplace(
        HousePlotRecord plot,
        GameObject houseObject,
        HouseDefinition definition,
        GameSaveVillager savedState)
    {
        if (plot == null || houseObject == null || definition == null || savedState == null)
        {
            Debug.LogError("Cannot restore a villager job workplace without complete save data.", this);
            return false;
        }

        if (jobController == null)
        {
            pendingJobWorkplacePlot = plot;
            pendingJobWorkplaceHouse = houseObject;
            pendingJobWorkplaceDefinition = definition;
            pendingJobWorkplaceState = savedState;
            return true;
        }

        return jobController.RestoreSavedWorkplace(plot, houseObject, definition, savedState);
    }

    internal void CaptureJobProductionProgress(GameSaveVillager savedVillager)
    {
        if (savedVillager == null
            || jobController == null
            || !jobController.TryCaptureProductionProgress(
                out VillagerItemType itemType,
                out float progressSeconds,
                out float durationSeconds))
        {
            return;
        }

        savedVillager.hasJobProductionProgress = true;
        savedVillager.jobProductionItemType = itemType.ToString();
        savedVillager.jobProductionProgressSeconds = progressSeconds;
        savedVillager.jobProductionDurationSeconds = durationSeconds;
    }

    internal void CaptureJobWorkplaceState(GameSaveVillager savedVillager)
    {
        if (savedVillager == null || jobController == null || jobController.WorkplaceHouse == null)
        {
            return;
        }

        savedVillager.jobWorkplaceIsSeparate = jobController.IsSeparateWorkplace;
        savedVillager.jobWorkplaceBuildingNewHouse = jobController.IsBuildingNewWorkplaceHouse;
        savedVillager.jobWorkplaceStage = jobController.WorkplaceStageName;
        savedVillager.jobWorkplaceConstructionProgressSeconds =
            jobController.WorkplaceConstructionProgressSeconds;
        savedVillager.jobWorkplaceHammeringTimer = jobController.WorkplaceHammeringTimer;
    }

    internal bool RestoreHome(
        HousePlotRecord plot,
        GameObject houseObject,
        VillagerHousingState housingState,
        float constructionProgressSeconds,
        float constructionHammerTimer,
        HouseDefinition definition,
        GameSaveVillager savedState)
    {
        if (plot == null || houseObject == null)
        {
            Debug.LogError("Cannot restore a villager home without its plot and house object.", this);
            return false;
        }

        bool isUnderConstruction = IsHouseConstructionStarted(housingState);
        if (housingState != VillagerHousingState.Housed && !isUnderConstruction)
        {
            Debug.LogError("Cannot restore an unsupported saved home state.", this);
            return false;
        }

        if (definition == null)
        {
            Debug.LogError("Cannot restore a saved home without its house definition.", this);
            return false;
        }

        housePlot = plot;
        claimedSpaceObject = houseObject;
        houseVisual = houseObject.GetComponent<HouseVisual>();
        selectedHouseDefinition = definition;
        HousingState = housingState;
        constructionTimer = constructionProgressSeconds;
        hammeringTimer = constructionHammerTimer;
        StopMoving();
        if ((housingState == VillagerHousingState.BuildingHouseStageOne
                || housingState == VillagerHousingState.BuildingHouseStageTwo)
            && !RestoreConstructionWorkCycle(savedState))
        {
            return false;
        }

        if (isUnderConstruction && settings != null)
        {
            HouseSettings restoredHouseSettings = GameData.Instance.houseSettings;
            float duration = housingState == VillagerHousingState.BuildingHouseStageOne
                ? restoredHouseSettings.firstConstructionDurationSeconds
                : housingState == VillagerHousingState.HouseConstructionBreak
                    ? restoredHouseSettings.constructionBreakDurationSeconds
                    : restoredHouseSettings.secondConstructionDurationSeconds;
            EnterBehavior(
                VillagerBehaviorMode.WorkingOnHome,
                Mathf.Max(0.1f, duration - constructionProgressSeconds));
            SetCurrentBehaviorDescription(GetHousingBehaviorDescription());
        }
        else if (!isUnderConstruction)
        {
            SetCurrentBehaviorDescription(currentBehavior != null
                ? GetBehaviorModeDescription(currentBehavior.mode)
                : GetBehaviorModeDescription(VillagerBehaviorMode.Idle));
        }

        return true;
    }

    private bool ApplySavedState(GameSaveVillager savedState)
    {
        if (!TryParseSavePosition(savedState.position, out Vector3 restoredPosition)
            || !TryParseSavePosition(savedState.localScale, out Vector3 restoredScale)
            || savedState.hunger < 0f
            || savedState.hunger > MaximumHunger
            || float.IsNaN(savedState.hunger)
            || float.IsInfinity(savedState.hunger)
            || savedState.fatigue < 0f
            || savedState.fatigue > MaximumFatigue
            || float.IsNaN(savedState.fatigue)
            || float.IsInfinity(savedState.fatigue)
            || !RestoreHealth(savedState.health))
        {
            Debug.LogError("A saved villager contains invalid position or vital-stat data.", this);
            return false;
        }

        string restoredJobType = savedState.jobType == nameof(JobType.None)
            ? nameof(JobType.Explorer)
            : savedState.jobType;
        if (!System.Enum.TryParse(restoredJobType, out JobType restoredJob)
            || !System.Enum.IsDefined(typeof(JobType), restoredJob)
            || !jobController.AssignJob(restoredJob))
        {
            Debug.LogError("Could not restore a saved villager job.", this);
            return false;
        }

        if (!jobController.RestoreSavedJobState(savedState))
        {
            return false;
        }

        inventory.Clear();
        resourceInventory.Clear();
        if (savedState.itemInventory != null)
        {
            foreach (GameSaveAmount savedItem in savedState.itemInventory)
            {
                if (savedItem == null
                    || savedItem.amount <= 0
                    || !System.Enum.TryParse(savedItem.type, out VillagerItemType itemType)
                    || !System.Enum.IsDefined(typeof(VillagerItemType), itemType)
                    || !AddInventoryItem(itemType, savedItem.amount))
                {
                    Debug.LogError("A saved villager item stack is invalid.", this);
                    return false;
                }
            }
        }

        if (savedState.resourceInventory != null)
        {
            foreach (GameSaveAmount savedResource in savedState.resourceInventory)
            {
                if (savedResource == null
                    || savedResource.amount <= 0
                    || !System.Enum.TryParse(savedResource.type, out ResourceType resourceType)
                    || !System.Enum.IsDefined(typeof(ResourceType), resourceType)
                    || !AddResourceInventory(resourceType, savedResource.amount))
                {
                    Debug.LogError("A saved villager resource stack is invalid.", this);
                    return false;
                }
            }
        }

        if (!string.IsNullOrEmpty(savedState.equippedItem))
        {
            if (!System.Enum.TryParse(savedState.equippedItem, out VillagerItemType equippedItemType)
                || !System.Enum.IsDefined(typeof(VillagerItemType), equippedItemType)
                || !EquipItem(equippedItemType))
            {
                Debug.LogError("Could not restore a villager's equipped item.", this);
                return false;
            }
        }

        Hunger = savedState.hunger;
        Fatigue = savedState.fatigue;
        transform.position = restoredPosition;
        transform.localScale = restoredScale;
        StopMoving();
        if (!System.Enum.TryParse(savedState.housingState, out VillagerHousingState restoredHousingState)
            || !System.Enum.IsDefined(typeof(VillagerHousingState), restoredHousingState))
        {
            Debug.LogError("A saved villager contains an invalid housing state.", this);
            return false;
        }

        constructionTimer = savedState.constructionProgressSeconds;
        hammeringTimer = savedState.constructionHammerTimer;
        HousingState = restoredHousingState == VillagerHousingState.Housed
            || IsHouseConstructionStarted(restoredHousingState)
                ? restoredHousingState
                : housePlot != null
                    ? VillagerHousingState.Housed
                    : VillagerHousingState.FindingRoad;
        if (IsHouseConstructionStarted(HousingState))
        {
            float duration = HousingState == VillagerHousingState.BuildingHouseStageOne
                ? houseSettings.firstConstructionDurationSeconds
                : HousingState == VillagerHousingState.HouseConstructionBreak
                    ? houseSettings.constructionBreakDurationSeconds
                    : houseSettings.secondConstructionDurationSeconds;
            EnterBehavior(
                VillagerBehaviorMode.WorkingOnHome,
                Mathf.Max(0.1f, duration - constructionTimer));
            SetCurrentBehaviorDescription(GetHousingBehaviorDescription());
        }
        else if (HousingState != VillagerHousingState.Housed)
        {
            SetCurrentBehaviorDescription(GetHousingBehaviorDescription());
        }
        else
        {
            SetCurrentBehaviorDescription(currentBehavior != null
                ? GetBehaviorModeDescription(currentBehavior.mode)
                : GetBehaviorModeDescription(VillagerBehaviorMode.Idle));
        }

        return true;
    }

    private static bool TryParseSavePosition(GameSavePosition savedPosition, out Vector3 position)
    {
        position = Vector3.zero;
        if (savedPosition == null
            || float.IsNaN(savedPosition.x)
            || float.IsNaN(savedPosition.y)
            || float.IsNaN(savedPosition.z)
            || float.IsInfinity(savedPosition.x)
            || float.IsInfinity(savedPosition.y)
            || float.IsInfinity(savedPosition.z))
        {
            return false;
        }

        position = new Vector3(savedPosition.x, savedPosition.y, savedPosition.z);
        return true;
    }

    public bool AddInventoryItem(VillagerItemType itemType, int amount)
    {
        if (!System.Enum.IsDefined(typeof(VillagerItemType), itemType) || amount <= 0)
        {
            return false;
        }

        foreach (VillagerInventoryEntry entry in inventory)
        {
            if (entry.itemType == itemType)
            {
                entry.amount += amount;
                return true;
            }
        }

        inventory.Add(new VillagerInventoryEntry { itemType = itemType, amount = amount });
        return true;
    }

    public int GetInventoryItemCount(VillagerItemType itemType)
    {
        foreach (VillagerInventoryEntry entry in inventory)
        {
            if (entry.itemType == itemType)
            {
                return entry.amount;
            }
        }

        return 0;
    }

    public bool TryRemoveInventoryItem(VillagerItemType itemType, int amount)
    {
        if (amount <= 0)
        {
            return false;
        }

        for (int index = 0; index < inventory.Count; index++)
        {
            VillagerInventoryEntry entry = inventory[index];
            if (entry.itemType != itemType || entry.amount < amount)
            {
                continue;
            }

            entry.amount -= amount;
            if (entry.amount == 0)
            {
                inventory.RemoveAt(index);
                if (equippedItem == itemType)
                {
                    equippedItem = null;
                    RefreshHeldItemVisual();
                }
            }

            return true;
        }

        return false;
    }

    public bool EquipItem(VillagerItemType itemType)
    {
        if (!System.Enum.IsDefined(typeof(VillagerItemType), itemType))
        {
            return false;
        }

        foreach (VillagerInventoryEntry entry in inventory)
        {
            if (entry.itemType == itemType && entry.amount > 0)
            {
                equippedItem = itemType;
                RefreshHeldItemVisual();
                return true;
            }
        }

        return false;
    }

    public void UnequipItem()
    {
        equippedItem = null;
        RefreshHeldItemVisual();
    }

    public bool CanUseEquippedToolForResource(ResourceType resourceType)
    {
        if (!equippedItem.HasValue)
        {
            return false;
        }

        if (!GameData.Instance.TryGetItemHarvestResourceType(
                equippedItem.Value,
                out ResourceType allowedResourceType))
        {
            return false;
        }

        return allowedResourceType == resourceType;
    }

    public void RefreshHeldItemVisual()
    {
        Transform heldItemTransform = FindDescendantByName(transform, "rightHandHeld");
        if (heldItemTransform == null)
        {
            Debug.LogError(
                "Villager instance '" + name
                + "' has no descendant named 'rightHandHeld'.",
                this);
            return;
        }

        SpriteRenderer heldItemRenderer = heldItemTransform.GetComponent<SpriteRenderer>();
        if (heldItemRenderer == null)
        {
            Debug.LogError(
                "The villager 'rightHandHeld' object must have a SpriteRenderer to show a held item.",
                heldItemTransform);
            return;
        }

        if (!equippedItem.HasValue
            || Person == null
            || !GameData.Instance.TryGetHeldItemSprite(
                equippedItem.Value,
                Person.isMale,
                out Sprite heldItemSprite))
        {
            heldItemRenderer.sprite = null;
            heldItemRenderer.enabled = false;
            return;
        }

        heldItemRenderer.sprite = heldItemSprite;
        heldItemRenderer.enabled = !isResourceHoldingPoseActive;
    }

    private static Transform FindDescendantByName(Transform parent, string targetName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == targetName)
            {
                return child;
            }

            Transform match = FindDescendantByName(child, targetName);
            if (match != null)
            {
                return match;
            }
        }

        return null;
    }

    public void ConfigureGatheringAnimation(Transform villagerRightArm)
    {
        this.villagerRightArm = villagerRightArm;
        ConfigureCombatAnimation(villagerRightArm);
        handMotion = GetComponent<VillagerHandMotion>();
        if (handMotion != null)
        {
            handMotion.ConfigureBodyParts(transform);
        }
    }

    internal bool ConfigurePlayerCarryAnimation(
        VillagerCarryAnimationSettings animationSettings)
    {
        if (animationSettings == null
            || animationSettings.frames == null
            || animationSettings.frames.Length != 3
            || animationSettings.frameDurationSeconds <= 0f
            || float.IsNaN(animationSettings.frameDurationSeconds)
            || float.IsInfinity(animationSettings.frameDurationSeconds))
        {
            Debug.LogError("Villager carry animation requires three valid frames and a positive frame duration.", this);
            return false;
        }

        carryAnimationParts.Clear();
        carryAnimationPartIndices.Clear();
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer renderer in renderers)
        {
            if (renderer.transform == transform
                || renderer.gameObject.name == "CarriedResourceIcon"
                || renderer.GetComponentInParent<GroundShadow>() != null)
            {
                continue;
            }

            if (carryAnimationPartIndices.ContainsKey(renderer.gameObject.name))
            {
                Debug.LogError(
                    "Villager body-part object names must be unique for carry animation.",
                    renderer);
                carryAnimationParts.Clear();
                carryAnimationPartIndices.Clear();
                return false;
            }

            carryAnimationPartIndices.Add(renderer.gameObject.name, carryAnimationParts.Count);
            carryAnimationParts.Add(new CarryAnimationPartState
            {
                transform = renderer.transform,
                spriteRenderer = renderer,
                originalLocalPosition = renderer.transform.localPosition,
                originalLocalRotation = renderer.transform.localRotation,
                originalFlipX = renderer.flipX,
                originalFlipY = renderer.flipY
            });
        }

        if (carryAnimationParts.Count == 0)
        {
            Debug.LogError("Villager prefab has no body-part SpriteRenderers to animate.", this);
            return false;
        }

        playerCarryFramePositions = new Vector3[animationSettings.frames.Length][];
        playerCarryFrameFlipX = new bool[animationSettings.frames.Length][];
        playerCarryFrameFlipY = new bool[animationSettings.frames.Length][];
        Vector3[] currentPositions = new Vector3[carryAnimationParts.Count];
        bool[] currentFlipX = new bool[carryAnimationParts.Count];
        bool[] currentFlipY = new bool[carryAnimationParts.Count];
        for (int index = 0; index < carryAnimationParts.Count; index++)
        {
            currentFlipX[index] = carryAnimationParts[index].originalFlipX;
            currentFlipY[index] = carryAnimationParts[index].originalFlipY;
        }

        for (int frameIndex = 0; frameIndex < animationSettings.frames.Length; frameIndex++)
        {
            MonsterAttackFrameRecord frame = animationSettings.frames[frameIndex];
            if (frame == null || frame.bodyParts == null)
            {
                Debug.LogError("Villager carry animation contains an invalid frame.", this);
                return ClearInvalidCarryAnimation();
            }

            foreach (MonsterAttackPartRecord part in frame.bodyParts)
            {
                if (part != null && part.name == "all"
                    && !ApplyPlayerCarryAnimationPart(
                        part,
                        currentPositions,
                        currentFlipX,
                        currentFlipY))
                {
                    return ClearInvalidCarryAnimation();
                }
            }

            foreach (MonsterAttackPartRecord part in frame.bodyParts)
            {
                if (part == null)
                {
                    Debug.LogError("Villager carry animation contains a missing body-part entry.", this);
                    return ClearInvalidCarryAnimation();
                }

                if (part.name != "all"
                    && !ApplyPlayerCarryAnimationPart(
                        part,
                        currentPositions,
                        currentFlipX,
                        currentFlipY))
                {
                    return ClearInvalidCarryAnimation();
                }
            }

            playerCarryFramePositions[frameIndex] =
                (Vector3[])currentPositions.Clone();
            playerCarryFrameFlipX[frameIndex] = (bool[])currentFlipX.Clone();
            playerCarryFrameFlipY[frameIndex] = (bool[])currentFlipY.Clone();
        }

        playerCarryAnimationSettings = animationSettings;
        return true;
    }

    internal void UpdatePlayerCarryAnimation(float deltaTime)
    {
        if (!IsPlayerCarried || playerCarryAnimationSettings == null)
        {
            return;
        }

        int frameCount = playerCarryFramePositions.Length;
        float frameDuration = playerCarryAnimationSettings.frameDurationSeconds;
        float cycleDuration = frameCount * frameDuration;
        playerCarryAnimationElapsed = (playerCarryAnimationElapsed + Mathf.Max(0f, deltaTime))
            % cycleDuration;
        float frameProgress = playerCarryAnimationElapsed / frameDuration;
        int frameIndex = Mathf.Min(Mathf.FloorToInt(frameProgress), frameCount - 1);
        float interpolation = frameProgress - frameIndex;
        int nextFrameIndex = (frameIndex + 1) % frameCount;
        ApplyPlayerCarryAnimationPose(frameIndex, nextFrameIndex, interpolation);
    }

    private bool ApplyPlayerCarryAnimationPart(
        MonsterAttackPartRecord part,
        Vector3[] positions,
        bool[] flipX,
        bool[] flipY)
    {
        if (part == null)
        {
            Debug.LogError("Villager carry animation contains a missing body-part entry.", this);
            return false;
        }

        if (part.name == "all")
        {
            for (int index = 0; index < carryAnimationParts.Count; index++)
            {
                if (part.position != null)
                {
                    positions[index] = new Vector3(
                        part.position.x,
                        part.position.y,
                        part.position.z);
                }

                ApplyPlayerCarryAnimationFlip(part.flipOnAxis, index, flipX, flipY);
            }

            return true;
        }

        if (string.IsNullOrWhiteSpace(part.name)
            || !carryAnimationPartIndices.TryGetValue(part.name, out int partIndex))
        {
            Debug.LogError(
                "Villager carry animation references missing body part '"
                + (part.name ?? "<null>") + "'.",
                this);
            return false;
        }

        if (part.position != null)
        {
            positions[partIndex] = new Vector3(
                part.position.x,
                part.position.y,
                part.position.z);
        }

        ApplyPlayerCarryAnimationFlip(part.flipOnAxis, partIndex, flipX, flipY);
        return true;
    }

    private static void ApplyPlayerCarryAnimationFlip(
        string flipOnAxis,
        int index,
        bool[] flipX,
        bool[] flipY)
    {
        if (flipOnAxis == "x")
        {
            flipX[index] = !flipX[index];
        }
        else if (flipOnAxis == "y")
        {
            flipY[index] = !flipY[index];
        }
    }

    private void ApplyPlayerCarryAnimationPose(
        int frameIndex,
        int nextFrameIndex,
        float interpolation)
    {
        for (int index = 0; index < carryAnimationParts.Count; index++)
        {
            CarryAnimationPartState part = carryAnimationParts[index];
            Vector3 startPosition = playerCarryFramePositions[frameIndex][index];
            Vector3 endPosition = playerCarryFramePositions[nextFrameIndex][index];
            Vector2 positionOffset = Vector2.Lerp(
                new Vector2(startPosition.x, startPosition.y),
                new Vector2(endPosition.x, endPosition.y),
                interpolation);
            part.transform.localPosition = part.originalLocalPosition
                + new Vector3(positionOffset.x, positionOffset.y, 0f);
            float rotationOffset = Mathf.LerpAngle(
                startPosition.z,
                endPosition.z,
                interpolation);
            part.transform.localRotation = part.originalLocalRotation
                * Quaternion.Euler(0f, 0f, rotationOffset);
            part.spriteRenderer.flipX = playerCarryFrameFlipX[frameIndex][index];
            part.spriteRenderer.flipY = playerCarryFrameFlipY[frameIndex][index];
        }
    }

    private bool ClearInvalidCarryAnimation()
    {
        carryAnimationParts.Clear();
        carryAnimationPartIndices.Clear();
        playerCarryAnimationSettings = null;
        playerCarryFramePositions = null;
        playerCarryFrameFlipX = null;
        playerCarryFrameFlipY = null;
        return false;
    }

    private void BeginPlayerCarryAnimation()
    {
        playerCarryAnimationElapsed = 0f;
        if (playerCarryAnimationSettings == null)
        {
            return;
        }

        foreach (CarryAnimationPartState part in carryAnimationParts)
        {
            part.originalLocalPosition = part.transform.localPosition;
            part.originalLocalRotation = part.transform.localRotation;
            part.originalFlipX = part.spriteRenderer.flipX;
            part.originalFlipY = part.spriteRenderer.flipY;
        }

        ApplyPlayerCarryAnimationPose(0, 1, 0f);
    }

    private void RestorePlayerCarryAnimationPose()
    {
        foreach (CarryAnimationPartState part in carryAnimationParts)
        {
            part.transform.localPosition = part.originalLocalPosition;
            part.transform.localRotation = part.originalLocalRotation;
            part.spriteRenderer.flipX = part.originalFlipX;
            part.spriteRenderer.flipY = part.originalFlipY;
        }

        playerCarryAnimationElapsed = 0f;
    }

    internal bool HasFailedPathRequestForAction
    {
        get { return HasFailedPathRequest; }
    }

    internal bool HasPersonality(VillagerPersonalityType personalityType)
    {
        return Person != null
            && Person.personalityTypes != null
            && System.Array.IndexOf(Person.personalityTypes, personalityType) >= 0;
    }

    internal bool TryRunHousingOperation()
    {
        bool started = UpdateHousingOperation();
        if (HousingState != VillagerHousingState.Housed)
        {
            SetCurrentBehaviorDescription(
                isRoadSearchPending && !hasRoadTarget
                    ? "Wandering while looking for a road"
                    : GetHousingBehaviorDescription());
        }

        if (started)
        {
            ClearNoWorkBehavior();
        }

        return started;
    }

    internal bool TryRunFoodOperation(bool emergency)
    {
        ClearNoWorkBehavior();
        StartFoodSeeking(emergency);
        UpdateFoodSeeking();
        return true;
    }

    internal bool TryRunProductiveOperation()
    {
        if (isRestingFromWork)
        {
            return false;
        }

        bool started = jobController != null && jobController.TryStartProductiveOperation();
        if (!isRestingFromWork
            && storageTripPurpose == StorageTripPurpose.None
            && !isSeekingFood
            && jobController != null)
        {
            string jobActivity = jobController.GetCurrentActivityDescription();
            if (!string.IsNullOrWhiteSpace(jobActivity))
            {
                SetCurrentBehaviorDescription(jobActivity);
            }
            else if (started)
            {
                SetCurrentBehaviorDescription(GetBehaviorModeDescription(VillagerBehaviorMode.Work));
            }
        }

        if (started && (jobController == null || !jobController.IsWaitingForCombatTarget))
        {
            ClearNoWorkBehavior();
        }

        return started;
    }

    internal bool TryRunLowHealthRestOperation()
    {
        if (settings == null || Health >= settings.lowHealthRestHealthThreshold)
        {
            return false;
        }

        BeginLowHealthRest();
        ApplyNoWorkDecision(true);
        return true;
    }

    internal bool TryRunCommunityStorageOperation()
    {
        if (!CanChooseCommunityStorageOperation)
        {
            return false;
        }

        return TryBeginCommunityStorageDeposit();
    }

    private bool TryBeginCommunityStorageDeposit()
    {
        if (storageTripPurpose != StorageTripPurpose.None)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || storageSelector == null)
        {
            return false;
        }

        return QueueStorageTargetSelection(
            mapManager,
            StorageTripPurpose.Deposit,
            ResourceType.Food,
            default(VillagerItemType),
            succeeded =>
            {
                if (!succeeded)
                {
                    nextCommunityStorageAttemptTime =
                        Time.time + settings.communityStorageSearchRetrySeconds;
                    return;
                }

                BeginStorageTrip(StorageTripPurpose.Deposit);
            });
    }

    internal bool TryRunLootPickupOperation(ResourceType? resourceType = null)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null
            || !mapManager.TryGetNearestDroppedLoot(
                this,
                out DroppedLoot loot,
                out _,
                out MapManager.PathResult path,
                resourceType))
        {
            return false;
        }

        return TryRunLootPickupOperation(loot, path);
    }

    internal bool TryRunLootPickupOperation(
        DroppedLoot loot,
        MapManager.PathResult path)
    {
        DroppedLootSettings lootSettings = GameData.Instance.droppedLootSettings;
        if (loot == null
            || !loot.IsAvailable
            || lootSettings == null)
        {
            return false;
        }

        ClearNoWorkBehavior();
        string lootName = loot.Type == DroppedLootType.Resource
            ? loot.ResourceType.ToString()
            : loot.ItemType.ToString();
        if (Vector2.Distance(transform.position, loot.transform.position)
            > lootSettings.pickupDistance)
        {
            SetCurrentBehaviorDescription("Going to pick up dropped " + lootName);
            if (path == null)
            {
                MoveTo(loot.transform.position, lootSettings.pickupDistance);
            }
            else
            {
                MoveToPrecomputedPath(path);
            }

            return true;
        }

        StopMoving();
        SetCurrentBehaviorDescription("Picking up dropped " + lootName);
        return loot.TryCollect(this);
    }

    internal bool TryRunLootBeforeCommunityStorageOperation()
    {
        return brain != null && brain.TryRunLootBeforeCommunityStorageOperation();
    }

    internal bool TryAddDroppedResource(ResourceType resourceType)
    {
        return AddResourceInventory(resourceType, 1);
    }

    internal void ApplyNoWorkDecision(bool stayHome)
    {
        // A forced rest must persist until its recovery threshold, independent of the cached
        // idle-at-home decision.
        stayHome = stayHome || isRestingFromWork;
        if (stayHome && HasHome)
        {
            isStayingHomeWithoutWork = true;
            isIdlingWithoutHome = false;
            MapManager mapManager = MapManager.Instance;
            if (mapManager == null)
            {
                if (!loggedMissingMapManager)
                {
                    Debug.LogError("Villager no-work behavior requires an active MapManager.", this);
                    loggedMissingMapManager = true;
                }

                return;
            }

            loggedMissingMapManager = false;
            Vector3 homePosition = GetHouseWorkPosition(mapManager);
            if (Vector2.Distance(transform.position, homePosition) > 0.1f)
            {
                isAtHomeWithoutWork = false;
                isRestingAtHome = false;
                SetCurrentBehaviorDescription(isRestingForLowHealth
                    ? "Going home to recover from injuries"
                    : isRestingFromWork
                        ? "Going home to recover from work fatigue"
                        : "Going home to wait for work");
                MoveTo(homePosition, 0.1f);
                return;
            }

            bool justArrivedHome = !isAtHomeWithoutWork;
            isAtHomeWithoutWork = true;
            StopMoving();
            if (justArrivedHome)
            {
                isRestingAtHome = isRestingFromWork
                    || Fatigue >= settings.homeRestStartFatigueThreshold;
            }
            else if (isRestingFromWork)
            {
                isRestingAtHome = true;
            }

            SetCurrentBehaviorDescription(isRestingAtHome
                ? "Resting at home"
                : JobAssignment != JobType.None && JobAssignment != JobType.Explorer
                    ? "Waiting at home for work as " + JobAssignment
                    : "Idle at home");

            if (currentBehavior == null || currentBehavior.mode != VillagerBehaviorMode.Idle)
            {
                EnterBehavior(VillagerBehaviorMode.Idle, settings.idleBehaviorDuration);
                SetCurrentBehaviorDescription(isRestingAtHome
                    ? "Resting at home"
                    : JobAssignment != JobType.None && JobAssignment != JobType.Explorer
                        ? "Waiting at home for work as " + JobAssignment
                        : "Idle at home");
            }

            return;
        }

        isStayingHomeWithoutWork = false;
        isAtHomeWithoutWork = false;
        isRestingAtHome = false;
        isIdlingWithoutHome = !HasHome;
        SetCurrentBehaviorDescription(isIdlingWithoutHome
            ? "Wandering while waiting for work"
            : "Wandering");
        if (currentBehavior == null || currentBehavior.mode != VillagerBehaviorMode.Wander)
        {
            EnterBehavior(VillagerBehaviorMode.Wander, settings.idleBehaviorDuration);
            SetCurrentBehaviorDescription(isIdlingWithoutHome
                ? "Wandering while waiting for work"
                : "Wandering");
        }

        SetMovementSpeed(DefaultMovementSpeed);
        MoveAround();
    }

    internal float GetReactionTimeForAction()
    {
        return GetReactionTime();
    }

    internal void StopForagingMovement()
    {
        StopMoving();
    }

    internal void MoveToForagingPosition(Vector3 position, float arrivalDistance)
    {
        MoveTo(position, arrivalDistance);
    }

    internal void MoveToForagingPosition(
        Vector3 position,
        float arrivalDistance,
        MapManager.PathResult path)
    {
        if (path == null)
        {
            MoveTo(position, arrivalDistance);
        }
        else
        {
            MoveToPrecomputedPath(path);
        }
    }

    internal void PlayForagingMotion(GenderedArmMotion motion, float duration)
    {
        PlayArmMotion(motion.GetPositions(Person.isMale), duration);
    }

    internal void PlayJobWorkAnimation(
        JobDefinition definition,
        VillagerItemType? fallbackItemType)
    {
        if (definition == null)
        {
            Debug.LogError("Cannot play a job work animation without a job definition.", this);
            return;
        }

        if (definition.workAnimationFrames != null && definition.workAnimationFrames.Length > 0)
        {
            PlayBodyPartMotion(
                definition.workAnimationFrames,
                definition.handMotionDurationSeconds);
            return;
        }

        if (fallbackItemType.HasValue
            && GameData.Instance.TryGetItemDefinition(
                fallbackItemType.Value,
                out ItemDefinition itemDefinition)
            && itemDefinition.defaultAnimation != null)
        {
            PlayBodyPartMotion(
                itemDefinition.defaultAnimation.frames,
                itemDefinition.defaultAnimation.durationSeconds);
            return;
        }

        if (missingWorkAnimationErrorsLogged.Add(definition.jobType))
        {
            Debug.LogError(
                "Job '" + definition.jobType
                + "' needs a work animation, but neither the job nor its item definition provides one.",
                this);
        }
    }

    protected override void PlayCombatAttackAnimation(float duration)
    {
        if (TryGetEquippedItemDefinition(out ItemDefinition itemDefinition)
            && itemDefinition.defaultAnimation != null)
        {
            isPlayingItemCombatAnimation = true;
            PlayBodyPartMotion(
                itemDefinition.defaultAnimation.frames,
                itemDefinition.defaultAnimation.durationSeconds);
            return;
        }

        isPlayingItemCombatAnimation = false;
        base.PlayCombatAttackAnimation(duration);
    }

    protected override void CancelCombatAttackAnimation()
    {
        if (isPlayingItemCombatAnimation && handMotion != null)
        {
            handMotion.CancelBodyHit();
        }

        isPlayingItemCombatAnimation = false;
    }

    protected override ArmMotionPoint[] GetCombatAttackMotionPositions()
    {
        return Person != null
            ? GameData.Instance.combatSettings.attackHitPositions.GetPositions(Person.isMale)
            : base.GetCombatAttackMotionPositions();
    }

    protected override bool CanTargetCombatant(Combatant target)
    {
        return jobController == null || jobController.CanTargetCombatant(target);
    }

    internal void ReportNearbyCombatTarget(
        Combatant target,
        MapManager.PathResult path)
    {
        if (brain == null)
        {
            Debug.LogError("Reporting nearby combat requires an initialized VillagerBrain.", this);
            return;
        }

        brain.SetNearbyCombatTarget(target, path);
    }

    internal int GetResourceInventoryAmountForJob(ResourceType resourceType)
    {
        return GetResourceInventoryAmount(resourceType);
    }

    internal bool TryBeginWorkplaceMaterialsWithdrawal(ResourceType resourceType, int amount)
    {
        return BeginCommunityStorageWithdrawal(
            resourceType,
            amount,
            StorageTripPurpose.WorkplaceMaterials);
    }

    internal bool TryBeginJobInputWithdrawal(ResourceType resourceType, int amount)
    {
        return BeginCommunityStorageWithdrawal(
            resourceType,
            amount,
            StorageTripPurpose.JobInputs);
    }

    internal bool TryRemoveResourceCostsForJob(ResourceCost[] costs)
    {
        if (costs == null)
        {
            return false;
        }

        foreach (ResourceCost cost in costs)
        {
            if (cost == null || GetResourceInventoryAmount(cost.resourceType) < cost.amount)
            {
                return false;
            }
        }

        foreach (ResourceCost cost in costs)
        {
            if (!TryRemoveResourceInventory(cost.resourceType, cost.amount))
            {
                Debug.LogError(
                    "Could not remove workplace materials from the villager's inventory.",
                    this);
                return false;
            }
        }

        return true;
    }

    internal bool TryGatherWorkplaceResource(ResourceType resourceType, int requestedAmount)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || requestedAmount <= 0)
        {
            StopMoving();
            return false;
        }

        bool hasAxe = CanUseEquippedToolForResource(resourceType);
        if (gatheringResource == null
            || !gatheringResource.CanGather(resourceType, hasAxe))
        {
            ReleaseGatheringResource(mapManager);
            if (!TryGetClosestReachableGatheringResource(
                    mapManager,
                    resourceType,
                    hasAxe))
            {
                StopMoving();
                return false;
            }

            isWaitingToApproachResource = true;
            resourceReactionTimer = GetReactionTime();
        }

        if (isWaitingToApproachResource)
        {
            resourceReactionTimer = Mathf.Max(0f, resourceReactionTimer - Time.deltaTime);
            if (resourceReactionTimer > 0f)
            {
                StopMoving();
                return true;
            }

            isWaitingToApproachResource = false;
        }

        if (gatheringPath == null)
        {
            ReleaseGatheringResource(mapManager);
            nextGatheringResourceSearchTime =
                Time.time + settings.resourceSearchRetrySeconds;
            StopMoving();
            return false;
        }

        Vector3 interactionPosition = gatheringPath.Destination;
        float interactionDistance = gatheringPath.ArrivalDistance;
        if (Vector2.Distance(transform.position, interactionPosition) > interactionDistance)
        {
            gatheringTimer = 0f;
            MoveToPrecomputedPath(gatheringPath);
            return true;
        }

        StopMoving();
        gatheringTimer -= Time.deltaTime;
        if (gatheringTimer > 0f)
        {
            return true;
        }

        PlayArmMotion(
            settings.handHitPositions.GetPositions(Person.isMale),
            settings.handMotionDurationSeconds);
        gatheringResource.PlayShake(
            resourceType,
            hasAxe,
            resourceSettings.shakeDurationSeconds,
            resourceSettings.shakeMagnitude,
            resourceSettings.shakeFrequency);
        if (mapManager.TryGatherResource(
                this,
                gatheringResource,
                resourceType,
                requestedAmount,
                hasAxe,
                out int gatheredAmount)
            && gatheredAmount > 0)
        {
            if (!AddResourceInventory(resourceType, gatheredAmount))
            {
                Debug.LogError(
                    "Could not add gathered " + resourceType + " to the villager's inventory.",
                    this);
            }
        }
        else
        {
            ReleaseGatheringResource(mapManager);
        }

        gatheringTimer = settings.gatheringPauseDurationSeconds;
        return true;
    }

    internal bool MoveToHouseWorkPosition(MapManager mapManager, HousePlotRecord plot)
    {
        return MoveToHouseWorkPosition(mapManager, plot, null);
    }

    internal bool MoveToHouseWorkPosition(
        MapManager mapManager,
        HousePlotRecord plot,
        MapManager.PathResult path)
    {
        if (mapManager == null || plot == null)
        {
            StopMoving();
            return false;
        }

        Vector3 workPosition = mapManager.GetHouseEntrancePosition(plot);
        if (Vector2.Distance(transform.position, workPosition) > 0.1f)
        {
            if (path == null)
            {
                MoveTo(workPosition, 0.1f);
            }
            else
            {
                MoveToPrecomputedPath(path);
            }

            return false;
        }

        StopMoving();
        return true;
    }

    internal bool MoveToPosition(Vector3 targetPosition, float arrivalDistance)
    {
        if (Vector2.Distance(transform.position, targetPosition) > arrivalDistance)
        {
            MoveTo(targetPosition, arrivalDistance);
            return false;
        }

        StopMoving();
        return true;
    }

    internal bool MoveToPosition(
        Vector3 targetPosition,
        float arrivalDistance,
        MapManager.PathResult path)
    {
        if (Vector2.Distance(transform.position, targetPosition) > arrivalDistance)
        {
            if (path == null)
            {
                MoveTo(targetPosition, arrivalDistance);
            }
            else
            {
                MoveToPrecomputedPath(path);
            }

            return false;
        }

        StopMoving();
        return true;
    }

    internal bool TryRunExplorerOperation(int radiusCells)
    {
        if (!HasHome || IsRestingFromWork)
        {
            ClearExplorerTarget();
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || mapManager.GridCellSize <= 0f)
        {
            Debug.LogError("Explorer behavior requires an active MapManager and valid grid.", this);
            return false;
        }

        Vector3 homePosition = mapManager.GetHouseEntrancePosition(housePlot);
        float radius = radiusCells * mapManager.GridCellSize;
        if (Vector2.Distance(transform.position, homePosition) > radius)
        {
            explorerTargetPosition = homePosition;
            hasExplorerTarget = true;
        }
        else if (!hasExplorerTarget
            || Vector2.Distance(transform.position, explorerTargetPosition) <= 0.1f
            || Vector2.Distance(explorerTargetPosition, homePosition) > radius
            || !mapManager.IsPositionAvailableForMovement(explorerTargetPosition))
        {
            if (!TryChooseExplorerTarget(mapManager, homePosition, radiusCells, radius))
            {
                hasExplorerTarget = false;
                SetCurrentBehaviorDescription("Looking for somewhere to explore");
                StopMoving();
                return true;
            }
        }

        if (currentBehavior == null || currentBehavior.mode != VillagerBehaviorMode.Wander)
        {
            EnterBehavior(VillagerBehaviorMode.Wander, settings.idleBehaviorDuration);
        }

        SetMovementSpeed(DefaultMovementSpeed);
        MoveToPosition(explorerTargetPosition, 0.1f);
        return true;
    }

    internal void ClearExplorerTarget()
    {
        hasExplorerTarget = false;
    }

    private bool TryChooseExplorerTarget(
        MapManager mapManager,
        Vector3 homePosition,
        int radiusCells,
        float radius)
    {
        Vector2Int homeCell = housePlot.entranceCell;
        float radiusSquared = radiusCells * (float)radiusCells;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * radiusCells;
            Vector2Int candidateCell = homeCell + new Vector2Int(
                Mathf.RoundToInt(offset.x),
                Mathf.RoundToInt(offset.y));
            Vector2 cellOffset = candidateCell - homeCell;
            if (candidateCell == homeCell
                || cellOffset.sqrMagnitude > radiusSquared
                || !mapManager.IsCellAvailableForMovement(candidateCell))
            {
                continue;
            }

            Vector3 candidatePosition = mapManager.GetGridCellBounds(candidateCell).center;
            candidatePosition.z = transform.position.z;
            if (Vector2.Distance(candidatePosition, homePosition) > radius)
            {
                continue;
            }

            explorerTargetPosition = candidatePosition;
            hasExplorerTarget = true;
            return true;
        }

        return false;
    }

    internal bool MoveToHomeAnnexWorkPosition(
        MapManager mapManager,
        HousePlotRecord plot,
        HouseVisual houseVisual)
    {
        if (mapManager == null || plot == null)
        {
            StopMoving();
            return false;
        }

        if (plot != housePlot
            || claimedSpaceObject == null
            || houseVisual == null
            || houseVisual.gameObject != claimedSpaceObject
            || !houseVisual.TryGetAnnexCenter(out Vector3 annexCenter))
        {
            LeaveHomeAnnexWorkPosition();
            return MoveToHouseWorkPosition(mapManager, plot);
        }

        if (isAtHomeAnnexWorkPosition)
        {
            return true;
        }

        if (!MoveToHouseWorkPosition(mapManager, plot))
        {
            return false;
        }

        homeAnnexEntrancePosition = mapManager.GetHouseEntrancePosition(plot);
        isAtHomeAnnexWorkPosition = true;
        SetAnnexWorkHousePlotException(plot);
        TeleportToPosition(annexCenter, false);
        return true;
    }

    internal void LeaveHomeAnnexWorkPosition()
    {
        if (!isAtHomeAnnexWorkPosition)
        {
            return;
        }

        Vector3 entrancePosition = homeAnnexEntrancePosition;
        isAtHomeAnnexWorkPosition = false;
        SetAnnexWorkHousePlotException(null);
        TeleportToPosition(entrancePosition, true);
    }

    private void PlayBodyPartMotion(JobAnimationFrameRecord[] frames, float duration)
    {
        if (handMotion == null)
        {
            Debug.LogError("Villager work animation requires a VillagerHandMotion component.", this);
            return;
        }

        handMotion.PlayBodyHit(frames, duration);
    }

    internal void PlayHouseHammerMotion()
    {
        PlayArmMotion(
            houseSettings.hammerHitPositions.GetPositions(Person.isMale),
            houseSettings.hammerMotionDurationSeconds);
    }

    internal float GetHouseVisualWidth(
        MapManager mapManager,
        HousePlotRecord plot,
        HouseDefinition definition)
    {
        return plot.dimensions.x * mapManager.GridCellSize * definition.visualScale;
    }

    internal void SetJobBehavior(VillagerBehaviorMode mode, float duration)
    {
        EnterBehavior(mode, duration);
    }

    internal void OnForagedFood(int amount)
    {
        Hunger = Mathf.Max(0f, Hunger - amount * settings.hungerRestoredPerFoodUnit);
        if (ShouldFinishFoodSeeking())
        {
            FinishFoodSeeking();
            return;
        }

        jobController.ReleaseForagingResource();
        foodSeekingStage = FoodSeekingStage.CheckInventory;
        SetCurrentBehaviorDescription(GetFoodSeekingDescription());
    }

    internal void OnForagedResource(ResourceType resourceType, int amount)
    {
        if (!AddResourceInventory(resourceType, amount))
        {
            Debug.LogError(
                "Could not add foraged " + resourceType + " to the villager's inventory.",
                this);
        }
    }

    protected override void Update()
    {
        if (!IsAlive)
        {
            EndJobOperationFrame();
            return;
        }

        if (settings == null || houseSettings == null || resourceSettings == null)
        {
            EndJobOperationFrame();
            return;
        }

        if (jobController != null)
        {
            jobController.BeginOperationFrame();
        }

        Hunger = Mathf.Min(
            MaximumHunger,
            Hunger + settings.hungerIncreasePerSecond * Time.deltaTime);
        if (Hunger >= MaximumHunger)
        {
            Die(null, DeathCause.Starvation);
            EndJobOperationFrame();
            return;
        }

        RefreshHousingRoadRevision();
        if (jobController != null)
        {
            jobController.UpdateRequiredItemAvailability();
        }

        if (IsCombatEngaged)
        {
            SetCurrentBehaviorDescription("Fighting");
            if (jobController != null)
            {
                jobController.PauseJobWork();
            }

            StopConstructionAssistance();
            CancelConstructionReturn();
            ClearNoWorkBehavior();
            UpdateFatigue(Time.deltaTime);
            EndJobOperationFrame();
            base.Update();
            return;
        }

        if (isReturningFromConstruction)
        {
            UpdateConstructionReturn();
            UpdateFatigue(Time.deltaTime);
            EndJobOperationFrame();
            base.Update();
            return;
        }

        if (isInPathFailureStuckBehavior)
        {
            pathFailureStuckTimer -= Time.deltaTime;
            if (pathFailureStuckTimer > 0f)
            {
                UpdateFatigue(Time.deltaTime);
                EndJobOperationFrame();
                base.Update();
                return;
            }

            EndPathFailureStuckBehavior();
        }
        else if (HasFailedPathRequest)
        {
            if (TrySkipUnreachableResourceTarget())
            {
                StopMoving();
            }
            else
            {
                BeginPathFailureStuckBehavior();
                UpdateFatigue(Time.deltaTime);
                EndJobOperationFrame();
                base.Update();
                return;
            }
        }

        if (storageTripPurpose != StorageTripPurpose.None)
        {
            UpdateCommunityStorageTrip();
            UpdateFatigue(Time.deltaTime);
            EndJobOperationFrame();
            base.Update();
            return;
        }

        if (isSeekingFood)
        {
            if (Hunger > settings.emergencyFoodHungerThreshold)
            {
                if (!isEmergencyFoodSeeking)
                {
                    isEmergencyFoodSeeking = true;
                    SetCurrentBehaviorDescription(GetFoodSeekingDescription());
                }
            }

            if (ShouldFinishFoodSeeking())
            {
                FinishFoodSeeking();
            }
            else if (!isEmergencyFoodSeeking
                && !isRestingFromWork
                && HasPreferredDroppedLootNearby())
            {
                FinishFoodSeeking();
            }
            else
            {
                UpdateFoodSeeking();
                UpdateFatigue(Time.deltaTime);
                EndJobOperationFrame();
                base.Update();
                return;
            }
        }

        brain.DecideNextOperation();
        UpdateFatigue(Time.deltaTime);
        EndJobOperationFrame();
        base.Update();
    }

    private void BeginPathFailureStuckBehavior()
    {
        if (storageTripPurpose != StorageTripPurpose.None)
        {
            FinishCommunityStorageTrip(false);
        }

        if (!isSeekingFood && jobController != null)
        {
            jobController.PauseJobWork();
        }

        StopConstructionAssistance();
        behaviorBeforePathFailureStuck = currentBehavior;
        behaviorTimerBeforePathFailureStuck = behaviorTimer;
        behaviorDescriptionBeforePathFailureStuck = currentBehaviorDescription;
        isInPathFailureStuckBehavior = true;
        pathFailureStuckTimer = settings.pathFailureStuckDurationSeconds;
        EnterBehavior(
            VillagerBehaviorMode.Stuck,
            settings.pathFailureStuckDurationSeconds);
    }

    private void EndPathFailureStuckBehavior()
    {
        isInPathFailureStuckBehavior = false;
        pathFailureStuckTimer = 0f;
        currentBehavior = behaviorBeforePathFailureStuck
            ?? new VillagerBehaviorStage
            {
                mode = VillagerBehaviorMode.Idle,
                duration = settings.idleBehaviorDuration,
                isPrimary = true
            };
        behaviorTimer = behaviorTimerBeforePathFailureStuck;
        SetCurrentBehaviorDescription(
            behaviorBeforePathFailureStuck != null
                && !string.IsNullOrWhiteSpace(behaviorDescriptionBeforePathFailureStuck)
                ? behaviorDescriptionBeforePathFailureStuck
                : GetBehaviorModeDescription(currentBehavior.mode));
        behaviorBeforePathFailureStuck = null;
        behaviorTimerBeforePathFailureStuck = 0f;
        behaviorDescriptionBeforePathFailureStuck = null;
        if (brain != null)
        {
            brain.ResetAfterPathFailure();
        }
    }

    private void LateUpdate()
    {
        UpdateResourceHoldingVisual();
    }

    private void EndJobOperationFrame()
    {
        if (jobController != null)
        {
            jobController.EndOperationFrame();
        }
    }

    private void InitializeResourceHoldingVisual()
    {
        if (villagerRightArm == null)
        {
            villagerRightArm = FindDescendantByName(transform, "rightArm");
        }

        if (villagerRightArm == null)
        {
            Debug.LogError(
                "Villager resource-holding visuals require a descendant named 'rightArm'.",
                this);
            return;
        }

        GameObject iconObject = new GameObject("CarriedResourceIcon", typeof(SpriteRenderer));
        iconObject.transform.SetParent(villagerRightArm, false);
        iconObject.transform.localPosition = settings.resourceHoldingIconLocalPosition;
        resourceHoldingIconRenderer = iconObject.GetComponent<SpriteRenderer>();
        resourceHoldingIconRenderer.sortingLayerName =
            settings.resourceHoldingIconSortingLayer;
        resourceHoldingIconRenderer.sortingOrder =
            settings.resourceHoldingIconSortingOrder;
        resourceHoldingIconRenderer.enabled = false;

        if (handMotion == null)
        {
            handMotion = GetComponent<VillagerHandMotion>();
        }

        if (handMotion == null)
        {
            Debug.LogError(
                "Villager resource-holding visuals require a configured right-arm motion component.",
                this);
        }
    }

    private void UpdateResourceHoldingVisual()
    {
        if (resourceHoldingIconRenderer == null)
        {
            return;
        }

        if (!TryGetResourceToDisplay(out ResourceType resourceType) || IsCombatEngaged)
        {
            resourceHoldingIconRenderer.enabled = false;
            resourceHoldingIconType = null;
            bool wasHoldingResources = isResourceHoldingPoseActive;
            isResourceHoldingPoseActive = false;
            if (wasHoldingResources)
            {
                if (handMotion != null)
                {
                    handMotion.ClearHoldingPose();
                }

                RefreshHeldItemVisual();
            }

            return;
        }

        if (!isResourceHoldingPoseActive)
        {
            if (handMotion != null && Person != null)
            {
                ArmMotionPoint holdingArmPosition = Person.isMale
                    ? settings.maleResourceHoldingArmPosition
                    : settings.femaleResourceHoldingArmPosition;
                handMotion.SetHoldingPose(holdingArmPosition);
            }
            else if (handMotion != null)
            {
                handMotion.ClearHoldingPose();
            }

            resourceHoldingIconRenderer.transform.localRotation = Quaternion.Euler(
                0f,
                0f,
                -villagerRightArm.localEulerAngles.z);
            isResourceHoldingPoseActive = true;
            RefreshHeldItemVisual();
        }

        UIManager uiManager = UIManager.Instance;
        if (uiManager == null)
        {
            if (!loggedMissingResourceHoldingIconManager)
            {
                Debug.LogError(
                    "Villager is carrying resources, but UIManager is unavailable to provide resource icons.",
                    this);
                loggedMissingResourceHoldingIconManager = true;
            }

            resourceHoldingIconRenderer.enabled = false;
            return;
        }

        loggedMissingResourceHoldingIconManager = false;
        if (!resourceHoldingIconType.HasValue || resourceHoldingIconType.Value != resourceType)
        {
            resourceHoldingIconType = resourceType;
            Sprite iconSprite = uiManager.GetResourceIcon(resourceType);
            resourceHoldingIconRenderer.sprite = iconSprite;
            if (iconSprite != null)
            {
                float iconWidth = GameData.Instance.mapSettings.gridCellSize * 0.35f
                    * GameData.Instance.uiSettings.uiIconScaleOnWorld;
                float spriteWidth = iconSprite.bounds.size.x;
                float iconScale = spriteWidth > 0f ? iconWidth / spriteWidth : 1f;
                resourceHoldingIconRenderer.transform.localScale = Vector3.one * iconScale;
            }
        }

        resourceHoldingIconRenderer.enabled = resourceHoldingIconRenderer.sprite != null;
    }

    private bool TryGetResourceToDisplay(out ResourceType resourceType)
    {
        resourceType = default(ResourceType);
        bool isHaulingResources = storageTripPurpose != StorageTripPurpose.None
            || (HousingState == VillagerHousingState.GatheringHouseResources
                && gatheringResource == null)
            || HousingState == VillagerHousingState.DeliveringHouseResources
            || (JobAssignment != JobType.None && IsMoving);
        if (!isHaulingResources
            || (gatheringResource != null
                && HousingState != VillagerHousingState.DeliveringHouseResources
                && storageTripPurpose == StorageTripPurpose.None))
        {
            return false;
        }

        int largestAmount = 0;
        int tiedResourceCount = 0;
        foreach (VillagerResourceEntry entry in resourceInventory)
        {
            if (entry != null && entry.amount > 0)
            {
                if (entry.amount > largestAmount)
                {
                    largestAmount = entry.amount;
                    tiedResourceCount = 1;
                }
                else if (entry.amount == largestAmount)
                {
                    tiedResourceCount++;
                }
            }
        }

        if (largestAmount == 0)
        {
            return false;
        }

        if (resourceHoldingIconType.HasValue)
        {
            foreach (VillagerResourceEntry entry in resourceInventory)
            {
                if (entry != null
                    && entry.amount == largestAmount
                    && entry.resourceType == resourceHoldingIconType.Value)
                {
                    resourceType = entry.resourceType;
                    return true;
                }
            }
        }

        int selectedTie = UnityEngine.Random.Range(0, tiedResourceCount);
        foreach (VillagerResourceEntry entry in resourceInventory)
        {
            if (entry == null || entry.amount != largestAmount)
            {
                continue;
            }

            if (selectedTie == 0)
            {
                resourceType = entry.resourceType;
                return true;
            }

            selectedTie--;
        }

        return false;
    }

    private void UpdateFatigue(float deltaTime)
    {
        if (isRestingAtHome)
        {
            float restFatigueThreshold = GetHomeRestFatigueThreshold();
            RecoverWhileResting(
                deltaTime,
                settings.fatigueRecoveryPerSecond,
                restFatigueThreshold);
            bool hasRecovered = HasRecoveredFromRest(restFatigueThreshold);
            if (hasRecovered)
            {
                isRestingAtHome = false;
                isRestingFromWork = false;
                isRestingForLowHealth = false;
            }
            return;
        }

        if (isStayingHomeWithoutWork && isAtHomeWithoutWork)
        {
            RecoverWhileResting(deltaTime, settings.fatigueRecoveryPerSecond, 0f);
            return;
        }

        if (isIdlingWithoutHome)
        {
            RecoverWhileResting(
                deltaTime,
                settings.homelessIdleFatigueRecoveryPerSecond,
                0f);
            bool hasRecovered = HasRecoveredFromRest(GetHomeRestFatigueThreshold());
            if (isRestingFromWork && hasRecovered)
            {
                isRestingFromWork = false;
                isRestingForLowHealth = false;
            }

            return;
        }

        Fatigue = Mathf.Min(
            MaximumFatigue,
            Fatigue + settings.fatigueIncreasePerSecond * deltaTime);
    }

    private void RecoverWhileResting(
        float deltaTime,
        float fatigueRecoveryPerSecond,
        float minimumFatigue)
    {
        RecoverHealth(settings.healthRecoveryPerSecond * deltaTime);
        Fatigue = Mathf.Max(
            minimumFatigue,
            Fatigue - fatigueRecoveryPerSecond * deltaTime);
    }

    private bool HasRecoveredFromRest(float fatigueThreshold)
    {
        if (HasPersonality(VillagerPersonalityType.Perfectionist))
        {
            return Fatigue <= 0f && Health >= MaximumHealth;
        }

        return isRestingForLowHealth
            ? Health >= settings.lowHealthRestHealthThreshold
            : Fatigue <= fatigueThreshold && Health >= MaximumHealth;
    }

    private void ClearNoWorkBehavior()
    {
        if (brain != null)
        {
            brain.ResetNoWorkDecision();
        }

        isRestingAtHome = false;
        isIdlingWithoutHome = false;
        isStayingHomeWithoutWork = false;
        isAtHomeWithoutWork = false;
    }

    internal void BeginWorkFatigueRest()
    {
        if (isRestingFromWork)
        {
            return;
        }

        if (jobController != null)
        {
            jobController.PauseJobWork();
        }

        StopConstructionAssistance();
        // Work fatigue uses hysteresis: the villager starts resting at the productive
        // threshold and cannot work again until below the lower home-rest threshold.
        isRestingFromWork = true;
        isRestingAtHome = false;
        SetCurrentBehaviorDescription("Resting to recover from work fatigue");
    }

    private void BeginLowHealthRest()
    {
        if (isRestingForLowHealth)
        {
            return;
        }

        if (jobController != null)
        {
            jobController.PauseJobWork();
        }

        StopConstructionAssistance();
        isRestingFromWork = true;
        isRestingForLowHealth = true;
        isRestingAtHome = false;
        SetCurrentBehaviorDescription("Resting to recover from injuries");
    }

    private float GetHomeRestFatigueThreshold()
    {
        if (HasPersonality(VillagerPersonalityType.Perfectionist))
        {
            return 0f;
        }

        return HasPersonality(VillagerPersonalityType.Lazy)
            ? settings.lazyHomeRestFatigueThreshold
            : settings.homeRestFatigueThreshold;
    }

    internal void SetCurrentBehaviorDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            Debug.LogError("Cannot set a villager's current behavior to empty text.", this);
            return;
        }

        if (currentBehaviorDescription != description)
        {
            currentBehaviorDescription = description;
        }
    }

    private string GetStorageTripDescription()
    {
        switch (storageTripPurpose)
        {
            case StorageTripPurpose.Deposit:
                return IsDroppingOffFullInventory()
                    ? "Dropping off full inventory"
                    : "Dropping off "
                        + GetCommunityStorageDepositContents()
                        + " at community storage";
            case StorageTripPurpose.Food:
                return (isEmergencyFoodSeeking ? "Urgently picking up " : "Picking up ")
                    + FormatStorageAmount("Food", storageTripRequestedAmount)
                    + " from community storage to satisfy hunger";
            case StorageTripPurpose.HouseMaterials:
                return "Picking up "
                    + FormatStorageAmount(
                        storageTripResourceType.ToString(),
                        storageTripRequestedAmount)
                    + " from community storage for house construction";
            case StorageTripPurpose.WorkplaceMaterials:
                return "Picking up "
                    + FormatStorageAmount(
                        storageTripResourceType.ToString(),
                        storageTripRequestedAmount)
                    + " from community storage for workplace construction";
            case StorageTripPurpose.JobInputs:
                return "Picking up "
                    + FormatStorageAmount(
                        storageTripResourceType.ToString(),
                        storageTripRequestedAmount)
                    + " from community storage for "
                    + JobAssignment
                    + " work";
            case StorageTripPurpose.JobItem:
                return "Picking up "
                    + FormatStorageAmount(
                        storageTripItemType.ToString(),
                        storageTripRequestedAmount)
                    + " from community storage for "
                    + JobAssignment
                    + " work";
            default:
                return "Going to storage";
        }
    }

    private bool IsDroppingOffFullInventory()
    {
        bool hasDepositContents = false;
        foreach (VillagerResourceEntry entry in resourceInventory)
        {
            if (entry == null || entry.amount <= 0)
            {
                continue;
            }

            if (!GameData.Instance.IsCommunityStorageResource(entry.resourceType))
            {
                return false;
            }

            hasDepositContents = true;
        }

        foreach (VillagerInventoryEntry entry in inventory)
        {
            if (entry == null)
            {
                continue;
            }

            int equippedAmount = equippedItem == entry.itemType ? 1 : 0;
            if (entry.amount > equippedAmount)
            {
                hasDepositContents = true;
            }
        }

        return hasDepositContents;
    }

    private string GetCommunityStorageDepositContents()
    {
        List<string> contents = new List<string>();
        foreach (VillagerResourceEntry entry in resourceInventory)
        {
            if (entry != null
                && entry.amount > 0
                && GameData.Instance.IsCommunityStorageResource(entry.resourceType))
            {
                contents.Add(FormatStorageAmount(entry.resourceType.ToString(), entry.amount));
            }
        }

        foreach (VillagerInventoryEntry entry in inventory)
        {
            if (entry == null)
            {
                continue;
            }

            int equippedAmount = equippedItem == entry.itemType ? 1 : 0;
            int amountToDeposit = Mathf.Max(0, entry.amount - equippedAmount);
            if (amountToDeposit > 0)
            {
                contents.Add(FormatStorageAmount(entry.itemType.ToString(), amountToDeposit));
            }
        }

        return contents.Count > 0 ? string.Join(", ", contents.ToArray()) : "supplies";
    }

    private static string FormatStorageAmount(string itemName, int amount)
    {
        return amount > 1 ? itemName + " x" + amount : itemName;
    }

    private string GetFoodSeekingDescription()
    {
        string hungerDescription = isEmergencyFoodSeeking ? "Very hungry: " : "Hungry: ";
        switch (foodSeekingStage)
        {
            case FoodSeekingStage.CheckInventory:
                return hungerDescription + "checking personal inventory for food";
            case FoodSeekingStage.SelectNearestSource:
                return hungerDescription + "looking for the nearest food source";
            case FoodSeekingStage.TravelToHome:
                return hungerDescription + "going home to get food";
            case FoodSeekingStage.TravelToDroppedFood:
                return hungerDescription + "going to pick up dropped food";
            case FoodSeekingStage.Foraging:
                return hungerDescription + "foraging for food";
            default:
                return hungerDescription + "looking for food";
        }
    }

    private string GetHousingBehaviorDescription()
    {
        switch (HousingState)
        {
            case VillagerHousingState.FindingRoad:
                if (isWaitingForRoadChange)
                {
                    return "Waiting for a road before looking for a house";
                }

                if (isWaitingToClaimPlot)
                {
                    return "Waiting before claiming a house plot";
                }

                if (isWaitingForRoadReaction)
                {
                    return "Pausing before searching for a road";
                }

                return "Looking for a road to build a house";
            case VillagerHousingState.ClaimingHousePlot:
                return "Waiting to claim a house plot";
            case VillagerHousingState.GatheringHouseResources:
                ResourceCost missingCost = FindMissingHouseCost();
                if (missingCost == null)
                {
                    return "Preparing to deliver materials for a house";
                }

                if (gatheringResource == null)
                {
                    return "Looking for "
                        + missingCost.resourceType
                        + " to build a house";
                }

                string gatheringAction = isWaitingToApproachResource
                    ? "Preparing to gather "
                    : IsMoving
                        ? "Moving to gather "
                        : "Gathering ";
                return gatheringAction + missingCost.resourceType + " for a house";
            case VillagerHousingState.DeliveringHouseResources:
                return "Delivering materials to build a house";
            case VillagerHousingState.BuildingHouseStageOne:
                return "Building a house (stage 1)";
            case VillagerHousingState.HouseConstructionBreak:
                return "Taking a break between house-building stages";
            case VillagerHousingState.BuildingHouseStageTwo:
                return "Building a house (stage 2)";
            case VillagerHousingState.Housed:
                return null;
            default:
                return "Unknown housing activity";
        }
    }

    private string GetBehaviorModeDescription(VillagerBehaviorMode mode)
    {
        switch (mode)
        {
            case VillagerBehaviorMode.Idle:
                return JobAssignment != JobType.None && JobAssignment != JobType.Explorer
                    ? "Waiting for work as " + JobAssignment
                    : "Idle";
            case VillagerBehaviorMode.Wander:
                if (JobAssignment == JobType.Explorer)
                {
                    return hasExplorerTarget
                        ? "Exploring the area"
                        : "Looking for somewhere to explore";
                }

                return JobAssignment != JobType.None
                    ? "Waiting for work as " + JobAssignment
                    : "Wandering";
            case VillagerBehaviorMode.Work:
                return JobAssignment != JobType.None
                    ? "Working as " + JobAssignment
                    : "Working";
            case VillagerBehaviorMode.Eat:
                return "Eating";
            case VillagerBehaviorMode.Sleeps:
                return "Sleeping";
            case VillagerBehaviorMode.EndingTask:
                return "Finishing the current task";
            case VillagerBehaviorMode.Alert:
                return "On alert";
            case VillagerBehaviorMode.Fighting:
                return "Fighting";
            case VillagerBehaviorMode.Fleeing:
                return "Fleeing from combat";
            case VillagerBehaviorMode.Dying:
                return "Dying";
            case VillagerBehaviorMode.Building:
                return "Building";
            case VillagerBehaviorMode.LookingForFood:
                return "Looking for food";
            case VillagerBehaviorMode.Foraging:
                return "Foraging for food";
            case VillagerBehaviorMode.LoadingToStorage:
                return "Going to storage";
            case VillagerBehaviorMode.WorkingOnHome:
                return "Working on a home";
            case VillagerBehaviorMode.Stuck:
                return "Waiting because movement is blocked";
            default:
                return "Unknown behavior";
        }
    }

    private void RefreshHousingRoadRevision()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || observedRoadRevision == mapManager.RoadRevision)
        {
            return;
        }

        observedRoadRevision = mapManager.RoadRevision;
        housingSearchAttempts = 0;
        nextHousingSearchAttemptTime = 0f;
        isWaitingForRoadChange = false;
        if (HousingState == VillagerHousingState.FindingRoad)
        {
            roadReactionTimer = GetReactionTime();
            isWaitingForRoadReaction = true;
        }
    }

    private void RegisterHousingSearchFailure()
    {
        if (Time.time < nextHousingSearchAttemptTime)
        {
            return;
        }

        housingSearchAttempts++;
        nextHousingSearchAttemptTime = Time.time + settings.housingSearchRetrySeconds;
        if (housingSearchAttempts >= settings.housingSearchAttemptsBeforePause)
        {
            isWaitingForRoadChange = true;
            IsLookingForStreet = false;
            isWaitingToClaimPlot = false;
            StopMoving();
        }
    }

    private bool UpdateHousingOperation()
    {
        if (TryMoveIntoAvailableHouse())
        {
            housingSearchAttempts = 0;
            isWaitingForRoadChange = false;
            return true;
        }

        if (isWaitingForRoadChange)
        {
            return false;
        }

        behaviorTimer += Time.deltaTime;
        switch (HousingState)
        {
            case VillagerHousingState.FindingRoad:
                UpdateFindingRoad();
                break;
            case VillagerHousingState.ClaimingHousePlot:
                UpdateClaimingHousePlot();
                break;
            case VillagerHousingState.GatheringHouseResources:
                UpdateGatheringHouseResources();
                break;
            case VillagerHousingState.DeliveringHouseResources:
                UpdateDeliveringHouseResources();
                break;
            case VillagerHousingState.BuildingHouseStageOne:
                UpdateBuildingHouseStageOne();
                break;
            case VillagerHousingState.HouseConstructionBreak:
                UpdateHouseConstructionBreak();
                break;
            case VillagerHousingState.BuildingHouseStageTwo:
                UpdateBuildingHouseStageTwo();
                break;
            case VillagerHousingState.Housed:
                StopMoving();
                break;
            default:
                Debug.LogError("Villager has an unsupported housing state.", this);
                break;
        }

        return true;
    }

    private bool TryMoveIntoAvailableHouse()
    {
        if (HousingState == VillagerHousingState.Housed
            || IsHouseConstructionStarted(HousingState))
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null
            || !mapManager.HasAvailableHouse(houseSettings.defaultHouseDimensions))
        {
            return false;
        }

        ReleaseGatheringResource(mapManager);
        if (housePlot != null)
        {
            mapManager.ReleaseHousePlot(this);
            if (claimedSpaceObject != null)
            {
                Destroy(claimedSpaceObject);
                claimedSpaceObject = null;
            }

            housePlot = null;
            houseVisual = null;
        }

        if (!mapManager.TryClaimAvailableHouse(
                this,
                houseSettings.defaultHouseDimensions,
                out housePlot,
                out claimedSpaceObject))
        {
            HousingState = VillagerHousingState.FindingRoad;
            return false;
        }

        houseVisual = claimedSpaceObject.GetComponent<HouseVisual>();
        if (houseVisual == null)
        {
            Debug.LogError("An available house is missing its HouseVisual component.", claimedSpaceObject);
            mapManager.ReleaseCompletedHouse(this);
            housePlot = null;
            claimedSpaceObject = null;
            HousingState = VillagerHousingState.FindingRoad;
            return false;
        }

        IsLookingForStreet = false;
        isWaitingToClaimPlot = false;
        HousingState = VillagerHousingState.Housed;
        EnterBehavior(VillagerBehaviorMode.Idle, settings.idleBehaviorDuration);
        return true;
    }

    private static bool IsHouseConstructionStarted(VillagerHousingState housingState)
    {
        return housingState == VillagerHousingState.BuildingHouseStageOne
            || housingState == VillagerHousingState.HouseConstructionBreak
            || housingState == VillagerHousingState.BuildingHouseStageTwo;
    }

    private void StartFoodSeeking(bool emergency)
    {
        if (isSeekingFood)
        {
            isEmergencyFoodSeeking = isEmergencyFoodSeeking || emergency;
            SetCurrentBehaviorDescription(GetFoodSeekingDescription());
            return;
        }

        StopConstructionAssistance();
        isSeekingFood = true;
        isEmergencyFoodSeeking = emergency;
        jobController.PauseJobForEmergencyFood();

        foodSeekingStage = FoodSeekingStage.CheckInventory;
        nextFoodSourceSearchTime = 0f;
        selectedFoodLoot = null;
        selectedFoodSourcePath = null;
        behaviorBeforeFoodSeeking = currentBehavior;
        behaviorTimerBeforeFoodSeeking = behaviorTimer;
        behaviorDescriptionBeforeFoodSeeking = currentBehaviorDescription;
        jobController.BeginEmergencyFoodSearch();
        MapManager mapManager = MapManager.Instance;
        if (gatheringResource != null)
        {
            ReleaseGatheringResource(mapManager);
        }

        SetFoodSeekingBehavior(VillagerBehaviorMode.LookingForFood);
        StopMoving();
    }

    private void UpdateFoodSeeking()
    {
        switch (foodSeekingStage)
        {
            case FoodSeekingStage.CheckInventory:
                if (TryConsumeStoredFood())
                {
                    if (ShouldFinishFoodSeeking())
                    {
                        FinishFoodSeeking();
                        return;
                    }

                    if (GetResourceInventoryAmount(ResourceType.Food) > 0)
                    {
                        break;
                    }
                }

                foodSeekingStage = FoodSeekingStage.SelectNearestSource;
                SetCurrentBehaviorDescription(GetFoodSeekingDescription());
                break;
            case FoodSeekingStage.SelectNearestSource:
                QueueNearestFoodSourceSearch();
                break;
            case FoodSeekingStage.TravelToHome:
                UpdateHomeFoodSeeking();
                break;
            case FoodSeekingStage.TravelToDroppedFood:
                UpdateDroppedFoodSeeking();
                break;
            case FoodSeekingStage.Foraging:
                if (jobController == null || !jobController.UpdateEmergencyFoodSearch())
                {
                    if (foodSeekingStage == FoodSeekingStage.Foraging)
                    {
                        foodSeekingStage = FoodSeekingStage.SelectNearestSource;
                        SetFoodSeekingBehavior(VillagerBehaviorMode.LookingForFood);
                    }
                }

                break;
            default:
                Debug.LogError("Villager has an unsupported food-seeking stage.", this);
                FinishFoodSeeking();
                break;
        }
    }

    private bool TryConsumeStoredFood()
    {
        int foodAmount = GetResourceInventoryAmount(ResourceType.Food);
        if (foodAmount <= 0 || !TryRemoveResourceInventory(ResourceType.Food, 1))
        {
            return false;
        }

        Hunger = Mathf.Max(0f, Hunger - settings.hungerRestoredPerFoodUnit);
        return true;
    }

    private void QueueNearestFoodSourceSearch()
    {
        if (isFoodSourceSearchPending || Time.time < nextFoodSourceSearchTime)
        {
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            nextFoodSourceSearchTime =
                Time.time + settings.foodResourceSearchRetrySeconds;
            return;
        }

        isFoodSourceSearchPending = true;
        SetPathfindingDecisionWaiting(true);
        if (!mapManager.EnqueuePathfindingRequest(
                this,
                "food-source-target",
                () =>
                {
                    isFoodSourceSearchPending = false;
                    if (!isActiveAndEnabled)
                    {
                        return;
                    }

                    SetPathfindingDecisionWaiting(false);
                    if (isSeekingFood)
                    {
                        SelectNearestFoodSource(mapManager);
                    }
                }))
        {
            isFoodSourceSearchPending = false;
            SetPathfindingDecisionWaiting(false);
            nextFoodSourceSearchTime =
                Time.time + settings.foodResourceSearchRetrySeconds;
        }
    }

    private void SelectNearestFoodSource(MapManager mapManager)
    {
        selectedFoodLoot = null;
        selectedFoodSourcePath = null;
        FoodSourceType nearestSource = FoodSourceType.None;
        float nearestPathLength = float.PositiveInfinity;
        MapManager.PathResult nearestPath = null;
        CommunityStorage nearestStorage = null;
        DroppedLoot nearestLoot = null;
        ResourceObject nearestResource = null;

        HouseWorkplace home = HomeHouseObject != null
            ? HomeHouseObject.GetComponent<HouseWorkplace>()
            : null;
        if (home != null
            && home.IsInitialized
            && home.GetStoredResourceAmount(ResourceType.Food) > 0
            && HomeHousePlot != null)
        {
            Vector3 homeEntrance = mapManager.GetHouseEntrancePosition(HomeHousePlot);
            if (mapManager.TryFindPath(
                    transform.position,
                    homeEntrance,
                    0.1f,
                    out MapManager.PathResult homePath,
                    PrioritizesRoadPaths)
                && homePath != null
                && homePath.Length < nearestPathLength)
            {
                nearestSource = FoodSourceType.Home;
                nearestPathLength = homePath.Length;
                nearestPath = homePath;
            }
        }

        if (Time.time >= nextCommunityStorageAttemptTime
            && storageSelector != null
            && mapManager.GetCommunityStorageAmount(ResourceType.Food) > 0
            && storageSelector.TrySelectStorageForWithdrawal(
                ResourceType.Food,
                out CommunityStorage storage,
                out MapManager.PathResult storagePath)
            && storagePath != null
            && storagePath.Length < nearestPathLength)
        {
            nearestSource = FoodSourceType.CommunityStorage;
            nearestPathLength = storagePath.Length;
            nearestPath = storagePath;
            nearestStorage = storage;
        }

        if (GameData.Instance.droppedLootSettings != null
            && mapManager.TryGetNearestDroppedLoot(
                    this,
                    out DroppedLoot foodLoot,
                    out _,
                    out MapManager.PathResult lootPath,
                    ResourceType.Food,
                    false)
            && lootPath != null
            && lootPath.Length < nearestPathLength)
        {
            nearestSource = FoodSourceType.DroppedLoot;
            nearestPathLength = lootPath.Length;
            nearestPath = lootPath;
            nearestLoot = foodLoot;
        }

        ResourceObject foodResource = null;
        MapManager.PathResult foodResourcePath = null;
        if (jobController != null
            && jobController.TrySelectEmergencyFoodResource(
                mapManager,
                out foodResource,
                out foodResourcePath))
        {
            if (foodResourcePath != null
                && foodResourcePath.Length < nearestPathLength)
            {
                nearestSource = FoodSourceType.ResourceObject;
                nearestPathLength = foodResourcePath.Length;
                nearestPath = foodResourcePath;
                nearestResource = foodResource;
            }
            else
            {
                mapManager.ReleaseResourceReservation(foodResource, this);
            }
        }

        switch (nearestSource)
        {
            case FoodSourceType.Home:
                selectedFoodSourcePath = nearestPath;
                foodSeekingStage = FoodSeekingStage.TravelToHome;
                SetCurrentBehaviorDescription("Going home to get food");
                return;
            case FoodSourceType.CommunityStorage:
                if (BeginSelectedFoodStorageTrip(nearestStorage, nearestPath))
                {
                    selectedFoodSourcePath = null;
                    foodSeekingStage = FoodSeekingStage.CheckInventory;
                    return;
                }

                break;
            case FoodSourceType.DroppedLoot:
                selectedFoodLoot = nearestLoot;
                selectedFoodSourcePath = nearestPath;
                foodSeekingStage = FoodSeekingStage.TravelToDroppedFood;
                SetCurrentBehaviorDescription("Going to pick up dropped food");
                return;
            case FoodSourceType.ResourceObject:
                if (jobController != null
                    && jobController.BeginEmergencyFoodForaging(
                        nearestResource,
                        nearestPath))
                {
                    foodSeekingStage = FoodSeekingStage.Foraging;
                    SetFoodSeekingBehavior(VillagerBehaviorMode.Foraging);
                    return;
                }

                mapManager.ReleaseResourceReservation(nearestResource, this);
                break;
        }

        StopMoving();
        selectedFoodSourcePath = null;
        nextFoodSourceSearchTime = Time.time + settings.foodResourceSearchRetrySeconds;
        foodSeekingStage = FoodSeekingStage.SelectNearestSource;
        SetCurrentBehaviorDescription(GetFoodSeekingDescription());
    }

    private bool BeginSelectedFoodStorageTrip(
        CommunityStorage storage,
        MapManager.PathResult path)
    {
        if (storage == null
            || !storage.isActiveAndEnabled
            || path == null
            || storageTripPurpose != StorageTripPurpose.None
            || Time.time < nextCommunityStorageAttemptTime)
        {
            return false;
        }

        float targetHunger = isEmergencyFoodSeeking
            ? settings.resumeTaskHungerThreshold
            : settings.boredFoodSeekingHungerThreshold;
        int requestedAmount = Mathf.Max(
            1,
            Mathf.CeilToInt((Hunger - targetHunger) / settings.hungerRestoredPerFoodUnit));
        storageTripTarget = storage;
        storageTripPath = path;
        storageTripResourceType = ResourceType.Food;
        storageTripRequestedAmount = Mathf.Min(
            requestedAmount,
            storage.GetAmount(ResourceType.Food));
        if (storageTripRequestedAmount <= 0)
        {
            storageTripTarget = null;
            storageTripPath = null;
            return false;
        }

        BeginStorageTrip(StorageTripPurpose.Food);
        return true;
    }

    private void UpdateHomeFoodSeeking()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || HomeHousePlot == null)
        {
            StopMoving();
            foodSeekingStage = FoodSeekingStage.SelectNearestSource;
            return;
        }

        Vector3 homeEntrance = mapManager.GetHouseEntrancePosition(HomeHousePlot);
        bool reachedHome = MoveToPosition(homeEntrance, 0.1f, selectedFoodSourcePath);
        selectedFoodSourcePath = null;
        if (!reachedHome)
        {
            return;
        }

        if (TryConsumeHouseStoredFood())
        {
            if (ShouldFinishFoodSeeking())
            {
                FinishFoodSeeking();
                return;
            }

            foodSeekingStage = FoodSeekingStage.CheckInventory;
        }
        else
        {
            foodSeekingStage = FoodSeekingStage.SelectNearestSource;
        }

        SetCurrentBehaviorDescription(GetFoodSeekingDescription());
    }

    private void UpdateDroppedFoodSeeking()
    {
        DroppedLootSettings lootSettings = GameData.Instance.droppedLootSettings;
        if (selectedFoodLoot == null
            || !selectedFoodLoot.IsAvailable
            || lootSettings == null)
        {
            StopMoving();
            selectedFoodLoot = null;
            selectedFoodSourcePath = null;
            foodSeekingStage = FoodSeekingStage.SelectNearestSource;
            return;
        }

        bool reachedLoot = MoveToPosition(
            selectedFoodLoot.transform.position,
            lootSettings.pickupDistance,
            selectedFoodSourcePath);
        selectedFoodSourcePath = null;
        if (!reachedLoot)
        {
            return;
        }

        StopMoving();
        if (selectedFoodLoot.TryCollect(this))
        {
            foodSeekingStage = FoodSeekingStage.CheckInventory;
        }
        else
        {
            foodSeekingStage = FoodSeekingStage.SelectNearestSource;
        }

        selectedFoodLoot = null;
        SetCurrentBehaviorDescription(GetFoodSeekingDescription());
    }

    private bool BeginCommunityStorageWithdrawal(
        ResourceType resourceType,
        int requestedAmount,
        StorageTripPurpose purpose)
    {
        if (requestedAmount <= 0
            || purpose == StorageTripPurpose.None
            || Time.time < nextCommunityStorageAttemptTime)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null
            || mapManager.GetCommunityStorageAmount(resourceType) <= 0
            || storageSelector == null)
        {
            return false;
        }

        return QueueStorageTargetSelection(
            mapManager,
            purpose,
            resourceType,
            default(VillagerItemType),
            succeeded =>
            {
                if (succeeded)
                {
                    storageTripResourceType = resourceType;
                    storageTripRequestedAmount = requestedAmount;
                    BeginStorageTrip(purpose);
                }
                else
                {
                    nextCommunityStorageAttemptTime =
                        Time.time + settings.communityStorageSearchRetrySeconds;
                }
            });
    }

    internal bool TryBeginCommunityStorageItemWithdrawal(VillagerItemType itemType)
    {
        if (!System.Enum.IsDefined(typeof(VillagerItemType), itemType)
            || Time.time < nextCommunityStorageAttemptTime
            || storageTripPurpose != StorageTripPurpose.None
            || storageSelector == null)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        return mapManager != null
            && QueueStorageTargetSelection(
                mapManager,
                StorageTripPurpose.JobItem,
                ResourceType.Food,
                itemType,
                succeeded =>
                {
                    if (succeeded)
                    {
                        storageTripItemType = itemType;
                        storageTripRequestedAmount = 1;
                        BeginStorageTrip(StorageTripPurpose.JobItem);
                    }
                    else
                    {
                        nextCommunityStorageAttemptTime =
                            Time.time + settings.communityStorageSearchRetrySeconds;
                    }
                });
    }

    internal bool HasReachableCommunityStorageItem(VillagerItemType itemType)
    {
        MapManager mapManager = MapManager.Instance;
        return System.Enum.IsDefined(typeof(VillagerItemType), itemType)
            && mapManager != null
            && mapManager.GetCommunityStorageItemAmount(itemType) > 0;
    }

    private void UpdateCommunityStorageTrip()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            FinishCommunityStorageTrip(false);
            return;
        }

        if (!IsStorageTripTargetAvailable())
        {
            if (storageTripPurpose == StorageTripPurpose.Food
                || !TrySelectStorageTripTarget(mapManager))
            {
                FinishCommunityStorageTrip(storageTripMadeProgress);
                return;
            }
        }

        if (storageTripTarget == null)
        {
            return;
        }

        if (!mapManager.TryGetCommunityStorageEntrancePosition(
                storageTripTarget,
                out Vector3 entrancePosition))
        {
            Debug.LogError("Villager's selected community storage has no valid entrance.", this);
            FinishCommunityStorageTrip(false);
            return;
        }

        if (HasFailedPathRequestForAction
            && Vector2.Distance(transform.position, entrancePosition) > 0.1f)
        {
            FinishCommunityStorageTrip(false);
            return;
        }

        if (Vector2.Distance(transform.position, entrancePosition) > 0.1f)
        {
            MoveToPosition(entrancePosition, 0.1f, storageTripPath);
            storageTripPath = null;
            return;
        }

        StopMoving();
        StorageTripPurpose completedPurpose = storageTripPurpose;
        if (completedPurpose == StorageTripPurpose.Deposit)
        {
            for (int index = resourceInventory.Count - 1; index >= 0; index--)
            {
                VillagerResourceEntry entry = resourceInventory[index];
                bool hadPriorDepositProgress = storageTripMadeProgress;
                if (entry != null
                    && mapManager.TryDepositCommunityStorage(
                        storageTripTarget,
                        entry.resourceType,
                        entry.amount,
                        out int depositedAmount))
                {
                    storageTripMadeProgress = true;
                    if (!TryRemoveResourceInventory(entry.resourceType, depositedAmount))
                    {
                        Debug.LogError(
                            "Could not remove deposited resources from the villager's inventory.",
                            this);
                        mapManager.TryWithdrawCommunityStorage(
                            storageTripTarget,
                            entry.resourceType,
                            depositedAmount,
                            out _);
                        storageTripMadeProgress = hadPriorDepositProgress;
                    }
                }
            }

            for (int index = inventory.Count - 1; index >= 0; index--)
            {
                VillagerInventoryEntry entry = inventory[index];
                if (entry == null)
                {
                    continue;
                }

                int equippedAmount = equippedItem == entry.itemType ? 1 : 0;
                int depositableAmount = Mathf.Max(0, entry.amount - equippedAmount);
                int amountToDeposit = Mathf.Min(
                    depositableAmount,
                    storageTripTarget.RemainingCapacity);
                if (amountToDeposit <= 0
                    || !mapManager.TryDepositCommunityStorageItem(
                        storageTripTarget,
                        entry.itemType,
                        amountToDeposit))
                {
                    continue;
                }

                if (!TryRemoveInventoryItem(entry.itemType, amountToDeposit))
                {
                    Debug.LogError(
                        "Could not remove a deposited item from the villager's inventory.",
                        this);
                    if (!mapManager.TryWithdrawCommunityStorageItem(
                            storageTripTarget,
                            entry.itemType,
                            amountToDeposit,
                            out int restoredAmount)
                        || restoredAmount != amountToDeposit)
                    {
                        Debug.LogError(
                            "Could not restore a community-stored item after inventory transfer failed.",
                            storageTripTarget);
                    }

                    continue;
                }

                storageTripMadeProgress = true;
            }

            if (!HasCommunityStorageDepositInventory())
            {
                FinishCommunityStorageTrip(true);
                return;
            }

            storageTripTarget = null;
            if (!TrySelectStorageTripTarget(mapManager))
            {
                FinishCommunityStorageTrip(false);
            }
            else
            {
                SetCurrentBehaviorDescription(GetStorageTripDescription());
            }

            return;
        }

        if (completedPurpose == StorageTripPurpose.JobItem)
        {
            if (mapManager.TryWithdrawCommunityStorageItem(
                    storageTripTarget,
                    storageTripItemType,
                    storageTripRequestedAmount,
                    out int withdrawnItemAmount))
            {
                if (!AddInventoryItem(storageTripItemType, withdrawnItemAmount))
                {
                    Debug.LogError(
                        "Could not add a community-stored item to the villager's inventory.",
                        this);
                    if (!mapManager.TryDepositCommunityStorageItem(
                            storageTripTarget,
                            storageTripItemType,
                            withdrawnItemAmount))
                    {
                        Debug.LogError(
                            "Could not restore a community-stored item after inventory transfer failed.",
                            storageTripTarget);
                    }
                    FinishCommunityStorageTrip(storageTripMadeProgress);
                    return;
                }

                storageTripMadeProgress = true;
                FinishCommunityStorageTrip(true);
                return;
            }

            storageTripTarget = null;
            if (TrySelectStorageTripTarget(mapManager))
            {
                return;
            }

            FinishCommunityStorageTrip(storageTripMadeProgress);
            return;
        }

        if (mapManager.TryWithdrawCommunityStorage(
                storageTripTarget,
                storageTripResourceType,
                storageTripRequestedAmount,
                out int withdrawnAmount))
        {
            if (!AddResourceInventory(storageTripResourceType, withdrawnAmount))
            {
                Debug.LogError(
                    "Could not add withdrawn resources to the villager's inventory.",
                    this);
                mapManager.TryDepositCommunityStorage(
                    storageTripTarget,
                    storageTripResourceType,
                    withdrawnAmount,
                    out _);
                FinishCommunityStorageTrip(storageTripMadeProgress);
                return;
            }

            storageTripMadeProgress = true;
            storageTripRequestedAmount -= withdrawnAmount;
            if (completedPurpose == StorageTripPurpose.Food)
            {
                foodSeekingStage = FoodSeekingStage.CheckInventory;
                SetFoodSeekingBehavior(VillagerBehaviorMode.LookingForFood);
            }
            else if (completedPurpose == StorageTripPurpose.JobInputs && jobController != null)
            {
                jobController.OnJobInputsWithdrawn(storageTripResourceType, withdrawnAmount);
            }

            if (storageTripRequestedAmount > 0)
            {
                if (completedPurpose == StorageTripPurpose.Food)
                {
                    FinishCommunityStorageTrip(storageTripMadeProgress);
                    return;
                }

                storageTripTarget = null;
                if (TrySelectStorageTripTarget(mapManager))
                {
                    return;
                }
            }

            FinishCommunityStorageTrip(storageTripMadeProgress);
            return;
        }

        storageTripTarget = null;
        if (completedPurpose == StorageTripPurpose.Food)
        {
            FinishCommunityStorageTrip(storageTripMadeProgress);
            return;
        }

        if (TrySelectStorageTripTarget(mapManager))
        {
            return;
        }

        FinishCommunityStorageTrip(storageTripMadeProgress);
    }

    private bool IsStorageTripTargetAvailable()
    {
        if (storageTripTarget == null || !storageTripTarget.isActiveAndEnabled)
        {
            return false;
        }

        if (storageTripPurpose == StorageTripPurpose.Deposit)
        {
            return storageTripTarget.GetDepositAmount(resourceInventory) > 0
                || (storageTripTarget.RemainingCapacity > 0
                    && GetCommunityStorageItemDepositCount() > 0);
        }

        return storageTripPurpose == StorageTripPurpose.JobItem
            ? storageTripTarget.GetItemAmount(storageTripItemType) > 0
            : storageTripTarget.GetAmount(storageTripResourceType) > 0;
    }

    private bool TrySelectStorageTripTarget(MapManager mapManager)
    {
        if (mapManager == null || storageSelector == null)
        {
            return false;
        }

        return QueueStorageTargetSelection(
            mapManager,
            storageTripPurpose,
            storageTripResourceType,
            storageTripItemType,
            succeeded =>
            {
                if (!succeeded)
                {
                    FinishCommunityStorageTrip(storageTripMadeProgress);
                }
            });
    }

    private bool QueueStorageTargetSelection(
        MapManager mapManager,
        StorageTripPurpose purpose,
        ResourceType resourceType,
        VillagerItemType itemType,
        System.Action<bool> completed)
    {
        if (mapManager == null
            || purpose == StorageTripPurpose.None
            || storageSelector == null)
        {
            return false;
        }

        if (isStorageTargetSelectionPending)
        {
            return pendingStorageTargetPurpose == purpose;
        }

        bool isActiveTrip = storageTripPurpose != StorageTripPurpose.None;
        isStorageTargetSelectionPending = true;
        pendingStorageTargetPurpose = purpose;
        pendingStorageSelectionForActiveTrip = isActiveTrip;
        SetPathfindingDecisionWaiting(true);
        if (!mapManager.EnqueuePathfindingRequest(
                this,
                "storage-target",
                () =>
                {
                    isStorageTargetSelectionPending = false;
                    if (!isActiveAndEnabled)
                    {
                        return;
                    }

                    SetPathfindingDecisionWaiting(false);
                    bool stillExpectedTrip = pendingStorageSelectionForActiveTrip
                        ? storageTripPurpose == purpose
                        : storageTripPurpose == StorageTripPurpose.None;
                    pendingStorageSelectionForActiveTrip = false;
                    if (!stillExpectedTrip)
                    {
                        return;
                    }

                    bool foundStorage;
                    if (purpose == StorageTripPurpose.Deposit)
                    {
                        foundStorage = storageSelector.TrySelectStorageForDeposit(
                            resourceInventory,
                            inventory,
                            equippedItem,
                            out storageTripTarget,
                            out storageTripPath);
                        if (!foundStorage)
                        {
                            foundStorage = mapManager.TryCreateCommunityStorage(
                                this,
                                communityStorageSettings.dimensions,
                                out storageTripTarget);
                            storageTripPath = null;
                        }
                    }
                    else if (purpose == StorageTripPurpose.JobItem)
                    {
                        foundStorage = storageSelector.TrySelectStorageForItemWithdrawal(
                            itemType,
                            out storageTripTarget,
                            out storageTripPath);
                    }
                    else
                    {
                        foundStorage = storageSelector.TrySelectStorageForWithdrawal(
                            resourceType,
                            out storageTripTarget,
                            out storageTripPath);
                    }

                    if (!foundStorage)
                    {
                        storageTripTarget = null;
                        storageTripPath = null;
                    }

                    if (completed != null)
                    {
                        completed(foundStorage);
                    }
                }))
        {
            isStorageTargetSelectionPending = false;
            pendingStorageSelectionForActiveTrip = false;
            SetPathfindingDecisionWaiting(false);
            return false;
        }

        return true;
    }

    private void BeginStorageTrip(StorageTripPurpose purpose)
    {
        ClearNoWorkBehavior();
        storageTripPurpose = purpose;
        storageTripMadeProgress = false;
        EnterBehavior(VillagerBehaviorMode.LoadingToStorage, settings.idleBehaviorDuration);
        SetCurrentBehaviorDescription(GetStorageTripDescription());
    }

    private void FinishCommunityStorageTrip(bool succeeded)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.CancelPathfindingRequest(this, "storage-target");
        }

        if (isStorageTargetSelectionPending)
        {
            isStorageTargetSelectionPending = false;
            pendingStorageSelectionForActiveTrip = false;
            SetPathfindingDecisionWaiting(false);
        }

        StorageTripPurpose completedPurpose = storageTripPurpose;
        storageTripPurpose = StorageTripPurpose.None;
        storageTripTarget = null;
        storageTripPath = null;
        storageTripRequestedAmount = 0;
        storageTripMadeProgress = false;
        if (!succeeded)
        {
            nextCommunityStorageAttemptTime =
                Time.time + settings.communityStorageSearchRetrySeconds;
        }

        if (completedPurpose == StorageTripPurpose.Food)
        {
            if (!succeeded)
            {
                foodSeekingStage = FoodSeekingStage.SelectNearestSource;
                SetFoodSeekingBehavior(VillagerBehaviorMode.LookingForFood);
            }

            return;
        }

        if (completedPurpose == StorageTripPurpose.HouseMaterials)
        {
            EnterBehavior(VillagerBehaviorMode.Work, settings.idleBehaviorDuration);
            return;
        }

        if (completedPurpose == StorageTripPurpose.WorkplaceMaterials
            || completedPurpose == StorageTripPurpose.JobInputs
            || completedPurpose == StorageTripPurpose.JobItem)
        {
            EnterBehavior(VillagerBehaviorMode.Work, settings.idleBehaviorDuration);
            return;
        }

        if (completedPurpose == StorageTripPurpose.Deposit)
        {
            EnterBehavior(VillagerBehaviorMode.Idle, settings.idleBehaviorDuration);
        }
    }

    private bool ShouldFinishFoodSeeking()
    {
        return isEmergencyFoodSeeking
            ? Hunger < settings.resumeTaskHungerThreshold
            : Hunger <= settings.boredFoodSeekingHungerThreshold;
    }

    private bool TryRemoveResourceInventory(ResourceType resourceType, int amount)
    {
        for (int index = 0; index < resourceInventory.Count; index++)
        {
            VillagerResourceEntry entry = resourceInventory[index];
            if (entry.resourceType != resourceType || entry.amount < amount)
            {
                continue;
            }

            entry.amount -= amount;
            if (entry.amount == 0)
            {
                resourceInventory.RemoveAt(index);
            }

            return true;
        }

        return false;
    }

    private void SetFoodSeekingBehavior(VillagerBehaviorMode mode)
    {
        EnterBehavior(mode, settings.idleBehaviorDuration);
        SetCurrentBehaviorDescription(GetFoodSeekingDescription());
    }

    private void FinishFoodSeeking()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.CancelPathfindingRequest(this, "food-source-target");
        }

        if (isFoodSourceSearchPending)
        {
            isFoodSourceSearchPending = false;
            SetPathfindingDecisionWaiting(false);
        }

        selectedFoodLoot = null;
        selectedFoodSourcePath = null;
        jobController.ReleaseForagingResource();
        isSeekingFood = false;
        isEmergencyFoodSeeking = false;
        StopMoving();
        currentBehavior = behaviorBeforeFoodSeeking;
        if (currentBehavior == null)
        {
            currentBehavior = new VillagerBehaviorStage
            {
                mode = VillagerBehaviorMode.Idle,
                duration = settings.idleBehaviorDuration,
                isPrimary = true
            };
        }

        behaviorTimer = behaviorTimerBeforeFoodSeeking;
        SetCurrentBehaviorDescription(
            behaviorBeforeFoodSeeking != null
                && !string.IsNullOrWhiteSpace(behaviorDescriptionBeforeFoodSeeking)
                ? behaviorDescriptionBeforeFoodSeeking
                : GetBehaviorModeDescription(currentBehavior.mode));
        behaviorBeforeFoodSeeking = null;
        behaviorDescriptionBeforeFoodSeeking = null;
    }

    private bool HasPreferredDroppedLootNearby()
    {
        return brain != null && brain.HasPreferredLootTarget;
    }

    private void UpdateFindingRoad()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            if (!loggedMissingMapManager)
            {
                Debug.LogError("Villager housing requires an active MapManager.", this);
                loggedMissingMapManager = true;
            }

            StopMoving();
            return;
        }

        loggedMissingMapManager = false;
        if (isWaitingForRoadReaction)
        {
            roadReactionTimer = Mathf.Max(0f, roadReactionTimer - Time.deltaTime);
            if (roadReactionTimer > 0f)
            {
                return;
            }

            isWaitingForRoadReaction = false;
            hasRoadTarget = false;
            roadTargetPath = null;
        }

        if (hasRoadTarget && HasFailedPathRequest)
        {
            hasRoadTarget = false;
            roadTargetPath = null;
            StopMoving();
            RegisterHousingSearchFailure();
            if (isWaitingForRoadChange)
            {
                return;
            }
        }

        bool foundRoad = hasRoadTarget;
        float roadDistance = hasRoadTarget
            ? Vector2.Distance(transform.position, roadTargetPosition)
            : float.PositiveInfinity;
        if (!hasRoadTarget)
        {
            if (!isRoadSearchPending)
            {
                isRoadSearchPending = true;
                SetPathfindingDecisionWaiting(true);
                mapManager.EnqueuePathfindingRequest(
                    this,
                    "road-target",
                    () =>
                    {
                        isRoadSearchPending = false;
                        if (!isActiveAndEnabled)
                        {
                            return;
                        }

                        SetPathfindingDecisionWaiting(false);
                        if (HousingState != VillagerHousingState.FindingRoad)
                        {
                            return;
                        }

                        hasRoadTarget = mapManager.TryGetClosestReachableRoadPoint(
                            transform.position,
                            PrioritizeRoadPaths,
                            out roadTargetPosition,
                            out _,
                            out roadTargetPath);
                        if (!hasRoadTarget)
                        {
                            roadTargetPath = null;
                            RegisterHousingSearchFailure();
                        }
                    });
            }

            SetMovementSpeed(DefaultMovementSpeed);
            MoveAround();
            return;
        }

        if (foundRoad && roadDistance <= settings.roadDetectionDistance)
        {
            if (!isWaitingToClaimPlot)
            {
                isWaitingToClaimPlot = true;
                plotReactionTimer = GetReactionTime();
                IsLookingForStreet = false;
            }

            if (plotReactionTimer > 0f)
            {
                plotReactionTimer = Mathf.Max(0f, plotReactionTimer - Time.deltaTime);
                StopMoving();
                return;
            }

            isWaitingToClaimPlot = false;
            IsLookingForStreet = false;
            StopMoving();
            nextHousingSearchAttemptTime = 0f;
            HousingState = VillagerHousingState.ClaimingHousePlot;
            EnterBehavior(VillagerBehaviorMode.Work, settings.idleBehaviorDuration);
            return;
        }

        isWaitingToClaimPlot = false;
        IsLookingForStreet = true;
        if (foundRoad)
        {
            isInMovementPhase = false;
            SetMovementSpeed(Vector2.Distance(transform.position, roadTargetPosition) <= settings.roadSearchDistance
                ? DefaultMovementSpeed
                : settings.runningSpeed);
            MoveToPrecomputedPath(roadTargetPath);
            return;
        }

        hasRoadTarget = false;
        roadTargetPath = null;
        RegisterHousingSearchFailure();
        if (isWaitingForRoadChange)
        {
            return;
        }

        SetMovementSpeed(settings.runningSpeed);
        MoveAround();
    }

    private void UpdateClaimingHousePlot()
    {
        StopMoving();
        Player player = Player.Instance;
        MapManager mapManager = MapManager.Instance;
        if (player == null || mapManager == null)
        {
            if (!loggedMissingPlayer)
            {
                Debug.LogError("Villager house claiming requires active Player and MapManager components.", this);
                loggedMissingPlayer = true;
            }

            return;
        }

        loggedMissingPlayer = false;
        if (!player.HasClaimedSpacePrefab)
        {
            return;
        }

        if (Time.time < nextHousingSearchAttemptTime)
        {
            return;
        }

        if (!mapManager.TryClaimHousePlot(this, houseSettings.defaultHouseDimensions, out housePlot))
        {
            RegisterHousingSearchFailure();
            return;
        }

        housingSearchAttempts = 0;
        nextHousingSearchAttemptTime = 0f;
        claimedSpaceObject = player.PlaceClaimedSpace(housePlot);
        if (claimedSpaceObject == null)
        {
            mapManager.ReleaseHousePlot(this);
            housePlot = null;
            RegisterHousingSearchFailure();
            return;
        }

        houseVisual = claimedSpaceObject.GetComponent<HouseVisual>();
        if (houseVisual == null)
        {
            houseVisual = claimedSpaceObject.AddComponent<HouseVisual>();
        }

        HousingState = VillagerHousingState.GatheringHouseResources;
        EnterBehavior(VillagerBehaviorMode.Work, settings.idleBehaviorDuration);
    }

    private void UpdateGatheringHouseResources()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            StopMoving();
            return;
        }

        if (HasHouseResources())
        {
            ReleaseGatheringResource(mapManager);
            HousingState = VillagerHousingState.DeliveringHouseResources;
            EnterBehavior(VillagerBehaviorMode.Work, settings.idleBehaviorDuration);
            return;
        }

        ResourceCost missingCost = FindMissingHouseCost();
        if (missingCost == null)
        {
            StopMoving();
            return;
        }

        int missingAmount =
            missingCost.amount - GetResourceInventoryAmount(missingCost.resourceType);
        if (BeginCommunityStorageWithdrawal(
            missingCost.resourceType,
            missingAmount,
            StorageTripPurpose.HouseMaterials))
        {
            return;
        }

        bool hasAxe = CanUseEquippedToolForResource(missingCost.resourceType);
        if (gatheringResource == null
            || !gatheringResource.CanGather(missingCost.resourceType, hasAxe))
        {
            ReleaseGatheringResource(mapManager);
            if (!TryGetClosestReachableGatheringResource(
                    mapManager,
                    missingCost.resourceType,
                    hasAxe))
            {
                StopMoving();
                return;
            }

            isWaitingToApproachResource = true;
            resourceReactionTimer = GetReactionTime();
        }

        if (isWaitingToApproachResource)
        {
            resourceReactionTimer = Mathf.Max(0f, resourceReactionTimer - Time.deltaTime);
            if (resourceReactionTimer > 0f)
            {
                StopMoving();
                return;
            }

            isWaitingToApproachResource = false;
        }

        if (gatheringPath == null)
        {
            ReleaseGatheringResource(mapManager);
            nextGatheringResourceSearchTime =
                Time.time + settings.resourceSearchRetrySeconds;
            StopMoving();
            return;
        }

        Vector3 interactionPosition = gatheringPath.Destination;
        float interactionDistance = gatheringPath.ArrivalDistance;
        float distance = Vector2.Distance(transform.position, interactionPosition);
        if (distance > interactionDistance)
        {
            gatheringTimer = 0f;
            MoveToPrecomputedPath(gatheringPath);
            return;
        }

        StopMoving();
        gatheringTimer -= Time.deltaTime;
        if (gatheringTimer > 0f)
        {
            return;
        }

        PlayArmMotion(
            settings.handHitPositions.GetPositions(Person.isMale),
            settings.handMotionDurationSeconds);

        gatheringResource.PlayShake(
            missingCost.resourceType,
            hasAxe,
            resourceSettings.shakeDurationSeconds,
            resourceSettings.shakeMagnitude,
            resourceSettings.shakeFrequency);

        if (mapManager.TryGatherResource(
                this,
                gatheringResource,
                missingCost.resourceType,
                1,
                hasAxe,
                out int gatheredAmount))
        {
            if (!AddResourceInventory(missingCost.resourceType, gatheredAmount))
            {
                Debug.LogError(
                    "Could not add gathered " + missingCost.resourceType + " to the villager's inventory.",
                    this);
            }
        }
        else
        {
            ReleaseGatheringResource(mapManager);
        }

        gatheringTimer = settings.gatheringPauseDurationSeconds;
    }

    private void UpdateDeliveringHouseResources()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || housePlot == null)
        {
            StopMoving();
            return;
        }

        Vector3 workPosition = GetHouseWorkPosition(mapManager);
        if (Vector2.Distance(transform.position, workPosition) > 0.1f)
        {
            MoveTo(workPosition, 0.1f);
            return;
        }

        StopMoving();
        if (!TryRemoveHouseCosts())
        {
            Debug.LogError("Villager reached the house plot without carrying its required materials.", this);
            HousingState = VillagerHousingState.GatheringHouseResources;
            return;
        }

        housePlot.storedMaterials = CopyHouseCosts();
        selectedHouseDefinition =
            houseDefinitions[UnityEngine.Random.Range(0, houseDefinitions.Length)];
        float visualWidth = GetHouseVisualWidth(mapManager);
        houseVisual.ShowConstructionStage(
            houseBuildStageOneSprites,
            houseBuildStageOneColors,
            visualWidth,
            selectedHouseDefinition.visualOffset,
            selectedHouseDefinition.sortingAnchorOffset,
            false);
        HouseConstructionSite constructionSite =
            mapManager.GetOrCreateHouseConstructionSite(claimedSpaceObject);
        if (constructionSite == null
            || !constructionSite.BeginWorkStep(
                this,
                housePlot,
                GetHouseWorkPosition(mapManager),
                houseSettings.firstConstructionDurationSeconds))
        {
            Debug.LogError("Could not start the house construction site.", claimedSpaceObject);
            return;
        }

        HousingState = VillagerHousingState.BuildingHouseStageOne;
        constructionTimer = 0f;
        hammeringTimer = 0f;
        mapManager.NotifyHouseConstructionStarted(this);
        EnterBehavior(
            VillagerBehaviorMode.WorkingOnHome,
            houseSettings.firstConstructionDurationSeconds);
    }

    private void UpdateBuildingHouseStageOne()
    {
        if (!UpdateHouseConstruction(houseSettings.firstConstructionDurationSeconds))
        {
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || housePlot == null)
        {
            return;
        }

        HouseConstructionSite constructionSite =
            claimedSpaceObject != null
                ? mapManager.GetOrCreateHouseConstructionSite(claimedSpaceObject)
                : null;
        if (constructionSite != null)
        {
            constructionSite.EndWorkStep();
        }

        houseVisual.ShowConstructionStage(
            houseBuildStageTwoSprites,
            houseBuildStageTwoColors,
            GetHouseVisualWidth(mapManager),
            selectedHouseDefinition.visualOffset,
            selectedHouseDefinition.sortingAnchorOffset,
            true);
        HousingState = VillagerHousingState.HouseConstructionBreak;
        constructionTimer = 0f;
        hammeringTimer = 0f;
        EnterBehavior(
            VillagerBehaviorMode.WorkingOnHome,
            houseSettings.constructionBreakDurationSeconds);
    }

    private void UpdateHouseConstructionBreak()
    {
        StopMoving();
        constructionTimer += Time.deltaTime;
        if (constructionTimer < houseSettings.constructionBreakDurationSeconds)
        {
            return;
        }

        HousingState = VillagerHousingState.BuildingHouseStageTwo;
        constructionTimer = 0f;
        hammeringTimer = 0f;
        MapManager mapManager = MapManager.Instance;
        HouseConstructionSite constructionSite =
            mapManager != null && claimedSpaceObject != null
                ? mapManager.GetOrCreateHouseConstructionSite(claimedSpaceObject)
                : null;
        if (constructionSite == null
            || !constructionSite.BeginWorkStep(
                this,
                housePlot,
                GetHouseWorkPosition(mapManager),
                houseSettings.secondConstructionDurationSeconds))
        {
            Debug.LogError("Could not resume the house construction site for stage two.", this);
        }

        EnterBehavior(
            VillagerBehaviorMode.WorkingOnHome,
            houseSettings.secondConstructionDurationSeconds);
    }

    private void UpdateBuildingHouseStageTwo()
    {
        if (!UpdateHouseConstruction(houseSettings.secondConstructionDurationSeconds))
        {
            return;
        }

        if (houseVisual == null || selectedHouseDefinition == null || housePlot == null)
        {
            Debug.LogError("Cannot finish house construction because its visual or definition is missing.", this);
            return;
        }

        MapManager mapManager = MapManager.Instance;
        float visualWidth = mapManager != null
            ? GetHouseVisualWidth(mapManager)
            : housePlot.dimensions.x * selectedHouseDefinition.visualScale;
        if (claimedSpaceObject != null)
        {
            HouseConstructionSite constructionSite =
                claimedSpaceObject.GetComponent<HouseConstructionSite>();
            if (constructionSite != null)
            {
                constructionSite.Complete();
            }
        }

        houseVisual.ShowFinishedHouse(selectedHouseDefinition, visualWidth);
        HousingState = VillagerHousingState.Housed;
        if (mapManager != null)
        {
            mapManager.RegisterCompletedHouse(this, claimedSpaceObject);
        }

        EnterBehavior(VillagerBehaviorMode.Idle, settings.idleBehaviorDuration);
        StopMoving();
    }

    private bool UpdateHouseConstruction(float duration)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || housePlot == null)
        {
            StopMoving();
            return false;
        }

        HouseConstructionSite constructionSite =
            claimedSpaceObject != null
                ? mapManager.GetOrCreateHouseConstructionSite(claimedSpaceObject)
                : null;
        if (constructionSite == null)
        {
            StopMoving();
            return false;
        }

        int hammeringWorkerCount = constructionSite.HammeringWorkerCount;
        constructionTimer = Mathf.Min(
            duration,
            constructionTimer + Time.deltaTime * hammeringWorkerCount);
        UpdateConstructionWorkCycle(
            constructionSite,
            duration,
            hammeringWorkerCount);

        return constructionTimer >= duration && isConstructionWorkComplete;
    }

    internal void BeginConstructionWorkCycle(
        HouseConstructionSite site,
        HousePlotRecord plot,
        float durationSeconds)
    {
        if (site == null
            || plot == null
            || durationSeconds <= 0f
            || float.IsNaN(durationSeconds)
            || float.IsInfinity(durationSeconds))
        {
            Debug.LogError("Cannot begin a construction work cycle without valid site data.", this);
            return;
        }

        constructionWorkSite = site;
        constructionWorkPlot = plot;
        constructionWorkCurrentSide = GetConstructionEntranceSide(plot);
        constructionWorkTargetSide = constructionWorkCurrentSide;
        constructionWorkQuarterIndex = 0;
        constructionWorkQuarterProgressSeconds = 0f;
        constructionWorkTargetCell = plot.entranceCell;
        isConstructionWorkCycleActive = true;
        isConstructionWorkMoving = false;
        isConstructionWorkReturning = false;
        isConstructionWorkComplete = false;
        isConstructionWorkHammering = true;
        hammeringTimer = 0f;
    }

    internal void EndConstructionWorkCycle(HouseConstructionSite site)
    {
        if (site == null || constructionWorkSite != site)
        {
            return;
        }

        isConstructionWorkHammering = false;
        isConstructionWorkCycleActive = false;
        isConstructionWorkMoving = false;
        isConstructionWorkReturning = false;
        isConstructionWorkComplete = false;
        constructionWorkSite = null;
        constructionWorkPlot = null;
        constructionWorkQuarterIndex = 0;
        constructionWorkQuarterProgressSeconds = 0f;
        hammeringTimer = 0f;
        if (handMotion != null)
        {
            handMotion.CancelArmHit();
        }

        StopMoving();
    }

    internal bool UpdateConstructionWorkCycle(
        HouseConstructionSite site,
        float durationSeconds,
        int hammeringWorkerCount)
    {
        if (site == null
            || !site.IsActive
            || !isConstructionWorkCycleActive
            || constructionWorkSite != site
            || constructionWorkPlot == null)
        {
            return false;
        }

        if (isConstructionWorkMoving)
        {
            isConstructionWorkHammering = false;
            if (!HasSettledMovement)
            {
                return false;
            }

            StopMoving();
            isConstructionWorkMoving = false;
            if (isConstructionWorkReturning)
            {
                isConstructionWorkReturning = false;
                isConstructionWorkComplete = true;
                constructionWorkCurrentSide = GetConstructionEntranceSide(constructionWorkPlot);
                isConstructionWorkHammering = false;
            }
            else
            {
                constructionWorkCurrentSide = constructionWorkTargetSide;
                isConstructionWorkHammering = true;
            }

            hammeringTimer = 0f;
        }

        if (!isConstructionWorkComplete)
        {
            isConstructionWorkHammering = true;
            if (hammeringWorkerCount > 0)
            {
                constructionWorkQuarterProgressSeconds +=
                    Time.deltaTime * hammeringWorkerCount;
            }

            if (constructionWorkQuarterProgressSeconds
                >= durationSeconds * 0.25f)
            {
                BeginNextConstructionWorkPosition();
                return false;
            }
        }

        if (isConstructionWorkHammering)
        {
            hammeringTimer -= Time.deltaTime;
            if (hammeringTimer <= 0f)
            {
                PlayHouseHammerMotion();
                hammeringTimer = houseSettings.hammerPauseDurationSeconds;
            }
        }

        return isConstructionWorkHammering;
    }

    private void BeginNextConstructionWorkPosition()
    {
        isConstructionWorkHammering = false;
        if (handMotion != null)
        {
            handMotion.CancelArmHit();
        }

        constructionWorkQuarterProgressSeconds = 0f;
        if (constructionWorkQuarterIndex >= 3)
        {
            constructionWorkQuarterIndex = 4;
            isConstructionWorkReturning = true;
            constructionWorkTargetSide = GetConstructionEntranceSide(constructionWorkPlot);
            constructionWorkTargetCell = constructionWorkPlot.entranceCell;
        }
        else
        {
            constructionWorkQuarterIndex++;
            constructionWorkTargetSide = (constructionWorkCurrentSide + 1) % 4;
            List<Vector2Int> sideCells = GetConstructionSideCells(
                constructionWorkPlot,
                constructionWorkTargetSide);
            if (sideCells.Count == 0)
            {
                Debug.LogError("Cannot choose a construction work position on an empty house side.", this);
                return;
            }

            constructionWorkTargetCell =
                sideCells[UnityEngine.Random.Range(0, sideCells.Count)];
        }

        List<Vector3> waypoints = CreateClockwiseConstructionRoute(
            constructionWorkPlot,
            constructionWorkCurrentSide,
            transform.position,
            constructionWorkTargetSide,
            constructionWorkTargetCell);
        isConstructionWorkMoving = true;
        MoveDirectlyAlongPath(waypoints);
    }

    private void BeginConstructionReturn(HousePlotRecord plot)
    {
        if (plot == null)
        {
            return;
        }

        constructionReturnPlot = plot;
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            Debug.LogError("Cannot return a construction helper without an active MapManager.", this);
            isConstructionWorkHammering = false;
            isConstructionWorkCycleActive = false;
            isConstructionWorkMoving = false;
            isConstructionWorkReturning = false;
            constructionWorkSite = null;
            constructionWorkPlot = null;
            constructionReturnPlot = null;
            StopMoving();
            return;
        }

        Vector3 returnPosition = mapManager.GetHouseEntrancePosition(plot);
        if (Vector2.Distance(transform.position, returnPosition) <= 0.1f)
        {
            StopMoving();
            constructionReturnPlot = null;
            isConstructionWorkHammering = false;
            isConstructionWorkCycleActive = false;
            isConstructionWorkMoving = false;
            isConstructionWorkReturning = false;
            isConstructionWorkComplete = false;
            constructionWorkSite = null;
            constructionWorkPlot = null;
            constructionWorkQuarterIndex = 0;
            constructionWorkQuarterProgressSeconds = 0f;
            return;
        }

        int currentSide = constructionWorkCurrentSide;
        int entranceSide = GetConstructionEntranceSide(plot);
        constructionWorkTargetSide = entranceSide;
        constructionWorkTargetCell = plot.entranceCell;
        isConstructionWorkMoving = true;
        isConstructionWorkReturning = true;
        if (handMotion != null)
        {
            handMotion.CancelArmHit();
        }

        List<Vector3> waypoints = CreateClockwiseConstructionRoute(
            plot,
            currentSide,
            transform.position,
            entranceSide,
            plot.entranceCell);
        isConstructionWorkHammering = false;
        isConstructionWorkCycleActive = false;
        isReturningFromConstruction = true;
        MoveDirectlyAlongPath(waypoints);
    }

    private void UpdateConstructionReturn()
    {
        if (!isReturningFromConstruction || !HasSettledMovement)
        {
            return;
        }

        StopMoving();
        isReturningFromConstruction = false;
        constructionReturnPlot = null;
        constructionWorkSite = null;
        constructionWorkPlot = null;
        constructionWorkQuarterIndex = 0;
        constructionWorkQuarterProgressSeconds = 0f;
        isConstructionWorkMoving = false;
        isConstructionWorkReturning = false;
        isConstructionWorkComplete = false;
    }

    private void CancelConstructionReturn()
    {
        if (!isReturningFromConstruction)
        {
            return;
        }

        isReturningFromConstruction = false;
        constructionReturnPlot = null;
        constructionWorkSite = null;
        constructionWorkPlot = null;
        isConstructionWorkMoving = false;
        isConstructionWorkReturning = false;
        isConstructionWorkComplete = false;
        StopMoving();
    }

    internal void CaptureConstructionWorkCycle(GameSaveVillager savedVillager)
    {
        HousePlotRecord plot = constructionWorkPlot ?? constructionReturnPlot;
        bool hasWorkState = isConstructionWorkCycleActive
            || isReturningFromConstruction
            || helpingConstructionSite != null;
        if (savedVillager == null || !hasWorkState || plot == null)
        {
            return;
        }

        savedVillager.hasConstructionWorkCycle = true;
        savedVillager.constructionWorkIsHelper =
            helpingConstructionSite != null || isReturningFromConstruction;
        savedVillager.constructionWorkHasStarted =
            isConstructionWorkCycleActive || isReturningFromConstruction;
        savedVillager.constructionWorkSide = constructionWorkCurrentSide;
        savedVillager.constructionWorkTargetSide = constructionWorkTargetSide;
        savedVillager.constructionWorkQuarterIndex = constructionWorkQuarterIndex;
        savedVillager.constructionWorkQuarterProgressSeconds =
            constructionWorkQuarterProgressSeconds;
        if (!isConstructionWorkCycleActive && !isReturningFromConstruction)
        {
            savedVillager.constructionWorkSide = GetConstructionEntranceSide(plot);
            savedVillager.constructionWorkTargetSide =
                savedVillager.constructionWorkSide;
            savedVillager.constructionWorkQuarterIndex = 0;
            savedVillager.constructionWorkQuarterProgressSeconds = 0f;
        }

        savedVillager.constructionWorkTargetCell = new GameSaveCell
        {
            x = !isConstructionWorkCycleActive && !isReturningFromConstruction
                ? plot.entranceCell.x
                : constructionWorkTargetCell.x,
            y = !isConstructionWorkCycleActive && !isReturningFromConstruction
                ? plot.entranceCell.y
                : constructionWorkTargetCell.y
        };
        savedVillager.constructionWorkIsMoving =
            isConstructionWorkCycleActive && isConstructionWorkMoving
                || isReturningFromConstruction;
        savedVillager.constructionWorkIsReturning =
            isConstructionWorkCycleActive && isConstructionWorkReturning
                || isReturningFromConstruction;
        savedVillager.constructionWorkIsComplete =
            isConstructionWorkCycleActive && isConstructionWorkComplete;
        savedVillager.constructionWorkPlotOrigin = new GameSaveCell
        {
            x = plot.originCell.x,
            y = plot.originCell.y
        };
        savedVillager.constructionWorkPlotDimensions = new GameSaveCell
        {
            x = plot.dimensions.x,
            y = plot.dimensions.y
        };
        savedVillager.constructionWorkPlotEntrance = new GameSaveCell
        {
            x = plot.entranceCell.x,
            y = plot.entranceCell.y
        };
        savedVillager.constructionWorkPlotCenter = new GameSavePosition
        {
            x = plot.center.x,
            y = plot.center.y,
            z = plot.center.z
        };
    }

    internal bool RestoreConstructionWorkCycle(GameSaveVillager savedVillager)
    {
        if (savedVillager == null
            || !savedVillager.hasConstructionWorkCycle
            || constructionWorkPlot == null
            || savedVillager.constructionWorkTargetCell == null
            || !TryParseConstructionWorkPlot(savedVillager, out HousePlotRecord savedPlot)
            || !AreConstructionPlotsEqual(constructionWorkPlot, savedPlot))
        {
            Debug.LogError("Cannot restore an incomplete construction work cycle.", this);
            return false;
        }

        constructionWorkCurrentSide = savedVillager.constructionWorkSide;
        constructionWorkTargetSide = savedVillager.constructionWorkTargetSide;
        constructionWorkQuarterIndex = savedVillager.constructionWorkQuarterIndex;
        constructionWorkQuarterProgressSeconds =
            savedVillager.constructionWorkQuarterProgressSeconds;
        constructionWorkTargetCell = new Vector2Int(
            savedVillager.constructionWorkTargetCell.x,
            savedVillager.constructionWorkTargetCell.y);
        isConstructionWorkMoving = savedVillager.constructionWorkIsMoving;
        isConstructionWorkReturning = savedVillager.constructionWorkIsReturning;
        isConstructionWorkComplete = savedVillager.constructionWorkIsComplete;
        isConstructionWorkHammering =
            !isConstructionWorkMoving && !isConstructionWorkComplete;
        if (isConstructionWorkMoving)
        {
            List<Vector3> waypoints = CreateClockwiseConstructionRoute(
                constructionWorkPlot,
                constructionWorkCurrentSide,
                transform.position,
                constructionWorkTargetSide,
                constructionWorkTargetCell);
            MoveDirectlyAlongPath(waypoints);
        }

        return true;
    }

    private static bool AreConstructionPlotsEqual(
        HousePlotRecord first,
        HousePlotRecord second)
    {
        return first != null
            && second != null
            && first.originCell == second.originCell
            && first.dimensions == second.dimensions
            && first.entranceCell == second.entranceCell;
    }

    internal bool RestoreSavedConstructionWorkCycle(
        GameSaveVillager savedVillager,
        MapManager mapManager)
    {
        if (savedVillager == null
            || !savedVillager.hasConstructionWorkCycle
            || !TryParseConstructionWorkPlot(savedVillager, out HousePlotRecord plot))
        {
            Debug.LogError("Cannot restore a saved construction work cycle without its plot.", this);
            return false;
        }

        constructionWorkPlot = plot;
        constructionWorkCurrentSide = savedVillager.constructionWorkSide;
        constructionWorkTargetSide = savedVillager.constructionWorkTargetSide;
        constructionWorkQuarterIndex = savedVillager.constructionWorkQuarterIndex;
        constructionWorkQuarterProgressSeconds =
            savedVillager.constructionWorkQuarterProgressSeconds;
        constructionWorkTargetCell = new Vector2Int(
            savedVillager.constructionWorkTargetCell.x,
            savedVillager.constructionWorkTargetCell.y);
        isConstructionWorkMoving = savedVillager.constructionWorkIsMoving;
        isConstructionWorkReturning = savedVillager.constructionWorkIsReturning;
        isConstructionWorkComplete = savedVillager.constructionWorkIsComplete;
        isConstructionWorkHammering =
            !isConstructionWorkMoving && !isConstructionWorkComplete;

        if (savedVillager.constructionWorkIsReturning)
        {
            isConstructionWorkCycleActive = false;
            BeginConstructionReturn(plot);
            return true;
        }

        if (!savedVillager.constructionWorkIsHelper)
        {
            return RestoreConstructionWorkCycle(savedVillager);
        }

        if (mapManager == null
            || !mapManager.TryGetActiveConstructionSiteForPlot(
                plot,
                out HouseConstructionSite site)
            || !site.TryJoin(this))
        {
            Debug.LogError("Could not reconnect a saved construction helper to its site.", this);
            return false;
        }

        helpingConstructionSite = site;
        constructionWorkSite = site;
        if (!savedVillager.constructionWorkHasStarted)
        {
            isConstructionWorkCycleActive = false;
            SetCurrentBehaviorDescription("Going to help build a house");
            return true;
        }

        BeginConstructionWorkCycle(site, plot, site.StageDurationSeconds);
        if (!RestoreConstructionWorkCycle(savedVillager))
        {
            site.Leave(this);
            helpingConstructionSite = null;
            return false;
        }

        return true;
    }

    private static bool TryParseConstructionWorkPlot(
        GameSaveVillager savedVillager,
        out HousePlotRecord plot)
    {
        plot = null;
        if (savedVillager == null
            || savedVillager.constructionWorkPlotOrigin == null
            || savedVillager.constructionWorkPlotDimensions == null
            || savedVillager.constructionWorkPlotEntrance == null
            || savedVillager.constructionWorkPlotCenter == null
            || savedVillager.constructionWorkPlotDimensions.x <= 0
            || savedVillager.constructionWorkPlotDimensions.y <= 0)
        {
            return false;
        }

        if (!TryParseSavePosition(savedVillager.constructionWorkPlotCenter, out Vector3 center))
        {
            return false;
        }

        plot = new HousePlotRecord
        {
            originCell = new Vector2Int(
                savedVillager.constructionWorkPlotOrigin.x,
                savedVillager.constructionWorkPlotOrigin.y),
            dimensions = new Vector2Int(
                savedVillager.constructionWorkPlotDimensions.x,
                savedVillager.constructionWorkPlotDimensions.y),
            entranceCell = new Vector2Int(
                savedVillager.constructionWorkPlotEntrance.x,
                savedVillager.constructionWorkPlotEntrance.y),
            center = center
        };
        return true;
    }

    private static int GetConstructionEntranceSide(HousePlotRecord plot)
    {
        Vector2Int cell = plot.entranceCell;
        int minimumX = plot.originCell.x;
        int maximumX = minimumX + plot.dimensions.x - 1;
        int minimumY = plot.originCell.y;
        int maximumY = minimumY + plot.dimensions.y - 1;

        if (cell.x >= minimumX && cell.x <= maximumX)
        {
            if (cell.y > maximumY)
            {
                return 0;
            }

            if (cell.y < minimumY)
            {
                return 2;
            }
        }

        if (cell.y >= minimumY && cell.y <= maximumY)
        {
            if (cell.x > maximumX)
            {
                return 1;
            }

            if (cell.x < minimumX)
            {
                return 3;
            }
        }

        if (cell.x < minimumX && cell.y < minimumY)
        {
            return 3;
        }

        if (cell.x < minimumX && cell.y > maximumY)
        {
            return 0;
        }

        if (cell.x > maximumX && cell.y > maximumY)
        {
            return 1;
        }

        return 2;
    }

    private static List<Vector2Int> GetConstructionSideCells(
        HousePlotRecord plot,
        int side)
    {
        List<Vector2Int> sideCells = new List<Vector2Int>();
        switch (side)
        {
            case 0:
                for (int x = plot.originCell.x; x < plot.originCell.x + plot.dimensions.x; x++)
                {
                    sideCells.Add(new Vector2Int(x, plot.originCell.y + plot.dimensions.y));
                }

                break;
            case 1:
                for (int y = plot.originCell.y + plot.dimensions.y - 1;
                    y >= plot.originCell.y;
                    y--)
                {
                    sideCells.Add(new Vector2Int(plot.originCell.x + plot.dimensions.x, y));
                }

                break;
            case 2:
                for (int x = plot.originCell.x + plot.dimensions.x - 1;
                    x >= plot.originCell.x;
                    x--)
                {
                    sideCells.Add(new Vector2Int(x, plot.originCell.y - 1));
                }

                break;
            case 3:
                for (int y = plot.originCell.y; y < plot.originCell.y + plot.dimensions.y; y++)
                {
                    sideCells.Add(new Vector2Int(plot.originCell.x - 1, y));
                }

                break;
        }

        return sideCells;
    }

    private static List<Vector3> CreateClockwiseConstructionRoute(
        HousePlotRecord plot,
        int startSide,
        Vector3 startPosition,
        int targetSide,
        Vector2Int targetCell)
    {
        List<Vector3> waypoints = new List<Vector3>();
        Vector2Int currentCell = GetConstructionCellAtPosition(plot, startPosition);
        List<Vector2Int> targetSideCells = GetConstructionSideCells(plot, targetSide);
        if (targetSideCells.Contains(currentCell))
        {
            startSide = targetSide;
        }

        List<Vector2Int> startingSideCells =
            GetConstructionSideCells(plot, startSide);
        int startIndex = startingSideCells.IndexOf(currentCell);
        if (startIndex < 0)
        {
            startIndex = -1;
        }

        int targetIndexOnStartSide = startingSideCells.IndexOf(targetCell);
        if (startSide == targetSide
            && startIndex >= 0
            && targetIndexOnStartSide >= startIndex)
        {
            for (int index = startIndex + 1; index <= targetIndexOnStartSide; index++)
            {
                waypoints.Add(GetConstructionCellPosition(plot, startingSideCells[index]));
            }

            return waypoints;
        }

        for (int index = startIndex + 1; index < startingSideCells.Count; index++)
        {
            waypoints.Add(GetConstructionCellPosition(plot, startingSideCells[index]));
        }

        waypoints.Add(GetConstructionCellPosition(
            plot,
            GetConstructionCornerCell(plot, startSide)));
        int currentSide = (startSide + 1) % 4;
        for (int sideCount = 0; sideCount < 4; sideCount++)
        {
            List<Vector2Int> sideCells = GetConstructionSideCells(plot, currentSide);
            if (currentSide == targetSide)
            {
                int targetIndex = sideCells.IndexOf(targetCell);
                if (targetIndex < 0)
                {
                    if (sideCells.Count > 0)
                    {
                        waypoints.Add(GetConstructionCellPosition(plot, sideCells[0]));
                    }

                    waypoints.Add(GetConstructionCellPosition(plot, targetCell));
                    return waypoints;
                }

                for (int index = 0; index <= targetIndex; index++)
                {
                    waypoints.Add(GetConstructionCellPosition(plot, sideCells[index]));
                }

                return waypoints;
            }

            foreach (Vector2Int cell in sideCells)
            {
                waypoints.Add(GetConstructionCellPosition(plot, cell));
            }

            waypoints.Add(GetConstructionCellPosition(
                plot,
                GetConstructionCornerCell(plot, currentSide)));
            currentSide = (currentSide + 1) % 4;
        }

        return waypoints;
    }

    private static Vector2Int GetConstructionCornerCell(HousePlotRecord plot, int side)
    {
        int minimumX = plot.originCell.x;
        int maximumX = minimumX + plot.dimensions.x - 1;
        int minimumY = plot.originCell.y;
        int maximumY = minimumY + plot.dimensions.y - 1;
        switch (side)
        {
            case 0:
                return new Vector2Int(maximumX + 1, maximumY + 1);
            case 1:
                return new Vector2Int(maximumX + 1, minimumY - 1);
            case 2:
                return new Vector2Int(minimumX - 1, minimumY - 1);
            default:
                return new Vector2Int(minimumX - 1, maximumY + 1);
        }
    }

    private static Vector2Int GetConstructionCellAtPosition(
        HousePlotRecord plot,
        Vector3 position)
    {
        MapManager mapManager = MapManager.Instance;
        float gridCellSize = mapManager != null ? mapManager.GridCellSize : 0f;
        if (gridCellSize <= 0f)
        {
            return plot.entranceCell;
        }

        float originCenterX = plot.center.x
            - (plot.dimensions.x - 1) * gridCellSize * 0.5f;
        float originCenterY = plot.center.y
            - (plot.dimensions.y - 1) * gridCellSize * 0.5f;
        return new Vector2Int(
            plot.originCell.x + Mathf.RoundToInt((position.x - originCenterX) / gridCellSize),
            plot.originCell.y + Mathf.RoundToInt((position.y - originCenterY) / gridCellSize));
    }

    private static Vector3 GetConstructionCellPosition(
        HousePlotRecord plot,
        Vector2Int cell)
    {
        MapManager mapManager = MapManager.Instance;
        float gridCellSize = mapManager != null ? mapManager.GridCellSize : 0f;
        Vector3 position = plot.center + new Vector3(
            (cell.x - plot.originCell.x - (plot.dimensions.x - 1) * 0.5f) * gridCellSize,
            (cell.y - plot.originCell.y - (plot.dimensions.y - 1) * 0.5f) * gridCellSize,
            0f);
        position.z = plot.center.z;
        return position;
    }

    private bool HasHouseResources()
    {
        return FindMissingHouseCost() == null;
    }

    private ResourceCost FindMissingHouseCost()
    {
        foreach (ResourceCost cost in houseSettings.baseHouseCosts)
        {
            if (cost != null
                && GetResourceInventoryAmount(cost.resourceType) < cost.amount)
            {
                return cost;
            }
        }

        return null;
    }

    private bool AddResourceInventory(ResourceType resourceType, int amount)
    {
        if (!System.Enum.IsDefined(typeof(ResourceType), resourceType) || amount <= 0)
        {
            return false;
        }

        foreach (VillagerResourceEntry entry in resourceInventory)
        {
            if (entry.resourceType == resourceType)
            {
                entry.amount += amount;
                return true;
            }
        }

        resourceInventory.Add(new VillagerResourceEntry
        {
            resourceType = resourceType,
            amount = amount
        });
        return true;
    }

    private int GetResourceInventoryAmount(ResourceType resourceType)
    {
        foreach (VillagerResourceEntry entry in resourceInventory)
        {
            if (entry.resourceType == resourceType)
            {
                return entry.amount;
            }
        }

        return 0;
    }

    private bool TryRemoveHouseCosts()
    {
        if (!HasHouseResources())
        {
            return false;
        }

        foreach (ResourceCost cost in houseSettings.baseHouseCosts)
        {
            for (int index = 0; index < resourceInventory.Count; index++)
            {
                VillagerResourceEntry entry = resourceInventory[index];
                if (entry.resourceType != cost.resourceType)
                {
                    continue;
                }

                entry.amount -= cost.amount;
                if (entry.amount == 0)
                {
                    resourceInventory.RemoveAt(index);
                }

                break;
            }
        }

        return true;
    }

    private ResourceCost[] CopyHouseCosts()
    {
        ResourceCost[] storedMaterials = new ResourceCost[houseSettings.baseHouseCosts.Length];
        for (int index = 0; index < houseSettings.baseHouseCosts.Length; index++)
        {
            ResourceCost cost = houseSettings.baseHouseCosts[index];
            storedMaterials[index] = new ResourceCost
            {
                resourceType = cost.resourceType,
                amount = cost.amount
            };
        }

        return storedMaterials;
    }

    private Vector3 GetHouseWorkPosition(MapManager mapManager)
    {
        return mapManager.GetHouseEntrancePosition(housePlot);
    }

    private float GetHouseVisualWidth(MapManager mapManager)
    {
        return housePlot.dimensions.x
            * mapManager.GridCellSize
            * selectedHouseDefinition.visualScale;
    }

    private float GetReactionTime()
    {
        return Person != null ? Mathf.Max(0f, Person.reactionTime) : 0f;
    }

    protected override float DetectionReactionTime
    {
        get { return GetReactionTime(); }
    }

    private bool TryGetClosestReachableGatheringResource(
        MapManager mapManager,
        ResourceType resourceType,
        bool hasAxe)
    {
        UpdateGatheringResourceSearchRevisions(mapManager);
        if (Time.time < nextGatheringResourceSearchTime)
        {
            return false;
        }

        if (isGatheringResourceSearchPending)
        {
            return false;
        }

        isGatheringResourceSearchPending = true;
        SetPathfindingDecisionWaiting(true);
        mapManager.EnqueuePathfindingRequest(
            this,
            "gathering-resource-target",
            () =>
            {
                isGatheringResourceSearchPending = false;
                if (!isActiveAndEnabled)
                {
                    return;
                }

                SetPathfindingDecisionWaiting(false);
                bool foundResource = mapManager.TryGetClosestReachableResourceObject(
                    this,
                    resourceType,
                    transform.position,
                    hasAxe,
                    unreachableGatheringResources,
                    settings.gatheringDistance,
                    false,
                    out gatheringResource,
                    out gatheringPath);
                nextGatheringResourceSearchTime = foundResource
                    ? 0f
                    : Time.time + settings.resourceSearchRetrySeconds;
            });
        return false;
    }

    private void UpdateGatheringResourceSearchRevisions(MapManager mapManager)
    {
        if (gatheringPathfindingRevision == mapManager.PathfindingRevision
            && gatheringAvailabilityRevision == mapManager.ResourceAvailabilityRevision)
        {
            return;
        }

        unreachableGatheringResources.Clear();
        gatheringPathfindingRevision = mapManager.PathfindingRevision;
        gatheringAvailabilityRevision = mapManager.ResourceAvailabilityRevision;
        nextGatheringResourceSearchTime = 0f;
    }

    private bool TrySkipUnreachableResourceTarget()
    {
        MapManager mapManager = MapManager.Instance;
        if (jobController != null
            && jobController.TrySkipUnreachableForagingResource(mapManager))
        {
            return true;
        }

        if (mapManager == null || gatheringResource == null)
        {
            return false;
        }

        UpdateGatheringResourceSearchRevisions(mapManager);
        unreachableGatheringResources.Add(gatheringResource);
        ReleaseGatheringResource(mapManager);
        gatheringTimer = 0f;
        nextGatheringResourceSearchTime = 0f;
        return true;
    }

    private void ReleaseGatheringResource(MapManager mapManager)
    {
        if (mapManager != null)
        {
            mapManager.ReleaseResourceReservation(gatheringResource, this);
        }

        gatheringResource = null;
        gatheringPath = null;
        isWaitingToApproachResource = false;
        resourceReactionTimer = 0f;
    }

    public void CancelHousePlotForRoad()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.ReleaseHousePlot(this);
            ReleaseGatheringResource(mapManager);
        }

        if (claimedSpaceObject != null)
        {
            Destroy(claimedSpaceObject);
            claimedSpaceObject = null;
        }

        housePlot = null;
        HousingState = VillagerHousingState.FindingRoad;
        IsLookingForStreet = false;
        isWaitingToClaimPlot = false;
        plotReactionTimer = 0f;
        EnterBehavior(VillagerBehaviorMode.Wander, settings.idleBehaviorDuration);
    }

    public void CancelWorkplacePlotForRoad()
    {
        if (jobController != null)
        {
            jobController.CancelWorkplacePlotForRoad();
        }
    }

    private void MoveAround()
    {
        movementPhaseTimer -= Time.deltaTime;
        if (movementPhaseTimer > 0f)
        {
            return;
        }

        if (isInMovementPhase)
        {
            StopMoving();
            isInMovementPhase = false;
            movementPhaseTimer = UnityEngine.Random.Range(
                IdleDurationRange.x,
                IdleDurationRange.y);
        }
        else
        {
            isInMovementPhase = MoveRandomly();
            movementPhaseTimer = isInMovementPhase
                ? UnityEngine.Random.Range(
                    MovementDurationRange.x,
                    MovementDurationRange.y)
                : UnityEngine.Random.Range(
                    IdleDurationRange.x,
                    IdleDurationRange.y);
        }
    }

    protected override void OnDeath(Combatant killer)
    {
        string causeDescription;
        if (killer is Monster)
        {
            causeDescription = "was killed by a monster";
        }
        else if (killer is Villager killerVillager)
        {
            causeDescription = "was killed by " + GetDeathDisplayName(killerVillager);
        }
        else if (killer != null)
        {
            causeDescription = "was killed by " + killer.name;
        }
        else if (CauseOfDeath == DeathCause.Starvation)
        {
            causeDescription = "died of starvation";
        }
        else if (CauseOfDeath == DeathCause.Damage)
        {
            causeDescription = "died from injuries caused by an unknown source";
        }
        else
        {
            causeDescription = "died from unknown causes";
        }

        MessageSystem.SendSystemMessage(
            GetDeathDisplayName(this) + " " + causeDescription + ".",
            this);

        StopConstructionAssistance();
        MapManager mapManager = MapManager.Instance;
        if (inventory.Count > 0 || resourceInventory.Count > 0)
        {
            if (mapManager == null)
            {
                Debug.LogError(
                    "Dropping villager inventory requires an active MapManager.",
                    this);
            }
            else
            {
                DropInventoryAtDeath(mapManager);
            }
        }

        if (claimedSpaceObject != null)
        {
            HouseConstructionSite constructionSite =
                claimedSpaceObject.GetComponent<HouseConstructionSite>();
            if (constructionSite != null)
            {
                constructionSite.Complete();
            }
        }

        if (HousingState == VillagerHousingState.Housed && mapManager != null)
        {
            mapManager.ReleaseCompletedHouse(this);
        }

        ReleaseGatheringResource(mapManager);
        jobController.ReleaseForagingResource();
        jobController.ReleaseWorkplace();
        currentBehavior = new VillagerBehaviorStage
        {
            mode = VillagerBehaviorMode.Dying,
            isPrimary = true
        };
        SetCurrentBehaviorDescription(GetBehaviorModeDescription(VillagerBehaviorMode.Dying));
        StopMoving();

        Player player = Player.Instance;
        if (player != null)
        {
            player.UnregisterVillager(this);
        }
    }

    private static string GetDeathDisplayName(Villager villager)
    {
        Person person = villager != null ? villager.Person : null;
        if (person == null || string.IsNullOrWhiteSpace(person.name))
        {
            return "A villager";
        }

        return string.IsNullOrWhiteSpace(person.familyName)
            ? person.name
            : person.name + " " + person.familyName;
    }

    private void DropInventoryAtDeath(MapManager mapManager)
    {
        foreach (VillagerInventoryEntry entry in inventory)
        {
            for (int index = 0; index < entry.amount; index++)
            {
                if (!mapManager.SpawnDroppedItem(transform.position, entry.itemType))
                {
                    Debug.LogError(
                        "Could not drop the complete item inventory for the dead villager.",
                        this);
                    return;
                }
            }
        }

        foreach (VillagerResourceEntry entry in resourceInventory)
        {
            for (int index = 0; index < entry.amount; index++)
            {
                if (!mapManager.SpawnDroppedResource(
                        transform.position,
                        entry.resourceType))
                {
                    Debug.LogError(
                        "Could not drop the complete resource inventory for the dead villager.",
                        this);
                    return;
                }
            }
        }
    }

    private void EnterBehavior(VillagerBehaviorMode mode, float duration)
    {
        currentBehavior = new VillagerBehaviorStage
        {
            mode = mode,
            duration = Mathf.Max(0.1f, duration),
            isPrimary = true
        };
        SetCurrentBehaviorDescription(GetBehaviorModeDescription(mode));
        behaviorTimer = 0f;
        isInMovementPhase = false;
        movementPhaseTimer = 0f;
        StopMoving();
    }

    private void OnDestroy()
    {
        StopConstructionAssistance();
        if (claimedSpaceObject != null)
        {
            HouseConstructionSite constructionSite =
                claimedSpaceObject.GetComponent<HouseConstructionSite>();
            if (constructionSite != null)
            {
                constructionSite.Complete();
            }
        }

        Player player = Player.Instance;
        if (player != null)
        {
            player.UnregisterVillager(this);
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.CancelPathfindingRequests(this);
            mapManager.ReleaseHousePlot(this);
            mapManager.ReleaseResourceReservation(gatheringResource, this);
        }

        if (jobController != null)
        {
            jobController.ReleaseWorkplace();
        }

        if (HousingState != VillagerHousingState.Housed && claimedSpaceObject != null)
        {
            Destroy(claimedSpaceObject);
        }
    }
}
