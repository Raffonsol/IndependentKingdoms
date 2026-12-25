using System.Collections.Generic;
using UnityEngine;

public class VillagerJobController : MonoBehaviour
{
    private sealed class HaulerFoodPlan
    {
        public CommunityStorage source;
        public MapManager.PathResult sourcePath;
        public HouseWorkplace destination;
        public HousePlotRecord destinationPlot;
        public MapManager.PathResult destinationPath;
        public float priority;
    }

    private sealed class HaulerItemPlan
    {
        public HouseWorkplace source;
        public HousePlotRecord sourcePlot;
        public MapManager.PathResult sourcePath;
        public VillagerItemType itemType;
        public CommunityStorage destination;
        public MapManager.PathResult destinationPath;
        public float priority;
    }

    internal enum WorkplaceStage
    {
        None,
        GatheringMaterials,
        BuildingHouseStageOne,
        HouseConstructionBreak,
        BuildingHouseStageTwo,
        RenovatingAnnex,
        Ready
    }

    private Villager villager;
    private VillagerSettings settings;
    private ResourceSettings resourceSettings;
    private HouseSettings houseSettings;
    private HaulerSettings haulerSettings;
    private JobType jobAssignment;
    private JobDefinition jobDefinition;
    private ProductionRecipeDefinition selectedProductionRecipe;
    private ResourceCost[] annexRenovationCosts;
    private HouseDefinition[] houseDefinitions;
    private Sprite[] houseBuildStageOneSprites;
    private Sprite[] houseBuildStageTwoSprites;
    private Color[] houseBuildStageOneColors;
    private Color[] houseBuildStageTwoColors;
    private HousePlotRecord workplacePlot;
    private GameObject workplaceHouse;
    private HouseDefinition workplaceHouseDefinition;
    private ResourceCost[] workplaceProjectCosts;
    private ResourceObject foragingResource;
    private ResourceType foragingResourceType;
    private ResourceObject foragingInteractionResource;
    private ResourceType foragingInteractionResourceType;
    private MapManager.PathResult foragingPath;
    private Vector3 foragingInteractionPosition;
    private float foragingInteractionDistance;
    private float foragingInteractionArrivalDistance;
    private int foragingInteractionPathfindingRevision = -1;
    private HouseWorkplace requiredItemWorkplace;
    private HousePlotRecord requiredItemHousePlot;
    private MapManager.PathResult requiredItemPath;
    private readonly HashSet<ResourceObject> unreachableResources =
        new HashSet<ResourceObject>();
    private readonly Dictionary<ResourceType, int> jobInputStock =
        new Dictionary<ResourceType, int>();
    private CommunityStorage haulerFoodSource;
    private MapManager.PathResult haulerFoodSourcePath;
    private HouseWorkplace haulerFoodDestination;
    private HousePlotRecord haulerFoodDestinationPlot;
    private MapManager.PathResult haulerFoodDestinationPath;
    private HouseWorkplace haulerItemSource;
    private HousePlotRecord haulerItemSourcePlot;
    private MapManager.PathResult haulerItemSourcePath;
    private CommunityStorage haulerItemDestination;
    private MapManager.PathResult haulerItemDestinationPath;
    private VillagerItemType haulerItemType;
    private VillagerItemType? haulerCarriedItemType;
    private Monster combatTarget;
    private bool isWaitingForCombatTarget;
    private bool isCombatTargetSearchPending;
    private bool isRequiredItemSearchPending;
    private bool isForagingResourceSearchPending;
    private bool isHaulerSearchPending;
    private bool isHaulerFoodDestinationSearchPending;
    private bool isHaulerItemDestinationSearchPending;
    private bool hasHaulerPlanResult;
    private HaulerFoodPlan queuedHaulerFoodPlan;
    private HaulerItemPlan queuedHaulerItemPlan;
    private int haulerCarriedFoodAmount;
    private int haulerCarriedItemAmount;
    private HaulerTaskType lastHaulerTask;
    private HaulerTaskType activeHaulerTask;
    private bool hasPendingProductionProgress;
    private bool hasLoggedToolResourceSearchSuccess;
    private bool hasLoggedToolResourceSearchFailure;
    private bool hasReportedNoCombatTarget;
    private VillagerItemType pendingProductionItemType;
    private float pendingProductionProgressSeconds;
    private float pendingProductionDurationSeconds;
    private float foragingReactionTimer;
    private float foragingGatheringTimer;
    private float nextResourceSearchTime;
    private float workplaceConstructionTimer;
    private float workplaceHammeringTimer;
    private float workMotionTimer;
    private float nextRequiredItemSearchTime;
    private float nextHaulerSearchTime;
    private float nextCombatTargetSearchTime;
    private int pathfindingRevision = -1;
    private int availabilityRevision = -1;
    private bool isWaitingToApproachResource;
    private bool isForagingForJob;
    private bool isApproachingRequiredItem;
    private bool isWaitingForRequiredItem;
    private bool hasRequiredItemAvailable;
    private bool hasReportedMissingRequiredItem;
    private bool isSeparateWorkplace;
    private bool isBuildingNewWorkplaceHouse;
    private bool isWorkingAtHomeAnnexThisFrame;
    private WorkplaceStage workplaceStage;

    public JobType JobAssignment
    {
        get { return jobAssignment; }
    }

    internal bool IsWaitingForCombatTarget
    {
        get { return isWaitingForCombatTarget; }
    }

    internal bool CanTargetCombatant(Combatant target)
    {
        if (jobDefinition == null
            || jobDefinition.workType != JobWorkType.Combat
            || jobDefinition.combatTargetFilters == null)
        {
            return true;
        }

        Monster monster = target as Monster;
        foreach (CombatTargetFilter filter in jobDefinition.combatTargetFilters)
        {
            if (filter.filterType == CombatTargetFilterType.CanBeHunted
                && (monster == null || !monster.CanBeHunted))
            {
                return false;
            }

            if (filter.filterType == CombatTargetFilterType.MaximumDistance)
            {
                MapManager mapManager = MapManager.Instance;
                if (monster == null
                    || mapManager == null
                    || mapManager.GridCellSize <= 0f)
                {
                    return false;
                }

                float maximumDistance =
                    filter.maximumDistanceCells * mapManager.GridCellSize;
                if (((Vector2)monster.transform.position
                        - (Vector2)villager.transform.position).sqrMagnitude
                    > maximumDistance * maximumDistance)
                {
                    return false;
                }
            }
        }

        return true;
    }

    internal GameObject WorkplaceHouse
    {
        get { return workplaceHouse; }
    }

    internal HousePlotRecord WorkplacePlot
    {
        get { return workplacePlot; }
    }

    internal HouseDefinition WorkplaceHouseDefinition
    {
        get { return workplaceHouseDefinition; }
    }

    internal bool IsSeparateWorkplace
    {
        get { return isSeparateWorkplace; }
    }

    internal bool IsBuildingNewWorkplaceHouse
    {
        get { return isBuildingNewWorkplaceHouse; }
    }

    internal string WorkplaceStageName
    {
        get { return workplaceStage.ToString(); }
    }

    internal float WorkplaceConstructionProgressSeconds
    {
        get { return workplaceConstructionTimer; }
    }

    internal float WorkplaceHammeringTimer
    {
        get { return workplaceHammeringTimer; }
    }

    public bool IsForagingForJob
    {
        get { return isForagingForJob && foragingResource != null; }
    }

    public bool IsWaitingForRequiredItem
    {
        get { return isWaitingForRequiredItem; }
    }

    public bool HasRequiredItemAvailable
    {
        get { return isWaitingForRequiredItem && hasRequiredItemAvailable; }
    }

    public bool IsPreparingWorkplace
    {
        get
        {
            return jobDefinition != null
                && jobDefinition.needsAnnex
                && workplaceStage != WorkplaceStage.Ready;
        }
    }

    internal string GetCurrentActivityDescription()
    {
        if (jobDefinition == null)
        {
            return null;
        }

        string jobName = jobAssignment.ToString();
        if (isApproachingRequiredItem)
        {
            return "Going to collect "
                + GetRequiredItemName()
                + " for "
                + jobName
                + " work";
        }

        if (isWaitingForRequiredItem)
        {
            return hasRequiredItemAvailable
                ? "Waiting to collect " + GetRequiredItemName() + " for " + jobName
                : "Waiting for " + GetRequiredItemName()
                    + " to become available for " + jobName;
        }

        if (isWaitingForCombatTarget)
        {
            return "Waiting for a target to fight as " + jobName;
        }

        if (IsPreparingWorkplace)
        {
            return GetWorkplacePreparationDescription(jobName);
        }

        if (isForagingForJob)
        {
            if (foragingResource == null)
            {
                return "Looking for resources to gather as " + jobName;
            }

            string action = isWaitingToApproachResource
                ? "Preparing to gather "
                : "Gathering ";
            return action + foragingResourceType + " for " + jobName + " job";
        }

        if (jobDefinition.workType == JobWorkType.Production)
        {
            return selectedProductionRecipe != null
                ? "Producing " + selectedProductionRecipe.itemType + " as " + jobName
                : "Waiting for materials or storage space to produce as " + jobName;
        }

        if (jobDefinition.workType == JobWorkType.Hauling)
        {
            return GetHaulingActivityDescription(jobName);
        }

        return null;
    }

    private string GetRequiredItemName()
    {
        return jobDefinition.requiredEquippedItemType.HasValue
            ? jobDefinition.requiredEquippedItemType.Value.ToString()
            : "the required tool";
    }

    private string GetWorkplacePreparationDescription(string jobName)
    {
        string workplaceName = workplaceHouse != null
            && villager != null
            && workplaceHouse == villager.HomeHouseObject
                ? "home annex"
                : isBuildingNewWorkplaceHouse
                    ? "workplace house"
                    : "workplace annex";

        switch (workplaceStage)
        {
            case WorkplaceStage.GatheringMaterials:
                return "Gathering materials for the " + workplaceName + " as " + jobName;
            case WorkplaceStage.BuildingHouseStageOne:
                return "Building " + workplaceName + " (stage 1) for " + jobName;
            case WorkplaceStage.HouseConstructionBreak:
                return "Taking a construction break while preparing the "
                    + workplaceName
                    + " for "
                    + jobName;
            case WorkplaceStage.BuildingHouseStageTwo:
                return "Building " + workplaceName + " (stage 2) for " + jobName;
            case WorkplaceStage.RenovatingAnnex:
                return "Renovating the " + workplaceName + " for " + jobName;
            default:
                return "Looking for a place to build a "
                    + workplaceName
                    + " for "
                    + jobName;
        }
    }

    private string GetHaulingActivityDescription(string jobName)
    {
        if (haulerCarriedFoodAmount > 0)
        {
            return "Delivering Food x" + haulerCarriedFoodAmount
                + " to a home";
        }

        if (haulerCarriedItemAmount > 0 && haulerCarriedItemType.HasValue)
        {
            return "Delivering "
                + haulerCarriedItemType.Value
                + " x"
                + haulerCarriedItemAmount
                + " to community storage";
        }

        if (activeHaulerTask == HaulerTaskType.Food && haulerFoodSource != null)
        {
            return "Picking up Food from storage to deliver to a home";
        }

        if (activeHaulerTask == HaulerTaskType.Items && haulerItemSource != null)
        {
            return "Picking up "
                + haulerItemType
                + " from a workplace for community storage";
        }

        return "Waiting for goods to haul as " + jobName;
    }

    public void Initialize(
        Villager owner,
        VillagerSettings villagerSettings,
        ResourceSettings resourcesSettings)
    {
        if (owner == null || villagerSettings == null || resourcesSettings == null)
        {
            Debug.LogError(
                "VillagerJobController requires an owner, villager settings, and resource settings.",
                this);
            return;
        }

        villager = owner;
        settings = villagerSettings;
        resourceSettings = resourcesSettings;
        GameData gameData = GameData.Instance;
        houseSettings = gameData.houseSettings;
        haulerSettings = gameData.haulerSettings;
        annexRenovationCosts = gameData.annexRenovationCosts;
        houseDefinitions = gameData.houseDefinitions;
        houseBuildStageOneSprites = gameData.houseBuildStageOneSprites;
        houseBuildStageTwoSprites = gameData.houseBuildStageTwoSprites;
        houseBuildStageOneColors = gameData.houseBuildStageOneColors;
        houseBuildStageTwoColors = gameData.houseBuildStageTwoColors;
        jobAssignment = JobType.Explorer;
        if (!gameData.TryGetJobDefinition(JobType.Explorer, out jobDefinition))
        {
            Debug.LogError("The Explorer job definition could not be loaded.", this);
        }
    }

    internal GameSaveAmount[] CaptureJobInputStock()
    {
        List<GameSaveAmount> savedStock = new List<GameSaveAmount>();
        foreach (ResourceType resourceType in System.Enum.GetValues(typeof(ResourceType)))
        {
            int amount = GetJobInputStockAmount(resourceType);
            if (amount > 0)
            {
                savedStock.Add(new GameSaveAmount
                {
                    type = resourceType.ToString(),
                    amount = amount
                });
            }
        }

        return savedStock.ToArray();
    }

    internal void CaptureHaulerState(GameSaveVillager savedState)
    {
        if (savedState == null)
        {
            return;
        }

        savedState.haulerLastTaskType = lastHaulerTask.ToString();
        savedState.haulerCarriedFoodAmount = haulerCarriedFoodAmount;
        savedState.haulerCarriedItemAmount = haulerCarriedItemAmount;
        savedState.haulerCarriedItemType = haulerCarriedItemAmount > 0
            && haulerCarriedItemType.HasValue
                ? haulerCarriedItemType.Value.ToString()
                : string.Empty;
    }

    internal bool TryCaptureProductionProgress(
        out VillagerItemType itemType,
        out float progressSeconds,
        out float durationSeconds)
    {
        itemType = default(VillagerItemType);
        progressSeconds = 0f;
        durationSeconds = 0f;
        if (hasPendingProductionProgress)
        {
            itemType = pendingProductionItemType;
            progressSeconds = pendingProductionProgressSeconds;
            durationSeconds = pendingProductionDurationSeconds;
            return true;
        }

        if (workplaceHouse == null)
        {
            return false;
        }

        HouseWorkplace workplace = workplaceHouse.GetComponent<HouseWorkplace>();
        if (workplace == null || !workplace.HasProductionProgress)
        {
            return false;
        }

        itemType = workplace.ProductionItemType;
        progressSeconds = workplace.ProductionProgressSeconds;
        durationSeconds = workplace.ProductionDurationSeconds;
        return true;
    }

    internal bool RestoreSavedJobState(GameSaveVillager savedState)
    {
        if (savedState == null || savedState.jobInputStock == null)
        {
            Debug.LogError("Cannot restore job work from missing save data.", this);
            return false;
        }

        HaulerTaskType restoredLastTask = HaulerTaskType.None;
        VillagerItemType? restoredCarriedItemType = null;
        if ((!string.IsNullOrEmpty(savedState.haulerLastTaskType)
                && (!System.Enum.TryParse(
                        savedState.haulerLastTaskType,
                        out restoredLastTask)
                    || !System.Enum.IsDefined(typeof(HaulerTaskType), restoredLastTask)))
            || savedState.haulerCarriedFoodAmount < 0
            || savedState.haulerCarriedItemAmount < 0
            || (savedState.haulerCarriedFoodAmount > 0
                && savedState.haulerCarriedItemAmount > 0)
            || (savedState.haulerCarriedItemAmount > 0
                && (!System.Enum.TryParse(
                        savedState.haulerCarriedItemType,
                        out VillagerItemType restoredItemType)
                    || !System.Enum.IsDefined(typeof(VillagerItemType), restoredItemType)
                        || jobAssignment == JobType.Explorer))
            || (savedState.haulerCarriedFoodAmount > 0
                && jobAssignment == JobType.Explorer))
        {
            Debug.LogError("A saved villager contains invalid Hauler cargo or task data.", this);
            return false;
        }

        if (savedState.haulerCarriedItemAmount > 0)
        {
            System.Enum.TryParse(savedState.haulerCarriedItemType, out VillagerItemType itemType);
            restoredCarriedItemType = itemType;
        }

        lastHaulerTask = restoredLastTask;
        haulerCarriedFoodAmount = savedState.haulerCarriedFoodAmount;
        haulerCarriedItemAmount = savedState.haulerCarriedItemAmount;
        haulerCarriedItemType = restoredCarriedItemType;
        activeHaulerTask = HaulerTaskType.None;
        jobInputStock.Clear();
        foreach (GameSaveAmount savedAmount in savedState.jobInputStock)
        {
            if (savedAmount == null
                || savedAmount.amount <= 0
                || !System.Enum.TryParse(savedAmount.type, out ResourceType resourceType)
                || !System.Enum.IsDefined(typeof(ResourceType), resourceType)
                || jobInputStock.ContainsKey(resourceType))
            {
                Debug.LogError("A saved villager contains invalid job input stock.", this);
                return false;
            }

            jobInputStock.Add(resourceType, savedAmount.amount);
        }

        hasPendingProductionProgress = false;
        selectedProductionRecipe = null;
        if (!savedState.hasJobProductionProgress)
        {
            return true;
        }

        if (jobDefinition == null
            || jobDefinition.workType != JobWorkType.Production
            || !System.Enum.TryParse(
                savedState.jobProductionItemType,
                out VillagerItemType savedItemType)
            || !System.Enum.IsDefined(typeof(VillagerItemType), savedItemType)
            || !GameData.Instance.TryGetProductionRecipe(
                jobAssignment,
                savedItemType,
                out selectedProductionRecipe)
            || savedState.jobProductionDurationSeconds <= 0f
            || float.IsNaN(savedState.jobProductionDurationSeconds)
            || float.IsInfinity(savedState.jobProductionDurationSeconds)
            || savedState.jobProductionProgressSeconds < 0f
            || savedState.jobProductionProgressSeconds > savedState.jobProductionDurationSeconds
            || float.IsNaN(savedState.jobProductionProgressSeconds)
            || float.IsInfinity(savedState.jobProductionProgressSeconds))
        {
            Debug.LogError("A saved villager contains invalid production progress.", this);
            return false;
        }

        hasPendingProductionProgress = true;
        pendingProductionItemType = savedItemType;
        pendingProductionProgressSeconds = savedState.jobProductionProgressSeconds;
        pendingProductionDurationSeconds = savedState.jobProductionDurationSeconds;
        return true;
    }

    internal bool RestoreSavedWorkplace(
        HousePlotRecord plot,
        GameObject houseObject,
        HouseDefinition definition,
        GameSaveVillager savedState)
    {
        if (plot == null
            || houseObject == null
            || definition == null
            || savedState == null
            || jobDefinition == null
            || !jobDefinition.needsAnnex
            || !System.Enum.TryParse(
                savedState.jobWorkplaceStage,
                out WorkplaceStage restoredStage)
            || !System.Enum.IsDefined(typeof(WorkplaceStage), restoredStage)
            || restoredStage == WorkplaceStage.None
            || !IsFiniteNonnegative(savedState.jobWorkplaceConstructionProgressSeconds)
            || !IsFiniteNonnegative(savedState.jobWorkplaceHammeringTimer))
        {
            Debug.LogError("Cannot restore a job workplace from invalid save data.", this);
            return false;
        }

        HouseVisual houseVisual = houseObject.GetComponent<HouseVisual>();
        if (houseVisual == null)
        {
            Debug.LogError("A saved job workplace requires a HouseVisual component.", houseObject);
            return false;
        }

        workplaceHouse = houseObject;
        workplacePlot = plot;
        workplaceHouseDefinition = definition;
        workplaceStage = restoredStage;
        workplaceConstructionTimer = savedState.jobWorkplaceConstructionProgressSeconds;
        workplaceHammeringTimer = savedState.jobWorkplaceHammeringTimer;
        isSeparateWorkplace = savedState.jobWorkplaceIsSeparate;
        isBuildingNewWorkplaceHouse = savedState.jobWorkplaceBuildingNewHouse;
        workplaceProjectCosts = restoredStage == WorkplaceStage.GatheringMaterials
            ? isBuildingNewWorkplaceHouse
                ? CombineResourceCosts(houseSettings.baseHouseCosts, annexRenovationCosts)
                : annexRenovationCosts
            : null;

        float duration = 0f;
        VillagerBehaviorMode behavior = VillagerBehaviorMode.Idle;
        switch (restoredStage)
        {
            case WorkplaceStage.BuildingHouseStageOne:
                duration = houseSettings.firstConstructionDurationSeconds;
                behavior = VillagerBehaviorMode.Building;
                BeginConstructionWorkStep(duration);
                break;
            case WorkplaceStage.HouseConstructionBreak:
                duration = houseSettings.constructionBreakDurationSeconds;
                break;
            case WorkplaceStage.BuildingHouseStageTwo:
                duration = houseSettings.secondConstructionDurationSeconds;
                behavior = VillagerBehaviorMode.Building;
                BeginConstructionWorkStep(duration);
                break;
            case WorkplaceStage.RenovatingAnnex:
                duration = houseSettings.secondConstructionDurationSeconds;
                behavior = VillagerBehaviorMode.Building;
                BeginConstructionWorkStep(duration);
                break;
            case WorkplaceStage.GatheringMaterials:
                villager.StopForagingMovement();
                break;
        }

        if ((restoredStage == WorkplaceStage.BuildingHouseStageOne
                || restoredStage == WorkplaceStage.BuildingHouseStageTwo
                || restoredStage == WorkplaceStage.RenovatingAnnex)
            && !villager.RestoreConstructionWorkCycle(savedState))
        {
            return false;
        }

        if (duration > 0f)
        {
            villager.SetJobBehavior(
                GetHomeAwareConstructionBehavior(behavior),
                Mathf.Max(0.1f, duration - workplaceConstructionTimer));
        }

        return true;
    }

    public bool AssignJob(JobType job)
    {
        JobDefinition assignedDefinition = null;
        if (job == JobType.None
            || !GameData.Instance.CanAssignJob(job, out assignedDefinition)
            || (assignedDefinition.workType != JobWorkType.Exploration
                && assignedDefinition.workType != JobWorkType.FieldGathering
                && assignedDefinition.workType != JobWorkType.Production
                && assignedDefinition.workType != JobWorkType.Hauling
                && assignedDefinition.workType != JobWorkType.Combat))
        {
            return false;
        }

        if (job == JobType.Explorer
            && (haulerCarriedFoodAmount > 0 || haulerCarriedItemAmount > 0))
        {
            return false;
        }

        if (jobAssignment == job)
        {
            return true;
        }

        StopForagingForJob();
        if (jobDefinition == null
            || assignedDefinition == null
            || !jobDefinition.needsAnnex
            || !assignedDefinition.needsAnnex)
        {
            ReleaseWorkplace();
        }

        jobAssignment = job;
        jobDefinition = assignedDefinition;
        villager.ClearExplorerTarget();
        selectedProductionRecipe = null;
        hasLoggedToolResourceSearchSuccess = false;
        hasLoggedToolResourceSearchFailure = false;
        workMotionTimer = 0f;
        combatTarget = null;
        isWaitingForCombatTarget = false;
        nextCombatTargetSearchTime = 0f;
        hasReportedNoCombatTarget = false;
        ClearHaulerTargets();
        ClearRequiredItemWaiting();
        return true;
    }

    internal void BeginOperationFrame()
    {
        isWorkingAtHomeAnnexThisFrame = false;
    }

    internal void EndOperationFrame()
    {
        bool isWorkingAtHomeAnnex = isWorkingAtHomeAnnexThisFrame;
        isWorkingAtHomeAnnexThisFrame = false;
        if (!isWorkingAtHomeAnnex && villager != null)
        {
            villager.LeaveHomeAnnexWorkPosition();
        }
    }

    public bool TryStartProductiveOperation()
    {
        if (villager == null || settings == null || jobDefinition == null)
        {
            return false;
        }

        if (villager.Fatigue >= settings.productiveFatigueThreshold)
        {
            StopForagingForJob();
            return false;
        }

        if (haulerCarriedFoodAmount > 0 || haulerCarriedItemAmount > 0)
        {
            return UpdateHaulerDelivery();
        }

        if (jobDefinition.workType == JobWorkType.Hauling)
        {
            return UpdateHaulingOperation();
        }

        HouseWorkplace storage = GetProductiveHouseStorage();
        if (jobDefinition.workType != JobWorkType.Combat
            && storage != null
            && storage.IsFull)
        {
            StopForagingForJob();
            return false;
        }

        if (jobDefinition.needsAnnex)
        {
            UpdateWorkplacePreparation();
            if (workplaceStage != WorkplaceStage.Ready)
            {
                return true;
            }
        }

        if (!TryEnsureRequiredItemEquipped())
        {
            return isApproachingRequiredItem;
        }

        switch (jobDefinition.workType)
        {
            case JobWorkType.FieldGathering:
                if (!isForagingForJob)
                {
                    isForagingForJob = true;
                    ResetForagingSearch();
                }

                return UpdateForaging(true);
            case JobWorkType.Production:
                return UpdateProduction();
            case JobWorkType.Hauling:
                return UpdateHaulingOperation();
            case JobWorkType.Combat:
                return UpdateCombatOperation();
            default:
                return false;
        }
    }

    private bool UpdateCombatOperation()
    {
        if (combatTarget != null
            && combatTarget.IsAlive
            && combatTarget.isActiveAndEnabled
            && CanTargetCombatant(combatTarget))
        {
            isWaitingForCombatTarget = false;
            villager.MoveToPosition(combatTarget.transform.position, villager.AttackRange);
            return true;
        }

        combatTarget = null;

        if (Time.time < nextCombatTargetSearchTime)
        {
            return WaitAtHomeForCombatTarget();
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            nextCombatTargetSearchTime =
                Time.time + jobDefinition.resourceSearchRetrySeconds;
            return WaitAtHomeForCombatTarget();
        }

        if (isCombatTargetSearchPending)
        {
            return WaitAtHomeForCombatTarget();
        }

        isCombatTargetSearchPending = true;
        villager.SetPathfindingDecisionWaiting(true);
        mapManager.EnqueuePathfindingRequest(
            this,
            "job-combat-target",
            () =>
            {
                isCombatTargetSearchPending = false;
                if (!villager.isActiveAndEnabled)
                {
                    return;
                }

                villager.SetPathfindingDecisionWaiting(false);
                if (jobDefinition == null
                    || jobDefinition.workType != JobWorkType.Combat
                    || combatTarget != null)
                {
                    return;
                }

                if (!Combatant.TryFindNearestCombatTarget(
                        villager,
                        mapManager,
                        out Monster target,
                        out MapManager.PathResult targetPath))
                {
                    if (!hasReportedNoCombatTarget)
                    {
                        MessageSystem.SendVillagerMessage(
                            villager,
                            "I can't find a suitable target to fight.");
                        hasReportedNoCombatTarget = true;
                    }

                    nextCombatTargetSearchTime =
                        Time.time + jobDefinition.resourceSearchRetrySeconds;
                    WaitAtHomeForCombatTarget();
                    return;
                }

                hasReportedNoCombatTarget = false;
                combatTarget = target;
                isWaitingForCombatTarget = false;
                villager.MoveToPosition(
                    combatTarget.transform.position,
                    villager.AttackRange,
                    targetPath);
            });
        return WaitAtHomeForCombatTarget();
    }

    private bool WaitAtHomeForCombatTarget()
    {
        isWaitingForCombatTarget = true;
        if (villager.TryRunLootBeforeCommunityStorageOperation())
        {
            isWaitingForCombatTarget = false;
            return true;
        }

        if (villager.TryRunCommunityStorageOperation())
        {
            isWaitingForCombatTarget = false;
            return true;
        }

        villager.ApplyNoWorkDecision(true);
        return true;
    }

    private bool UpdateHaulingOperation()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || haulerSettings == null)
        {
            return false;
        }

        if (activeHaulerTask == HaulerTaskType.Food
            && haulerFoodSource != null)
        {
            return UpdateFoodPickup(mapManager);
        }

        if (activeHaulerTask == HaulerTaskType.Items
            && haulerItemSource != null)
        {
            return UpdateItemPickup(mapManager);
        }

        if (Time.time < nextHaulerSearchTime)
        {
            return false;
        }

        if (!hasHaulerPlanResult)
        {
            if (!isHaulerSearchPending)
            {
                isHaulerSearchPending = true;
                villager.SetPathfindingDecisionWaiting(true);
                mapManager.EnqueuePathfindingRequest(
                    this,
                    "hauler-plan",
                    () =>
                    {
                        isHaulerSearchPending = false;
                        if (!villager.isActiveAndEnabled)
                        {
                            return;
                        }

                        villager.SetPathfindingDecisionWaiting(false);
                        queuedHaulerFoodPlan = TryCreateHaulerFoodPlan(
                                mapManager,
                                out HaulerFoodPlan foodPlan)
                            ? foodPlan
                            : null;
                        queuedHaulerItemPlan = TryCreateHaulerItemPlan(
                                mapManager,
                                out HaulerItemPlan itemPlan)
                            ? itemPlan
                            : null;
                        hasHaulerPlanResult = true;
                    });
            }

            return true;
        }

        HaulerFoodPlan foodPlan = queuedHaulerFoodPlan;
        HaulerItemPlan itemPlan = queuedHaulerItemPlan;
        queuedHaulerFoodPlan = null;
        queuedHaulerItemPlan = null;
        hasHaulerPlanResult = false;

        if (foodPlan == null && itemPlan == null)
        {
            nextHaulerSearchTime = Time.time + haulerSettings.searchRetrySeconds;
            return false;
        }

        HaulerTaskType selectedTask;
        if (foodPlan == null)
        {
            selectedTask = HaulerTaskType.Items;
        }
        else if (itemPlan == null)
        {
            selectedTask = HaulerTaskType.Food;
        }
        else if (foodPlan.destination.GetStoredResourceAmount(ResourceType.Food) > 0)
        {
            selectedTask = HaulerTaskType.Items;
        }
        else if (Mathf.Approximately(foodPlan.priority, itemPlan.priority))
        {
            selectedTask = lastHaulerTask == HaulerTaskType.Food
                ? HaulerTaskType.Items
                : HaulerTaskType.Food;
        }
        else
        {
            selectedTask = foodPlan.priority > itemPlan.priority
                ? HaulerTaskType.Food
                : HaulerTaskType.Items;
        }

        activeHaulerTask = selectedTask;
        nextHaulerSearchTime = 0f;
        if (selectedTask == HaulerTaskType.Food)
        {
            haulerFoodSource = foodPlan.source;
            haulerFoodSourcePath = foodPlan.sourcePath;
            haulerFoodDestination = foodPlan.destination;
            haulerFoodDestinationPlot = foodPlan.destinationPlot;
            haulerFoodDestinationPath = foodPlan.destinationPath;
            return UpdateFoodPickup(mapManager);
        }

        haulerItemSource = itemPlan.source;
        haulerItemSourcePlot = itemPlan.sourcePlot;
        haulerItemSourcePath = itemPlan.sourcePath;
        haulerItemType = itemPlan.itemType;
        haulerItemDestination = itemPlan.destination;
        haulerItemDestinationPath = itemPlan.destinationPath;
        return UpdateItemPickup(mapManager);
    }

    private bool UpdateHaulerDelivery()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            return false;
        }

        if (haulerCarriedFoodAmount > 0)
        {
            activeHaulerTask = HaulerTaskType.Food;
            return UpdateFoodDelivery(mapManager);
        }

        if (haulerCarriedItemAmount > 0 && haulerCarriedItemType.HasValue)
        {
            activeHaulerTask = HaulerTaskType.Items;
            return UpdateItemDelivery(mapManager);
        }

        return false;
    }

    private bool TryCreateHaulerFoodPlan(
        MapManager mapManager,
        out HaulerFoodPlan plan)
    {
        plan = null;
        if (mapManager == null
            || haulerSettings == null)
        {
            return false;
        }

        List<KeyValuePair<float, CommunityStorage>> sourceCandidates =
            new List<KeyValuePair<float, CommunityStorage>>();
        foreach (CommunityStorage candidate in mapManager.CommunityStorages)
        {
            if (candidate == null
                || !candidate.isActiveAndEnabled
                || candidate.Capacity <= 0
                || candidate.GetAmount(ResourceType.Food) <= 0
                || !mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition))
            {
                continue;
            }

            sourceCandidates.Add(new KeyValuePair<float, CommunityStorage>(
                Vector2.Distance(villager.transform.position, entrancePosition),
                candidate));
        }

        sourceCandidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        List<KeyValuePair<float, HaulerFoodPlan>> reachableSources =
            new List<KeyValuePair<float, HaulerFoodPlan>>();
        HaulerFoodPlan fallbackSourcePlan = null;
        float fallbackSourceRatio = float.PositiveInfinity;
        float totalPriority = 0f;
        int sourceCandidateCount = Mathf.Min(
            GameData.Instance.mapSettings.targetPathSearchCandidateLimit,
            sourceCandidates.Count);
        for (int index = 0; index < sourceCandidateCount; index++)
        {
            CommunityStorage candidate = sourceCandidates[index].Value;
            if (!mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition)
                || !mapManager.TryFindPath(
                    villager.transform.position,
                    entrancePosition,
                    0.1f,
                    out MapManager.PathResult candidatePath,
                    villager.PrioritizesRoadPaths)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            float fullness = (float)candidate.GetTotalAmount() / candidate.Capacity;
            totalPriority += fullness;
            HaulerFoodPlan sourcePlan = new HaulerFoodPlan
            {
                source = candidate,
                sourcePath = candidatePath,
                priority = fullness
            };
            float detourRatio = GetPathDetourRatio(candidatePath);
            if (IsPathWithinDetourRatio(candidatePath))
            {
                reachableSources.Add(new KeyValuePair<float, HaulerFoodPlan>(
                    candidatePath.Length,
                    sourcePlan));
            }
            else if (detourRatio < fallbackSourceRatio)
            {
                fallbackSourceRatio = detourRatio;
                fallbackSourcePlan = sourcePlan;
            }
        }

        if (reachableSources.Count == 0 && fallbackSourcePlan != null)
        {
            reachableSources.Add(new KeyValuePair<float, HaulerFoodPlan>(
                fallbackSourcePlan.sourcePath.Length,
                fallbackSourcePlan));
        }

        CommunityStorage source = null;
        MapManager.PathResult sourcePath = null;
        Vector3 sourcePosition = Vector3.zero;
        float sourcePriority = float.NegativeInfinity;
        float shortestPathLength = float.PositiveInfinity;
        foreach (KeyValuePair<float, HaulerFoodPlan> reachableSource in reachableSources)
        {
            HaulerFoodPlan sourcePlan = reachableSource.Value;
            if (sourcePlan.priority > sourcePriority
                || (Mathf.Approximately(sourcePlan.priority, sourcePriority)
                    && sourcePlan.sourcePath.Length < shortestPathLength))
            {
                source = sourcePlan.source;
                sourcePriority = sourcePlan.priority;
                shortestPathLength = sourcePlan.sourcePath.Length;
                sourcePath = sourcePlan.sourcePath;
                mapManager.TryGetCommunityStorageEntrancePosition(source, out sourcePosition);
            }
        }

        if (source == null)
        {
            return false;
        }

        if (!TrySelectFoodDestination(
                mapManager,
                sourcePosition,
                out HouseWorkplace destination,
                out HousePlotRecord destinationPlot,
                out MapManager.PathResult destinationPath))
        {
            return false;
        }

        plan = new HaulerFoodPlan
        {
            source = source,
            sourcePath = sourcePath,
            destination = destination,
            destinationPlot = destinationPlot,
            destinationPath = destinationPath,
            priority = totalPriority
        };
        return true;
    }

    private bool TryCreateHaulerItemPlan(
        MapManager mapManager,
        out HaulerItemPlan plan)
    {
        plan = null;
        if (mapManager == null)
        {
            return false;
        }

        if (!GameData.Instance.TryGetJobDefinition(
                JobType.Woodwright,
                out JobDefinition blacksmithDefinition)
            || blacksmithDefinition.productionRecipes == null)
        {
            return false;
        }

        Player player = Player.Instance;
        if (player == null)
        {
            return false;
        }

        HashSet<GameObject> inspectedHouses = new HashSet<GameObject>();
        List<KeyValuePair<float, HaulerItemPlan>> sourceCandidates =
            new List<KeyValuePair<float, HaulerItemPlan>>();

        foreach (VillagerRecord record in player.Villagers)
        {
            Villager blacksmith = record != null ? record.Villager : null;
            if (blacksmith == null
                || !blacksmith.isActiveAndEnabled
                || blacksmith.JobAssignment != JobType.Woodwright)
            {
                continue;
            }

            GameObject sourceHouse = blacksmith.JobWorkplaceHouse != null
                ? blacksmith.JobWorkplaceHouse
                : blacksmith.HomeHouseObject;
            HousePlotRecord sourcePlot = blacksmith.JobWorkplacePlot != null
                ? blacksmith.JobWorkplacePlot
                : blacksmith.HomeHousePlot;
            if (sourceHouse == null
                || sourcePlot == null
                || !inspectedHouses.Add(sourceHouse))
            {
                continue;
            }

            HouseWorkplace sourceStorage = sourceHouse.GetComponent<HouseWorkplace>();
            if (sourceStorage == null || !sourceStorage.IsInitialized)
            {
                continue;
            }

            VillagerItemType sourceItemType = default(VillagerItemType);
            int sourceItemAmount = 0;
            foreach (ProductionRecipeDefinition recipe in blacksmithDefinition.productionRecipes)
            {
                if (recipe == null)
                {
                    continue;
                }

                int availableAmount =
                    sourceStorage.GetAvailableStoredItemAmount(recipe.itemType);
                if (availableAmount > sourceItemAmount)
                {
                    sourceItemType = recipe.itemType;
                    sourceItemAmount = availableAmount;
                }
            }

            if (sourceItemAmount <= 0)
            {
                continue;
            }

            float fullness = (float)sourceStorage.StoredAmount / sourceStorage.Capacity;
            Vector3 sourcePosition = mapManager.GetHouseEntrancePosition(sourcePlot);
            sourceCandidates.Add(new KeyValuePair<float, HaulerItemPlan>(
                Vector2.Distance(villager.transform.position, sourcePosition),
                new HaulerItemPlan
                {
                    source = sourceStorage,
                    sourcePlot = sourcePlot,
                    itemType = sourceItemType,
                    priority = fullness
                }));
        }

        sourceCandidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        List<KeyValuePair<float, HaulerItemPlan>> reachableSources =
            new List<KeyValuePair<float, HaulerItemPlan>>();
        HaulerItemPlan fallbackSource = null;
        float fallbackRatio = float.PositiveInfinity;
        float totalPriority = 0f;
        int sourceCandidateCount = Mathf.Min(
            GameData.Instance.mapSettings.targetPathSearchCandidateLimit,
            sourceCandidates.Count);
        for (int index = 0; index < sourceCandidateCount; index++)
        {
            HaulerItemPlan candidate = sourceCandidates[index].Value;
            if (!mapManager.TryFindPath(
                    villager.transform.position,
                    mapManager.GetHouseEntrancePosition(candidate.sourcePlot),
                    0.1f,
                    out MapManager.PathResult candidatePath,
                    villager.PrioritizesRoadPaths)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            candidate.sourcePath = candidatePath;
            totalPriority += candidate.priority;
            float detourRatio = GetPathDetourRatio(candidatePath);
            if (IsPathWithinDetourRatio(candidatePath))
            {
                reachableSources.Add(new KeyValuePair<float, HaulerItemPlan>(
                    candidatePath.Length,
                    candidate));
            }
            else if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackSource = candidate;
            }
        }

        if (reachableSources.Count == 0 && fallbackSource != null)
        {
            reachableSources.Add(new KeyValuePair<float, HaulerItemPlan>(
                fallbackSource.sourcePath.Length,
                fallbackSource));
        }

        HaulerItemPlan selectedSourcePlan = null;
        foreach (KeyValuePair<float, HaulerItemPlan> candidate in reachableSources)
        {
            if (selectedSourcePlan == null
                || candidate.Value.priority > selectedSourcePlan.priority
                || (Mathf.Approximately(
                        candidate.Value.priority,
                        selectedSourcePlan.priority)
                    && candidate.Value.sourcePath.Length
                        < selectedSourcePlan.sourcePath.Length))
            {
                selectedSourcePlan = candidate.Value;
            }
        }

        if (selectedSourcePlan == null)
        {
            return false;
        }

        Vector3 selectedSourcePosition =
            mapManager.GetHouseEntrancePosition(selectedSourcePlan.sourcePlot);
        if (!TrySelectCommunityStorageWithCapacity(
                mapManager,
                selectedSourcePosition,
                out CommunityStorage destination,
                out MapManager.PathResult destinationPath))
        {
            return false;
        }

        plan = new HaulerItemPlan
        {
            source = selectedSourcePlan.source,
            sourcePlot = selectedSourcePlan.sourcePlot,
            sourcePath = selectedSourcePlan.sourcePath,
            itemType = selectedSourcePlan.itemType,
            destination = destination,
            destinationPath = destinationPath,
            priority = totalPriority
        };
        return true;
    }

    private bool TrySelectFoodDestination(
        MapManager mapManager,
        Vector3 startPosition,
        out HouseWorkplace destination,
        out HousePlotRecord destinationPlot,
        out MapManager.PathResult selectedPath)
    {
        destination = null;
        destinationPlot = null;
        selectedPath = null;
        Player player = Player.Instance;
        if (mapManager == null || player == null)
        {
            return false;
        }

        List<KeyValuePair<float, HaulerFoodPlan>> candidates =
            new List<KeyValuePair<float, HaulerFoodPlan>>();
        HashSet<GameObject> inspectedHouses = new HashSet<GameObject>();
        foreach (VillagerRecord record in player.Villagers)
        {
            Villager resident = record != null ? record.Villager : null;
            GameObject houseObject = resident != null ? resident.HomeHouseObject : null;
            HousePlotRecord housePlot = resident != null ? resident.HomeHousePlot : null;
            if (resident == null
                || !resident.HasHome
                || houseObject == null
                || housePlot == null
                || !inspectedHouses.Add(houseObject))
            {
                continue;
            }

            HouseWorkplace house = houseObject.GetComponent<HouseWorkplace>();
            if (house == null
                || !house.IsInitialized
                || house.RemainingCapacity <= 0)
            {
                continue;
            }

            Vector3 entrancePosition = mapManager.GetHouseEntrancePosition(housePlot);
            candidates.Add(new KeyValuePair<float, HaulerFoodPlan>(
                Vector2.Distance(startPosition, entrancePosition),
                new HaulerFoodPlan
                {
                    destination = house,
                    destinationPlot = housePlot,
                    priority = house.GetStoredResourceAmount(ResourceType.Food)
                }));
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        List<HaulerFoodPlan> reachableCandidates = new List<HaulerFoodPlan>();
        HaulerFoodPlan fallbackCandidate = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(
            GameData.Instance.mapSettings.targetPathSearchCandidateLimit,
            candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            HaulerFoodPlan candidate = candidates[index].Value;
            if (!mapManager.TryFindPath(
                    startPosition,
                    mapManager.GetHouseEntrancePosition(candidate.destinationPlot),
                    0.1f,
                    out MapManager.PathResult candidatePath,
                    villager.PrioritizesRoadPaths)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            candidate.destinationPath = candidatePath;
            float detourRatio = GetPathDetourRatio(candidatePath);
            if (IsPathWithinDetourRatio(candidatePath))
            {
                reachableCandidates.Add(candidate);
            }
            else if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackCandidate = candidate;
            }
        }

        if (reachableCandidates.Count == 0 && fallbackCandidate != null)
        {
            reachableCandidates.Add(fallbackCandidate);
        }

        if (reachableCandidates.Count == 0)
        {
            return false;
        }

        float lowestFoodAmount = float.PositiveInfinity;
        foreach (HaulerFoodPlan candidate in reachableCandidates)
        {
            lowestFoodAmount = Mathf.Min(lowestFoodAmount, candidate.priority);
        }

        float shortestPathLength = float.PositiveInfinity;
        foreach (HaulerFoodPlan candidate in reachableCandidates)
        {
            if (Mathf.Approximately(candidate.priority, lowestFoodAmount)
                && candidate.destinationPath != null
                && candidate.destinationPath.Length < shortestPathLength)
            {
                shortestPathLength = candidate.destinationPath.Length;
                destination = candidate.destination;
                destinationPlot = candidate.destinationPlot;
                selectedPath = candidate.destinationPath;
            }
        }

        return destination != null;
    }

    private bool TrySelectCommunityStorageWithCapacity(
        MapManager mapManager,
        Vector3 startPosition,
        out CommunityStorage destination,
        out MapManager.PathResult selectedPath)
    {
        destination = null;
        selectedPath = null;
        List<KeyValuePair<float, CommunityStorage>> candidates =
            new List<KeyValuePair<float, CommunityStorage>>();
        foreach (CommunityStorage candidate in mapManager.CommunityStorages)
        {
            if (candidate == null
                || !candidate.isActiveAndEnabled
                || candidate.RemainingCapacity <= 0
                || !mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition))
            {
                continue;
            }

            candidates.Add(new KeyValuePair<float, CommunityStorage>(
                Vector2.Distance(startPosition, entrancePosition),
                candidate));
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        CommunityStorage fallbackStorage = null;
        MapManager.PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(
            GameData.Instance.mapSettings.targetPathSearchCandidateLimit,
            candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            CommunityStorage candidate = candidates[index].Value;
            if (!mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition)
                || !mapManager.TryFindPath(
                    startPosition,
                    entrancePosition,
                    0.1f,
                    out MapManager.PathResult candidatePath,
                    villager.PrioritizesRoadPaths)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            float detourRatio = GetPathDetourRatio(candidatePath);
            if (IsPathWithinDetourRatio(candidatePath))
            {
                destination = candidate;
                selectedPath = candidatePath;
                return true;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackStorage = candidate;
                fallbackPath = candidatePath;
            }
        }

        destination = fallbackStorage;
        selectedPath = fallbackPath;
        return destination != null;
    }

    private static float GetPathDetourRatio(MapManager.PathResult path)
    {
        float straightLineDistance = Vector2.Distance(path.StartPosition, path.Destination);
        if (straightLineDistance <= Mathf.Epsilon)
        {
            return path.Length <= Mathf.Epsilon ? 1f : float.PositiveInfinity;
        }

        return path.Length / straightLineDistance;
    }

    private static bool IsPathWithinDetourRatio(MapManager.PathResult path)
    {
        return path != null
            && GameData.Instance.mapSettings != null
            && GetPathDetourRatio(path)
                <= GameData.Instance.mapSettings.targetPathDetourRatio;
    }

    private bool UpdateFoodPickup(MapManager mapManager)
    {
        if (haulerFoodSource == null
            || haulerFoodDestination == null
            || haulerFoodDestinationPlot == null
            || !haulerFoodSource.isActiveAndEnabled)
        {
            ClearHaulerTargets();
            return false;
        }

        if (!mapManager.TryGetCommunityStorageEntrancePosition(
                haulerFoodSource,
                out Vector3 sourcePosition))
        {
            ClearHaulerTargets();
            return false;
        }

        bool reachedFoodSource = villager.MoveToPosition(
            sourcePosition,
            0.1f,
            haulerFoodSourcePath);
        haulerFoodSourcePath = null;
        if (!reachedFoodSource)
        {
            return true;
        }

        villager.StopForagingMovement();
        int sourceFoodAmount = haulerFoodSource.GetAmount(ResourceType.Food);
        int destinationCapacity = haulerFoodDestination.RemainingCapacity;
        if (sourceFoodAmount <= 0 || destinationCapacity <= 0)
        {
            ClearHaulerTargets();
            return false;
        }

        int batchAmount = Mathf.Max(
            1,
            Mathf.CeilToInt(
                sourceFoodAmount / (float)haulerSettings.foodUnitsPerBatchStep));
        int requestedAmount = Mathf.Min(
            sourceFoodAmount,
            destinationCapacity,
            batchAmount);
        if (mapManager.TryWithdrawCommunityStorage(
                haulerFoodSource,
                ResourceType.Food,
                requestedAmount,
                out int withdrawnAmount))
        {
            haulerCarriedFoodAmount = withdrawnAmount;
            haulerFoodSource = null;
            return UpdateFoodDelivery(mapManager);
        }

        ClearHaulerTargets();
        return false;
    }

    private bool UpdateFoodDelivery(MapManager mapManager)
    {
        if (haulerFoodDestination == null
            || haulerFoodDestinationPlot == null
            || !haulerFoodDestination.isActiveAndEnabled
            || haulerFoodDestination.RemainingCapacity <= 0)
        {
            if (Time.time < nextHaulerSearchTime)
            {
                return true;
            }

            if (!isHaulerFoodDestinationSearchPending)
            {
                isHaulerFoodDestinationSearchPending = true;
                villager.SetPathfindingDecisionWaiting(true);
                mapManager.EnqueuePathfindingRequest(
                    this,
                    "hauler-food-destination",
                    () =>
                    {
                        isHaulerFoodDestinationSearchPending = false;
                        if (!villager.isActiveAndEnabled)
                        {
                            return;
                        }

                        villager.SetPathfindingDecisionWaiting(false);
                        if (!TrySelectFoodDestination(
                                mapManager,
                                villager.transform.position,
                                out haulerFoodDestination,
                                out haulerFoodDestinationPlot,
                                out haulerFoodDestinationPath))
                        {
                            nextHaulerSearchTime =
                                Time.time + haulerSettings.searchRetrySeconds;
                            return;
                        }

                        nextHaulerSearchTime = 0f;
                    });
            }

            return true;
        }

        bool reachedFoodDestination = villager.MoveToHouseWorkPosition(
            mapManager,
            haulerFoodDestinationPlot,
            haulerFoodDestinationPath);
        haulerFoodDestinationPath = null;
        if (!reachedFoodDestination)
        {
            return true;
        }

        villager.StopForagingMovement();
        int amount = Mathf.Min(
            haulerCarriedFoodAmount,
            haulerFoodDestination.RemainingCapacity);
        if (amount <= 0
            || !haulerFoodDestination.TryStoreResource(ResourceType.Food, amount))
        {
            haulerFoodDestination = null;
            haulerFoodDestinationPlot = null;
            return true;
        }

        haulerCarriedFoodAmount -= amount;
        if (haulerCarriedFoodAmount == 0)
        {
            lastHaulerTask = HaulerTaskType.Food;
            ClearHaulerTargets();
        }
        else
        {
            haulerFoodDestination = null;
            haulerFoodDestinationPlot = null;
        }

        return true;
    }

    private bool UpdateItemPickup(MapManager mapManager)
    {
        if (haulerItemSource == null
            || haulerItemSourcePlot == null
            || !haulerItemSource.isActiveAndEnabled
            || haulerItemDestination == null
            || !haulerItemDestination.isActiveAndEnabled)
        {
            ClearHaulerTargets();
            return false;
        }

        bool reachedItemSource = villager.MoveToHouseWorkPosition(
            mapManager,
            haulerItemSourcePlot,
            haulerItemSourcePath);
        haulerItemSourcePath = null;
        if (!reachedItemSource)
        {
            return true;
        }

        villager.StopForagingMovement();
        int requestedAmount = Mathf.Min(
            haulerItemSource.GetAvailableStoredItemAmount(haulerItemType),
            haulerItemDestination.RemainingCapacity);
        if (requestedAmount <= 0
            || !haulerItemSource.TryWithdrawStoredItem(
                haulerItemType,
                requestedAmount,
                out int withdrawnAmount))
        {
            ClearHaulerTargets();
            return false;
        }

        haulerCarriedItemType = haulerItemType;
        haulerCarriedItemAmount = withdrawnAmount;
        haulerItemSource = null;
        return UpdateItemDelivery(mapManager);
    }

    private bool UpdateItemDelivery(MapManager mapManager)
    {
        if (haulerItemDestination == null
            || !haulerItemDestination.isActiveAndEnabled
            || haulerItemDestination.RemainingCapacity <= 0)
        {
            if (Time.time < nextHaulerSearchTime)
            {
                return true;
            }

            if (!isHaulerItemDestinationSearchPending)
            {
                isHaulerItemDestinationSearchPending = true;
                villager.SetPathfindingDecisionWaiting(true);
                mapManager.EnqueuePathfindingRequest(
                    this,
                    "hauler-item-destination",
                    () =>
                    {
                        isHaulerItemDestinationSearchPending = false;
                        if (!villager.isActiveAndEnabled)
                        {
                            return;
                        }

                        villager.SetPathfindingDecisionWaiting(false);
                        if (!TrySelectCommunityStorageWithCapacity(
                                mapManager,
                                villager.transform.position,
                                out haulerItemDestination,
                                out haulerItemDestinationPath))
                        {
                            nextHaulerSearchTime =
                                Time.time + haulerSettings.searchRetrySeconds;
                            return;
                        }

                        nextHaulerSearchTime = 0f;
                    });
            }

            return true;
        }

        if (!mapManager.TryGetCommunityStorageEntrancePosition(
                haulerItemDestination,
                out Vector3 destinationPosition))
        {
            haulerItemDestination = null;
            return true;
        }

        bool reachedItemDestination = villager.MoveToPosition(
            destinationPosition,
            0.1f,
            haulerItemDestinationPath);
        haulerItemDestinationPath = null;
        if (!reachedItemDestination)
        {
            return true;
        }

        villager.StopForagingMovement();
        int amount = Mathf.Min(
            haulerCarriedItemAmount,
            haulerItemDestination.RemainingCapacity);
        if (amount <= 0
            || !mapManager.TryDepositCommunityStorageItem(
                haulerItemDestination,
                haulerCarriedItemType.Value,
                amount))
        {
            haulerItemDestination = null;
            return true;
        }

        haulerCarriedItemAmount -= amount;
        if (haulerCarriedItemAmount == 0)
        {
            haulerCarriedItemType = null;
            lastHaulerTask = HaulerTaskType.Items;
            ClearHaulerTargets();
        }
        else
        {
            haulerItemDestination = null;
        }

        return true;
    }

    private void ClearHaulerTargets()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.CancelPathfindingRequest(this, "hauler-plan");
            mapManager.CancelPathfindingRequest(this, "hauler-food-destination");
            mapManager.CancelPathfindingRequest(this, "hauler-item-destination");
        }

        if (isHaulerSearchPending
            || isHaulerFoodDestinationSearchPending
            || isHaulerItemDestinationSearchPending)
        {
            villager.SetPathfindingDecisionWaiting(false);
        }

        isHaulerSearchPending = false;
        isHaulerFoodDestinationSearchPending = false;
        isHaulerItemDestinationSearchPending = false;
        hasHaulerPlanResult = false;
        queuedHaulerFoodPlan = null;
        queuedHaulerItemPlan = null;
        activeHaulerTask = HaulerTaskType.None;
        nextHaulerSearchTime = 0f;
        haulerFoodSource = null;
        haulerFoodSourcePath = null;
        haulerFoodDestination = null;
        haulerFoodDestinationPlot = null;
        haulerFoodDestinationPath = null;
        haulerItemSource = null;
        haulerItemSourcePlot = null;
        haulerItemSourcePath = null;
        haulerItemDestination = null;
        haulerItemDestinationPath = null;
    }

    public void UpdateRequiredItemAvailability()
    {
        if (jobDefinition == null || villager == null)
        {
            return;
        }

        if (villager.HousingState != VillagerHousingState.Housed)
        {
            ReleaseRequiredItemPickup();
            ClearRequiredItemWaiting();
            return;
        }

        if (!jobDefinition.requiresEquippedItem
            || !jobDefinition.requiredEquippedItemType.HasValue)
        {
            ClearRequiredItemWaiting();
            return;
        }

        VillagerItemType requiredItemType = jobDefinition.requiredEquippedItemType.Value;
        if (villager.EquippedItem == requiredItemType
            || villager.GetInventoryItemCount(requiredItemType) > 0)
        {
            ClearRequiredItemWaiting();
            return;
        }

        if (requiredItemWorkplace != null || isApproachingRequiredItem)
        {
            isWaitingForRequiredItem = false;
            hasRequiredItemAvailable = false;
            return;
        }

        if (!isWaitingForRequiredItem)
        {
            nextRequiredItemSearchTime = Time.time;
        }

        if (Time.time < nextRequiredItemSearchTime)
        {
            return;
        }

        EnterRequiredItemWait(
            Time.time + jobDefinition.resourceSearchRetrySeconds,
            true);
    }

    private bool TryEnsureRequiredItemEquipped()
    {
        if (!jobDefinition.requiresEquippedItem)
        {
            ClearRequiredItemWaiting();
            return true;
        }

        if (!jobDefinition.requiredEquippedItemType.HasValue)
        {
            Debug.LogError(
                "Job '" + jobDefinition.jobType
                + "' requires an item but has no required item type.",
                this);
            return false;
        }

        VillagerItemType requiredItemType = jobDefinition.requiredEquippedItemType.Value;
        if (villager.EquippedItem == requiredItemType)
        {
            ReleaseRequiredItemPickup();
            ClearRequiredItemWaiting();
            return true;
        }

        ReleaseForagingResource(MapManager.Instance);
        if (villager.GetInventoryItemCount(requiredItemType) > 0)
        {
            if (!villager.EquipItem(requiredItemType))
            {
                Debug.LogError(
                    "Could not equip required job item '" + requiredItemType + "'.",
                    villager);
                return false;
            }

            ReleaseRequiredItemPickup();
            ClearRequiredItemWaiting();
            return true;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            ReleaseRequiredItemPickup();
            WaitForRequiredItem();
            return false;
        }

        if (requiredItemWorkplace == null)
        {
            ReleaseRequiredItemPickup();
            if (!hasRequiredItemAvailable && Time.time < nextRequiredItemSearchTime)
            {
                EnterRequiredItemWait(nextRequiredItemSearchTime);
                return false;
            }

            if (!isRequiredItemSearchPending)
            {
                isRequiredItemSearchPending = true;
                villager.SetPathfindingDecisionWaiting(true);
                mapManager.EnqueuePathfindingRequest(
                    this,
                    "required-item-source",
                    () =>
                    {
                        isRequiredItemSearchPending = false;
                        if (!villager.isActiveAndEnabled)
                        {
                            return;
                        }

                        villager.SetPathfindingDecisionWaiting(false);
                        if (jobDefinition == null
                            || !jobDefinition.requiredEquippedItemType.HasValue
                            || jobDefinition.requiredEquippedItemType.Value != requiredItemType
                            || requiredItemWorkplace != null)
                        {
                            return;
                        }

                        if (mapManager.TryReserveHouseItem(
                                villager,
                                requiredItemType,
                                out requiredItemWorkplace,
                                out requiredItemHousePlot,
                                out requiredItemPath))
                        {
                            isWaitingForRequiredItem = false;
                            hasRequiredItemAvailable = false;
                            return;
                        }

                        if (mapManager.GetCommunityStorageItemAmount(requiredItemType) > 0
                            && villager.TryBeginCommunityStorageItemWithdrawal(requiredItemType))
                        {
                            isWaitingForRequiredItem = false;
                            hasRequiredItemAvailable = false;
                            return;
                        }

                        WaitForRequiredItem();
                    });
            }

            return false;
        }

        if (!requiredItemWorkplace.isActiveAndEnabled
            || requiredItemHousePlot == null)
        {
            ReleaseRequiredItemPickup();
            WaitForRequiredItem();
            villager.StopForagingMovement();
            return false;
        }

        Vector3 entrancePosition =
            mapManager.GetHouseEntrancePosition(requiredItemHousePlot);
        if (isApproachingRequiredItem
            && villager.HasFailedPathRequestForAction
            && Vector2.Distance(villager.transform.position, entrancePosition) > 0.1f)
        {
            ReleaseRequiredItemPickup();
            WaitForRequiredItem();
            villager.StopForagingMovement();
            return false;
        }

        bool reachedRequiredItemHouse = villager.MoveToHouseWorkPosition(
            mapManager,
            requiredItemHousePlot,
            requiredItemPath);
        requiredItemPath = null;
        if (!reachedRequiredItemHouse)
        {
            isApproachingRequiredItem = true;
            return false;
        }

        if (!requiredItemWorkplace.TryWithdrawReservedItem(
                villager,
                out VillagerItemType withdrawnItemType))
        {
            ReleaseRequiredItemPickup();
            WaitForRequiredItem();
            return false;
        }

        HouseWorkplace sourceWorkplace = requiredItemWorkplace;
        ReleaseRequiredItemPickup();
        if (!villager.AddInventoryItem(withdrawnItemType, 1))
        {
            if (!sourceWorkplace.TryStoreItem(withdrawnItemType, 1))
            {
                Debug.LogError(
                    "Could not restore a required item after the villager could not add it to inventory.",
                    sourceWorkplace);
            }

            WaitForRequiredItem();
            Debug.LogError(
                "Could not add required job item '" + withdrawnItemType + "' to villager inventory.",
                villager);
            return false;
        }

        if (!villager.EquipItem(withdrawnItemType))
        {
            Debug.LogError(
                "Could not equip required job item '" + withdrawnItemType + "' after pickup.",
                villager);
            return false;
        }

        ClearRequiredItemWaiting();
        return true;
    }

    private void WaitForRequiredItem()
    {
        EnterRequiredItemWait(Time.time + jobDefinition.resourceSearchRetrySeconds);
    }

    private void EnterRequiredItemWait(
        float nextSearchTime,
        bool rememberAvailability = false)
    {
        bool availabilityWasChecked = TryCheckRequiredItemAvailability(
            jobDefinition.requiredEquippedItemType.Value,
            out bool itemAvailable);
        bool shouldReportMissingItem = availabilityWasChecked
            && !itemAvailable
            && !hasReportedMissingRequiredItem;

        isWaitingForRequiredItem = true;
        hasRequiredItemAvailable = rememberAvailability
            && availabilityWasChecked
            && itemAvailable;
        nextRequiredItemSearchTime = nextSearchTime;

        if (availabilityWasChecked && itemAvailable)
        {
            hasReportedMissingRequiredItem = false;
        }

        if (shouldReportMissingItem)
        {
            MessageSystem.SendVillagerMessage(
                villager,
                "I don't have the " + jobDefinition.requiredEquippedItemType.Value
                    + " I need to do this job.");
            hasReportedMissingRequiredItem = true;
        }
    }

    private bool TryCheckRequiredItemAvailability(
        VillagerItemType itemType,
        out bool itemAvailable)
    {
        itemAvailable = false;
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            return false;
        }

        itemAvailable = mapManager.HasAvailableHouseItem(villager, itemType)
            || villager.HasReachableCommunityStorageItem(itemType);
        return true;
    }

    private void ClearRequiredItemWaiting()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.CancelPathfindingRequest(this, "required-item-source");
        }

        if (isRequiredItemSearchPending)
        {
            villager.SetPathfindingDecisionWaiting(false);
        }

        isRequiredItemSearchPending = false;
        isWaitingForRequiredItem = false;
        hasRequiredItemAvailable = false;
        hasReportedMissingRequiredItem = false;
        nextRequiredItemSearchTime = 0f;
    }

    private void ReleaseRequiredItemPickup()
    {
        if (requiredItemWorkplace != null)
        {
            requiredItemWorkplace.ReleaseStoredItemReservation(villager);
        }

        requiredItemWorkplace = null;
        requiredItemHousePlot = null;
        requiredItemPath = null;
        isApproachingRequiredItem = false;
    }

    private HouseWorkplace GetProductiveHouseStorage()
    {
        GameObject houseObject = workplaceHouse != null
            ? workplaceHouse
            : villager.HomeHouseObject;
        MapManager mapManager = MapManager.Instance;
        if (houseObject == null || mapManager == null)
        {
            return null;
        }

        return mapManager.GetOrCreateHouseWorkplace(houseObject);
    }

    private bool UpdateProduction()
    {
        if (!jobDefinition.needsAnnex && workplaceHouse == null)
        {
            workplaceHouse = villager.HomeHouseObject;
            workplacePlot = villager.HomeHousePlot;
            if (workplaceHouse == null || workplacePlot == null)
            {
                return false;
            }
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || workplacePlot == null || workplaceHouse == null)
        {
            return false;
        }

        HouseWorkplace workplace = mapManager.GetOrCreateHouseWorkplace(workplaceHouse);
        if (workplace == null)
        {
            return false;
        }

        if (selectedProductionRecipe == null)
        {
            if (hasPendingProductionProgress)
            {
                GameData.Instance.TryGetProductionRecipe(
                    jobAssignment,
                    pendingProductionItemType,
                    out selectedProductionRecipe);
            }
            else if (workplace.HasProductionProgress)
            {
                GameData.Instance.TryGetProductionRecipe(
                    jobAssignment,
                    workplace.ProductionItemType,
                    out selectedProductionRecipe);
            }
            else
            {
                selectedProductionRecipe = SelectProductionRecipe(mapManager);
            }
        }

        if (selectedProductionRecipe == null)
        {
            villager.StopForagingMovement();
            return true;
        }

        if (workplace.RemainingCapacity
            < selectedProductionRecipe.outputAmount
                + GetMaximumStoneCraftingByproductAmount(selectedProductionRecipe))
        {
            villager.StopForagingMovement();
            return true;
        }

        foreach (ResourceCost input in selectedProductionRecipe.inputCosts)
        {
            int missingAmount = input.amount
                - villager.GetResourceInventoryAmountForJob(input.resourceType);
            if (missingAmount <= 0)
            {
                continue;
            }

            if (mapManager.GetCommunityStorageAmount(input.resourceType) > 0
                && villager.TryBeginJobInputWithdrawal(input.resourceType, missingAmount))
            {
                return true;
            }

            villager.StopForagingMovement();
            return true;
        }

        if (!workplace.CanStoreItem(
                selectedProductionRecipe.itemType,
                selectedProductionRecipe.outputAmount)
            || workplace.RemainingCapacity
                < selectedProductionRecipe.outputAmount
                    + GetMaximumStoneCraftingByproductAmount(selectedProductionRecipe))
        {
            return true;
        }

        HouseVisual houseVisual = workplaceHouse.GetComponent<HouseVisual>();
        if (workplaceHouse == villager.HomeHouseObject
            && workplacePlot == villager.HomeHousePlot)
        {
            if (!villager.MoveToHomeAnnexWorkPosition(mapManager, workplacePlot, houseVisual))
            {
                return true;
            }
        }
        else if (!villager.MoveToHouseWorkPosition(mapManager, workplacePlot))
        {
            return true;
        }

        if (villager.IsAtHomeAnnexWorkPosition)
        {
            isWorkingAtHomeAnnexThisFrame = true;
        }

        if (workMotionTimer > 0f)
        {
            workMotionTimer -= Time.deltaTime;
        }

        if (workMotionTimer <= 0f)
        {
            villager.PlayJobWorkAnimation(jobDefinition, selectedProductionRecipe.itemType);
            workMotionTimer = jobDefinition.workMotionIntervalSeconds;
        }

        if (hasPendingProductionProgress)
        {
            if (pendingProductionItemType != selectedProductionRecipe.itemType
                || !workplace.RestoreProductionProgress(
                    pendingProductionItemType,
                    pendingProductionDurationSeconds,
                    pendingProductionProgressSeconds))
            {
                Debug.LogError("Could not resume the saved production operation.", villager);
                return true;
            }

            hasPendingProductionProgress = false;
        }

        workplace.AdvanceProduction(
            selectedProductionRecipe.itemType,
            selectedProductionRecipe.productionDurationSeconds,
            Time.deltaTime);
        if (!workplace.IsProductionComplete(selectedProductionRecipe.itemType))
        {
            return true;
        }

        if (!workplace.CanStoreItem(
                selectedProductionRecipe.itemType,
                selectedProductionRecipe.outputAmount))
        {
            return true;
        }

        if (!villager.TryRemoveResourceCostsForJob(selectedProductionRecipe.inputCosts))
        {
            Debug.LogError("Woodwright could not consume the configured production inputs.", villager);
            return true;
        }

        foreach (ResourceCost input in selectedProductionRecipe.inputCosts)
        {
            jobInputStock[input.resourceType] = Mathf.Max(
                0,
                GetJobInputStockAmount(input.resourceType) - input.amount);
        }

        if (!workplace.TryStoreItem(
                selectedProductionRecipe.itemType,
                selectedProductionRecipe.outputAmount))
        {
            Debug.LogError("Could not store the produced item at the workplace.", workplaceHouse);
            return true;
        }

        if (UsesStoneForProduction(selectedProductionRecipe))
        {
            StoneCraftingByproductSettings byproductSettings =
                GameData.Instance.stoneCraftingByproductSettings;
            StoreStoneCraftingByproduct(
                workplace,
                ResourceType.Copper,
                byproductSettings.copperChance);
            StoreStoneCraftingByproduct(
                workplace,
                ResourceType.Tin,
                byproductSettings.tinChance);
        }

        workplace.CompleteProduction(selectedProductionRecipe.itemType);
        selectedProductionRecipe = null;
        return true;
    }

    private static int GetMaximumStoneCraftingByproductAmount(
        ProductionRecipeDefinition recipe)
    {
        if (!UsesStoneForProduction(recipe))
        {
            return 0;
        }

        StoneCraftingByproductSettings settings =
            GameData.Instance.stoneCraftingByproductSettings;
        return (settings.copperChance > 0f ? 1 : 0)
            + (settings.tinChance > 0f ? 1 : 0);
    }

    private static bool UsesStoneForProduction(ProductionRecipeDefinition recipe)
    {
        if (recipe == null || recipe.inputCosts == null)
        {
            return false;
        }

        foreach (ResourceCost input in recipe.inputCosts)
        {
            if (input != null
                && input.resourceType == ResourceType.Stone
                && input.amount > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static void StoreStoneCraftingByproduct(
        HouseWorkplace workplace,
        ResourceType resourceType,
        float chance)
    {
        if (chance <= 0f || UnityEngine.Random.value > chance)
        {
            return;
        }

        if (!workplace.TryStoreResource(resourceType, 1))
        {
            Debug.LogError(
                "Could not store a stone-crafting mineral byproduct at the workplace.",
                workplace.gameObject);
        }
    }

    private ProductionRecipeDefinition SelectProductionRecipe(MapManager mapManager)
    {
        List<ProductionRecipeDefinition> inventoryCandidates =
            new List<ProductionRecipeDefinition>();
        foreach (ProductionRecipeDefinition recipe in jobDefinition.productionRecipes)
        {
            if (CanAffordRecipeFromInventory(recipe))
            {
                inventoryCandidates.Add(recipe);
            }
        }

        List<ProductionRecipeDefinition> candidates = inventoryCandidates;
        if (candidates.Count == 0)
        {
            candidates = new List<ProductionRecipeDefinition>();
            foreach (ProductionRecipeDefinition recipe in jobDefinition.productionRecipes)
            {
                if (CanAffordRecipeFromTown(recipe, mapManager))
                {
                    candidates.Add(recipe);
                }
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        int lowestStoredAmount = int.MaxValue;
        List<ProductionRecipeDefinition> leastStoredCandidates =
            new List<ProductionRecipeDefinition>();
        foreach (ProductionRecipeDefinition candidate in candidates)
        {
            int storedAmount = mapManager.GetTownStoredItemAmount(candidate.itemType);
            if (storedAmount < lowestStoredAmount)
            {
                lowestStoredAmount = storedAmount;
                leastStoredCandidates.Clear();
            }

            if (storedAmount == lowestStoredAmount)
            {
                leastStoredCandidates.Add(candidate);
            }
        }

        return leastStoredCandidates[
            UnityEngine.Random.Range(0, leastStoredCandidates.Count)];
    }

    private bool CanAffordRecipeFromInventory(ProductionRecipeDefinition recipe)
    {
        foreach (ResourceCost input in recipe.inputCosts)
        {
            if (villager.GetResourceInventoryAmountForJob(input.resourceType) < input.amount)
            {
                return false;
            }
        }

        return true;
    }

    private bool CanAffordRecipeFromTown(
        ProductionRecipeDefinition recipe,
        MapManager mapManager)
    {
        foreach (ResourceCost input in recipe.inputCosts)
        {
            int availableAmount = villager.GetResourceInventoryAmountForJob(input.resourceType)
                + mapManager.GetCommunityStorageAmount(input.resourceType);
            if (availableAmount < input.amount)
            {
                return false;
            }
        }

        return true;
    }

    internal void OnJobInputsWithdrawn(ResourceType resourceType, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        if (jobInputStock.TryGetValue(resourceType, out int currentAmount))
        {
            jobInputStock[resourceType] = currentAmount + amount;
        }
        else
        {
            jobInputStock.Add(resourceType, amount);
        }
    }

    private int GetJobInputStockAmount(ResourceType resourceType)
    {
        return jobInputStock.TryGetValue(resourceType, out int amount) ? amount : 0;
    }

    private void UpdateWorkplacePreparation()
    {
        if (workplaceStage == WorkplaceStage.None && !TrySelectWorkplace())
        {
            villager.StopForagingMovement();
            return;
        }

        switch (workplaceStage)
        {
            case WorkplaceStage.GatheringMaterials:
                UpdateWorkplaceMaterialGathering();
                break;
            case WorkplaceStage.BuildingHouseStageOne:
                if (UpdateWorkplaceConstructionStage(houseSettings.firstConstructionDurationSeconds))
                {
                    ShowWorkplaceConstructionStageTwo();
                }
                break;
            case WorkplaceStage.HouseConstructionBreak:
                villager.StopForagingMovement();
                workplaceConstructionTimer += Time.deltaTime;
                if (workplaceConstructionTimer >= houseSettings.constructionBreakDurationSeconds)
                {
                    workplaceStage = WorkplaceStage.BuildingHouseStageTwo;
                    workplaceConstructionTimer = 0f;
                    workplaceHammeringTimer = 0f;
                    BeginConstructionWorkStep(houseSettings.secondConstructionDurationSeconds);
                    villager.SetJobBehavior(
                        GetHomeAwareConstructionBehavior(VillagerBehaviorMode.Building),
                        houseSettings.secondConstructionDurationSeconds);
                }
                break;
            case WorkplaceStage.BuildingHouseStageTwo:
                if (UpdateWorkplaceConstructionStage(houseSettings.secondConstructionDurationSeconds))
                {
                    FinishWorkplaceHouseConstruction();
                }
                break;
            case WorkplaceStage.RenovatingAnnex:
                if (UpdateWorkplaceConstructionStage(houseSettings.secondConstructionDurationSeconds))
                {
                    FinishWorkplaceAnnexRenovation();
                }
                break;
        }
    }

    private bool TrySelectWorkplace()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            return false;
        }

        GameObject homeHouse = villager.HomeHouseObject;
        if (villager.HousingState == VillagerHousingState.Housed
            && homeHouse != null
            && villager.HomeHousePlot != null
            && mapManager.TryReserveWorkplaceAnnex(homeHouse, villager))
        {
            SetWorkplaceHouse(homeHouse, villager.HomeHousePlot, false);
            if (HasWorkplaceAnnex())
            {
                workplaceStage = WorkplaceStage.Ready;
            }
            else
            {
                BeginAnnexRenovation();
            }

            return true;
        }

        if (mapManager.TryClaimAvailableWorkplaceHouse(
                villager,
                out HousePlotRecord availablePlot,
                out GameObject availableHouse))
        {
            SetWorkplaceHouse(availableHouse, availablePlot, true);
            if (HasWorkplaceAnnex())
            {
                workplaceStage = WorkplaceStage.Ready;
            }
            else
            {
                BeginAnnexRenovation();
            }

            return true;
        }

        isSeparateWorkplace = true;
        if (!mapManager.TryClaimWorkplaceHousePlot(
                villager,
                houseSettings.defaultHouseDimensions,
                out HousePlotRecord newPlot))
        {
            return false;
        }

        Player player = Player.Instance;
        if (player == null)
        {
            Debug.LogError("Cannot build a workplace house without an active Player.", villager);
            mapManager.ReleaseWorkplaceHouse(villager);
            isSeparateWorkplace = false;
            return false;
        }

        GameObject newHouse = player.PlaceClaimedSpace(newPlot);
        if (newHouse == null)
        {
            mapManager.ReleaseWorkplaceHouse(villager);
            isSeparateWorkplace = false;
            return false;
        }

        HouseVisual houseVisual = newHouse.GetComponent<HouseVisual>();
        if (houseVisual == null)
        {
            houseVisual = newHouse.AddComponent<HouseVisual>();
        }

        SetWorkplaceHouse(newHouse, newPlot, true);
        mapManager.SetWorkplaceHouseObject(villager, newHouse);
        if (!mapManager.TryReserveWorkplaceAnnex(newHouse, villager))
        {
            mapManager.ReleaseWorkplaceHouse(villager);
            workplaceHouse = null;
            workplacePlot = null;
            workplaceStage = WorkplaceStage.None;
            return false;
        }

        workplaceHouseDefinition =
            houseDefinitions[UnityEngine.Random.Range(0, houseDefinitions.Length)];
        workplaceProjectCosts = CombineResourceCosts(
            houseSettings.baseHouseCosts,
            annexRenovationCosts);
        isBuildingNewWorkplaceHouse = true;
        workplaceStage = WorkplaceStage.GatheringMaterials;
        return true;
    }

    private void SetWorkplaceHouse(
        GameObject houseObject,
        HousePlotRecord housePlot,
        bool isSeparate)
    {
        workplaceHouse = houseObject;
        workplacePlot = housePlot;
        isSeparateWorkplace = isSeparate;
        workplaceHouseDefinition = houseObject.GetComponent<HouseVisual>() != null
            ? houseObject.GetComponent<HouseVisual>().Definition
            : null;
    }

    private VillagerBehaviorMode GetHomeAwareConstructionBehavior(
        VillagerBehaviorMode fallbackBehavior)
    {
        return workplaceHouse != null && workplaceHouse == villager.HomeHouseObject
            ? VillagerBehaviorMode.WorkingOnHome
            : fallbackBehavior;
    }

    private bool HasWorkplaceAnnex()
    {
        HouseVisual houseVisual = workplaceHouse != null
            ? workplaceHouse.GetComponent<HouseVisual>()
            : null;
        return houseVisual != null && houseVisual.HasAnnex;
    }

    private void BeginAnnexRenovation()
    {
        workplaceProjectCosts = annexRenovationCosts;
        isBuildingNewWorkplaceHouse = false;
        workplaceStage = WorkplaceStage.GatheringMaterials;
    }

    private void UpdateWorkplaceMaterialGathering()
    {
        ResourceCost missingCost = FindMissingCost(workplaceProjectCosts);
        if (missingCost != null)
        {
            int missingAmount = missingCost.amount
                - villager.GetResourceInventoryAmountForJob(missingCost.resourceType);
            if (!villager.TryBeginWorkplaceMaterialsWithdrawal(
                    missingCost.resourceType,
                    missingAmount))
            {
                villager.TryGatherWorkplaceResource(missingCost.resourceType, missingAmount);
            }

            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (!villager.MoveToHouseWorkPosition(mapManager, workplacePlot))
        {
            return;
        }

        if (!villager.TryRemoveResourceCostsForJob(workplaceProjectCosts))
        {
            Debug.LogError("Villager reached a workplace without its required materials.", villager);
            return;
        }

        workplacePlot.storedMaterials = CopyCosts(workplaceProjectCosts);
        if (isBuildingNewWorkplaceHouse)
        {
            StartWorkplaceHouseConstruction();
        }
        else
        {
            StartWorkplaceAnnexRenovation();
        }
    }

    private void StartWorkplaceHouseConstruction()
    {
        MapManager mapManager = MapManager.Instance;
        HouseVisual houseVisual = workplaceHouse.GetComponent<HouseVisual>();
        float visualWidth = villager.GetHouseVisualWidth(
            mapManager,
            workplacePlot,
            workplaceHouseDefinition);
        houseVisual.ShowConstructionStage(
            houseBuildStageOneSprites,
            houseBuildStageOneColors,
            visualWidth,
            workplaceHouseDefinition.visualOffset,
            workplaceHouseDefinition.sortingAnchorOffset,
            false);
        mapManager.NotifyWorkplaceConstructionStarted(villager);
        BeginConstructionWorkStep(houseSettings.firstConstructionDurationSeconds);
        workplaceStage = WorkplaceStage.BuildingHouseStageOne;
        workplaceConstructionTimer = 0f;
        workplaceHammeringTimer = 0f;
        villager.SetJobBehavior(
            GetHomeAwareConstructionBehavior(VillagerBehaviorMode.Building),
            houseSettings.firstConstructionDurationSeconds);
    }

    private void ShowWorkplaceConstructionStageTwo()
    {
        HouseConstructionSite constructionSite = GetConstructionSite();
        if (constructionSite != null)
        {
            constructionSite.EndWorkStep();
        }

        HouseVisual houseVisual = workplaceHouse.GetComponent<HouseVisual>();
        houseVisual.ShowConstructionStage(
            houseBuildStageTwoSprites,
            houseBuildStageTwoColors,
            villager.GetHouseVisualWidth(
                MapManager.Instance,
                workplacePlot,
                workplaceHouseDefinition),
            workplaceHouseDefinition.visualOffset,
            workplaceHouseDefinition.sortingAnchorOffset,
            true);
        workplaceStage = WorkplaceStage.HouseConstructionBreak;
        workplaceConstructionTimer = 0f;
        workplaceHammeringTimer = 0f;
        villager.SetJobBehavior(
            GetHomeAwareConstructionBehavior(VillagerBehaviorMode.Idle),
            houseSettings.constructionBreakDurationSeconds);
    }

    private void FinishWorkplaceHouseConstruction()
    {
        HouseConstructionSite constructionSite = GetConstructionSite();
        if (constructionSite != null)
        {
            constructionSite.EndWorkStep();
        }

        float visualWidth = villager.GetHouseVisualWidth(
            MapManager.Instance,
            workplacePlot,
            workplaceHouseDefinition);
        HouseVisual houseVisual = workplaceHouse.GetComponent<HouseVisual>();
        houseVisual.ShowFinishedHouse(workplaceHouseDefinition, visualWidth);
        if (!MapManager.Instance.RegisterCompletedWorkplaceHouse(
                villager,
                workplacePlot,
                workplaceHouse))
        {
            return;
        }

        isBuildingNewWorkplaceHouse = false;
        StartWorkplaceAnnexRenovation();
    }

    private void StartWorkplaceAnnexRenovation()
    {
        BeginConstructionWorkStep(houseSettings.secondConstructionDurationSeconds);
        HouseVisual houseVisual = workplaceHouse.GetComponent<HouseVisual>();
        houseVisual.ShowRenovationProgress(
            houseBuildStageTwoSprites,
            houseBuildStageTwoColors,
            villager.GetHouseVisualWidth(
                MapManager.Instance,
                workplacePlot,
                workplaceHouseDefinition),
            workplaceHouseDefinition.visualOffset,
            workplaceHouseDefinition.sortingAnchorOffset);
        workplaceStage = WorkplaceStage.RenovatingAnnex;
        workplaceConstructionTimer = 0f;
        workplaceHammeringTimer = 0f;
        villager.SetJobBehavior(
            GetHomeAwareConstructionBehavior(VillagerBehaviorMode.Building),
            houseSettings.secondConstructionDurationSeconds);
    }

    private void FinishWorkplaceAnnexRenovation()
    {
        HouseConstructionSite constructionSite = GetConstructionSite();
        if (constructionSite != null)
        {
            constructionSite.Complete();
        }

        HouseVisual houseVisual = workplaceHouse.GetComponent<HouseVisual>();
        houseVisual.CompleteAnnexRenovation();
        workplaceStage = WorkplaceStage.Ready;
        workplaceConstructionTimer = 0f;
        workplaceHammeringTimer = 0f;
        villager.SetJobBehavior(VillagerBehaviorMode.Idle, settings.idleBehaviorDuration);
    }

    private bool UpdateWorkplaceConstructionStage(float duration)
    {
        HouseConstructionSite constructionSite = GetConstructionSite();
        if (constructionSite == null)
        {
            return false;
        }

        int hammeringWorkerCount = constructionSite.HammeringWorkerCount;
        workplaceConstructionTimer = Mathf.Min(
            duration,
            workplaceConstructionTimer + Time.deltaTime * hammeringWorkerCount);
        villager.UpdateConstructionWorkCycle(
            constructionSite,
            duration,
            hammeringWorkerCount);

        return workplaceConstructionTimer >= duration
            && villager.IsConstructionWorkComplete;
    }

    private ResourceCost FindMissingCost(ResourceCost[] costs)
    {
        if (costs == null)
        {
            return null;
        }

        foreach (ResourceCost cost in costs)
        {
            if (cost != null
                && villager.GetResourceInventoryAmountForJob(cost.resourceType) < cost.amount)
            {
                return cost;
            }
        }

        return null;
    }

    private static ResourceCost[] CopyCosts(ResourceCost[] costs)
    {
        ResourceCost[] copy = new ResourceCost[costs.Length];
        for (int index = 0; index < costs.Length; index++)
        {
            copy[index] = new ResourceCost
            {
                resourceType = costs[index].resourceType,
                amount = costs[index].amount
            };
        }

        return copy;
    }

    private static ResourceCost[] CombineResourceCosts(
        ResourceCost[] firstCosts,
        ResourceCost[] secondCosts)
    {
        List<ResourceCost> combinedCosts = new List<ResourceCost>();
        AddResourceCosts(combinedCosts, firstCosts);
        AddResourceCosts(combinedCosts, secondCosts);
        return combinedCosts.ToArray();
    }

    private static void AddResourceCosts(List<ResourceCost> combinedCosts, ResourceCost[] costs)
    {
        if (costs == null)
        {
            return;
        }

        foreach (ResourceCost cost in costs)
        {
            if (cost == null || cost.amount <= 0)
            {
                continue;
            }

            ResourceCost combinedCost = combinedCosts.Find(
                existing => existing.resourceType == cost.resourceType);
            if (combinedCost == null)
            {
                combinedCosts.Add(new ResourceCost
                {
                    resourceType = cost.resourceType,
                    amount = cost.amount
                });
            }
            else
            {
                combinedCost.amount += cost.amount;
            }
        }
    }

    private static bool IsFiniteNonnegative(float value)
    {
        return value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
    }

    internal void ReleaseWorkplace()
    {
        MapManager mapManager = MapManager.Instance;
        HouseConstructionSite constructionSite = GetConstructionSite();
        if (constructionSite != null)
        {
            constructionSite.Complete();
        }

        if (mapManager != null)
        {
            if (workplaceHouse != null)
            {
                mapManager.ReleaseWorkplaceAnnex(workplaceHouse, villager);
            }

            if (isSeparateWorkplace)
            {
                mapManager.ReleaseWorkplaceHouse(villager);
            }
        }

        workplaceHouse = null;
        workplacePlot = null;
        workplaceHouseDefinition = null;
        workplaceProjectCosts = null;
        workplaceStage = WorkplaceStage.None;
        isSeparateWorkplace = false;
        isBuildingNewWorkplaceHouse = false;
    }

    private HouseConstructionSite GetConstructionSite()
    {
        return workplaceHouse != null
            ? workplaceHouse.GetComponent<HouseConstructionSite>()
            : null;
    }

    private void BeginConstructionWorkStep(float durationSeconds)
    {
        MapManager mapManager = MapManager.Instance;
        HouseConstructionSite constructionSite = mapManager != null && workplaceHouse != null
            ? mapManager.GetOrCreateHouseConstructionSite(workplaceHouse)
            : null;
        if (mapManager == null || constructionSite == null)
        {
            Debug.LogError("Cannot begin workplace construction without an active construction site.", this);
            return;
        }

        if (!constructionSite.BeginWorkStep(
                villager,
                workplacePlot,
                mapManager.GetHouseEntrancePosition(workplacePlot),
                durationSeconds))
        {
            Debug.LogError("Could not begin the workplace construction work step.", this);
        }
    }

    public void CancelWorkplacePlotForRoad()
    {
        ReleaseWorkplace();
        villager.StopForagingMovement();
    }

    public void PauseJobForEmergencyFood()
    {
        PauseJobWork();
    }

    public void PauseJobWork()
    {
        bool wasPickingUpRequiredItem =
            requiredItemWorkplace != null || isApproachingRequiredItem;
        StopForagingForJob();
        if (wasPickingUpRequiredItem
            && jobDefinition != null
            && jobDefinition.requiresEquippedItem
            && jobDefinition.requiredEquippedItemType.HasValue
            && villager.EquippedItem != jobDefinition.requiredEquippedItemType.Value
            && villager.GetInventoryItemCount(
                jobDefinition.requiredEquippedItemType.Value) == 0)
        {
            WaitForRequiredItem();
        }
    }

    public void BeginEmergencyFoodSearch()
    {
        ResetForagingSearch();
    }

    public bool TrySelectEmergencyFoodResource(
        MapManager mapManager,
        out ResourceObject resource,
        out MapManager.PathResult path)
    {
        resource = null;
        path = null;
        return mapManager != null
            && mapManager.TryGetClosestReachableResourceObject(
                villager,
                ResourceType.Food,
                villager.transform.position,
                false,
                unreachableResources,
                settings.gatheringDistance,
                false,
                out resource,
                out path);
    }

    public bool BeginEmergencyFoodForaging(
        ResourceObject resource,
        MapManager.PathResult path)
    {
        if (resource == null
            || path == null
            || !resource.CanGather(ResourceType.Food, false))
        {
            return false;
        }

        ReleaseForagingResource(MapManager.Instance);
        foragingResource = resource;
        foragingResourceType = ResourceType.Food;
        foragingPath = path;
        isForagingForJob = false;
        nextResourceSearchTime = 0f;
        isWaitingToApproachResource = true;
        foragingReactionTimer = villager.GetReactionTimeForAction();
        foragingInteractionPosition = path.Destination;
        foragingInteractionDistance = path.ArrivalDistance;
        foragingInteractionResource = resource;
        foragingInteractionResourceType = ResourceType.Food;
        foragingInteractionArrivalDistance = settings.gatheringDistance;
        foragingInteractionPathfindingRevision = path.PathfindingRevision;
        return true;
    }

    public bool UpdateEmergencyFoodSearch()
    {
        if (foragingResource == null)
        {
            return false;
        }

        UpdateForaging(false);
        return foragingResource != null;
    }

    public void ReleaseForagingResource()
    {
        ReleaseForagingResource(MapManager.Instance);
    }

    internal bool TrySkipUnreachableForagingResource(MapManager mapManager)
    {
        if (foragingResource == null)
        {
            return false;
        }

        unreachableResources.Add(foragingResource);
        ReleaseForagingResource(mapManager);
        nextResourceSearchTime = 0f;
        return true;
    }

    private bool UpdateForaging(bool isForagerJob)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            villager.StopForagingMovement();
            return false;
        }

        if (pathfindingRevision != mapManager.PathfindingRevision)
        {
            unreachableResources.Clear();
            pathfindingRevision = mapManager.PathfindingRevision;
            nextResourceSearchTime = 0f;
        }

        if (availabilityRevision != mapManager.ResourceAvailabilityRevision)
        {
            unreachableResources.Clear();
            availabilityRevision = mapManager.ResourceAvailabilityRevision;
            nextResourceSearchTime = 0f;
        }

        if (foragingResource != null && villager.HasFailedPathRequestForAction)
        {
            unreachableResources.Add(foragingResource);
            ReleaseForagingResource(mapManager);
        }

        bool requiresEquippedTool = isForagerJob
            && jobDefinition != null
            && jobDefinition.requiresEquippedItem;
        bool canUseEquippedToolForWork = !requiresEquippedTool;
        if (requiresEquippedTool)
        {
            if (jobDefinition.resourceTypes == null
                || jobDefinition.resourceTypes.Length != 1)
            {
                if (!hasLoggedToolResourceSearchFailure)
                {
                    Debug.LogWarning(
                        "Tool resource search for " + jobAssignment
                            + " was not attempted because its definition must contain exactly one resource type.",
                        villager);
                    hasLoggedToolResourceSearchFailure = true;
                }

                villager.StopForagingMovement();
                return false;
            }

            if (villager.EquippedItem != jobDefinition.requiredEquippedItemType)
            {
                if (!hasLoggedToolResourceSearchFailure)
                {
                    LogToolResourceSearchResult(
                        mapManager,
                        jobDefinition.resourceTypes[0],
                        false,
                        "Resource search was not attempted because the equipped item is "
                            + villager.EquippedItem + "; required item is "
                            + jobDefinition.requiredEquippedItemType + ".");
                    hasLoggedToolResourceSearchFailure = true;
                }

                villager.StopForagingMovement();
                return false;
            }

            canUseEquippedToolForWork = villager.CanUseEquippedToolForResource(jobDefinition.resourceTypes[0]);
            if (!canUseEquippedToolForWork)
            {
                if (!hasLoggedToolResourceSearchFailure)
                {
                    LogToolResourceSearchResult(
                        mapManager,
                        jobDefinition.resourceTypes[0],
                        false,
                        "Resource search was not attempted because the equipped item cannot harvest this resource.");
                    hasLoggedToolResourceSearchFailure = true;
                }

                villager.StopForagingMovement();
                return false;
            }
        }

        float gatheringDistance = isForagerJob
            ? jobDefinition.gatheringDistance
            : settings.gatheringDistance;
        if (foragingResource == null
            || !foragingResource.CanGather(
                foragingResourceType,
                requiresEquippedTool && canUseEquippedToolForWork)
            || (requiresEquippedTool
                && foragingResource.CanBeFullyGatheredByBareHand(foragingResourceType)))
        {
            ReleaseForagingResource(mapManager);
            if (!isForagerJob)
            {
                villager.StopForagingMovement();
                return false;
            }

            if (Time.time < nextResourceSearchTime)
            {
                villager.StopForagingMovement();
                return false;
            }

            if (!isForagingResourceSearchPending)
            {
                isForagingResourceSearchPending = true;
                villager.SetPathfindingDecisionWaiting(true);
                mapManager.EnqueuePathfindingRequest(
                    this,
                    "job-foraging-resource",
                    () =>
                    {
                        isForagingResourceSearchPending = false;
                        if (!villager.isActiveAndEnabled)
                        {
                            return;
                        }

                        villager.SetPathfindingDecisionWaiting(false);
                        SearchForagingResource(
                            mapManager,
                            isForagerJob,
                            requiresEquippedTool,
                            gatheringDistance);
                    });
            }

            villager.StopForagingMovement();
            return false;
        }

        if (foragingPath == null)
        {
            ReleaseForagingResource(mapManager);
            villager.StopForagingMovement();
            return false;
        }

        if (isWaitingToApproachResource)
        {
            foragingReactionTimer = Mathf.Max(0f, foragingReactionTimer - Time.deltaTime);
            if (foragingReactionTimer > 0f)
            {
                villager.StopForagingMovement();
                return true;
            }

            isWaitingToApproachResource = false;
        }

        if (foragingInteractionResource != foragingResource
            || foragingInteractionResourceType != foragingResourceType
            || !Mathf.Approximately(
                foragingInteractionArrivalDistance,
                gatheringDistance)
            || foragingInteractionPathfindingRevision != mapManager.PathfindingRevision)
        {
            foragingInteractionPosition = foragingPath.Destination;
            foragingInteractionDistance = foragingPath.ArrivalDistance;
            foragingInteractionResource = foragingResource;
            foragingInteractionResourceType = foragingResourceType;
            foragingInteractionArrivalDistance = gatheringDistance;
            foragingInteractionPathfindingRevision = mapManager.PathfindingRevision;
        }

        if (Vector2.Distance(
                villager.transform.position,
                foragingInteractionPosition) > foragingInteractionDistance)
        {
            villager.SetCurrentBehaviorDescription(
                "Going to gather " + foragingResourceType);
            villager.MoveToPosition(
                foragingInteractionPosition,
                foragingInteractionDistance,
                foragingPath);
            return true;
        }

        villager.StopForagingMovement();
        return GatherForagingResource(mapManager, isForagerJob, requiresEquippedTool);
    }

    private void SearchForagingResource(
        MapManager mapManager,
        bool isForagerJob,
        bool requiresEquippedTool,
        float gatheringDistance)
    {
        bool foundResource = isForagerJob
            ? (requiresEquippedTool
                ? mapManager.TryGetClosestReachableResourceObject(
                    villager,
                    jobDefinition.resourceTypes[0],
                    villager.transform.position,
                    true,
                    unreachableResources,
                    gatheringDistance,
                    true,
                    out foragingResource,
                    out foragingPath)
                : mapManager.TryGetClosestReachableBareHandResourceObject(
                    villager,
                    villager.transform.position,
                    unreachableResources,
                    GetAllowedResourceTypes(),
                    gatheringDistance,
                    out foragingResource,
                    out foragingResourceType,
                    out foragingPath))
            : mapManager.TryGetClosestReachableResourceObject(
                villager,
                ResourceType.Food,
                villager.transform.position,
                false,
                unreachableResources,
                gatheringDistance,
                false,
                out foragingResource,
                out foragingPath);
        if (!foundResource)
        {
            if (requiresEquippedTool && !hasLoggedToolResourceSearchFailure)
            {
                LogToolResourceSearchResult(
                    mapManager,
                    jobDefinition.resourceTypes[0],
                    false,
                    "Resource search ran but found no reachable candidate; candidates may be reserved, excluded, or unreachable.");
                hasLoggedToolResourceSearchFailure = true;
            }

            nextResourceSearchTime = Time.time
                + (isForagerJob
                    ? jobDefinition.resourceSearchRetrySeconds
                    : settings.foodResourceSearchRetrySeconds);
            return;
        }

        if (requiresEquippedTool)
        {
            foragingResourceType = jobDefinition.resourceTypes[0];
            if (!hasLoggedToolResourceSearchSuccess)
            {
                LogToolResourceSearchResult(
                    mapManager,
                    foragingResourceType,
                    true,
                    "Selected individual resource object '" + foragingResource.name
                        + "' (outcrop child: " + (foragingResource.OutcropOwner != null) + ").");
                hasLoggedToolResourceSearchSuccess = true;
            }
        }
        else if (!isForagerJob)
        {
            foragingResourceType = ResourceType.Food;
        }

        nextResourceSearchTime = 0f;
        isWaitingToApproachResource = true;
        foragingReactionTimer = villager.GetReactionTimeForAction();
        if (foragingPath != null)
        {
            foragingInteractionResource = foragingResource;
            foragingInteractionResourceType = foragingResourceType;
            foragingInteractionPosition = foragingPath.Destination;
            foragingInteractionDistance = foragingPath.ArrivalDistance;
            foragingInteractionArrivalDistance = gatheringDistance;
            foragingInteractionPathfindingRevision = foragingPath.PathfindingRevision;
        }
    }

    private bool GatherForagingResource(
        MapManager mapManager,
        bool isForagerJob,
        bool requiresEquippedTool)
    {
        if (foragingResource == null)
        {
            return false;
        }

        foragingGatheringTimer -= Time.deltaTime;
        if (foragingGatheringTimer > 0f)
        {
            return true;
        }

        if (isForagerJob)
        {
            villager.PlayJobWorkAnimation(
                jobDefinition,
                jobDefinition.requiredEquippedItemType);
        }
        else
        {
            villager.PlayForagingMotion(
                settings.handHitPositions,
                settings.handMotionDurationSeconds);
        }
        bool hasRequiredToolForCurrentGather = requiresEquippedTool
            && villager.EquippedItem == jobDefinition.requiredEquippedItemType
            && villager.CanUseEquippedToolForResource(foragingResourceType);
        foragingResource.PlayShake(
            foragingResourceType,
            hasRequiredToolForCurrentGather,
            resourceSettings.shakeDurationSeconds,
            resourceSettings.shakeMagnitude,
            resourceSettings.shakeFrequency);
        if (mapManager.TryGatherResource(
                villager,
                foragingResource,
                foragingResourceType,
                isForagerJob ? jobDefinition.harvestAmount : 1,
                hasRequiredToolForCurrentGather,
                out int gatheredAmount)
            && gatheredAmount > 0)
        {
            if (isForagerJob)
            {
                villager.OnForagedResource(foragingResourceType, gatheredAmount);
            }
            else
            {
                villager.OnForagedFood(gatheredAmount);
            }
        }
        else
        {
            ReleaseForagingResource(mapManager);
        }

        foragingGatheringTimer = isForagerJob
            ? jobDefinition.gatheringPauseDurationSeconds
            : settings.gatheringPauseDurationSeconds;
        return true;
    }

    private void LogToolResourceSearchResult(
        MapManager mapManager,
        ResourceType resourceType,
        bool foundResource,
        string result)
    {
        int registeredResourceCount = 0;
        int toolEligibleResourceCount = 0;
        int eligibleOutcropChildCount = 0;
        foreach (ResourceObject resourceObject in mapManager.GetRegisteredResourceObjects())
        {
            if (resourceObject == null)
            {
                continue;
            }

            bool hasResourceType = false;
            foreach (ResourceType availableType in resourceObject.AvailableResourceTypes)
            {
                if (availableType == resourceType)
                {
                    hasResourceType = true;
                    break;
                }
            }

            if (!hasResourceType)
            {
                continue;
            }

            registeredResourceCount++;
            if (!resourceObject.CanGather(resourceType, true)
                || resourceObject.CanBeFullyGatheredByBareHand(resourceType))
            {
                continue;
            }

            toolEligibleResourceCount++;
            if (resourceObject.OutcropOwner != null)
            {
                eligibleOutcropChildCount++;
            }
        }

        string message = "Tool resource search for " + jobAssignment + " (" + resourceType + "): "
            + result
            + " Registered: " + registeredResourceCount
            + ", tool-eligible: " + toolEligibleResourceCount
            + ", eligible outcrop children: " + eligibleOutcropChildCount + ".";

        if (foundResource)
        {
            Debug.Log(message, villager);
        }
        else
        {
            Debug.LogWarning(message, villager);
        }
    }

    private ISet<ResourceType> GetAllowedResourceTypes()
    {
        if (jobDefinition == null
            || jobDefinition.gatherAnyAvailableResource
            || jobDefinition.resourceTypes == null)
        {
            return null;
        }

        return new HashSet<ResourceType>(jobDefinition.resourceTypes);
    }

    private void StopForagingForJob()
    {
        CancelForagingResourceSearch();
        ReleaseRequiredItemPickup();
        if (isForagingForJob)
        {
            ReleaseForagingResource(MapManager.Instance);
        }

        isForagingForJob = false;
    }

    private void ResetForagingSearch()
    {
        CancelForagingResourceSearch();
        unreachableResources.Clear();
        nextResourceSearchTime = 0f;
        foragingGatheringTimer = 0f;
        isWaitingToApproachResource = false;
        MapManager mapManager = MapManager.Instance;
        pathfindingRevision = mapManager != null ? mapManager.PathfindingRevision : -1;
        availabilityRevision = mapManager != null
            ? mapManager.ResourceAvailabilityRevision
            : -1;
        ReleaseForagingResource(mapManager);
    }

    private void CancelForagingResourceSearch()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.CancelPathfindingRequest(this, "job-foraging-resource");
        }

        if (isForagingResourceSearchPending)
        {
            villager.SetPathfindingDecisionWaiting(false);
        }

        isForagingResourceSearchPending = false;
    }

    private void ReleaseForagingResource(MapManager mapManager)
    {
        if (mapManager != null)
        {
            mapManager.ReleaseResourceReservation(foragingResource, villager);
        }

        foragingResource = null;
        foragingResourceType = default(ResourceType);
        foragingPath = null;
        foragingInteractionResource = null;
        foragingInteractionResourceType = default(ResourceType);
        foragingInteractionArrivalDistance = 0f;
        foragingInteractionPathfindingRevision = -1;
        isWaitingToApproachResource = false;
        foragingReactionTimer = 0f;
    }

    private void OnDestroy()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.CancelPathfindingRequests(this);
        }

        if (villager != null)
        {
            villager.SetPathfindingDecisionWaiting(false);
        }

        ReleaseRequiredItemPickup();
        ReleaseForagingResource(MapManager.Instance);
        ReleaseWorkplace();
    }
}
