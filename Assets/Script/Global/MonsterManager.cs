using System.Collections.Generic;
using UnityEngine;

public class MonsterManager : MonoBehaviour
{
    private sealed class AttackScheduleState
    {
        public MonsterAttackDefinition definition;
        public bool isActive;
        public float nextAttackTime;
        public int nextCountdownIndex;
    }

    private static readonly int[] AttackCountdownSeconds = { 10, 5, 3, 2, 1 };

    private static MonsterManager instance;

    public static MonsterManager Instance
    {
        get { return instance; }
    }

    [SerializeField] private GameObject monsterPrefab;

    private readonly List<Monster> spawnedMonsters = new List<Monster>();
    private readonly HashSet<Monster> attackSpawnedMonsters = new HashSet<Monster>();
    private readonly Dictionary<string, int> monsterNameIndices =
        new Dictionary<string, int>();
    private readonly List<AttackScheduleState> attackSchedules =
        new List<AttackScheduleState>();
    private MonsterDefinition[] definitions;
    private MonsterAttackDefinition[] attackDefinitions;
    private MonsterSpawnSettings spawnSettings;
    private float spawnTimer;
    private float elapsedGameTimeSeconds;
    private int nextAttackSpawnRequestId;

    public IReadOnlyList<Monster> Monsters
    {
        get { return spawnedMonsters; }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogError("Only one MonsterManager can be active at a time.", this);
            enabled = false;
            return;
        }

        instance = this;
        GameData gameData = GameData.Instance;
        definitions = gameData.monsterDefinitions;
        attackDefinitions = gameData.monsterAttackDefinitions;
        spawnSettings = gameData.monsterSpawnSettings;
    }

    private void Start()
    {
        if (monsterPrefab == null
            || monsterPrefab.GetComponent<Monster>() == null
            || definitions == null
            || definitions.Length == 0
            || attackDefinitions == null
            || spawnSettings == null)
        {
            Debug.LogError(
                "MonsterManager requires a Monster prefab and valid monster data from GameData.",
                this);
            enabled = false;
            return;
        }

        if (MapManager.Instance == null)
        {
            Debug.LogError("MonsterManager requires an active MapManager.", this);
            enabled = false;
            return;
        }

        if (Player.Instance == null)
        {
            Debug.LogError("MonsterManager requires an active Player.", this);
            enabled = false;
            return;
        }

        if (UnityEngine.Camera.main == null)
        {
            Debug.LogError("Monster spawning requires an active camera tagged MainCamera.", this);
            enabled = false;
            return;
        }

        spawnTimer = spawnSettings.spawnIntervalSeconds;
        InitializeAttackSchedules();
    }

    private void Update()
    {
        PruneInactiveMonsters();
        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            spawnTimer = spawnSettings.spawnIntervalSeconds;
            TrySpawnOneMonster();
        }

        float deltaTime = Time.deltaTime;
        elapsedGameTimeSeconds += deltaTime;
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null
            || !mapManager.TryGetFirstRoadStartPosition(out _))
        {
            foreach (AttackScheduleState schedule in attackSchedules)
            {
                if (schedule.isActive)
                {
                    schedule.nextAttackTime += deltaTime;
                }
            }

            return;
        }

        UpdateAttackSchedules(mapManager);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void TrySpawnOneMonster()
    {
        if (spawnedMonsters.Count >= spawnSettings.maximumTotalAmount)
        {
            return;
        }

        MonsterDefinition definition = ChooseSpawnDefinition();
        if (definition == null)
        {
            return;
        }

        if (!TryFindSpawnPosition(out Vector3 spawnPosition))
        {
            Debug.LogWarning(
                "MonsterManager could not find a valid spawn position for '" + definition.id
                + "' after " + spawnSettings.spawnPositionAttemptsPerInterval + " attempts.",
                this);
            return;
        }

        GameObject monsterObject = Instantiate(monsterPrefab, spawnPosition, Quaternion.identity);
        Monster monster = monsterObject.GetComponent<Monster>();
        if (monster == null || !monster.Configure(definition))
        {
            Debug.LogError(
                "Could not configure a spawned monster using definition '" + definition.id + "'.",
                monsterObject);
            Destroy(monsterObject);
            return;
        }

        AssignUniqueMonsterName(monster);
        spawnedMonsters.Add(monster);
    }

    private MonsterDefinition ChooseSpawnDefinition()
    {
        float totalWeight = 0f;
        foreach (MonsterDefinition definition in definitions)
        {
            if (definition != null
                && definition.spawnWeight > 0f
                && definition.maximumAmount > CountMonstersOfType(definition.id))
            {
                totalWeight += definition.spawnWeight;
            }
        }

        if (totalWeight <= 0f)
        {
            return null;
        }

        float selection = UnityEngine.Random.value * totalWeight;
        foreach (MonsterDefinition definition in definitions)
        {
            if (definition == null
                || definition.spawnWeight <= 0f
                || definition.maximumAmount <= CountMonstersOfType(definition.id))
            {
                continue;
            }

            selection -= definition.spawnWeight;
            if (selection <= 0f)
            {
                return definition;
            }
        }

        return null;
    }

    private bool TryFindSpawnPosition(out Vector3 spawnPosition)
    {
        spawnPosition = Vector3.zero;
        MapManager mapManager = MapManager.Instance;
        UnityEngine.Camera activeCamera = UnityEngine.Camera.main;
        if (mapManager == null || activeCamera == null || Player.Instance == null)
        {
            return false;
        }

        for (int attempt = 0; attempt < spawnSettings.spawnPositionAttemptsPerInterval; attempt++)
        {
            if (!mapManager.TryGetRandomAvailableMapCellPosition(out Vector3 candidate))
            {
                continue;
            }

            if (IsInsideCameraView(activeCamera, candidate)
                || IsTooCloseToVillager(candidate))
            {
                continue;
            }

            spawnPosition = candidate;
            return true;
        }

        return false;
    }

    private bool IsTooCloseToVillager(Vector3 position)
    {
        foreach (VillagerRecord record in Player.Instance.Villagers)
        {
            Villager villager = record != null ? record.Villager : null;
            if (villager != null
                && villager.IsAlive
                && Vector2.Distance(position, villager.transform.position)
                    < spawnSettings.minimumVillagerDistance)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInsideCameraView(UnityEngine.Camera activeCamera, Vector3 position)
    {
        Vector3 viewportPosition = activeCamera.WorldToViewportPoint(position);
        return viewportPosition.z >= 0f
            && viewportPosition.x >= 0f
            && viewportPosition.x <= 1f
            && viewportPosition.y >= 0f
            && viewportPosition.y <= 1f;
    }

    private int CountMonstersOfType(string definitionId)
    {
        int count = 0;
        foreach (Monster monster in spawnedMonsters)
        {
            if (monster != null
                && monster.IsAlive
                && monster.DefinitionId == definitionId)
            {
                count++;
            }
        }

        return count;
    }

    private void PruneInactiveMonsters()
    {
        for (int index = spawnedMonsters.Count - 1; index >= 0; index--)
        {
            Monster monster = spawnedMonsters[index];
            if (monster == null || !monster.IsAlive)
            {
                attackSpawnedMonsters.Remove(monster);
                spawnedMonsters.RemoveAt(index);
            }
        }
    }

    public bool RestoreSavedMonsters(GameSaveMonster[] savedMonsters)
    {
        if (savedMonsters == null
            || monsterPrefab == null
            || definitions == null
            || definitions.Length == 0
            || spawnSettings == null)
        {
            Debug.LogError(
                "Cannot restore monsters without saved data, a Monster prefab, and valid definitions.",
                this);
            return false;
        }

        List<Monster> restoredMonsters = new List<Monster>();
        foreach (GameSaveMonster savedMonster in savedMonsters)
        {
            MonsterDefinition definition = savedMonster != null
                ? FindDefinition(savedMonster.definitionId)
                : null;
            if (savedMonster == null
                || savedMonster.position == null
                || definition == null
                || definition.combatSettings == null)
            {
                Debug.LogError("A saved monster could not be resolved to a valid monster definition.", this);
                DestroyRestoredMonsters(restoredMonsters);
                return false;
            }

            Vector3 position = new Vector3(
                savedMonster.position.x,
                savedMonster.position.y,
                savedMonster.position.z);
            GameObject monsterObject = Instantiate(monsterPrefab, position, Quaternion.identity);
            Monster monster = monsterObject.GetComponent<Monster>();
            if (monster == null
                || !monster.Configure(definition)
                || !monster.SetFaction(savedMonster.factionId)
                || !monster.RestoreHealth(savedMonster.health)
                || (savedMonster.isMarchingToVillageCenter
                    && (savedMonster.marchTargetPosition == null
                        || !monster.SetMarchTarget(new Vector3(
                            savedMonster.marchTargetPosition.x,
                            savedMonster.marchTargetPosition.y,
                            savedMonster.marchTargetPosition.z)))))
            {
                Debug.LogError(
                    "Could not restore a saved monster using definition '" + definition.id + "'.",
                    monsterObject);
                Destroy(monsterObject);
                DestroyRestoredMonsters(restoredMonsters);
                return false;
            }

            monster.transform.position = position;
            restoredMonsters.Add(monster);
        }

        foreach (Monster existingMonster in spawnedMonsters)
        {
            if (existingMonster != null)
            {
                Destroy(existingMonster.gameObject);
            }
        }

        spawnedMonsters.Clear();
        attackSpawnedMonsters.Clear();
        monsterNameIndices.Clear();
        foreach (Monster monster in restoredMonsters)
        {
            AssignUniqueMonsterName(monster);
        }

        spawnedMonsters.AddRange(restoredMonsters);
        foreach (int index in GetSavedAttackSpawnIndices(savedMonsters))
        {
            attackSpawnedMonsters.Add(restoredMonsters[index]);
        }

        spawnTimer = spawnSettings.spawnIntervalSeconds;
        return true;
    }

    public float ElapsedGameTimeSeconds
    {
        get { return elapsedGameTimeSeconds; }
    }

    public bool IsAttackSpawned(Monster monster)
    {
        return monster != null && attackSpawnedMonsters.Contains(monster);
    }

    internal void NotifyAttackMonsterReachedRoad(Monster monster)
    {
        if (monster != null)
        {
            attackSpawnedMonsters.Remove(monster);
        }
    }

    public GameSaveMonsterAttackSchedule[] GetAttackSchedulesForSave()
    {
        GameSaveMonsterAttackSchedule[] savedSchedules =
            new GameSaveMonsterAttackSchedule[attackSchedules.Count];
        for (int index = 0; index < attackSchedules.Count; index++)
        {
            AttackScheduleState schedule = attackSchedules[index];
            savedSchedules[index] = new GameSaveMonsterAttackSchedule
            {
                attackId = schedule.definition.id,
                isActive = schedule.isActive,
                nextAttackTime = schedule.nextAttackTime,
                nextCountdownIndex = schedule.nextCountdownIndex
            };
        }

        return savedSchedules;
    }

    public bool RestoreAttackSchedule(
        float savedElapsedGameTimeSeconds,
        GameSaveMonsterAttackSchedule[] savedSchedules)
    {
        if (!IsFiniteNonnegative(savedElapsedGameTimeSeconds)
            || savedSchedules == null
            || savedSchedules.Length != attackSchedules.Count)
        {
            Debug.LogError("Saved monster attack scheduling data is incomplete or invalid.", this);
            return false;
        }

        List<AttackScheduleState> restoredSchedules =
            new List<AttackScheduleState>(attackSchedules.Count);
        HashSet<string> restoredAttackIds = new HashSet<string>();
        foreach (GameSaveMonsterAttackSchedule savedSchedule in savedSchedules)
        {
            AttackScheduleState configuredSchedule = null;
            if (savedSchedule != null)
            {
                foreach (AttackScheduleState schedule in attackSchedules)
                {
                    if (schedule.definition.id == savedSchedule.attackId)
                    {
                        configuredSchedule = schedule;
                        break;
                    }
                }
            }

            if (savedSchedule == null
                || configuredSchedule == null
                || !restoredAttackIds.Add(savedSchedule.attackId)
                || savedSchedule.isActive != configuredSchedule.definition.activeOnStart
                || !IsFiniteNonnegative(savedSchedule.nextAttackTime)
                || savedSchedule.nextCountdownIndex < 0
                || savedSchedule.nextCountdownIndex > AttackCountdownSeconds.Length
                || (!savedSchedule.isActive
                    && (savedSchedule.nextAttackTime != 0f
                        || savedSchedule.nextCountdownIndex != 0)))
            {
                Debug.LogError(
                    "A saved monster attack schedule does not match the configured attack definitions.",
                    this);
                return false;
            }

            restoredSchedules.Add(new AttackScheduleState
            {
                definition = configuredSchedule.definition,
                isActive = savedSchedule.isActive,
                nextAttackTime = savedSchedule.nextAttackTime,
                nextCountdownIndex = savedSchedule.nextCountdownIndex
            });
        }

        elapsedGameTimeSeconds = savedElapsedGameTimeSeconds;
        attackSchedules.Clear();
        attackSchedules.AddRange(restoredSchedules);
        return true;
    }

    private void InitializeAttackSchedules()
    {
        elapsedGameTimeSeconds = 0f;
        attackSchedules.Clear();
        foreach (MonsterAttackDefinition definition in attackDefinitions)
        {
            attackSchedules.Add(new AttackScheduleState
            {
                definition = definition,
                isActive = definition.activeOnStart,
                nextAttackTime = definition.activeOnStart
                    ? definition.gameTimeBeforeFirstAttackSeconds
                    : 0f
            });
        }
    }

    private void UpdateAttackSchedules(MapManager mapManager)
    {
        foreach (AttackScheduleState schedule in attackSchedules)
        {
            if (!schedule.isActive)
            {
                continue;
            }

            float secondsUntilAttack = schedule.nextAttackTime - elapsedGameTimeSeconds;
            while (schedule.nextCountdownIndex < AttackCountdownSeconds.Length
                && secondsUntilAttack
                    <= AttackCountdownSeconds[schedule.nextCountdownIndex])
            {
                int countdownSeconds =
                    AttackCountdownSeconds[schedule.nextCountdownIndex];
                MessageSystem.SendSystemMessage(
                    "The " + schedule.definition.id + " attack begins in "
                    + countdownSeconds + " seconds.",
                    this);
                schedule.nextCountdownIndex++;
            }

            if (secondsUntilAttack > 0f
                || schedule.nextCountdownIndex < AttackCountdownSeconds.Length)
            {
                continue;
            }

            if (!mapManager.TryGetRandomRoadStartPosition(out Vector3 targetRoadPosition))
            {
                Debug.LogError(
                    "Could not select a road for the scheduled '" + schedule.definition.id
                    + "' monster attack.",
                    this);
                schedule.nextAttackTime = elapsedGameTimeSeconds
                    + UnityEngine.Random.Range(
                        schedule.definition.minimumIntervalSeconds,
                        schedule.definition.maximumIntervalSeconds);
                schedule.nextCountdownIndex = 0;
                continue;
            }

            MessageSystem.SendSystemMessage(
                "The " + schedule.definition.id + " attack has started.",
                this);
            SpawnAttack(schedule.definition, targetRoadPosition);
            schedule.nextAttackTime = elapsedGameTimeSeconds
                + UnityEngine.Random.Range(
                    schedule.definition.minimumIntervalSeconds,
                    schedule.definition.maximumIntervalSeconds);
            schedule.nextCountdownIndex = 0;
        }
    }

    private void SpawnAttack(MonsterAttackDefinition attack, Vector3 targetRoadPosition)
    {
        List<MonsterDefinition> requestedSpawns = new List<MonsterDefinition>();
        foreach (MonsterAttackMonsterAmountDefinition monsterAmount in attack.monsters)
        {
            int amount = UnityEngine.Random.Range(
                monsterAmount.minimumAmount,
                monsterAmount.maximumAmount + 1);
            MonsterDefinition definition = FindDefinition(monsterAmount.monsterId);
            for (int index = 0; index < amount; index++)
            {
                if (definition != null)
                {
                    requestedSpawns.Add(definition);
                }
            }
        }

        if (requestedSpawns.Count == 0)
        {
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            ReportAttackSpawnFailure(attack);
            return;
        }

        int remainingRequests = requestedSpawns.Count;
        bool failedToSpawnMonster = false;
        foreach (MonsterDefinition definition in requestedSpawns)
        {
            string requestKey = "monster-attack-spawn-" + nextAttackSpawnRequestId++;
            if (!mapManager.EnqueuePathfindingRequest(
                    MapManager.PathfindingQueueType.Monster,
                    this,
                    requestKey,
                    () =>
                    {
                        if (!TrySpawnAttackMonster(
                                definition,
                                targetRoadPosition,
                                mapManager))
                        {
                            failedToSpawnMonster = true;
                        }

                        remainingRequests--;
                        if (remainingRequests == 0 && failedToSpawnMonster)
                        {
                            ReportAttackSpawnFailure(attack);
                        }
                    }))
            {
                failedToSpawnMonster = true;
                remainingRequests--;
            }
        }

        if (remainingRequests == 0 && failedToSpawnMonster)
        {
            ReportAttackSpawnFailure(attack);
        }
    }

    private bool TrySpawnAttackMonster(
        MonsterDefinition definition,
        Vector3 targetRoadPosition,
        MapManager mapManager)
    {
        if (definition == null
            || mapManager == null
            || !mapManager.TryGetRandomAttackSpawnPosition(
                targetRoadPosition,
                spawnSettings.spawnPositionAttemptsPerInterval,
                out Vector3 spawnPosition))
        {
            return false;
        }

        GameObject monsterObject = Instantiate(monsterPrefab, spawnPosition, Quaternion.identity);
        Monster monster = monsterObject.GetComponent<Monster>();
        if (monster == null
            || !monster.Configure(definition)
            || !monster.SetMarchTarget(targetRoadPosition))
        {
            Debug.LogError(
                "Could not configure an attack monster using definition '"
                + definition.id + "'.",
                monsterObject);
            Destroy(monsterObject);
            return false;
        }

        AssignUniqueMonsterName(monster);
        spawnedMonsters.Add(monster);
        attackSpawnedMonsters.Add(monster);
        return true;
    }

    private void ReportAttackSpawnFailure(MonsterAttackDefinition attack)
    {
        string message = "Some monsters in the " + attack.id
            + " attack could not be spawned because no unoccupied map-edge positions "
            + "with a clear path to the selected road were available.";
        Debug.LogWarning(message, this);
        MessageSystem.SendSystemMessage(message, this);
    }

    private void AssignUniqueMonsterName(Monster monster)
    {
        int nextIndex;
        monsterNameIndices.TryGetValue(monster.DefinitionId, out nextIndex);
        nextIndex++;
        monsterNameIndices[monster.DefinitionId] = nextIndex;
        monster.gameObject.name = monster.DefinitionId + " " + nextIndex;
    }

    private static bool IsFiniteNonnegative(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
    }

    private static List<int> GetSavedAttackSpawnIndices(GameSaveMonster[] savedMonsters)
    {
        List<int> attackSpawnIndices = new List<int>();
        for (int index = 0; index < savedMonsters.Length; index++)
        {
            if (savedMonsters[index].isAttackSpawned)
            {
                attackSpawnIndices.Add(index);
            }
        }

        return attackSpawnIndices;
    }

    private MonsterDefinition FindDefinition(string definitionId)
    {
        if (string.IsNullOrWhiteSpace(definitionId))
        {
            return null;
        }

        foreach (MonsterDefinition definition in definitions)
        {
            if (definition != null && definition.id == definitionId)
            {
                return definition;
            }
        }

        return null;
    }

    private static void DestroyRestoredMonsters(List<Monster> monsters)
    {
        foreach (Monster monster in monsters)
        {
            if (monster != null)
            {
                Destroy(monster.gameObject);
            }
        }
    }
}
