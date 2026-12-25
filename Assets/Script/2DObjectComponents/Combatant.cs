using System.Collections.Generic;
using UnityEngine;

public abstract class Combatant : Mover
{
    private const float CombatStatusLogIntervalSeconds = 5f;

    private sealed class UnreachableTargetRecord
    {
        public int pathfindingRevision;
        public Vector2Int targetCell;
        public Vector2Int startCell;
    }

    protected enum DeathCause
    {
        Unknown,
        Combat,
        Damage,
        Starvation
    }

    private static readonly List<Combatant> activeCombatants = new List<Combatant>();

    private int factionId;

    private CombatSettings combatSettings;
    private VillagerHandMotion armMotion;
    private SpriteRenderer[] damageFlashRenderers;
    private Color[] damageFlashOriginalColors;
    private Combatant currentTarget;
    private MapManager.PathResult currentTargetPath;
    private MapManager.PathResult cooldownAlignmentPath;
    private Combatant cooldownAlignmentTarget;
    private float health;
    private float damageFlashDurationSeconds;
    private float damageFlashTimer;
    private float attackWindupTimer;
    private float attackAnimationEndTime;
    private float nextAttackAllowedTime;
    private float nextDirectPathfindingRequestTime;
    private float detectionTimer;
    private bool attackInProgress;
    private bool attackHasImpacted;
    private Vector3 knockbackStartPosition;
    private Vector3 knockbackEndPosition;
    private float knockbackDuration;
    private float knockbackElapsed;
    private float cooldownAlignmentSide;
    private float combatStatusLogTimer;
    private string combatMovementPurpose = "approaching target";
    private bool loggedCombatPathFailure;
    private bool isCombatTargetPathSearchPending;
    private bool isCooldownAlignmentPending;
    private readonly Dictionary<Combatant, UnreachableTargetRecord> unreachableTargets =
        new Dictionary<Combatant, UnreachableTargetRecord>();

    public int FactionId
    {
        get { return factionId; }
    }

    public float Health
    {
        get { return health; }
    }

    public float MaximumHealth
    {
        get { return combatSettings != null ? combatSettings.maximumHealth : 0f; }
    }

    public virtual float AttackDamage
    {
        get { return combatSettings != null ? combatSettings.attackDamage : 0f; }
    }

    public virtual float AttackRange
    {
        get { return combatSettings != null ? combatSettings.attackRange : 0f; }
    }

    public float AttackWindupSeconds
    {
        get { return combatSettings != null ? combatSettings.attackWindupSeconds : 0f; }
    }

    public float AttackRecoverySeconds
    {
        get { return combatSettings != null ? combatSettings.attackRecoverySeconds : 0f; }
    }

    public float AttackCooldownSeconds
    {
        get { return combatSettings != null ? combatSettings.attackCooldownSeconds : 0f; }
    }

    public bool IsAlive { get; private set; }
    public bool IsCombatEngaged { get; private set; }
    protected DeathCause CauseOfDeath { get; private set; }
    internal Combatant CurrentCombatTarget
    {
        get { return currentTarget; }
    }

    protected bool IsKnockedBack { get; private set; }
    protected override bool CanUseRoadMovementSpeedBonus
    {
        get { return !IsCombatEngaged; }
    }

    private bool IsInKnockback
    {
        get { return IsKnockedBack; }
    }

    protected virtual int DefaultFactionId
    {
        get { return 1; }
    }

    protected virtual float DetectionReactionTime
    {
        get { return combatSettings != null ? combatSettings.monsterReactionTimeSeconds : 0f; }
    }

    internal bool TryBeginDirectPathfindingRequest(float cooldownSeconds)
    {
        if (Time.time < nextDirectPathfindingRequestTime)
        {
            return false;
        }

        nextDirectPathfindingRequestTime = Time.time + cooldownSeconds;
        return true;
    }

    protected override void Awake()
    {
        base.Awake();
        factionId = DefaultFactionId;
        combatSettings = GameData.Instance.combatSettings;
        if (combatSettings == null)
        {
            Debug.LogError("Combatant settings could not be loaded from GameData.", this);
            enabled = false;
            return;
        }

        health = combatSettings.maximumHealth;
        damageFlashDurationSeconds = combatSettings.damageFlashDurationSeconds;
        IsAlive = true;
        Transform rightArm = FindRightArm();
        if (rightArm != null)
        {
            ConfigureCombatAnimation(rightArm);
        }
    }

    protected virtual void OnEnable()
    {
        if (!activeCombatants.Contains(this))
        {
            activeCombatants.Add(this);
        }
    }

    protected virtual void OnDisable()
    {
        activeCombatants.Remove(this);
    }

    protected override void Update()
    {
        UpdateDamageFlash(Time.deltaTime);
        if (!IsAlive || combatSettings == null)
        {
            return;
        }

        if (IsKnockedBack)
        {
            if (attackInProgress && nextAttackAllowedTime > Time.time)
            {
                nextAttackAllowedTime += Time.deltaTime;
            }

            base.Update();
            UpdateKnockback(Time.deltaTime);
            LogCombatStatusIfDue(Time.deltaTime);
            return;
        }

        if (currentTarget != null
            && (!currentTarget.IsAlive
                || !currentTarget.isActiveAndEnabled
                || currentTarget.factionId == factionId))
        {
            currentTarget = null;
            currentTargetPath = null;
            ResetCooldownAlignment();
            StopMoving();
            SetMovementSpeed(DefaultMovementSpeed);
            IsCombatEngaged = false;
            detectionTimer = 0f;
            combatStatusLogTimer = 0f;
            combatMovementPurpose = "approaching target";
            loggedCombatPathFailure = false;
            ResetAttack(false);
        }

        if (currentTarget == null)
        {
            detectionTimer -= Time.deltaTime;
            if (detectionTimer <= 0f && !isCombatTargetPathSearchPending)
            {
                Combatant detectedTarget = FindEnemyInDetectionRange(false, out _);
                Villager candidateVillager = this as Villager;
                if (candidateVillager != null && !IsAssignedCombatJob())
                {
                    candidateVillager.ReportNearbyCombatTarget(detectedTarget, null);
                    ResetEnemyDetectionTimer();
                }
                else if (detectedTarget != null)
                {
                    QueueCombatTargetPathSearch();
                }
                else
                {
                    ResetEnemyDetectionTimer();
                }
            }
        }

        if (currentTarget == null)
        {
            if (IsCombatEngaged)
            {
                StopMoving();
                SetMovementSpeed(DefaultMovementSpeed);
                ResetAttack(false);
            }

            IsCombatEngaged = false;
            combatStatusLogTimer = 0f;
            base.Update();
            return;
        }

        if (!IsCombatEngaged)
        {
            SetMovementSpeed(RunningSpeed);
        }

        IsCombatEngaged = true;
        MoveInCombat(currentTarget);
        UpdateAttack(currentTarget);
        base.Update();
        LogCombatStatusIfDue(Time.deltaTime);
    }

    public bool SetFaction(int newFactionId)
    {
        if (newFactionId < 0)
        {
            Debug.LogError("Combatant faction IDs cannot be negative.", this);
            return false;
        }

        factionId = newFactionId;
        currentTarget = null;
        currentTargetPath = null;
        ResetCooldownAlignment();
        StopMoving();
        SetMovementSpeed(DefaultMovementSpeed);
        detectionTimer = 0f;
        IsCombatEngaged = false;
        combatStatusLogTimer = 0f;
        combatMovementPurpose = "approaching target";
        loggedCombatPathFailure = false;
        ResetAttack(true);
        return true;
    }

    internal bool ConfigureCombatSettings(CombatSettings settings)
    {
        if (settings == null)
        {
            Debug.LogError("Cannot configure a combatant without combat settings.", this);
            return false;
        }

        combatSettings = settings;
        health = settings.maximumHealth;
        IsAlive = true;
        currentTarget = null;
        currentTargetPath = null;
        ResetCooldownAlignment();
        detectionTimer = 0f;
        combatStatusLogTimer = 0f;
        IsCombatEngaged = false;
        ResetAttack(true);
        return true;
    }

    internal bool RestoreHealth(float restoredHealth)
    {
        if (float.IsNaN(restoredHealth)
            || float.IsInfinity(restoredHealth)
            || restoredHealth <= 0f
            || restoredHealth > MaximumHealth)
        {
            Debug.LogError("Cannot restore combatant health outside its valid range.", this);
            return false;
        }

        health = restoredHealth;
        IsAlive = true;
        return true;
    }

    internal void RecoverHealth(float amount)
    {
        if (float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0f)
        {
            Debug.LogError("Cannot recover combatant health by an invalid amount.", this);
            return;
        }

        if (!IsAlive || amount == 0f || health >= MaximumHealth)
        {
            return;
        }

        health = Mathf.Min(MaximumHealth, health + amount);
    }

    public void ConfigureCombatAnimation(Transform combatantArm)
    {
        if (combatantArm == null)
        {
            Debug.LogError("Cannot configure combat animation without an arm transform.", this);
            return;
        }

        armMotion = GetComponent<VillagerHandMotion>();
        if (armMotion == null)
        {
            armMotion = gameObject.AddComponent<VillagerHandMotion>();
        }

        armMotion.Configure(combatantArm);
    }

    public void TakeDamage(float amount)
    {
        TakeDamage(amount, null);
    }

    private void TakeDamage(float amount, Combatant attacker)
    {
        if (!IsAlive || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount))
        {
            return;
        }

        StartDamageFlash();
        float damageTaken = Mathf.Min(health, amount);
        health = Mathf.Max(0f, health - damageTaken);
        UIManager uiManager = UIManager.Instance;
        if (uiManager != null)
        {
            Vector3 popupPosition = transform.position;
            Villager villager = this as Villager;
            if (villager != null && villager.HoverAnchor != null)
            {
                popupPosition = villager.HoverAnchor.position;
            }

            uiManager.ShowDamagePopup(popupPosition, damageTaken);
        }
        else
        {
            Debug.LogError("Displaying combat damage requires an active UIManager.", this);
        }

        if (health > 0f && IsValidEnemy(attacker, true))
        {
            EngageTarget(attacker, true, null, true);
            if (attacker.combatSettings != null && attacker.combatSettings.knockbackCells > 0)
            {
                BeginKnockback(attacker, attacker.combatSettings.knockbackCells);
            }
        }

        if (health <= 0f)
        {
            Die(attacker, attacker != null ? DeathCause.Combat : DeathCause.Damage);
        }
    }

    private void StartDamageFlash()
    {
        if (damageFlashRenderers == null)
        {
            List<SpriteRenderer> bodyRenderers = new List<SpriteRenderer>();
            SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
            foreach (SpriteRenderer renderer in renderers)
            {
                if (renderer.transform == transform
                    || renderer.gameObject.name == "CarriedResourceIcon"
                    || renderer.GetComponentInParent<GroundShadow>() != null)
                {
                    continue;
                }

                bodyRenderers.Add(renderer);
            }

            damageFlashRenderers = bodyRenderers.ToArray();
            damageFlashOriginalColors = new Color[damageFlashRenderers.Length];
            for (int index = 0; index < damageFlashRenderers.Length; index++)
            {
                damageFlashOriginalColors[index] = damageFlashRenderers[index].color;
            }
        }

        damageFlashTimer = damageFlashDurationSeconds;
        foreach (SpriteRenderer renderer in damageFlashRenderers)
        {
            renderer.color = Color.red;
        }
    }

    private void UpdateDamageFlash(float deltaTime)
    {
        if (damageFlashTimer <= 0f)
        {
            return;
        }

        damageFlashTimer = Mathf.Max(0f, damageFlashTimer - deltaTime);
        float fadeProgress = 1f - damageFlashTimer / damageFlashDurationSeconds;
        for (int index = 0; index < damageFlashRenderers.Length; index++)
        {
            SpriteRenderer renderer = damageFlashRenderers[index];
            if (renderer != null)
            {
                renderer.color = Color.Lerp(Color.red, damageFlashOriginalColors[index], fadeProgress);
            }
        }
    }

    protected void PlayArmMotion(ArmMotionPoint[] positions, float duration)
    {
        if (armMotion != null)
        {
            armMotion.PlayHit(positions, duration);
        }
    }

    protected virtual void PlayCombatAttackAnimation(float duration)
    {
        PlayArmMotion(GetCombatAttackMotionPositions(), duration);
    }

    protected virtual ArmMotionPoint[] GetCombatAttackMotionPositions()
    {
        return combatSettings.attackHitPositions.GetPositions(true);
    }

    protected virtual void CancelCombatAttackAnimation()
    {
    }

    protected virtual void OnDeath(Combatant killer)
    {
    }

    internal bool TryFindReachableEnemyInDetectionRange(
        out Combatant detected,
        out MapManager.PathResult selectedPath)
    {
        detected = FindEnemyInDetectionRange(true, out selectedPath);
        return detected != null;
    }

    private void QueueCombatTargetPathSearch()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            ResetEnemyDetectionTimer();
            return;
        }

        isCombatTargetPathSearchPending = true;
        Villager waitingVillager = this as Villager;
        if (waitingVillager != null)
        {
            waitingVillager.SetPathfindingDecisionWaiting(true);
        }

        if (!mapManager.EnqueuePathfindingRequest(
                this,
                "combat-target-route",
                () =>
                {
                    isCombatTargetPathSearchPending = false;
                    if (!isActiveAndEnabled || !IsAlive)
                    {
                        return;
                    }

                    Villager searchingVillager = this as Villager;
                    if (searchingVillager != null)
                    {
                        searchingVillager.SetPathfindingDecisionWaiting(false);
                    }

                    if (currentTarget == null
                        && TryFindReachableEnemyInDetectionRange(
                            out Combatant target,
                            out MapManager.PathResult path))
                    {
                        EngageTarget(target, false, path);
                    }

                    ResetEnemyDetectionTimer();
                }))
        {
            isCombatTargetPathSearchPending = false;
            if (waitingVillager != null)
            {
                waitingVillager.SetPathfindingDecisionWaiting(false);
            }

            ResetEnemyDetectionTimer();
        }
    }

    private void ResetEnemyDetectionTimer()
    {
        detectionTimer = Mathf.Max(
            Time.deltaTime,
            DetectionReactionTime * combatSettings.detectionIntervalReactionTimeMultiplier);
    }

    private Combatant FindEnemyInDetectionRange(
        bool findPath,
        out MapManager.PathResult selectedPath)
    {
        selectedPath = null;

        float gridCellSize = GameData.Instance.mapSettings.gridCellSize;
        if (gridCellSize <= 0f)
        {
            return null;
        }

        Vector2Int ownCell = WorldPositionToGridCell(transform.position, gridCellSize);
        Vector2Int forward = FacingDirection;
        Combatant detected = null;
        float nearestDistance = float.PositiveInfinity;
        bool respectTargetFilters = !(this is Villager) || IsAssignedCombatJob();
        List<KeyValuePair<float, Combatant>> candidates =
            findPath ? new List<KeyValuePair<float, Combatant>>() : null;
        MapManager mapManager = MapManager.Instance;

        for (int index = activeCombatants.Count - 1; index >= 0; index--)
        {
            Combatant candidate = activeCombatants[index];
            if (candidate == null || !candidate.IsAlive || !candidate.isActiveAndEnabled)
            {
                if (!ReferenceEquals(candidate, null))
                {
                    unreachableTargets.Remove(candidate);
                }

                activeCombatants.RemoveAt(index);
                continue;
            }

            if (candidate == this
                || candidate.factionId == factionId
                || (respectTargetFilters && !CanTargetCombatant(candidate)))
            {
                continue;
            }

            Vector2Int candidateCell = WorldPositionToGridCell(
                candidate.transform.position,
                gridCellSize);
            Vector2Int offset = candidateCell - ownCell;
            int forwardDistance = offset.x * forward.x + offset.y * forward.y;
            int sideDistance = Mathf.Abs(offset.x * forward.y - offset.y * forward.x);
            bool insideDetectionCone = forwardDistance >= 1
                && forwardDistance <= combatSettings.detectionRangeCells
                && sideDistance <= forwardDistance;
            bool insideCircularDetection = offset.sqrMagnitude
                <= combatSettings.circularDetectionRangeCells
                    * combatSettings.circularDetectionRangeCells;
            if (!insideDetectionCone && !insideCircularDetection)
            {
                continue;
            }

            if (IsKnownUnreachable(candidate, mapManager, ownCell, gridCellSize))
            {
                continue;
            }

            float distance = Vector2.Distance(
                transform.position,
                candidate.transform.position);
            if (findPath)
            {
                candidates.Add(new KeyValuePair<float, Combatant>(distance, candidate));
            }
            else if (distance < nearestDistance)
            {
                nearestDistance = distance;
                detected = candidate;
            }
        }

        if (!findPath)
        {
            return detected;
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        if (candidates.Count == 0)
        {
            return null;
        }

        if (mapManager == null)
        {
            return null;
        }

        Combatant fallbackTarget = null;
        MapManager.PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(
            GameData.Instance.mapSettings.targetPathSearchCandidateLimit,
            candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            Combatant candidate = candidates[index].Value;
            if (Vector2.Distance(transform.position, candidate.transform.position)
                <= AttackRange)
            {
                return candidate;
            }

            if (!mapManager.TryFindPath(
                    transform.position,
                    candidate.transform.position,
                    AttackRange,
                    out MapManager.PathResult candidatePath,
                    false)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                RememberUnreachable(candidate, mapManager, ownCell, gridCellSize);
                continue;
            }

            float detourRatio = GetTargetPathDetourRatio(candidatePath);
            if (IsPathWithinTargetDetourRatio(candidatePath))
            {
                detected = candidate;
                selectedPath = candidatePath;
                return detected;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackTarget = candidate;
                fallbackPath = candidatePath;
            }
        }

        detected = fallbackTarget;
        selectedPath = fallbackPath;
        return detected;
    }

    private bool IsKnownUnreachable(
        Combatant candidate,
        MapManager mapManager,
        Vector2Int startCell,
        float gridCellSize)
    {
        if (mapManager == null
            || !unreachableTargets.TryGetValue(
                candidate,
                out UnreachableTargetRecord record))
        {
            return false;
        }

        Vector2Int targetCell = WorldPositionToGridCell(
            candidate.transform.position,
            gridCellSize);
        if (record.pathfindingRevision == mapManager.PathfindingRevision
            && record.startCell == startCell
            && record.targetCell == targetCell)
        {
            return true;
        }

        unreachableTargets.Remove(candidate);
        return false;
    }

    private void RememberUnreachable(
        Combatant candidate,
        MapManager mapManager,
        Vector2Int startCell,
        float gridCellSize)
    {
        unreachableTargets[candidate] = new UnreachableTargetRecord
        {
            pathfindingRevision = mapManager.PathfindingRevision,
            startCell = startCell,
            targetCell = WorldPositionToGridCell(
                candidate.transform.position,
                gridCellSize)
        };
    }

    private void EngageTarget(
        Combatant target,
        bool prioritize,
        MapManager.PathResult targetPath = null,
        bool ignoreJobTargetFilter = false)
    {
        if (!IsValidEnemy(target, ignoreJobTargetFilter)
            || (currentTarget != null && currentTarget != target && !prioritize))
        {
            return;
        }

        if (currentTarget == target)
        {
            return;
        }

        bool enteringCombat = !IsCombatEngaged;
        ResetCooldownAlignment();
        currentTarget = target;
        currentTargetPath = targetPath;
        combatStatusLogTimer = 0f;
        combatMovementPurpose = "approaching target";
        loggedCombatPathFailure = false;
        IsCombatEngaged = true;
        SetMovementSpeed(RunningSpeed);
        Debug.Log(
            "[Combat] " + name + " engaged target '" + target.name
            + "' (faction " + target.factionId + ").",
            this);
        if (enteringCombat && this is Villager villager)
        {
            MessageSystem.SendVillagerMessage(
                villager,
                "I'm fighting " + target.name + ".");
            CallForHelp(target);
        }
    }

    private bool IsValidEnemy(Combatant target, bool ignoreJobTargetFilter = false)
    {
        return target != null
            && target != this
            && target.IsAlive
            && target.isActiveAndEnabled
            && target.factionId != factionId
            && (ignoreJobTargetFilter || CanTargetCombatant(target));
    }

    protected virtual bool CanTargetCombatant(Combatant target)
    {
        return true;
    }

    internal bool TryEngageCombatTarget(
        Combatant target,
        MapManager.PathResult targetPath)
    {
        if (!IsValidEnemy(target, true))
        {
            return false;
        }

        EngageTarget(target, true, targetPath, true);
        return currentTarget == target;
    }

    private bool IsAssignedCombatJob()
    {
        Villager villager = this as Villager;
        return villager != null
            && GameData.Instance.TryGetJobDefinition(
                villager.JobAssignment,
                out JobDefinition jobDefinition)
            && jobDefinition.workType == JobWorkType.Combat;
    }

    internal static bool TryFindNearestCombatTarget(
        Villager villager,
        MapManager mapManager,
        out Monster monster)
    {
        return TryFindNearestCombatTarget(villager, mapManager, out monster, out _);
    }

    internal static bool TryFindNearestCombatTarget(
        Villager villager,
        MapManager mapManager,
        out Monster monster,
        out MapManager.PathResult selectedPath)
    {
        monster = null;
        selectedPath = null;
        if (villager == null
            || !villager.IsAlive
            || !villager.isActiveAndEnabled
            || mapManager == null
            || mapManager.GridCellSize <= 0f)
        {
            return false;
        }

        List<KeyValuePair<float, Monster>> candidates =
            new List<KeyValuePair<float, Monster>>();
        for (int index = activeCombatants.Count - 1; index >= 0; index--)
        {
            Combatant combatant = activeCombatants[index];
            if (combatant == null || !combatant.IsAlive || !combatant.isActiveAndEnabled)
            {
                activeCombatants.RemoveAt(index);
                continue;
            }

            Monster candidate = combatant as Monster;
            if (candidate == null || !villager.IsValidEnemy(candidate))
            {
                continue;
            }

            candidates.Add(new KeyValuePair<float, Monster>(
                Vector2.Distance(villager.transform.position, candidate.transform.position),
                candidate));
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        Monster fallbackTarget = null;
        MapManager.PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(
            GameData.Instance.mapSettings.targetPathSearchCandidateLimit,
            candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            Monster candidate = candidates[index].Value;
            if (!mapManager.TryFindPath(
                    villager.transform.position,
                    candidate.transform.position,
                    villager.AttackRange,
                    out MapManager.PathResult candidatePath,
                    false)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            float detourRatio = GetTargetPathDetourRatio(candidatePath);
            if (detourRatio <= GameData.Instance.mapSettings.targetPathDetourRatio)
            {
                monster = candidate;
                selectedPath = candidatePath;
                return true;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackTarget = candidate;
                fallbackPath = candidatePath;
            }
        }

        monster = fallbackTarget;
        selectedPath = fallbackPath;
        return monster != null;
    }

    private static float GetTargetPathDetourRatio(MapManager.PathResult path)
    {
        float straightLineDistance = Vector2.Distance(path.StartPosition, path.Destination);
        if (straightLineDistance <= Mathf.Epsilon)
        {
            return path.Length <= Mathf.Epsilon ? 1f : float.PositiveInfinity;
        }

        return path.Length / straightLineDistance;
    }

    private static bool IsPathWithinTargetDetourRatio(MapManager.PathResult path)
    {
        return path != null
            && GameData.Instance.mapSettings != null
            && GetTargetPathDetourRatio(path)
                <= GameData.Instance.mapSettings.targetPathDetourRatio;
    }

    private void CallForHelp(Combatant enemy)
    {
        VillagerSettings settings = GameData.Instance.villagerSettings;
        MapSettings mapSettings = GameData.Instance.mapSettings;
        if (settings == null || mapSettings == null || mapSettings.gridCellSize <= 0f)
        {
            return;
        }

        float helpRange = settings.combatHelpCallRangeCells * mapSettings.gridCellSize;
        for (int index = activeCombatants.Count - 1; index >= 0; index--)
        {
            Combatant nearby = activeCombatants[index];
            if (nearby == null || !nearby.IsAlive || !nearby.isActiveAndEnabled)
            {
                activeCombatants.RemoveAt(index);
                continue;
            }

            if (nearby == this
                || nearby.factionId != factionId
                || !(nearby is Villager)
                || Vector2.Distance(transform.position, nearby.transform.position) > helpRange)
            {
                continue;
            }

            Villager nearbyVillager = (Villager)nearby;
            nearbyVillager.ReportNearbyCombatTarget(enemy, null);
        }
    }

    private void MoveInCombat(Combatant target)
    {
        float targetDistance = Vector2.Distance(transform.position, target.transform.position);
        bool isInAttackCooldown = Time.time < nextAttackAllowedTime;
        bool shouldAlignDuringCooldown = !attackInProgress
            && isInAttackCooldown
            && targetDistance <= AttackRange * 1.5f;
        if (shouldAlignDuringCooldown)
        {
            currentTargetPath = null;
            if (cooldownAlignmentTarget != target)
            {
                cooldownAlignmentTarget = target;
                cooldownAlignmentSide = 0f;
                cooldownAlignmentPath = null;
                isCooldownAlignmentPending = true;
                MapManager mapManager = MapManager.Instance;
                if (mapManager != null)
                {
                    bool requestAccepted = mapManager.TryExecuteCombatPathfindingRequest(
                        this,
                        () =>
                        {
                            isCooldownAlignmentPending = false;
                            if (!isActiveAndEnabled
                                || currentTarget != target
                                || !target.IsAlive)
                            {
                                return;
                            }

                            if (TryFindShorterCooldownAlignmentPath(
                                    target,
                                    out float side,
                                    out MapManager.PathResult alignmentPath))
                            {
                                cooldownAlignmentSide = side;
                                cooldownAlignmentPath = alignmentPath;
                            }
                            else
                            {
                                cooldownAlignmentSide = 0f;
                                cooldownAlignmentPath = null;
                            }
                        });
                    if (!requestAccepted)
                    {
                        isCooldownAlignmentPending = false;
                        cooldownAlignmentTarget = null;
                        cooldownAlignmentPath = null;
                    }
                }
                else
                {
                    isCooldownAlignmentPending = false;
                    cooldownAlignmentPath = null;
                }
            }

            if (cooldownAlignmentSide != 0f)
            {
                combatMovementPurpose = "aligning horizontally with target";
                Vector3 destination = target.transform.position
                    + Vector3.right * (cooldownAlignmentSide * AttackRange);
                UpdateFacingFromDirection(destination - transform.position);
                if (cooldownAlignmentPath != null)
                {
                    MapManager.PathResult alignmentPath = cooldownAlignmentPath;
                    cooldownAlignmentPath = null;
                    MoveToPrecomputedCombatPath(alignmentPath);
                }
                else
                {
                    MoveToCombatTarget(destination);
                }
                if (HasFailedPathRequest)
                {
                    LogCombatPathFailure(target);
                }
                else
                {
                    loggedCombatPathFailure = false;
                }

                return;
            }
        }
        else
        {
            ResetCooldownAlignment();
        }

        combatMovementPurpose = "approaching target";
        if (targetDistance <= AttackRange)
        {
            currentTargetPath = null;
            StopMoving();
            loggedCombatPathFailure = false;
            return;
        }

        UpdateFacingFromDirection(target.transform.position - transform.position);
        if (currentTargetPath != null)
        {
            MoveToPrecomputedCombatPath(currentTargetPath);
            currentTargetPath = null;
        }
        else
        {
            MoveToMovingCombatTarget(target.transform.position, AttackRange);
        }
        if (HasFailedPathRequest)
        {
            LogCombatPathFailure(target);
        }
        else
        {
            loggedCombatPathFailure = false;
        }
    }

    private bool TryFindShorterCooldownAlignmentPath(
        Combatant target,
        out float side,
        out MapManager.PathResult selectedPath)
    {
        side = 0f;
        selectedPath = null;
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || AttackRange <= 0f)
        {
            return false;
        }

        Vector3 leftDestination = target.transform.position + Vector3.left * AttackRange;
        Vector3 rightDestination = target.transform.position + Vector3.right * AttackRange;
        bool hasLeftPath = mapManager.TryFindPath(
            transform.position,
            leftDestination,
            0f,
            out MapManager.PathResult leftPath,
            PrioritizeRoadPaths);
        bool hasRightPath = mapManager.TryFindPath(
            transform.position,
            rightDestination,
            0f,
            out MapManager.PathResult rightPath,
            PrioritizeRoadPaths);
        if (!hasLeftPath && !hasRightPath)
        {
            return false;
        }

        if (hasLeftPath
            && (!hasRightPath
                || leftPath.Length <= rightPath.Length))
        {
            side = -1f;
            selectedPath = leftPath;
        }
        else
        {
            side = 1f;
            selectedPath = rightPath;
        }

        return true;
    }

    private void ResetCooldownAlignment()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.CancelPathfindingRequest(this, "combat-alignment");
        }

        cooldownAlignmentTarget = null;
        cooldownAlignmentSide = 0f;
        cooldownAlignmentPath = null;
        isCooldownAlignmentPending = false;
    }

    private void LogCombatPathFailure(Combatant target)
    {
        if (loggedCombatPathFailure)
        {
            return;
        }

        MapManager mapManager = MapManager.Instance;
        Debug.LogWarning(
            "[Combat] " + name + " could not find a path to target '"
            + (target != null ? target.name : "none") + "' from "
            + transform.position + " toward "
            + (target != null ? target.transform.position.ToString() : "unknown position")
            + ". Pathfinding revision: "
            + (mapManager != null ? mapManager.PathfindingRevision.ToString() : "unavailable")
            + ". Retrying combat movement.",
            this);
        loggedCombatPathFailure = true;
    }

    private void LogCombatStatusIfDue(float deltaTime)
    {
        if (!IsAlive || !IsCombatEngaged || currentTarget == null)
        {
            combatStatusLogTimer = 0f;
            return;
        }

        combatStatusLogTimer += deltaTime;
        if (combatStatusLogTimer < CombatStatusLogIntervalSeconds)
        {
            return;
        }

        float reportedInterval = combatStatusLogTimer;
        combatStatusLogTimer = 0f;
        string action = attackInProgress
            ? (!attackHasImpacted
                ? "attacking (wind-up)"
                : Time.time < attackAnimationEndTime
                    ? "attacking (recovery animation)"
                    : "attacking (impact resolved)")
            : IsMoving
                ? combatMovementPurpose
                : !IsWithinAttackRange(currentTarget)
                    ? "waiting outside attack range"
                    : Time.time < nextAttackAllowedTime
                        ? "waiting for attack cooldown"
                        : "in range and ready to attack";

        Debug.Log(
            "[Combat status] " + name + " engaged with '" + currentTarget.name
            + "': " + action + " for " + reportedInterval.ToString("0.0")
            + "s; moving=" + IsMoving
            + ", attacking=" + attackInProgress
            + ", position=" + transform.position
            + ", targetPosition=" + currentTarget.transform.position
            + ", targetDistance="
            + Vector2.Distance(transform.position, currentTarget.transform.position).ToString("0.00")
            + ", movementSpeed=" + MovementSpeed.ToString("0.00")
            + ", attackCooldownRemaining="
            + Mathf.Max(0f, nextAttackAllowedTime - Time.time).ToString("0.00")
            + "s, pathFailed=" + HasFailedPathRequest + ".",
            this);
    }

    private bool IsWithinAttackRange(Combatant target)
    {
        return Vector2.Distance(transform.position, target.transform.position) <= AttackRange;
    }

    private static Vector2Int WorldPositionToGridCell(Vector3 position, float gridCellSize)
    {
        return new Vector2Int(
            Mathf.FloorToInt(position.x / gridCellSize),
            Mathf.FloorToInt(position.y / gridCellSize));
    }

    private void UpdateAttack(Combatant target)
    {
        if (attackInProgress && attackHasImpacted)
        {
            if (Time.time >= attackAnimationEndTime)
            {
                ResetAttack(false);
            }

            return;
        }

        if (!attackInProgress)
        {
            if (Time.time < nextAttackAllowedTime || !IsWithinAttackRange(target))
            {
                return;
            }

            attackInProgress = true;
            attackWindupTimer = combatSettings.attackWindupSeconds;
            attackHasImpacted = false;
            float animationDuration = combatSettings.attackWindupSeconds
                + combatSettings.attackRecoverySeconds;
            attackAnimationEndTime = Time.time + animationDuration;
            nextAttackAllowedTime = attackAnimationEndTime + combatSettings.attackCooldownSeconds;
            PlayCombatAttackAnimation(animationDuration);
        }

        attackWindupTimer = Mathf.Max(0f, attackWindupTimer - Time.deltaTime);
        if (!attackHasImpacted && attackWindupTimer <= 0f)
        {
            attackHasImpacted = true;
            target.TakeDamage(AttackDamage, this);
        }
    }

    private void ResetAttack(bool resetCooldown)
    {
        bool wasInProgress = attackInProgress;
        attackWindupTimer = 0f;
        attackInProgress = false;
        attackHasImpacted = false;
        attackAnimationEndTime = 0f;
        if (wasInProgress)
        {
            CancelCombatAttackAnimation();
        }

        if (resetCooldown)
        {
            nextAttackAllowedTime = Time.time;
        }
    }

    private void BeginKnockback(Combatant attacker, int distanceInCells)
    {
        Vector2 direction = (Vector2)transform.position - (Vector2)attacker.transform.position;
        if (direction.sqrMagnitude <= 0.000001f)
        {
            Vector2Int fallbackDirection = -attacker.FacingDirection;
            direction = new Vector2(fallbackDirection.x, fallbackDirection.y);
            if (direction.sqrMagnitude <= 0.000001f)
            {
                direction = Vector2.right;
            }
        }

        BeginKnockback(direction, distanceInCells);
    }

    public void ApplyKnockbackFrom(Vector3 sourcePosition, int distanceInCells)
    {
        if (!IsAlive || distanceInCells <= 0)
        {
            return;
        }

        Vector2 direction = (Vector2)transform.position - (Vector2)sourcePosition;
        if (direction.sqrMagnitude <= 0.000001f)
        {
            direction = Vector2.up;
        }

        BeginKnockback(direction, distanceInCells);
    }

    private void BeginKnockback(Vector2 direction, int distanceInCells)
    {
        if (distanceInCells <= 0)
        {
            return;
        }

        MapManager mapManager = MapManager.Instance;
        GameData gameData = GameData.Instance;
        float gridCellSize = mapManager != null ? mapManager.GridCellSize : 0f;
        if (mapManager == null || gridCellSize <= 0f)
        {
            Debug.LogError("Knockback requires an active MapManager with a valid grid.", this);
            return;
        }

        direction.Normalize();
        float requestedDistance = distanceInCells * gridCellSize;
        float availableDistance = GetAvailableKnockbackDistance(
            mapManager,
            transform.position,
            direction,
            requestedDistance,
            gridCellSize);
        if (availableDistance <= 0.001f)
        {
            return;
        }

        CombatSettings sharedCombatSettings = gameData.combatSettings;
        if (sharedCombatSettings == null
            || sharedCombatSettings.knockbackDurationPerCellSeconds <= 0f)
        {
            Debug.LogError("Knockback duration settings could not be loaded from GameData.", this);
            return;
        }

        knockbackStartPosition = transform.position;
        ResetAttack(false);
        knockbackEndPosition = knockbackStartPosition + (Vector3)(direction * availableDistance);
        knockbackEndPosition.z = knockbackStartPosition.z;
        knockbackDuration = availableDistance / gridCellSize
            * sharedCombatSettings.knockbackDurationPerCellSeconds;
        knockbackElapsed = 0f;
        IsKnockedBack = true;
        StopMoving();
        SetMovementAnimationSuppressed(true);
        if (armMotion != null)
        {
            armMotion.SetPaused(true);
        }
    }

    private static float GetAvailableKnockbackDistance(
        MapManager mapManager,
        Vector3 startPosition,
        Vector2 direction,
        float requestedDistance,
        float gridCellSize)
    {
        int sampleCount = Mathf.CeilToInt(requestedDistance / (gridCellSize * 0.05f));
        Vector2Int lastCell = WorldPositionToGridCell(startPosition, gridCellSize);
        float lastAvailableDistance = 0f;
        for (int sampleIndex = 1; sampleIndex <= sampleCount; sampleIndex++)
        {
            float distance = requestedDistance * sampleIndex / sampleCount;
            Vector2 samplePosition = (Vector2)startPosition + direction * distance;
            Vector2Int sampleCell = WorldPositionToGridCell(samplePosition, gridCellSize);
            if (sampleCell == lastCell)
            {
                lastAvailableDistance = distance;
                continue;
            }

            if (!mapManager.IsCellAvailableForMovement(sampleCell))
            {
                break;
            }

            lastCell = sampleCell;
            lastAvailableDistance = distance;
        }

        return lastAvailableDistance;
    }

    private void UpdateKnockback(float deltaTime)
    {
        knockbackElapsed = Mathf.Min(knockbackDuration, knockbackElapsed + deltaTime);
        float progress = knockbackElapsed / knockbackDuration;
        transform.position = Vector3.Lerp(knockbackStartPosition, knockbackEndPosition, progress);
        if (knockbackElapsed < knockbackDuration)
        {
            return;
        }

        IsKnockedBack = false;
        SetMovementAnimationSuppressed(false);
        if (armMotion != null)
        {
            armMotion.SetPaused(false);
        }
    }

    private Transform FindRightArm()
    {
        Transform[] childTransforms = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in childTransforms)
        {
            if (child != transform && child.name == "rightArm")
            {
                return child;
            }
        }

        return null;
    }

    protected void Die(
        Combatant killer = null,
        DeathCause cause = DeathCause.Unknown)
    {
        if (!IsAlive)
        {
            return;
        }

        CauseOfDeath = cause == DeathCause.Unknown && killer != null
            ? DeathCause.Combat
            : cause;
        Debug.Log(
            "[Combat] " + name + " died"
            + (killer != null ? " to '" + killer.name + "'" : "")
            + ".",
            this);
        IsAlive = false;
        IsCombatEngaged = false;
        combatStatusLogTimer = 0f;
        activeCombatants.Remove(this);
        currentTarget = null;
        currentTargetPath = null;
        detectionTimer = 0f;
        loggedCombatPathFailure = false;
        ResetAttack(false);
        StopMoving();
        OnDeath(killer);
        Destroy(gameObject);
    }
}
