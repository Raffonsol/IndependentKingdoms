using UnityEngine;

public class VillagerBrain : MonoBehaviour
{
    private enum Operation
    {
        Housing,
        Food,
        Productive,
        Combat,
        CommunityStorage,
        ConstructionAssistance,
        HealthRest,
        Loot
    }

    private Villager villager;
    private VillagerSettings settings;
    private bool hasNoWorkDecision;
    private bool noWorkDecisionIsStayHome;
    private bool hasActiveOperation;
    private Operation activeOperation;
    private VillagerHousingState observedHousingState;
    private JobType observedJobAssignment;
    private DroppedLoot selectedLootTarget;
    private MapManager.PathResult selectedLootPath;
    private bool selectedLootPreferred;
    private int selectedLootRevision = -1;
    private int selectedLootPathfindingRevision = -1;
    private bool isLootSearchPending;
    private bool isCombatTargetSearchPending;
    private Combatant nearbyCombatTarget;
    private MapManager.PathResult nearbyCombatPath;

    public bool HasPreferredLootTarget
    {
        get { return selectedLootTarget != null && selectedLootPreferred; }
    }

    private bool HasNearbyCombatTarget
    {
        get
        {
            return nearbyCombatTarget != null
                && nearbyCombatTarget.IsAlive
                && nearbyCombatTarget.isActiveAndEnabled;
        }
    }

    public void Initialize(Villager owner, VillagerSettings villagerSettings)
    {
        if (owner == null || villagerSettings == null)
        {
            Debug.LogError("VillagerBrain requires an owner and villager settings.", this);
            return;
        }

        villager = owner;
        settings = villagerSettings;
        observedHousingState = owner.HousingState;
        observedJobAssignment = owner.JobAssignment;
    }

    public void DecideNextOperation()
    {
        if (villager == null || settings == null)
        {
            return;
        }

        if (observedHousingState != villager.HousingState
            || observedJobAssignment != villager.JobAssignment)
        {
            ResetNoWorkDecision();
            hasActiveOperation = false;
            observedHousingState = villager.HousingState;
            observedJobAssignment = villager.JobAssignment;
        }

        if (villager.JobAssignment != JobType.None
            && villager.Fatigue >= settings.productiveFatigueThreshold)
        {
            villager.BeginWorkFatigueRest();
        }

        bool housingAvailable = villager.HousingState != VillagerHousingState.Housed;
        bool emergencyFoodAvailable = villager.Hunger > settings.emergencyFoodHungerThreshold;
        bool foodAvailable = emergencyFoodAvailable
            || (villager.HousingState == VillagerHousingState.Housed
                && villager.Hunger > settings.boredFoodSeekingHungerThreshold);
        bool communityStorageAvailable = villager.CanChooseCommunityStorageOperation;
        bool requiredItemAvailable = villager.IsWaitingForRequiredItem
            && villager.HasRequiredItemAvailable;
        bool isCriticalFatigueRest = villager.IsRestingFromWork
            || (villager.HasHome
                && villager.Fatigue >= settings.homeRestStartFatigueThreshold);

        float housingPriority = housingAvailable
            ? settings.housingOperationPriority
                - (villager.HasPersonality(VillagerPersonalityType.Lazy)
                    ? settings.lazyHousingPriorityPenalty
                    : 0f)
            : float.NegativeInfinity;
        float foodPriority = foodAvailable
            ? settings.foodOperationPriority
                + villager.Hunger * settings.hungerFoodPriorityMultiplier
                + (emergencyFoodAvailable ? settings.emergencyFoodPriorityBonus : 0f)
            : float.NegativeInfinity;
        float combatPriority = HasNearbyCombatTarget && !isCriticalFatigueRest
            ? settings.nearbyCombatOperationPriority
                + (villager.HasPersonality(VillagerPersonalityType.Angry)
                    ? settings.angryCombatOperationPriorityBonus
                    : 0f)
                - (villager.HasPersonality(VillagerPersonalityType.Coward)
                    ? settings.cowardCombatOperationPriorityPenalty
                    : 0f)
            : float.NegativeInfinity;
        float productivePriority = villager.HousingState == VillagerHousingState.Housed
            && villager.JobAssignment != JobType.Explorer
            && villager.JobAssignment != JobType.None
            && !villager.IsRestingFromWork
            && villager.Fatigue < settings.productiveFatigueThreshold
            ? (villager.IsPreparingJobWorkplace
                ? settings.housingOperationPriority
                    - (villager.HasPersonality(VillagerPersonalityType.Lazy)
                        ? settings.lazyHousingPriorityPenalty
                        : 0f)
                : villager.IsWaitingForRequiredItem && !villager.HasRequiredItemAvailable
                    ? settings.productiveOperationPriorityWhileMissingRequiredItem
                    : settings.productiveOperationPriority)
            : float.NegativeInfinity;
        VillagerBehaviorStage currentBehavior = villager.CurrentBehavior;
        bool isNoWorkBehavior = !hasActiveOperation
            && (currentBehavior == null
                || currentBehavior.mode == VillagerBehaviorMode.Idle
                || currentBehavior.mode == VillagerBehaviorMode.Wander);
        bool noWorkBehaviorHasEnded = currentBehavior == null
            || villager.BehaviorTimer >= currentBehavior.duration;
        if (requiredItemAvailable
            && isNoWorkBehavior
            && !settings.requiredItemWaitInterruptibility.idleRestWander
            && !noWorkBehaviorHasEnded)
        {
            productivePriority =
                settings.productiveOperationPriorityWhileMissingRequiredItem;
        }

        if (villager.Health < settings.lowHealthRestHealthThreshold)
        {
            float healthRestPriority = Mathf.Max(
                settings.lowHealthRestOperationPriority,
                productivePriority + 1f);
            if (healthRestPriority > foodPriority
                && villager.TryRunLowHealthRestOperation())
            {
                hasActiveOperation = true;
                activeOperation = Operation.HealthRest;
                ResetNoWorkDecision();
                return;
            }
        }

        float communityStoragePriority =
            GetCommunityStoragePriority(communityStorageAvailable);
        float constructionAssistancePriority = float.NegativeInfinity;
        bool continuingConstructionAssistance = villager.IsHelpingConstruction;
        bool anotherOperationIsActive = hasActiveOperation
            && activeOperation != Operation.ConstructionAssistance;
        MapManager mapManager = MapManager.Instance;
        if (continuingConstructionAssistance
            || (!anotherOperationIsActive
                && villager.HasPersonality(VillagerPersonalityType.Helpful)
                && villager.CanStartConstructionAssistance
                && mapManager != null
                && mapManager.HasActiveConstructionSiteFor(villager)))
        {
            constructionAssistancePriority = settings.helpfulConstructionOperationPriority;
        }

        if (communityStorageAvailable
            && constructionAssistancePriority > communityStoragePriority)
        {
            constructionAssistancePriority = communityStoragePriority;
        }

        if (requiredItemAvailable
            && continuingConstructionAssistance
            && settings.requiredItemWaitInterruptibility.helpfulConstruction
            && productivePriority > float.NegativeInfinity)
        {
            constructionAssistancePriority = Mathf.Min(
                constructionAssistancePriority,
                productivePriority - 1f);
        }

        float lootPriority = GetLootPriority(mapManager, isCriticalFatigueRest);

        Operation firstOperation = Operation.Housing;
        float firstPriority = housingPriority;
        Operation secondOperation = Operation.Food;
        float secondPriority = foodPriority;
        Operation thirdOperation = Operation.Productive;
        float thirdPriority = productivePriority;
        Operation fourthOperation = Operation.Combat;
        float fourthPriority = combatPriority;
        Operation fifthOperation = Operation.CommunityStorage;
        float fifthPriority = communityStoragePriority;
        Operation sixthOperation = Operation.ConstructionAssistance;
        float sixthPriority = constructionAssistancePriority;
        Operation seventhOperation = Operation.Loot;
        float seventhPriority = lootPriority;
        OrderByPriority(ref firstOperation, ref firstPriority, ref secondOperation, ref secondPriority);
        OrderByPriority(ref secondOperation, ref secondPriority, ref thirdOperation, ref thirdPriority);
        OrderByPriority(ref thirdOperation, ref thirdPriority, ref fourthOperation, ref fourthPriority);
        OrderByPriority(ref fourthOperation, ref fourthPriority, ref fifthOperation, ref fifthPriority);
        OrderByPriority(ref fifthOperation, ref fifthPriority, ref sixthOperation, ref sixthPriority);
        OrderByPriority(ref sixthOperation, ref sixthPriority, ref seventhOperation, ref seventhPriority);
        OrderByPriority(ref firstOperation, ref firstPriority, ref secondOperation, ref secondPriority);
        OrderByPriority(ref secondOperation, ref secondPriority, ref thirdOperation, ref thirdPriority);
        OrderByPriority(ref thirdOperation, ref thirdPriority, ref fourthOperation, ref fourthPriority);
        OrderByPriority(ref fourthOperation, ref fourthPriority, ref fifthOperation, ref fifthPriority);
        OrderByPriority(ref fifthOperation, ref fifthPriority, ref sixthOperation, ref sixthPriority);
        OrderByPriority(ref firstOperation, ref firstPriority, ref secondOperation, ref secondPriority);
        OrderByPriority(ref secondOperation, ref secondPriority, ref thirdOperation, ref thirdPriority);
        OrderByPriority(ref thirdOperation, ref thirdPriority, ref fourthOperation, ref fourthPriority);
        OrderByPriority(ref fourthOperation, ref fourthPriority, ref fifthOperation, ref fifthPriority);
        OrderByPriority(ref firstOperation, ref firstPriority, ref secondOperation, ref secondPriority);
        OrderByPriority(ref secondOperation, ref secondPriority, ref thirdOperation, ref thirdPriority);
        OrderByPriority(ref thirdOperation, ref thirdPriority, ref fourthOperation, ref fourthPriority);
        OrderByPriority(ref firstOperation, ref firstPriority, ref secondOperation, ref secondPriority);
        OrderByPriority(ref secondOperation, ref secondPriority, ref thirdOperation, ref thirdPriority);
        OrderByPriority(ref firstOperation, ref firstPriority, ref secondOperation, ref secondPriority);

        Operation selectedOperation = firstOperation;
        if (TryRunPrioritizedOperation(
                firstOperation,
                firstPriority,
                housingAvailable,
                foodAvailable,
                out selectedOperation)
            || TryRunPrioritizedOperation(
                secondOperation,
                secondPriority,
                housingAvailable,
                foodAvailable,
                out selectedOperation)
            || TryRunPrioritizedOperation(
                thirdOperation,
                thirdPriority,
                housingAvailable,
                foodAvailable,
                out selectedOperation)
            || TryRunPrioritizedOperation(
                fourthOperation,
                fourthPriority,
                housingAvailable,
                foodAvailable,
                out selectedOperation)
            || TryRunPrioritizedOperation(
                fifthOperation,
                fifthPriority,
                housingAvailable,
                foodAvailable,
                out selectedOperation)
            || TryRunPrioritizedOperation(
                sixthOperation,
                sixthPriority,
                housingAvailable,
                foodAvailable,
                out selectedOperation)
            || TryRunPrioritizedOperation(
                seventhOperation,
                seventhPriority,
                housingAvailable,
                foodAvailable,
                out selectedOperation))
        {
            hasActiveOperation = true;
            activeOperation = selectedOperation;
            ResetNoWorkDecision();
            return;
        }

        hasActiveOperation = false;
        if (villager.HasHome
            && villager.Fatigue >= settings.homeRestStartFatigueThreshold)
        {
            noWorkDecisionIsStayHome = true;
            hasNoWorkDecision = true;
        }
        else if (villager.JobAssignment == JobType.Explorer
            && villager.HasHome
            && !villager.IsRestingFromWork)
        {
            if (!hasNoWorkDecision)
            {
                float stayHomeProbability = villager.HasPersonality(VillagerPersonalityType.Lazy)
                    ? settings.lazyIdleHomeStayProbability
                    : settings.idleHomeStayProbability;
                noWorkDecisionIsStayHome = UnityEngine.Random.value < stayHomeProbability;
                hasNoWorkDecision = true;
            }

            if (noWorkDecisionIsStayHome)
            {
                hasActiveOperation = false;
                villager.ApplyNoWorkDecision(true);
                return;
            }

            if (villager.TryRunExplorerOperation(settings.explorationRadiusCells))
            {
                hasActiveOperation = true;
                activeOperation = Operation.Productive;
            }
            else
            {
                hasActiveOperation = false;
                ResetNoWorkDecision();
            }

            return;
        }
        else if (!hasNoWorkDecision)
        {
            float stayHomeProbability = villager.HasPersonality(VillagerPersonalityType.Lazy)
                ? settings.lazyIdleHomeStayProbability
                : settings.idleHomeStayProbability;
            noWorkDecisionIsStayHome = villager.HasHome
                && UnityEngine.Random.value < stayHomeProbability;
            hasNoWorkDecision = true;
        }

        villager.ApplyNoWorkDecision(noWorkDecisionIsStayHome);
    }

    public void ResetNoWorkDecision()
    {
        hasNoWorkDecision = false;
        noWorkDecisionIsStayHome = false;
    }

    internal void SetNearbyCombatTarget(
        Combatant target,
        MapManager.PathResult path)
    {
        nearbyCombatTarget = target != null
            && target.IsAlive
            && target.isActiveAndEnabled
            ? target
            : null;
        nearbyCombatPath = nearbyCombatTarget != null ? path : null;
    }

    internal bool TryRunLootBeforeCommunityStorageOperation()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            return false;
        }

        bool isCriticalFatigueRest = villager.IsRestingFromWork
            || (villager.HasHome
                && villager.Fatigue >= settings.homeRestStartFatigueThreshold);
        float storagePriority = GetCommunityStoragePriority(
            villager.CanChooseCommunityStorageOperation);
        float lootPriority = GetLootPriority(mapManager, isCriticalFatigueRest);
        return lootPriority > storagePriority
            && TryRunSelectedLootOperation();
    }

    private float GetCommunityStoragePriority(bool isAvailable)
    {
        if (!isAvailable)
        {
            return float.NegativeInfinity;
        }

        float priority = settings.communityStorageOperationPriority
            + villager.CommunityStorageSurplusAmount
                * settings.communityStoragePriorityPerItem;
        if (villager.JobAssignment == JobType.Hunter)
        {
            float healthFraction = villager.MaximumHealth > 0f
                ? Mathf.Clamp01(villager.Health / villager.MaximumHealth)
                : 1f;
            priority *= Mathf.Lerp(
                1f,
                settings.hunterLowHealthStoragePriorityMultiplier,
                1f - healthFraction);
        }

        return priority;
    }

    private float GetLootPriority(
        MapManager mapManager,
        bool isCriticalFatigueRest)
    {
        if (isCriticalFatigueRest
            || mapManager == null
            || !TryEnsureLootTarget(mapManager))
        {
            return float.NegativeInfinity;
        }

        if (selectedLootPreferred)
        {
            return settings.preferredLootPickupOperationPriority;
        }

        float distance = selectedLootPath != null
            ? selectedLootPath.Length
            : Vector2.Distance(
                villager.transform.position,
                selectedLootTarget.transform.position);
        float proximity = 1f - Mathf.Clamp01(
            distance
                / (mapManager.GridCellSize * settings.lootPickupProximityPriorityRangeCells));
        return settings.lootPickupOperationPriority
            + settings.lootPickupProximityPriorityBonus * proximity;
    }

    public void ResetAfterPathFailure()
    {
        hasActiveOperation = false;
        villager.ClearExplorerTarget();
        ResetNoWorkDecision();
    }

    private bool TryRunPrioritizedOperation(
        Operation operation,
        float priority,
        bool housingAvailable,
        bool foodAvailable,
        out Operation selectedOperation)
    {
        selectedOperation = operation;
        if (priority <= float.NegativeInfinity)
        {
            return false;
        }

        return TryRunOperation(operation, housingAvailable, foodAvailable);
    }

    private bool TryRunOperation(Operation operation, bool housingAvailable, bool foodAvailable)
    {
        if (operation != Operation.ConstructionAssistance)
        {
            villager.StopConstructionAssistance();
        }

        switch (operation)
        {
            case Operation.Housing:
                return housingAvailable && villager.TryRunHousingOperation();
            case Operation.Food:
                return foodAvailable && villager.TryRunFoodOperation(
                    villager.Hunger > settings.emergencyFoodHungerThreshold);
            case Operation.Productive:
                return villager.TryRunProductiveOperation();
            case Operation.Combat:
                return TryRunNearbyCombatOperation();
            case Operation.HealthRest:
                return villager.TryRunLowHealthRestOperation();
            case Operation.CommunityStorage:
                return villager.TryRunCommunityStorageOperation();
            case Operation.ConstructionAssistance:
                return villager.TryRunConstructionAssistance();
            case Operation.Loot:
                return TryRunSelectedLootOperation();
            default:
                Debug.LogError("VillagerBrain received an unsupported operation.", this);
                return false;
        }
    }

    private bool TryRunSelectedLootOperation()
    {
        if (selectedLootTarget == null || !selectedLootTarget.IsAvailable)
        {
            return false;
        }

        if (selectedLootPath != null)
        {
            return villager.TryRunLootPickupOperation(selectedLootTarget, selectedLootPath);
        }

        DroppedLootSettings lootSettings = GameData.Instance.droppedLootSettings;
        if (lootSettings != null
            && Vector2.Distance(
                villager.transform.position,
                selectedLootTarget.transform.position)
                <= lootSettings.pickupDistance)
        {
            return villager.TryRunLootPickupOperation(selectedLootTarget, null);
        }

        if (isLootSearchPending)
        {
            return true;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            return false;
        }

        isLootSearchPending = true;
        villager.SetPathfindingDecisionWaiting(true);
        if (!mapManager.EnqueuePathfindingRequest(
                this,
                "loot-target-route",
                () =>
                {
                    isLootSearchPending = false;
                    if (villager == null || !villager.isActiveAndEnabled)
                    {
                        return;
                    }

                    villager.SetPathfindingDecisionWaiting(false);
                    if (!IsLootOperationStillSelected())
                    {
                        return;
                    }

                    bool foundLoot = mapManager.TryGetNearestDroppedLoot(
                        villager,
                        out DroppedLoot loot,
                        out bool preferred,
                        out MapManager.PathResult path);
                    selectedLootRevision = mapManager.DroppedLootRevision;
                    selectedLootPathfindingRevision = mapManager.PathfindingRevision;
                    if (!foundLoot)
                    {
                        selectedLootTarget = null;
                        selectedLootPath = null;
                        selectedLootPreferred = false;
                        return;
                    }

                    selectedLootTarget = loot;
                    selectedLootPath = path;
                    selectedLootPreferred = preferred;
                }))
        {
            isLootSearchPending = false;
            villager.SetPathfindingDecisionWaiting(false);
            return false;
        }

        return true;
    }

    private bool IsLootOperationStillSelected()
    {
        if (!hasActiveOperation)
        {
            return false;
        }

        if (activeOperation == Operation.Loot)
        {
            return true;
        }

        if (activeOperation != Operation.CommunityStorage)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            return false;
        }

        bool isCriticalFatigueRest = villager.IsRestingFromWork
            || (villager.HasHome
                && villager.Fatigue >= settings.homeRestStartFatigueThreshold);
        return GetLootPriority(mapManager, isCriticalFatigueRest)
            > GetCommunityStoragePriority(villager.CanChooseCommunityStorageOperation);
    }

    private bool TryRunNearbyCombatOperation()
    {
        if (!HasNearbyCombatTarget)
        {
            SetNearbyCombatTarget(null, null);
            return false;
        }

        if (Vector2.Distance(
                villager.transform.position,
                nearbyCombatTarget.transform.position)
            <= villager.AttackRange)
        {
            bool engaged = villager.TryEngageCombatTarget(nearbyCombatTarget, null);
            SetNearbyCombatTarget(null, null);
            return engaged;
        }

        MapManager mapManager = MapManager.Instance;
        if (nearbyCombatPath != null
            && mapManager != null
            && nearbyCombatPath.PathfindingRevision == mapManager.PathfindingRevision)
        {
            bool engaged = villager.TryEngageCombatTarget(
                nearbyCombatTarget,
                nearbyCombatPath);
            SetNearbyCombatTarget(null, null);
            return engaged;
        }

        nearbyCombatPath = null;
        if (isCombatTargetSearchPending)
        {
            return true;
        }

        if (mapManager == null)
        {
            return false;
        }

        isCombatTargetSearchPending = true;
        villager.SetPathfindingDecisionWaiting(true);
        if (!mapManager.EnqueuePathfindingRequest(
                this,
                "nearby-combat-target",
                () =>
                {
                    isCombatTargetSearchPending = false;
                    if (villager == null || !villager.isActiveAndEnabled)
                    {
                        return;
                    }

                    villager.SetPathfindingDecisionWaiting(false);
                    if (!hasActiveOperation
                        || activeOperation != Operation.Combat
                        || villager.IsCombatEngaged
                        || !villager.TryFindReachableEnemyInDetectionRange(
                            out Combatant target,
                            out MapManager.PathResult path))
                    {
                        SetNearbyCombatTarget(null, null);
                        return;
                    }

                    SetNearbyCombatTarget(target, path);
                }))
        {
            isCombatTargetSearchPending = false;
            villager.SetPathfindingDecisionWaiting(false);
            return false;
        }

        return true;
    }

    private bool TryEnsureLootTarget(MapManager mapManager)
    {
        if (selectedLootTarget == null
            && selectedLootRevision == mapManager.DroppedLootRevision
            && selectedLootPathfindingRevision == mapManager.PathfindingRevision)
        {
            return false;
        }

        if (selectedLootTarget != null
            && selectedLootTarget.IsAvailable
            && selectedLootRevision == mapManager.DroppedLootRevision
            && selectedLootPathfindingRevision == mapManager.PathfindingRevision
            && (selectedLootPath == null
                || selectedLootPath.PathfindingRevision == mapManager.PathfindingRevision))
        {
            return true;
        }

        selectedLootTarget = null;
        selectedLootPath = null;
        selectedLootPreferred = false;
        bool foundLoot = mapManager.TryGetNearestDroppedLootCandidate(
            villager,
            out selectedLootTarget,
            out selectedLootPreferred);
        selectedLootRevision = mapManager.DroppedLootRevision;
        selectedLootPathfindingRevision = mapManager.PathfindingRevision;
        return foundLoot;
    }

    private static void OrderByPriority(
        ref Operation firstOperation,
        ref float firstPriority,
        ref Operation secondOperation,
        ref float secondPriority)
    {
        if (secondPriority <= firstPriority)
        {
            return;
        }

        Operation temporaryOperation = firstOperation;
        firstOperation = secondOperation;
        secondOperation = temporaryOperation;

        float temporaryPriority = firstPriority;
        firstPriority = secondPriority;
        secondPriority = temporaryPriority;
    }
}
