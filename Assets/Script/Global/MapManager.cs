using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class MapManager : MonoBehaviour
{
    public enum PathfindingQueueType
    {
        Villager,
        Monster
    }

    public sealed class PathResult
    {
        public Vector3 StartPosition { get; private set; }
        public Vector3 Destination { get; private set; }
        public float ArrivalDistance { get; private set; }
        public bool PrioritizeRoads { get; private set; }
        public int PathfindingRevision { get; private set; }
        public float Length { get; private set; }
        public List<Vector3> Waypoints { get; private set; }

        internal PathResult(
            Vector3 startPosition,
            Vector3 destination,
            float arrivalDistance,
            bool prioritizeRoads,
            int pathfindingRevision,
            float length,
            List<Vector3> waypoints)
        {
            StartPosition = startPosition;
            Destination = destination;
            ArrivalDistance = arrivalDistance;
            PrioritizeRoads = prioritizeRoads;
            PathfindingRevision = pathfindingRevision;
            Length = length;
            Waypoints = waypoints;
        }
    }

    private const int PathComponentCacheWorkBudgetPerFrame = 8192;

    private const int WaterNorthBit = 1;
    private const int WaterEastBit = 2;
    private const int WaterSouthBit = 4;
    private const int WaterWestBit = 8;
    private const int WaterNorthEastBit = 1;
    private const int WaterSouthEastBit = 2;
    private const int WaterSouthWestBit = 4;
    private const int WaterNorthWestBit = 8;
    private static readonly Vector2Int[] PathfindingDirections =
    {
        Vector2Int.left,
        Vector2Int.right,
        Vector2Int.down,
        Vector2Int.up,
        new Vector2Int(-1, -1),
        new Vector2Int(-1, 1),
        new Vector2Int(1, -1),
        new Vector2Int(1, 1)
    };

    private sealed class AvailableHouseRecord
    {
        public HousePlotRecord housePlot;
        public GameObject houseObject;
        public PathResult path;
    }

    private sealed class PathfindingRequest
    {
        public MonoBehaviour requester;
        public string key;
        public Action action;
    }

    private sealed class PathfindingRequestQueue
    {
        public readonly List<PathfindingRequest> requests =
            new List<PathfindingRequest>();
        public float nextExecutionTime;
        public bool isExecuting;
    }

    private sealed class GeneratedRiver
    {
        public readonly List<Vector2Int> centerline;
        public readonly HashSet<Vector2Int> cells;

        public GeneratedRiver(List<Vector2Int> riverCenterline, HashSet<Vector2Int> riverCells)
        {
            centerline = riverCenterline;
            cells = riverCells;
        }
    }

    private struct PathfindingNode
    {
        public Vector2Int cell;
        public float movementCost;
        public float estimatedTotalCost;
    }

    private sealed class PathfindingMinHeap
    {
        private readonly List<PathfindingNode> nodes = new List<PathfindingNode>();

        public int Count
        {
            get { return nodes.Count; }
        }

        public void Enqueue(PathfindingNode node)
        {
            int index = nodes.Count;
            nodes.Add(node);
            while (index > 0)
            {
                int parentIndex = (index - 1) / 2;
                if (!HasHigherPriority(nodes[index], nodes[parentIndex]))
                {
                    break;
                }

                Swap(index, parentIndex);
                index = parentIndex;
            }
        }

        public PathfindingNode Dequeue()
        {
            PathfindingNode first = nodes[0];
            int lastIndex = nodes.Count - 1;
            PathfindingNode last = nodes[lastIndex];
            nodes.RemoveAt(lastIndex);
            if (nodes.Count == 0)
            {
                return first;
            }

            nodes[0] = last;
            int index = 0;
            while (true)
            {
                int leftIndex = index * 2 + 1;
                if (leftIndex >= nodes.Count)
                {
                    break;
                }

                int rightIndex = leftIndex + 1;
                int bestChildIndex = rightIndex < nodes.Count
                    && HasHigherPriority(nodes[rightIndex], nodes[leftIndex])
                    ? rightIndex
                    : leftIndex;
                if (!HasHigherPriority(nodes[bestChildIndex], nodes[index]))
                {
                    break;
                }

                Swap(index, bestChildIndex);
                index = bestChildIndex;
            }

            return first;
        }

        private void Swap(int firstIndex, int secondIndex)
        {
            PathfindingNode temporary = nodes[firstIndex];
            nodes[firstIndex] = nodes[secondIndex];
            nodes[secondIndex] = temporary;
        }

        private static bool HasHigherPriority(PathfindingNode first, PathfindingNode second)
        {
            return first.estimatedTotalCost < second.estimatedTotalCost
                || (first.estimatedTotalCost == second.estimatedTotalCost
                    && first.movementCost < second.movementCost);
        }
    }

    private sealed class WaterTileSpriteSet
    {
        public Sprite[] isolated;
        public Sprite[] endNorth;
        public Sprite[] channelNorthSouth;
        public Sprite[][] elbowNorthEastByDiagonal;
        public Sprite[][] threeSidesWestByDiagonals;
        public Sprite[][] fullByDiagonals;
    }

    [Serializable]
    private class RoadRecord
    {
        public List<Vector3> keyPoints = new List<Vector3>();
    }

    private static MapManager instance;

    public static MapManager Instance
    {
        get { return instance; }
    }

    public Vector3[][] GetRoadKeyPointPaths()
    {
        Vector3[][] paths = new Vector3[roads.Count][];
        for (int index = 0; index < roads.Count; index++)
        {
            List<Vector3> keyPoints = roads[index] != null
                ? roads[index].keyPoints
                : null;
            paths[index] = keyPoints != null ? keyPoints.ToArray() : new Vector3[0];
        }

        return paths;
    }

    public bool TryGetFirstRoadStartPosition(out Vector3 position)
    {
        position = Vector3.zero;
        if (roads.Count == 0
            || roads[0] == null
            || roads[0].keyPoints == null
            || roads[0].keyPoints.Count == 0)
        {
            return false;
        }

        position = roads[0].keyPoints[0];
        return true;
    }

    public bool TryGetRandomRoadStartPosition(out Vector3 position)
    {
        position = Vector3.zero;
        List<RoadRecord> validRoads = new List<RoadRecord>();
        foreach (RoadRecord road in roads)
        {
            if (road != null && road.keyPoints != null && road.keyPoints.Count > 0)
            {
                validRoads.Add(road);
            }
        }

        if (validRoads.Count == 0)
        {
            return false;
        }

        RoadRecord selectedRoad =
            validRoads[UnityEngine.Random.Range(0, validRoads.Count)];
        position = selectedRoad.keyPoints[0];
        return true;
    }

    public ResourceObject[] GetRegisteredResourceObjects()
    {
        ResourceObject[] result = new ResourceObject[registeredResourceObjects.Count];
        registeredResourceObjects.CopyTo(result);
        return result;
    }

    public GameSaveCell[] GetWaterCellsForSave()
    {
        List<Vector2Int> orderedCells = new List<Vector2Int>(waterCells);
        orderedCells.Sort(CompareGridCells);
        GameSaveCell[] savedCells = new GameSaveCell[orderedCells.Count];
        for (int index = 0; index < orderedCells.Count; index++)
        {
            savedCells[index] = new GameSaveCell
            {
                x = orderedCells[index].x,
                y = orderedCells[index].y
            };
        }

        return savedCells;
    }

    public EnvironmentObject[] GetRegisteredEnvironmentObjects()
    {
        EnvironmentObject[] result =
            new EnvironmentObject[registeredEnvironmentObjects.Count];
        registeredEnvironmentObjects.CopyTo(result);
        return result;
    }

    public OutcropInstance[] GetRegisteredOutcropInstances()
    {
        return outcropInstances.ToArray();
    }

    public CommunityStorage[] GetCommunityStorages()
    {
        return communityStorages.ToArray();
    }

    public void GetHouseWorkplaces(List<HouseWorkplace> results)
    {
        if (results == null)
        {
            Debug.LogError("A house workplace list is required to collect house storage.", this);
            return;
        }

        results.Clear();
        HashSet<GameObject> seenHouseObjects = new HashSet<GameObject>();
        foreach (GameObject houseObject in completedHouseObjects.Values)
        {
            AddHouseWorkplace(houseObject, seenHouseObjects, results);
        }

        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (availableHouse != null)
            {
                AddHouseWorkplace(
                    availableHouse.houseObject,
                    seenHouseObjects,
                    results);
            }
        }

        foreach (AvailableHouseRecord workplaceHouse in claimedWorkplaceHouses.Values)
        {
            if (workplaceHouse != null)
            {
                AddHouseWorkplace(
                    workplaceHouse.houseObject,
                    seenHouseObjects,
                    results);
            }
        }
    }

    private static void AddHouseWorkplace(
        GameObject houseObject,
        ISet<GameObject> seenHouseObjects,
        List<HouseWorkplace> results)
    {
        if (houseObject == null || !seenHouseObjects.Add(houseObject))
        {
            return;
        }

        HouseWorkplace workplace = houseObject.GetComponent<HouseWorkplace>();
        if (workplace != null && workplace.IsInitialized)
        {
            results.Add(workplace);
        }
    }

    public bool TryGetNearestDroppedLoot(
        Villager villager,
        out DroppedLoot loot,
        out bool preferredForVillager,
        ResourceType? resourceType = null)
    {
        return TryGetNearestDroppedLoot(
            villager,
            out loot,
            out preferredForVillager,
            out _,
            resourceType);
    }

    public bool TryGetNearestDroppedLootCandidate(
        Villager villager,
        out DroppedLoot loot,
        out bool preferredForVillager,
        ResourceType? resourceType = null,
        bool prioritizePreferred = true)
    {
        loot = null;
        preferredForVillager = false;
        if (villager == null)
        {
            return false;
        }

        float nearestDistance = float.PositiveInfinity;
        foreach (DroppedLoot candidate in droppedLoot)
        {
            if (candidate == null
                || !candidate.IsAvailable
                || (resourceType.HasValue
                    && (candidate.Type != DroppedLootType.Resource
                        || candidate.ResourceType != resourceType.Value)))
            {
                continue;
            }

            bool isPreferred = candidate.PreferredCollector == villager;
            bool hasPreferredPriority = prioritizePreferred && isPreferred;
            bool selectedHasPreferredPriority =
                prioritizePreferred && preferredForVillager;
            float distance = Vector2.Distance(
                villager.transform.position,
                candidate.transform.position);
            if (loot == null
                || (hasPreferredPriority && !selectedHasPreferredPriority)
                || (hasPreferredPriority == selectedHasPreferredPriority
                    && distance < nearestDistance))
            {
                loot = candidate;
                preferredForVillager = isPreferred;
                nearestDistance = distance;
            }
        }

        return loot != null;
    }

    public bool TryGetNearestDroppedLoot(
        Villager villager,
        out DroppedLoot loot,
        out bool preferredForVillager,
        out PathResult selectedPath,
        ResourceType? resourceType = null)
    {
        return TryGetNearestDroppedLoot(
            villager,
            out loot,
            out preferredForVillager,
            out selectedPath,
            resourceType,
            true);
    }

    public bool TryGetNearestDroppedLoot(
        Villager villager,
        out DroppedLoot loot,
        out bool preferredForVillager,
        out PathResult selectedPath,
        ResourceType? resourceType,
        bool prioritizePreferred)
    {
        loot = null;
        preferredForVillager = false;
        selectedPath = null;
        if (villager == null)
        {
            return false;
        }

        List<KeyValuePair<float, DroppedLoot>> candidates =
            new List<KeyValuePair<float, DroppedLoot>>();
        foreach (DroppedLoot candidate in droppedLoot)
        {
            if (candidate == null
                || !candidate.IsAvailable
                || (resourceType.HasValue
                    && (candidate.Type != DroppedLootType.Resource
                        || candidate.ResourceType != resourceType.Value)))
            {
                continue;
            }

            float distance = Vector2.Distance(
                villager.transform.position,
                candidate.transform.position);
            candidates.Add(new KeyValuePair<float, DroppedLoot>(distance, candidate));
        }

        candidates.Sort((first, second) =>
        {
            bool firstPreferred = first.Value.PreferredCollector == villager;
            bool secondPreferred = second.Value.PreferredCollector == villager;
            if (prioritizePreferred && firstPreferred != secondPreferred)
            {
                return firstPreferred ? -1 : 1;
            }

            return first.Key.CompareTo(second.Key);
        });

        DroppedLoot fallbackLoot = null;
        PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        DroppedLoot preferredFallbackLoot = null;
        PathResult preferredFallbackPath = null;
        float preferredFallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(settings.targetPathSearchCandidateLimit, candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            DroppedLoot candidate = candidates[index].Value;
            if (!TryFindPath(
                    villager.transform.position,
                    candidate.transform.position,
                    droppedLootSettings != null ? droppedLootSettings.pickupDistance : 0f,
                    out PathResult candidatePath,
                    villager.PrioritizesRoadPaths)
                || candidatePath == null)
            {
                continue;
            }

            bool preferred = candidate.PreferredCollector == villager;
            float detourRatio = GetTargetPathDetourRatio(candidatePath);
            if (IsPathWithinTargetDetourRatio(candidatePath))
            {
                loot = candidate;
                preferredForVillager = preferred;
                selectedPath = candidatePath;
                return true;
            }

            if (prioritizePreferred
                && preferred
                && detourRatio < preferredFallbackRatio)
            {
                preferredFallbackRatio = detourRatio;
                preferredFallbackLoot = candidate;
                preferredFallbackPath = candidatePath;
            }
            else if ((!prioritizePreferred || !preferred)
                && detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackLoot = candidate;
                fallbackPath = candidatePath;
            }
        }

        if (prioritizePreferred && preferredFallbackLoot != null)
        {
            loot = preferredFallbackLoot;
            preferredForVillager = true;
            selectedPath = preferredFallbackPath;
            return true;
        }

        loot = fallbackLoot;
        selectedPath = fallbackPath;
        return loot != null;
    }

    public bool TryGetDroppedLootAtWorldPosition(
        Vector3 worldPosition,
        out DroppedLoot loot)
    {
        loot = null;
        if (settings == null
            || settings.gridCellSize <= 0f
            || droppedLootSettings == null)
        {
            return false;
        }

        float nearestDistanceSquared = float.PositiveInfinity;
        foreach (DroppedLoot candidate in droppedLoot)
        {
            if (candidate == null || !candidate.IsAvailable)
            {
                continue;
            }

            Vector2 offset = (Vector2)worldPosition - (Vector2)candidate.transform.position;
            SpriteRenderer spriteRenderer = candidate.GetComponent<SpriteRenderer>();
            Vector2 hitExtents = spriteRenderer != null
                ? (Vector2)spriteRenderer.bounds.extents
                : Vector2.one * Mathf.Max(
                    droppedLootSettings.pickupDistance,
                    settings.gridCellSize * 0.5f);
            float distanceSquared = offset.sqrMagnitude;
            if (Mathf.Abs(offset.x) <= hitExtents.x + droppedLootSettings.pickupDistance
                && Mathf.Abs(offset.y) <= hitExtents.y + droppedLootSettings.pickupDistance
                && distanceSquared < nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                loot = candidate;
            }
        }

        return loot != null;
    }

    public bool SpawnDroppedResource(
        Vector3 position,
        ResourceType resourceType,
        Villager preferredCollector = null)
    {
        return SpawnDroppedLoot(
            position,
            DroppedLootType.Resource,
            resourceType,
            default(VillagerItemType),
            preferredCollector);
    }

    public bool SpawnDroppedItem(
        Vector3 position,
        VillagerItemType itemType,
        Villager preferredCollector = null)
    {
        return SpawnDroppedLoot(
            position,
            DroppedLootType.Item,
            default(ResourceType),
            itemType,
            preferredCollector);
    }

    internal void UnregisterDroppedLoot(DroppedLoot loot)
    {
        if (loot != null && droppedLoot.Remove(loot))
        {
            DroppedLootRevision++;
        }
    }

    private bool SpawnDroppedLoot(
        Vector3 position,
        DroppedLootType type,
        ResourceType resourceType,
        VillagerItemType itemType,
        Villager preferredCollector)
    {
        if (settings == null || droppedLootSettings == null || settings.gridCellSize <= 0f)
        {
            Debug.LogError("Spawning dropped loot requires valid map and loot settings.", this);
            return false;
        }

        UIManager uiManager = UIManager.Instance;
        if (uiManager == null)
        {
            Debug.LogError("Spawning dropped loot requires an active UIManager.", this);
            return false;
        }

        Sprite icon = type == DroppedLootType.Resource
            ? uiManager.GetResourceIcon(resourceType)
            : uiManager.GetItemIcon(itemType);
        if (icon == null)
        {
            Debug.LogError("No world icon is configured for dropped " + type + ".", this);
            return false;
        }

        GameOverlord gameOverlord = GameOverlord.Instance;
        if (gameOverlord == null || gameOverlord.RoadTilePrefab == null)
        {
            Debug.LogError("Spawning dropped loot requires a road tile prefab.", this);
            return false;
        }

        SpriteRenderer roadTileRenderer =
            gameOverlord.RoadTilePrefab.GetComponentInChildren<SpriteRenderer>();
        if (roadTileRenderer == null)
        {
            Debug.LogError(
                "Spawning dropped loot requires a SpriteRenderer on the road tile prefab.",
                this);
            return false;
        }

        communityStorageIconSortingLayerId = roadTileRenderer.sortingLayerID;
        communityStorageIconSortingOrder = roadTileRenderer.sortingOrder + 1;
        float iconWidth = settings.gridCellSize * 0.35f
            * GameData.Instance.uiSettings.uiIconScaleOnWorld;
        float spriteWidth = icon.bounds.size.x;
        float iconScale = spriteWidth > 0f ? iconWidth / spriteWidth : 1f;
        Vector2 jitter = UnityEngine.Random.insideUnitCircle * settings.gridCellSize * 0.45f;
        string lootName = type == DroppedLootType.Resource
            ? resourceType.ToString()
            : itemType.ToString();
        GameObject lootObject = new GameObject("Dropped " + lootName);
        lootObject.transform.position = new Vector3(
            position.x + jitter.x,
            position.y + jitter.y,
            position.z);
        lootObject.transform.localScale = Vector3.one * iconScale;
        SpriteRenderer spriteRenderer = lootObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = icon;
        spriteRenderer.sortingLayerID = communityStorageIconSortingLayerId;
        spriteRenderer.sortingOrder = communityStorageIconSortingOrder;
        DroppedLoot newLoot = lootObject.AddComponent<DroppedLoot>();
        if (!newLoot.Initialize(
                this,
                type,
                resourceType,
                itemType,
                preferredCollector,
                droppedLootSettings.lifetimeSeconds))
        {
            Destroy(lootObject);
            return false;
        }

        droppedLoot.Add(newLoot);
        DroppedLootRevision++;
        return true;
    }

    private readonly List<Vector3> roadKeyPoints = new List<Vector3>();
    private readonly List<RoadRecord> roads = new List<RoadRecord>();
    private readonly HashSet<Vector2Int> roadCells = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> waterCells = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> fordWalkableCells = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> occupiedPlacementCells =
        new HashSet<Vector2Int>();
    private int occupiedPlacementCellsFrame = -1;
    private readonly List<GeneratedRiver> generatedRivers = new List<GeneratedRiver>();
    private int[] pathComponentIds;
    private int pathComponentRevision = -1;
    private int pathComponentMinimumCellX;
    private int pathComponentMinimumCellY;
    private int pathComponentWidth;
    private int pathComponentHeight;
    private int[] pathComponentBuildQueue;
    private int pathComponentBuildRevision = -1;
    private int pathComponentBuildMinimumCellX;
    private int pathComponentBuildMinimumCellY;
    private int pathComponentBuildWidth;
    private int pathComponentBuildHeight;
    private int pathComponentBuildClearIndex;
    private int pathComponentBuildScanIndex;
    private int pathComponentBuildQueueHead;
    private int pathComponentBuildQueueTail;
    private int pathComponentBuildComponentId;
    private bool isPathComponentCacheBuilding;
    private readonly Dictionary<Vector2Int, GameObject> waterTileObjects =
        new Dictionary<Vector2Int, GameObject>();
    private WaterTileSpriteSet waterTileSprites;
    private Material waterEffectMaterial;
    private readonly Dictionary<Vector2Int, HashSet<ResourceObject>> resourceObjectsByCell =
        new Dictionary<Vector2Int, HashSet<ResourceObject>>();
    private readonly HashSet<ResourceObject> registeredResourceObjects =
        new HashSet<ResourceObject>();
    private readonly Dictionary<Vector2Int, HashSet<EnvironmentObject>> environmentObjectsByCell =
        new Dictionary<Vector2Int, HashSet<EnvironmentObject>>();
    private readonly HashSet<EnvironmentObject> registeredEnvironmentObjects =
        new HashSet<EnvironmentObject>();
    private readonly List<OutcropInstance> outcropInstances =
        new List<OutcropInstance>();
    private readonly Dictionary<ResourceObject, Villager> resourceReservations =
        new Dictionary<ResourceObject, Villager>();
    private readonly HashSet<Vector2Int> claimedHouseCells = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> communityStorageCells = new HashSet<Vector2Int>();
    private readonly List<Villager> housePlotQueue = new List<Villager>();
    private readonly Dictionary<Villager, HousePlotRecord> claimedHousePlots =
        new Dictionary<Villager, HousePlotRecord>();
    private readonly Dictionary<Villager, HousePlotRecord> claimedWorkplacePlots =
        new Dictionary<Villager, HousePlotRecord>();
    private readonly Dictionary<Villager, GameObject> workplacePlotObjects =
        new Dictionary<Villager, GameObject>();
    private readonly HashSet<Villager> startedWorkplacePlots = new HashSet<Villager>();
    private readonly Dictionary<Villager, AvailableHouseRecord> claimedWorkplaceHouses =
        new Dictionary<Villager, AvailableHouseRecord>();
    private readonly Dictionary<Villager, GameObject> completedHouseObjects =
        new Dictionary<Villager, GameObject>();
    private readonly List<AvailableHouseRecord> availableHouses =
        new List<AvailableHouseRecord>();
    private readonly List<CommunityStorage> communityStorages = new List<CommunityStorage>();
    private readonly List<DroppedLoot> droppedLoot = new List<DroppedLoot>();
    private readonly List<HouseConstructionSite> activeConstructionSites =
        new List<HouseConstructionSite>();
    private readonly PathfindingRequestQueue villagerPathfindingQueue =
        new PathfindingRequestQueue();
    private readonly PathfindingRequestQueue monsterPathfindingQueue =
        new PathfindingRequestQueue();
    private readonly List<ResourceObjectDefinition> runtimeSpawnDefinitions =
        new List<ResourceObjectDefinition>();
    private readonly Dictionary<ResourceObjectDefinition, float> runtimeSpawnTimers =
        new Dictionary<ResourceObjectDefinition, float>();
    private readonly HashSet<ResourceObjectDefinition> loggedRuntimeSpawnPositionFailures =
        new HashSet<ResourceObjectDefinition>();
    private readonly List<EnvironmentObjectDefinition> runtimeEnvironmentSpawnDefinitions =
        new List<EnvironmentObjectDefinition>();
    private readonly Dictionary<EnvironmentObjectDefinition, float> runtimeEnvironmentSpawnTimers =
        new Dictionary<EnvironmentObjectDefinition, float>();
    private readonly HashSet<EnvironmentObjectDefinition> loggedRuntimeEnvironmentSpawnPositionFailures =
        new HashSet<EnvironmentObjectDefinition>();
    private readonly System.Random runtimeSpawnRandom = new System.Random();
    private readonly System.Random waterTileVariantRandom = new System.Random();
    private readonly Dictionary<CommunityStorage, Dictionary<ResourceType, List<GameObject>>>
        communityStorageIconInstances =
            new Dictionary<CommunityStorage, Dictionary<ResourceType, List<GameObject>>>();

    [SerializeField] private GameObject resourceObjectPrefab;
    [SerializeField] private GameObject environmentObjectPrefab;
    [SerializeField] private GameObject waterTilePrefab;
    [SerializeField] private GameObject productionProgressBarPrefab;

    private MapSettings settings;
    private int pathfindingExecutionDepth;

    public bool IsExecutingPathfindingRequest
    {
        get { return pathfindingExecutionDepth > 0; }
    }

    private Vector2 mapSize
    {
        get { return settings != null ? settings.mapSize : Vector2.zero; }
    }

    private int houseStorageCapacity;
    private CommunityStorageSettings communityStorageSettings;
    private UnityEngine.Camera mapCamera;
    private GameObject startMarkerInstance;
    private LineRenderer roadPreviewInstance;
    private Vector3 roadStartPoint;
    private Vector2 pointerDownPosition;
    private bool isRoadBuilding;
    private bool isVillagerSummoning;
    private bool hasRoadStartPoint;
    private bool isTrackingClick;
    private bool loggedMissingCommunityStoragePrefab;
    private bool loggedMissingCommunityStorageIconManager;
    private int communityStorageIconSortingLayerId;
    private int communityStorageIconSortingOrder;
    private DroppedLootSettings droppedLootSettings;

    private void Start()
    {
        SpawnResourceObjects();
        SpawnOutcrops();
        SpawnEnvironmentObjects();
        InitializeRuntimeResourceSpawning();
        InitializeRuntimeEnvironmentSpawning();
        if (GameSaveManager.HasPendingLoad)
        {
            StartCoroutine(RestorePendingGameAfterInitialization());
        }
    }

    private bool InitializeWaterCells()
    {
        if (settings == null
            || settings.waterGenerationSettings == null
            || settings.waterVisualSettings == null)
        {
            Debug.LogError("Water settings could not be loaded from GameData.", this);
            return false;
        }

        if (!TryLoadWaterTileSprites())
        {
            return false;
        }

        HashSet<Vector2Int> determinedCells = DetermineWaterCells();
        return determinedCells != null && ReplaceWaterCells(determinedCells);
    }

    private bool TryLoadWaterTileSprites()
    {
        Sprite[] availableSprites = Resources.LoadAll<Sprite>("Water");
        if (availableSprites == null || availableSprites.Length == 0)
        {
            Debug.LogError("No water tile sprites were found in Resources/Water.", this);
            return false;
        }

        Sprite[] isolated =
            LoadWaterTileSpriteVariants(availableSprites, "water_isolated");
        Sprite[] endNorth =
            LoadWaterTileSpriteVariants(availableSprites, "water_end_n");
        Sprite[] channelNorthSouth =
            LoadWaterTileSpriteVariants(availableSprites, "water_channel_ns");
        Sprite[] elbowNorthEast =
            LoadWaterTileSpriteVariants(availableSprites, "water_elbow_ne_connected");
        Sprite[] threeSidesWest =
            LoadWaterTileSpriteVariants(
                availableSprites,
                "water_three_sides_west_shore_connected");
        Sprite[] full = LoadWaterTileSpriteVariants(availableSprites, "water_full");
        Sprite[] mainEffect =
            LoadWaterTileSpriteVariants(availableSprites, "water_effect_main");
        Sprite[] spumeEffect =
            LoadWaterTileSpriteVariants(availableSprites, "water_effect_spume");
        if (isolated == null
            || endNorth == null
            || channelNorthSouth == null
            || elbowNorthEast == null
            || threeSidesWest == null
            || full == null
            || mainEffect == null
            || mainEffect.Length != 1
            || spumeEffect == null
            || spumeEffect.Length != 1)
        {
            if (mainEffect != null && mainEffect.Length != 1)
            {
                Debug.LogError("Water main-effect art must contain exactly one Sprite.", this);
            }

            if (spumeEffect != null && spumeEffect.Length != 1)
            {
                Debug.LogError("Water spume art must contain exactly one Sprite.", this);
            }

            return false;
        }

        if (mainEffect[0].texture == null
            || spumeEffect[0].texture == null
            || mainEffect[0].texture.width != spumeEffect[0].texture.width
            || mainEffect[0].texture.height != spumeEffect[0].texture.height)
        {
            Debug.LogError(
                "Water main-effect and spume textures must have matching dimensions.",
                this);
            return false;
        }

        Shader waterShader = Resources.Load<Shader>("Water/WaterSurface");
        if (waterShader == null)
        {
            Debug.LogError("Water surface shader was not found in Resources/Water.", this);
            return false;
        }

        waterEffectMaterial = new Material(waterShader)
        {
            name = "WaterSurfaceRuntime"
        };
        waterEffectMaterial.SetTexture("_WaterEffectMainTex", mainEffect[0].texture);
        waterEffectMaterial.SetTexture("_WaterEffectSpumeTex", spumeEffect[0].texture);
        float patternWorldWidth = settings.waterVisualSettings.patternWorldWidth;
        float patternWorldHeight = patternWorldWidth
            * mainEffect[0].texture.height
            / mainEffect[0].texture.width;
        waterEffectMaterial.SetVector(
            "_PatternWorldSize",
            new Vector4(patternWorldWidth, patternWorldHeight, 0f, 0f));
        waterEffectMaterial.SetFloat(
            "_VerticalScrollSpeed",
            settings.waterVisualSettings.verticalScrollSpeed);
        waterEffectMaterial.SetFloat(
            "_MainLayerOpacity",
            settings.waterVisualSettings.mainLayerOpacity);
        waterEffectMaterial.SetFloat(
            "_SpumeLayerOpacity",
            settings.waterVisualSettings.spumeLayerOpacity);

        // Keep per-mask slots for future notched art; use connected artwork for now.
        Sprite[][] elbowVariants =
        {
            elbowNorthEast,
            elbowNorthEast
        };
        Sprite[][] threeSideVariants =
        {
            threeSidesWest,
            threeSidesWest,
            threeSidesWest,
            threeSidesWest
        };
        Sprite[][] fullVariants = new Sprite[16][];
        for (int diagonalMask = 0; diagonalMask < fullVariants.Length; diagonalMask++)
        {
            fullVariants[diagonalMask] = full;
        }

        waterTileSprites = new WaterTileSpriteSet
        {
            isolated = isolated,
            endNorth = endNorth,
            channelNorthSouth = channelNorthSouth,
            elbowNorthEastByDiagonal = elbowVariants,
            threeSidesWestByDiagonals = threeSideVariants,
            fullByDiagonals = fullVariants
        };
        return true;
    }

    private Sprite[] LoadWaterTileSpriteVariants(
        Sprite[] availableSprites,
        string assetBaseName)
    {
        SortedDictionary<int, Sprite> orderedVariants =
            new SortedDictionary<int, Sprite>();
        foreach (Sprite sprite in availableSprites)
        {
            if (sprite == null)
            {
                continue;
            }

            string spriteAssetName = sprite.texture != null
                ? sprite.texture.name
                : sprite.name;
            if (!TryGetWaterSpriteVariantOrder(
                    spriteAssetName,
                    assetBaseName,
                    out int variantOrder))
            {
                string spriteName = sprite.name;
                int finalSeparator = spriteName.LastIndexOf('_');
                if (finalSeparator >= 0
                    && int.TryParse(spriteName.Substring(finalSeparator + 1), out _))
                {
                    spriteName = spriteName.Substring(0, finalSeparator);
                }

                if (!TryGetWaterSpriteVariantOrder(
                        spriteName,
                        assetBaseName,
                        out variantOrder))
                {
                    continue;
                }
            }

            if (orderedVariants.ContainsKey(variantOrder))
            {
                Debug.LogError(
                    "Water tile family '" + assetBaseName
                    + "' has duplicate variation index " + (variantOrder - 1) + ".",
                    this);
                return null;
            }

            orderedVariants.Add(variantOrder, sprite);
        }

        if (orderedVariants.Count == 0)
        {
            Debug.LogError(
                "Water tile family '" + assetBaseName
                + "' has no Sprite in Resources/Water.",
                this);
            return null;
        }

        Sprite[] variants = new Sprite[orderedVariants.Count];
        int index = 0;
        foreach (KeyValuePair<int, Sprite> variant in orderedVariants)
        {
            variants[index++] = variant.Value;
        }

        return variants;
    }

    private static bool TryGetWaterSpriteVariantOrder(
        string spriteAssetName,
        string assetBaseName,
        out int variantOrder)
    {
        variantOrder = 0;
        if (spriteAssetName == assetBaseName)
        {
            return true;
        }

        if (string.IsNullOrEmpty(spriteAssetName)
            || !spriteAssetName.StartsWith(assetBaseName, StringComparison.Ordinal))
        {
            return false;
        }

        string suffix = spriteAssetName.Substring(assetBaseName.Length);
        if (suffix.StartsWith("_", StringComparison.Ordinal))
        {
            suffix = suffix.Substring(1);
        }

        if (!int.TryParse(suffix, out int numberedVariant) || numberedVariant < 0)
        {
            return false;
        }

        variantOrder = numberedVariant + 1;
        return true;
    }

    private HashSet<Vector2Int> DetermineWaterCells()
    {
        WaterGenerationSettings generation = settings.waterGenerationSettings;
        if (!TryGetMapGridCellBounds(
                out Vector2Int minimumCell,
                out Vector2Int maximumCell))
        {
            Debug.LogError("Cannot determine water cells for an invalid map grid.", this);
            return null;
        }

        System.Random random = generation.randomSeed == 0
            ? new System.Random()
            : new System.Random(generation.randomSeed);
        HashSet<Vector2Int> determinedCells = new HashSet<Vector2Int>();
        generatedRivers.Clear();
        AddIrregularCoastWater(
            determinedCells,
            random,
            minimumCell,
            maximumCell,
            generation);

        for (int riverIndex = 0; riverIndex < generation.riverCount; riverIndex++)
        {
            GeneratedRiver river = AddRandomRiver(
                random,
                minimumCell,
                maximumCell,
                generation);
            generatedRivers.Add(river);
            determinedCells.UnionWith(river.cells);
        }

        return determinedCells;
    }

    private bool TryGetMapGridCellBounds(
        out Vector2Int minimumCell,
        out Vector2Int maximumCell)
    {
        minimumCell = Vector2Int.zero;
        maximumCell = Vector2Int.zero;
        if (settings == null
            || settings.gridCellSize <= 0f
            || mapSize.x <= 0f
            || mapSize.y <= 0f)
        {
            return false;
        }

        Vector2 mapMinimum = (Vector2)transform.position - mapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)transform.position + mapSize * 0.5f;
        minimumCell = new Vector2Int(
            Mathf.CeilToInt(mapMinimum.x / settings.gridCellSize),
            Mathf.CeilToInt(mapMinimum.y / settings.gridCellSize));
        maximumCell = new Vector2Int(
            Mathf.FloorToInt(mapMaximum.x / settings.gridCellSize) - 1,
            Mathf.FloorToInt(mapMaximum.y / settings.gridCellSize) - 1);
        return maximumCell.x >= minimumCell.x && maximumCell.y >= minimumCell.y;
    }

    private static void AddIrregularCoastWater(
        HashSet<Vector2Int> cells,
        System.Random random,
        Vector2Int minimumCell,
        Vector2Int maximumCell,
        WaterGenerationSettings generation)
    {
        if (generation.edgeCoveragePercentPerEdge <= 0)
        {
            return;
        }

        for (int edge = 0; edge < 4; edge++)
        {
            AddCoastSegment(cells, random, minimumCell, maximumCell, generation, edge);
        }
    }

    private static void AddCoastSegment(
        HashSet<Vector2Int> cells,
        System.Random random,
        Vector2Int minimumCell,
        Vector2Int maximumCell,
        WaterGenerationSettings generation,
        int edge)
    {
        bool horizontalEdge = edge == 0 || edge == 1;
        int edgeLength = horizontalEdge
            ? maximumCell.y - minimumCell.y + 1
            : maximumCell.x - minimumCell.x + 1;
        int segmentLength = Mathf.Clamp(
            Mathf.RoundToInt(edgeLength * generation.edgeCoveragePercentPerEdge / 100f),
            1,
            edgeLength);
        int segmentStart = random.Next(0, edgeLength - segmentLength + 1);
        int maximumDepth = horizontalEdge
            ? maximumCell.x - minimumCell.x + 1
            : maximumCell.y - minimumCell.y + 1;
        int configuredDepth = Mathf.Min(generation.edgeWaterWidthCells, maximumDepth);
        int depth = random.Next(1, configuredDepth + 1);

        for (int offset = 0; offset < segmentLength; offset++)
        {
            if (offset > 0)
            {
                depth = Mathf.Clamp(depth + random.Next(-1, 2), 1, configuredDepth);
            }

            int along = segmentStart + offset;
            for (int inward = 0; inward < depth; inward++)
            {
                Vector2Int cell;
                switch (edge)
                {
                    case 0:
                        cell = new Vector2Int(
                            minimumCell.x + inward,
                            minimumCell.y + along);
                        break;
                    case 1:
                        cell = new Vector2Int(
                            maximumCell.x - inward,
                            minimumCell.y + along);
                        break;
                    case 2:
                        cell = new Vector2Int(
                            minimumCell.x + along,
                            minimumCell.y + inward);
                        break;
                    default:
                        cell = new Vector2Int(
                            minimumCell.x + along,
                            maximumCell.y - inward);
                        break;
                }

                cells.Add(cell);
            }
        }
    }

    private static GeneratedRiver AddRandomRiver(
        System.Random random,
        Vector2Int minimumCell,
        Vector2Int maximumCell,
        WaterGenerationSettings generation)
    {
        int startEdge = random.Next(0, 4);
        int endEdge = random.Next(0, 3);
        if (endEdge >= startEdge)
        {
            endEdge++;
        }

        Vector2Int start = GetRandomBoundaryCell(
            random,
            startEdge,
            minimumCell,
            maximumCell);
        Vector2Int end = GetRandomBoundaryCell(
            random,
            endEdge,
            minimumCell,
            maximumCell);
        List<Vector2Int> centerline = CreateRiverCenterline(
            random,
            start,
            end,
            minimumCell,
            maximumCell,
            generation);
        int riverWidth = random.Next(
            generation.minimumRiverWidthCells,
            generation.maximumRiverWidthCells + 1);
        HashSet<Vector2Int> riverCells = new HashSet<Vector2Int>();
        AddRiverCells(riverCells, centerline, riverWidth, minimumCell, maximumCell);
        return new GeneratedRiver(centerline, riverCells);
    }

    private static Vector2Int GetRandomBoundaryCell(
        System.Random random,
        int edge,
        Vector2Int minimumCell,
        Vector2Int maximumCell)
    {
        switch (edge)
        {
            case 0:
                return new Vector2Int(
                    minimumCell.x,
                    random.Next(minimumCell.y, maximumCell.y + 1));
            case 1:
                return new Vector2Int(
                    maximumCell.x,
                    random.Next(minimumCell.y, maximumCell.y + 1));
            case 2:
                return new Vector2Int(
                    random.Next(minimumCell.x, maximumCell.x + 1),
                    minimumCell.y);
            default:
                return new Vector2Int(
                    random.Next(minimumCell.x, maximumCell.x + 1),
                    maximumCell.y);
        }
    }

    private static List<Vector2Int> CreateRiverCenterline(
        System.Random random,
        Vector2Int start,
        Vector2Int end,
        Vector2Int minimumCell,
        Vector2Int maximumCell,
        WaterGenerationSettings generation)
    {
        List<Vector2Int> controlPoints = new List<Vector2Int> { start };
        Vector2 direction = (Vector2)(end - start);
        Vector2 perpendicular = direction.sqrMagnitude > 0f
            ? new Vector2(-direction.y, direction.x).normalized
            : Vector2.zero;

        for (int pointIndex = 1;
            pointIndex <= generation.riverControlPointCount;
            pointIndex++)
        {
            float progress = pointIndex / (float)(generation.riverControlPointCount + 1);
            int offset = random.Next(
                -generation.riverMeanderAmplitudeCells,
                generation.riverMeanderAmplitudeCells + 1);
            Vector2 point = Vector2.Lerp(start, end, progress)
                + perpendicular * offset;
            point.x = Mathf.Clamp(point.x, minimumCell.x, maximumCell.x);
            point.y = Mathf.Clamp(point.y, minimumCell.y, maximumCell.y);
            controlPoints.Add(new Vector2Int(
                Mathf.RoundToInt(point.x),
                Mathf.RoundToInt(point.y)));
        }

        controlPoints.Add(end);
        List<Vector2Int> centerline = new List<Vector2Int>();
        for (int index = 0; index < controlPoints.Count - 1; index++)
        {
            AppendGridLine(centerline, controlPoints[index], controlPoints[index + 1]);
        }

        return centerline;
    }

    private static void AppendGridLine(
        List<Vector2Int> cells,
        Vector2Int start,
        Vector2Int end)
    {
        int x = start.x;
        int y = start.y;
        int deltaX = Math.Abs(end.x - start.x);
        int stepX = start.x < end.x ? 1 : -1;
        int deltaY = -Math.Abs(end.y - start.y);
        int stepY = start.y < end.y ? 1 : -1;
        int error = deltaX + deltaY;

        while (true)
        {
            Vector2Int cell = new Vector2Int(x, y);
            if (cells.Count == 0 || cells[cells.Count - 1] != cell)
            {
                cells.Add(cell);
            }

            if (x == end.x && y == end.y)
            {
                break;
            }

            int doubledError = 2 * error;
            if (doubledError >= deltaY)
            {
                error += deltaY;
                x += stepX;
            }

            if (doubledError <= deltaX)
            {
                error += deltaX;
                y += stepY;
            }
        }
    }

    private static void AddRiverCells(
        HashSet<Vector2Int> cells,
        List<Vector2Int> centerline,
        int width,
        Vector2Int minimumCell,
        Vector2Int maximumCell)
    {
        int minimumOffset = -((width - 1) / 2);
        int maximumOffset = width / 2;
        foreach (Vector2Int center in centerline)
        {
            for (int offsetX = minimumOffset; offsetX <= maximumOffset; offsetX++)
            {
                for (int offsetY = minimumOffset; offsetY <= maximumOffset; offsetY++)
                {
                    Vector2Int cell = center + new Vector2Int(offsetX, offsetY);
                    if (cell.x >= minimumCell.x
                        && cell.x <= maximumCell.x
                        && cell.y >= minimumCell.y
                        && cell.y <= maximumCell.y)
                    {
                        cells.Add(cell);
                    }
                }
            }
        }
    }

    private bool TryGetWaterTileAppearance(
        Vector2Int cell,
        out Sprite sprite,
        out int counterClockwiseQuarterTurns)
    {
        sprite = null;
        counterClockwiseQuarterTurns = 0;
        if (waterTileSprites == null)
        {
            return false;
        }

        int cardinalMask = 0;
        if (IsWaterVisualNeighbor(cell + Vector2Int.up))
        {
            cardinalMask |= WaterNorthBit;
        }

        if (IsWaterVisualNeighbor(cell + Vector2Int.right))
        {
            cardinalMask |= WaterEastBit;
        }

        if (IsWaterVisualNeighbor(cell + Vector2Int.down))
        {
            cardinalMask |= WaterSouthBit;
        }

        if (IsWaterVisualNeighbor(cell + Vector2Int.left))
        {
            cardinalMask |= WaterWestBit;
        }

        int diagonalMask = 0;
        if (IsWaterVisualNeighbor(cell + new Vector2Int(1, 1)))
        {
            diagonalMask |= WaterNorthEastBit;
        }

        if (IsWaterVisualNeighbor(cell + new Vector2Int(1, -1)))
        {
            diagonalMask |= WaterSouthEastBit;
        }

        if (IsWaterVisualNeighbor(cell + new Vector2Int(-1, -1)))
        {
            diagonalMask |= WaterSouthWestBit;
        }

        if (IsWaterVisualNeighbor(cell + new Vector2Int(-1, 1)))
        {
            diagonalMask |= WaterNorthWestBit;
        }

        int cardinalCount = CountWaterMaskBits(cardinalMask);
        if (cardinalCount == 0)
        {
            sprite = SelectRandomWaterTileSprite(waterTileSprites.isolated);
            return true;
        }

        if (cardinalCount == 1)
        {
            if (!TryGetWaterTileRotation(
                    WaterNorthBit,
                    cardinalMask,
                    out counterClockwiseQuarterTurns))
            {
                return false;
            }

            sprite = SelectRandomWaterTileSprite(waterTileSprites.endNorth);
            return true;
        }

        if (cardinalCount == 2)
        {
            if (cardinalMask == (WaterNorthBit | WaterSouthBit))
            {
                sprite = SelectRandomWaterTileSprite(waterTileSprites.channelNorthSouth);
                return true;
            }

            if (cardinalMask == (WaterEastBit | WaterWestBit))
            {
                sprite = SelectRandomWaterTileSprite(waterTileSprites.channelNorthSouth);
                counterClockwiseQuarterTurns = 1;
                return true;
            }

            if (!TryGetWaterTileRotation(
                    WaterNorthBit | WaterEastBit,
                    cardinalMask,
                    out counterClockwiseQuarterTurns))
            {
                return false;
            }

            int canonicalDiagonals = RotateWaterDiagonalMask(
                diagonalMask,
                (4 - counterClockwiseQuarterTurns) % 4);
            int northEastConnected =
                (canonicalDiagonals & WaterNorthEastBit) != 0 ? 1 : 0;
            sprite = SelectRandomWaterTileSprite(
                waterTileSprites.elbowNorthEastByDiagonal[northEastConnected]);
            return true;
        }

        if (cardinalCount == 3)
        {
            int canonicalThreeSideMask = WaterNorthBit | WaterEastBit | WaterSouthBit;
            if (!TryGetWaterTileRotation(
                    canonicalThreeSideMask,
                    cardinalMask,
                    out counterClockwiseQuarterTurns))
            {
                return false;
            }

            int canonicalDiagonals = RotateWaterDiagonalMask(
                diagonalMask,
                (4 - counterClockwiseQuarterTurns) % 4);
            int cornerMask = 0;
            if ((canonicalDiagonals & WaterNorthEastBit) != 0)
            {
                cornerMask |= 1;
            }

            if ((canonicalDiagonals & WaterSouthEastBit) != 0)
            {
                cornerMask |= 2;
            }

            sprite = SelectRandomWaterTileSprite(
                waterTileSprites.threeSidesWestByDiagonals[cornerMask]);
            return true;
        }

        int canonicalFullDiagonals = GetCanonicalWaterDiagonalMask(
            diagonalMask,
            out counterClockwiseQuarterTurns);
        sprite = SelectRandomWaterTileSprite(
            waterTileSprites.fullByDiagonals[canonicalFullDiagonals]);
        return true;
    }

    private Sprite SelectRandomWaterTileSprite(Sprite[] variants)
    {
        if (variants == null || variants.Length == 0)
        {
            return null;
        }

        return variants[waterTileVariantRandom.Next(variants.Length)];
    }

    private bool IsWaterVisualNeighbor(Vector2Int cell)
    {
        return waterCells.Contains(cell) || !IsCellInsideMap(cell);
    }

    private static int CountWaterMaskBits(int mask)
    {
        int count = 0;
        while (mask != 0)
        {
            count += mask & 1;
            mask >>= 1;
        }

        return count;
    }

    private static bool TryGetWaterTileRotation(
        int canonicalCardinalMask,
        int targetCardinalMask,
        out int counterClockwiseQuarterTurns)
    {
        for (int quarterTurns = 0; quarterTurns < 4; quarterTurns++)
        {
            if (RotateWaterCardinalMask(canonicalCardinalMask, quarterTurns)
                == targetCardinalMask)
            {
                counterClockwiseQuarterTurns = quarterTurns;
                return true;
            }
        }

        counterClockwiseQuarterTurns = 0;
        return false;
    }

    private static int RotateWaterCardinalMask(int mask, int quarterTurns)
    {
        for (int turn = 0; turn < quarterTurns; turn++)
        {
            int rotated = 0;
            if ((mask & WaterNorthBit) != 0)
            {
                rotated |= WaterWestBit;
            }

            if ((mask & WaterEastBit) != 0)
            {
                rotated |= WaterNorthBit;
            }

            if ((mask & WaterSouthBit) != 0)
            {
                rotated |= WaterEastBit;
            }

            if ((mask & WaterWestBit) != 0)
            {
                rotated |= WaterSouthBit;
            }

            mask = rotated;
        }

        return mask;
    }

    private static int RotateWaterDiagonalMask(int mask, int quarterTurns)
    {
        for (int turn = 0; turn < quarterTurns; turn++)
        {
            int rotated = 0;
            if ((mask & WaterNorthEastBit) != 0)
            {
                rotated |= WaterNorthWestBit;
            }

            if ((mask & WaterNorthWestBit) != 0)
            {
                rotated |= WaterSouthWestBit;
            }

            if ((mask & WaterSouthWestBit) != 0)
            {
                rotated |= WaterSouthEastBit;
            }

            if ((mask & WaterSouthEastBit) != 0)
            {
                rotated |= WaterNorthEastBit;
            }

            mask = rotated;
        }

        return mask;
    }

    private static int GetCanonicalWaterDiagonalMask(
        int mask,
        out int counterClockwiseQuarterTurns)
    {
        int canonicalMask = mask;
        counterClockwiseQuarterTurns = 0;
        for (int quarterTurns = 1; quarterTurns < 4; quarterTurns++)
        {
            int rotatedMask = RotateWaterDiagonalMask(mask, quarterTurns);
            if (rotatedMask < canonicalMask)
            {
                canonicalMask = rotatedMask;
                counterClockwiseQuarterTurns = (4 - quarterTurns) % 4;
            }
        }

        return canonicalMask;
    }

    private bool ReplaceWaterCells(IEnumerable<Vector2Int> cells)
    {
        if (waterTilePrefab == null)
        {
            Debug.LogError("MapManager requires a water tile prefab.", this);
            return false;
        }

        if (waterEffectMaterial == null)
        {
            Debug.LogError("Water effects material has not been initialized.", this);
            return false;
        }

        SpriteRenderer prefabRenderer =
            waterTilePrefab.GetComponentInChildren<SpriteRenderer>();
        if (prefabRenderer == null)
        {
            Debug.LogError("The water tile prefab requires a SpriteRenderer.", waterTilePrefab);
            return false;
        }

        HashSet<Vector2Int> uniqueCells = new HashSet<Vector2Int>();
        foreach (Vector2Int cell in cells)
        {
            if (!IsCellInsideMap(cell) || !uniqueCells.Add(cell))
            {
                Debug.LogError("Water cells must be unique and inside the map.", this);
                return false;
            }
        }

        List<Vector2Int> orderedCells = new List<Vector2Int>(uniqueCells);
        orderedCells.Sort(CompareGridCells);
        ClearWaterTiles();
        waterCells.UnionWith(uniqueCells);

        foreach (Vector2Int cell in orderedCells)
        {
            if (!TryGetWaterTileAppearance(
                    cell,
                    out Sprite sprite,
                    out int counterClockwiseQuarterTurns)
                || sprite == null
                || sprite.bounds.size.x <= 0f
                || sprite.bounds.size.y <= 0f)
            {
                Debug.LogError("Could not select a valid water tile sprite.", this);
                ClearWaterTiles();
                return false;
            }

            Vector3 position = GridCellToWorldPosition(cell, settings.gridCellSize);
            position.z = MapCenter.z;
            GameObject tile = Instantiate(
                waterTilePrefab,
                position,
                Quaternion.identity,
                transform);
            if (tile == null)
            {
                Debug.LogError("Failed to instantiate a water tile.", this);
                ClearWaterTiles();
                return false;
            }

            SpriteRenderer tileRenderer = tile.GetComponentInChildren<SpriteRenderer>();
            if (tileRenderer == null)
            {
                Debug.LogError("An instantiated water tile has no SpriteRenderer.", tile);
                Destroy(tile);
                ClearWaterTiles();
                return false;
            }

            tile.name = "WaterTile";
            tileRenderer.sprite = sprite;
            tileRenderer.sharedMaterial = waterEffectMaterial;
            Vector2 spriteSize = sprite.bounds.size;
            tile.transform.localScale = new Vector3(
                settings.gridCellSize / spriteSize.x,
                settings.gridCellSize / spriteSize.y,
                1f);
            tile.transform.rotation = Quaternion.Euler(
                0f,
                0f,
                counterClockwiseQuarterTurns * 90f);
            waterTileObjects.Add(cell, tile);
        }

        PathfindingRevision++;
        return true;
    }

    private bool RestoreWaterCells(GameSaveCell[] savedCells)
    {
        if (savedCells == null)
        {
            Debug.LogError("Cannot restore water cells from missing save data.", this);
            return false;
        }

        generatedRivers.Clear();
        List<Vector2Int> cells = new List<Vector2Int>(savedCells.Length);
        HashSet<Vector2Int> uniqueCells = new HashSet<Vector2Int>();
        foreach (GameSaveCell savedCell in savedCells)
        {
            if (savedCell == null)
            {
                Debug.LogError("Cannot restore an invalid saved water cell.", this);
                return false;
            }

            Vector2Int cell = new Vector2Int(savedCell.x, savedCell.y);
            if (!IsCellInsideMap(cell) || !uniqueCells.Add(cell))
            {
                Debug.LogError("Saved water cells must be unique and inside the map.", this);
                return false;
            }

            cells.Add(cell);
        }

        return ReplaceWaterCells(cells);
    }

    private void ClearWaterTiles()
    {
        foreach (GameObject tile in waterTileObjects.Values)
        {
            if (tile != null)
            {
                Destroy(tile);
            }
        }

        waterTileObjects.Clear();
        waterCells.Clear();
        fordWalkableCells.Clear();
    }

    private static int CompareGridCells(Vector2Int first, Vector2Int second)
    {
        int xComparison = first.x.CompareTo(second.x);
        return xComparison != 0 ? xComparison : first.y.CompareTo(second.y);
    }

    private IEnumerator RestorePendingGameAfterInitialization()
    {
        yield return null;
        if (!GameSaveManager.TryRestorePendingGame())
        {
            GameSaveManager.ClearPendingLoad();
        }
    }

    public bool RestoreSavedWorld(GameSaveSnapshot snapshot)
    {
        if (snapshot == null
            || snapshot.roads == null
            || snapshot.resourceObjects == null
            || snapshot.environmentObjects == null
            || snapshot.waterCells == null
            || snapshot.outcrops == null
            || snapshot.communityStorages == null)
        {
            Debug.LogError("Cannot restore a world with missing map data.", this);
            return false;
        }

        ClearDroppedLoot();
        ClearWaterTiles();
        ResourceObject[] existingResources = GetRegisteredResourceObjects();
        foreach (ResourceObject resourceObject in existingResources)
        {
            RemoveResourceObjectWithoutYield(resourceObject);
        }

        EnvironmentObject[] existingEnvironmentObjects = GetRegisteredEnvironmentObjects();
        foreach (EnvironmentObject environmentObject in existingEnvironmentObjects)
        {
            UnregisterEnvironmentObject(environmentObject);
        }

        outcropInstances.Clear();
        roadKeyPoints.Clear();
        roads.Clear();
        roadCells.Clear();
        resourceReservations.Clear();
        occupiedPlacementCells.Clear();
        occupiedPlacementCellsFrame = -1;
        claimedHouseCells.Clear();
        communityStorageCells.Clear();
        housePlotQueue.Clear();
        claimedHousePlots.Clear();
        claimedWorkplacePlots.Clear();
        workplacePlotObjects.Clear();
        startedWorkplacePlots.Clear();
        claimedWorkplaceHouses.Clear();
        completedHouseObjects.Clear();
        availableHouses.Clear();
        communityStorages.Clear();
        communityStorageIconInstances.Clear();

        if (!RestoreWaterCells(snapshot.waterCells)
            || !RestoreEnvironmentObjects(snapshot.environmentObjects)
            || !RestoreRoads(snapshot.roads)
            || !RestoreResourceObjects(snapshot.resourceObjects)
            || !RestoreOutcrops(snapshot.outcrops)
            || !RestoreCommunityStorages(snapshot.communityStorages))
        {
            return false;
        }

        ResetRuntimeResourceSpawnTimers();
        ResetRuntimeEnvironmentSpawnTimers();
        return true;
    }

    private void ClearDroppedLoot()
    {
        foreach (DroppedLoot loot in droppedLoot)
        {
            if (loot != null)
            {
                Destroy(loot.gameObject);
            }
        }

        droppedLoot.Clear();
        DroppedLootRevision++;
    }

    public bool TryRegisterSavedHouse(
        Villager villager,
        HousePlotRecord plot,
        GameObject houseObject)
    {
        if (villager == null
            || plot == null
            || houseObject == null
            || plot.dimensions.x <= 0
            || plot.dimensions.y <= 0
            || !IsHousePlotAvailable(plot.originCell, plot.dimensions))
        {
            Debug.LogError("Cannot register a saved house whose plot is invalid or occupied.", this);
            return false;
        }

        HouseWorkplace workplace = GetOrCreateHouseWorkplace(houseObject);
        if (workplace == null || !workplace.TrySetResident(villager))
        {
            Debug.LogError("Could not register the saved house resident.", houseObject);
            return false;
        }

        for (int x = 0; x < plot.dimensions.x; x++)
        {
            for (int y = 0; y < plot.dimensions.y; y++)
            {
                claimedHouseCells.Add(new Vector2Int(plot.originCell.x + x, plot.originCell.y + y));
            }
        }

        claimedHousePlots.Add(villager, plot);
        completedHouseObjects[villager] = houseObject;
        CreateHouseRoadConnection(plot);
        return true;
    }

    public bool TryRegisterSavedHouseInProgress(
        Villager villager,
        HousePlotRecord plot,
        GameObject houseObject)
    {
        if (villager == null
            || plot == null
            || houseObject == null
            || plot.dimensions.x <= 0
            || plot.dimensions.y <= 0
            || claimedHousePlots.ContainsKey(villager)
            || !IsHousePlotAvailable(plot.originCell, plot.dimensions))
        {
            Debug.LogError(
                "Cannot register a saved house under construction whose plot is invalid or occupied.",
                this);
            return false;
        }

        for (int x = 0; x < plot.dimensions.x; x++)
        {
            for (int y = 0; y < plot.dimensions.y; y++)
            {
                claimedHouseCells.Add(new Vector2Int(
                    plot.originCell.x + x,
                    plot.originCell.y + y));
            }
        }

        claimedHousePlots.Add(villager, plot);
        NotifyHouseConstructionStarted(villager);
        return true;
    }

    public bool TryRegisterSavedWorkplaceHouse(
        Villager worker,
        HousePlotRecord plot,
        GameObject houseObject)
    {
        if (worker == null
            || plot == null
            || houseObject == null
            || plot.dimensions.x <= 0
            || plot.dimensions.y <= 0
            || claimedWorkplaceHouses.ContainsKey(worker)
            || !IsHousePlotAvailable(plot.originCell, plot.dimensions))
        {
            Debug.LogError(
                "Cannot register a saved workplace whose plot is invalid or occupied.",
                this);
            return false;
        }

        HouseWorkplace workplace = GetOrCreateHouseWorkplace(houseObject);
        if (workplace == null || !workplace.TryReserve(worker))
        {
            Debug.LogError("Could not reserve a saved workplace for its worker.", houseObject);
            return false;
        }

        for (int x = 0; x < plot.dimensions.x; x++)
        {
            for (int y = 0; y < plot.dimensions.y; y++)
            {
                claimedHouseCells.Add(new Vector2Int(
                    plot.originCell.x + x,
                    plot.originCell.y + y));
            }
        }

        claimedWorkplaceHouses.Add(worker, new AvailableHouseRecord
        {
            housePlot = plot,
            houseObject = houseObject
        });
        CreateHouseRoadConnection(plot);
        return true;
    }

    public bool TryRegisterSavedWorkplacePlot(
        Villager worker,
        HousePlotRecord plot,
        GameObject houseObject,
        bool constructionStarted)
    {
        if (worker == null
            || plot == null
            || houseObject == null
            || plot.dimensions.x <= 0
            || plot.dimensions.y <= 0
            || claimedWorkplacePlots.ContainsKey(worker)
            || !IsHousePlotAvailable(plot.originCell, plot.dimensions))
        {
            Debug.LogError(
                "Cannot register a saved workplace plot whose location is invalid or occupied.",
                this);
            return false;
        }

        HouseWorkplace workplace = GetOrCreateHouseWorkplace(houseObject);
        if (workplace == null || !workplace.TryReserve(worker))
        {
            Debug.LogError("Could not reserve a saved workplace plot for its worker.", houseObject);
            return false;
        }

        for (int x = 0; x < plot.dimensions.x; x++)
        {
            for (int y = 0; y < plot.dimensions.y; y++)
            {
                claimedHouseCells.Add(new Vector2Int(
                    plot.originCell.x + x,
                    plot.originCell.y + y));
            }
        }

        claimedWorkplacePlots.Add(worker, plot);
        workplacePlotObjects.Add(worker, houseObject);
        if (constructionStarted)
        {
            NotifyWorkplaceConstructionStarted(worker);
        }

        return true;
    }

    private bool RestoreRoads(GameSaveRoad[] savedRoads)
    {
        if (savedRoads.Length == 0)
        {
            return true;
        }

        GameOverlord gameOverlord = GameOverlord.Instance;
        if (gameOverlord == null || gameOverlord.RoadTilePrefab == null)
        {
            Debug.LogError("Loading saved roads requires a road tile prefab.", this);
            return false;
        }

        foreach (GameSaveRoad savedRoad in savedRoads)
        {
            if (savedRoad == null || savedRoad.keyPoints == null || savedRoad.keyPoints.Length < 2)
            {
                Debug.LogError("A saved road must contain at least two key points.", this);
                return false;
            }

            List<Vector3> roadPath = new List<Vector3>();
            foreach (GameSavePosition savedPoint in savedRoad.keyPoints)
            {
                if (!TryParseSavePosition(savedPoint, out Vector3 point))
                {
                    Debug.LogError("A saved road contains an invalid key point.", this);
                    return false;
                }

                roadPath.Add(point);
            }

            HashSet<Vector2Int> cellsToAdd = new HashSet<Vector2Int>();
            for (int index = 0; index < roadPath.Count - 1; index++)
            {
                List<Vector2Int> segmentCells = CreateGridCellPath(
                    WorldPositionToGridCell(roadPath[index], settings.gridCellSize),
                    WorldPositionToGridCell(roadPath[index + 1], settings.gridCellSize),
                    false);
                if (segmentCells.Count < 2)
                {
                    Debug.LogError("A saved road contains a degenerate segment.", this);
                    return false;
                }

                foreach (Vector2Int cell in segmentCells)
                {
                    cellsToAdd.Add(cell);
                }

                PlaceRoadTilesAlongSegment(
                    gameOverlord.RoadTilePrefab,
                    roadPath[index],
                    roadPath[index + 1]);
            }

            foreach (Vector3 point in roadPath)
            {
                if (!ContainsRoadKeyPoint(point))
                {
                    roadKeyPoints.Add(point);
                }
            }

            foreach (Vector2Int cell in cellsToAdd)
            {
                if (IsCellWaterBlocked(cell) || IsEnvironmentCellOccupied(cell))
                {
                    Debug.LogError(
                        "A saved road overlaps an occupied water or environment cell.",
                        this);
                    return false;
                }

                roadCells.Add(cell);
            }

            roads.Add(new RoadRecord { keyPoints = roadPath });
            RoadRevision++;
        }

        return true;
    }

    private bool RestoreResourceObjects(GameSaveResourceObject[] savedObjects)
    {
        foreach (GameSaveResourceObject savedObject in savedObjects)
        {
            if (savedObject == null
                || !savedObject.hasGridCell
                || savedObject.remainingResources == null
                || !TryParseCell(savedObject.gridCell, out Vector2Int cell)
                || !TryParseSavePosition(savedObject.position, out Vector3 position)
                || IsCellWaterBlocked(cell)
                || roadCells.Contains(cell)
                || resourceObjectsByCell.ContainsKey(cell)
                || environmentObjectsByCell.ContainsKey(cell))
            {
                Debug.LogError("A saved resource object contains invalid or overlapping placement data.", this);
                return false;
            }

            ResourceObjectDefinition definition = FindResourceObjectDefinition(savedObject.definitionId);
            GameObject prefab = definition != null ? GetResourceObjectPrefab() : null;
            if (definition == null || prefab == null)
            {
                Debug.LogError("Could not resolve saved resource object '" + savedObject.definitionId + "'.", this);
                return false;
            }

            Quaternion rotation = savedObject.hasSavedTransform
                ? Quaternion.Euler(0f, 0f, savedObject.rotationZ)
                : Quaternion.identity;
            Vector3 localScale = savedObject.hasSavedTransform
                ? new Vector3(
                    savedObject.localScale.x,
                    savedObject.localScale.y,
                    savedObject.localScale.z)
                : Vector3.zero;
            if (!TryCreateResourceObject(
                    definition,
                    prefab,
                    position,
                    rotation,
                    savedObject.hasSavedTransform,
                    localScale,
                    1f,
                    out ResourceObject resourceObject,
                    savedObject.stageIndex,
                    savedObject.growthElapsedSeconds))
            {
                return false;
            }

            HashSet<ResourceType> restoredTypes = new HashSet<ResourceType>();
            foreach (GameSaveResourceAmount savedAmount in savedObject.remainingResources)
            {
                if (savedAmount == null
                    || !Enum.TryParse(savedAmount.resourceType, out ResourceType resourceType)
                    || !Enum.IsDefined(typeof(ResourceType), resourceType)
                    || !restoredTypes.Add(resourceType)
                    || !resourceObject.TryRestoreAmounts(
                        resourceType,
                        savedAmount.amount,
                        savedAmount.bareHandAmount))
                {
                    Debug.LogError(
                        "A saved resource object contains an invalid remaining-resource amount.",
                        resourceObject);
                    Destroy(resourceObject.gameObject);
                    return false;
                }
            }

            if (restoredTypes.Count != resourceObject.AvailableResourceTypes.Count)
            {
                Debug.LogError(
                    "A saved resource object is missing one or more resource stocks.",
                    resourceObject);
                Destroy(resourceObject.gameObject);
                return false;
            }

            if (!TryRegisterResourceObject(resourceObject, cell))
            {
                Debug.LogError(
                    "Could not register restored resource object '" + savedObject.definitionId
                    + "' across its occupied cells.",
                    resourceObject);
                Destroy(resourceObject.gameObject);
                return false;
            }

            PathfindingRevision++;
            ResourceAvailabilityRevision++;
        }

        return true;
    }

    private bool RestoreOutcrops(GameSaveOutcrop[] savedOutcrops)
    {
        GameData gameData = GameData.Instance;
        foreach (GameSaveOutcrop savedOutcrop in savedOutcrops)
        {
            if (savedOutcrop == null
                || !gameData.TryGetOutcropDefinition(
                    savedOutcrop.definitionId,
                    out OutcropDefinition definition)
                || !TryParseSavePosition(savedOutcrop.position, out Vector3 position)
                || !TryParseSavePosition(savedOutcrop.localScale, out Vector3 localScale))
            {
                Debug.LogError("A saved outcrop contains invalid or unresolved data.", this);
                return false;
            }

            GameObject outcropObject = Instantiate(
                definition.prefab,
                position,
                Quaternion.Euler(0f, 0f, savedOutcrop.rotationZ),
                transform);
            outcropObject.transform.localScale = Vector3.one;
            OutcropInstance outcrop = outcropObject.GetComponent<OutcropInstance>();
            if (outcrop == null || !outcrop.Initialize(definition))
            {
                Debug.LogError(
                    "Could not initialize restored outcrop '" + savedOutcrop.definitionId + "'.",
                    outcropObject);
                Destroy(outcropObject);
                return false;
            }

            if (!outcrop.SetResourceScale(localScale))
            {
                Debug.LogError(
                    "Could not restore resource scale or ground shadows for outcrop '"
                    + savedOutcrop.definitionId + "'.",
                    outcropObject);
                Destroy(outcropObject);
                return false;
            }

            HashSet<string> restoredPaths =
                new HashSet<string>(StringComparer.Ordinal);
            foreach (GameSaveOutcropResourceObject savedResource in savedOutcrop.resourceObjects)
            {
                if (savedResource == null
                    || string.IsNullOrWhiteSpace(savedResource.hierarchyPath)
                    || !restoredPaths.Add(savedResource.hierarchyPath)
                    || !outcrop.TryGetResourceObject(
                        savedResource.hierarchyPath,
                        out ResourceObject resourceObject))
                {
                    Debug.LogError(
                        "A saved outcrop contains an invalid child resource path.",
                        outcropObject);
                    Destroy(outcropObject);
                    return false;
                }

                OutcropResourceObjectDefinition childDefinition = null;
                foreach (OutcropResourceObjectDefinition candidate in definition.resourceObjects)
                {
                    if (candidate != null
                        && string.Equals(
                            candidate.hierarchyPath,
                            savedResource.hierarchyPath,
                            StringComparison.Ordinal))
                    {
                        childDefinition = candidate;
                        break;
                    }
                }

                if (childDefinition == null
                    || !resourceObject.Initialize(
                        childDefinition.resourceObjectDefinition,
                        savedResource.stageIndex,
                        savedResource.growthElapsedSeconds,
                        childDefinition.visualSprite))
                {
                    Debug.LogError(
                        "Could not restore resource object '" + savedResource.hierarchyPath
                        + "' in outcrop '" + savedOutcrop.definitionId + "'.",
                        resourceObject);
                    Destroy(outcropObject);
                    return false;
                }

                HashSet<ResourceType> restoredTypes = new HashSet<ResourceType>();
                foreach (GameSaveResourceAmount savedAmount in savedResource.remainingResources)
                {
                    if (savedAmount == null
                        || !Enum.TryParse(savedAmount.resourceType, out ResourceType resourceType)
                        || !Enum.IsDefined(typeof(ResourceType), resourceType)
                        || !restoredTypes.Add(resourceType)
                        || !resourceObject.TryRestoreAmounts(
                            resourceType,
                            savedAmount.amount,
                            savedAmount.bareHandAmount))
                    {
                        Debug.LogError(
                            "A saved outcrop child contains an invalid remaining-resource amount.",
                            resourceObject);
                        Destroy(outcropObject);
                        return false;
                    }
                }

                if (restoredTypes.Count != resourceObject.AvailableResourceTypes.Count)
                {
                    Debug.LogError(
                        "A saved outcrop child is missing one or more resource stocks.",
                        resourceObject);
                    Destroy(outcropObject);
                    return false;
                }
            }

            ResourceObject[] outcropResources = outcrop.GetResourceObjects();
            HashSet<Vector2Int> occupiedCells = new HashSet<Vector2Int>();
            foreach (ResourceObject resourceObject in outcropResources)
            {
                if (resourceObject == null)
                {
                    continue;
                }

                if (!restoredPaths.Contains(resourceObject.GetOutcropChildPath()))
                {
                    outcrop.RemoveResourceObject(resourceObject);
                    Destroy(resourceObject.gameObject);
                    continue;
                }

                if (!resourceObject.TryGetOccupiedGridCells(
                    settings.gridCellSize,
                    out Vector2Int[] resourceCells))
                {
                    Debug.LogError(
                        "Could not calculate occupied cells for restored outcrop child.",
                        resourceObject);
                    Destroy(outcropObject);
                    return false;
                }

                foreach (Vector2Int cell in resourceCells)
                {
                    if (!IsCellInsideMap(cell))
                    {
                        Debug.LogError(
                            "A saved outcrop occupies cells outside the map.",
                            resourceObject);
                        Destroy(outcropObject);
                        return false;
                    }

                    if (!occupiedCells.Add(cell))
                    {
                        continue;
                    }

                    if (roadCells.Contains(cell)
                        || IsCellWaterBlocked(cell)
                        || resourceObjectsByCell.ContainsKey(cell)
                        || environmentObjectsByCell.ContainsKey(cell)
                        || claimedHouseCells.Contains(cell)
                        || communityStorageCells.Contains(cell)
                        || IsOccupiedByStartedHouse(cell))
                    {
                        Debug.LogError(
                            "A saved outcrop overlaps an occupied map cell.",
                            resourceObject);
                        Destroy(outcropObject);
                        return false;
                    }
                }
            }

            if (outcrop.GetResourceObjects().Length == 0)
            {
                Debug.LogError("A saved outcrop must contain at least one remaining resource.", outcropObject);
                Destroy(outcropObject);
                return false;
            }

            foreach (ResourceObject resourceObject in outcrop.GetResourceObjects())
            {
                if (!TryRegisterResourceObject(resourceObject))
                {
                    Debug.LogError(
                        "Could not register restored outcrop resource across its occupied cells.",
                        resourceObject);
                    UnregisterOutcropResources(outcrop);
                    Destroy(outcropObject);
                    return false;
                }

                PathfindingRevision++;
                ResourceAvailabilityRevision++;
            }
        }

        return true;
    }

    private bool RestoreEnvironmentObjects(GameSaveEnvironmentObject[] savedObjects)
    {
        foreach (GameSaveEnvironmentObject savedObject in savedObjects)
        {
            if (savedObject == null
                || !savedObject.hasGridCell
                || !TryParseCell(savedObject.gridCell, out Vector2Int cell)
                || !TryParseSavePosition(savedObject.position, out Vector3 position))
            {
                Debug.LogError(
                    "A saved environment object contains invalid or overlapping placement data.",
                    this);
                return false;
            }

            EnvironmentObjectDefinition definition =
                FindEnvironmentObjectDefinition(savedObject.definitionId);
            GameObject prefab = definition != null ? GetEnvironmentObjectPrefab() : null;
            if (definition == null || prefab == null)
            {
                Debug.LogError(
                    "Could not resolve saved environment object '"
                    + savedObject.definitionId + "'.",
                    this);
                return false;
            }

            bool isRiverCrossing =
                definition.placementMode == EnvironmentObjectPlacementMode.RiverCrossing;
            if (IsCellOccupiedForResourceSpawn(cell, false, null, isRiverCrossing))
            {
                Debug.LogError(
                    "A saved environment object contains invalid or overlapping placement data.",
                    this);
                return false;
            }

            Vector3 localScale = new Vector3(
                savedObject.localScale.x,
                savedObject.localScale.y,
                savedObject.localScale.z);
            if (!TryCreateEnvironmentObject(
                    definition,
                    prefab,
                    position,
                    Quaternion.Euler(0f, 0f, savedObject.rotationZ),
                    true,
                    localScale,
                    1f,
                    out EnvironmentObject environmentObject,
                    savedObject.stageIndex,
                    savedObject.growthElapsedSeconds))
            {
                return false;
            }

            if (!environmentObject.TryGetOccupiedGridCells(
                    settings.gridCellSize,
                    out Vector2Int[] occupiedCells,
                    cell))
            {
                Debug.LogError(
                    "Could not calculate occupied cells for restored environment object.",
                    environmentObject);
                Destroy(environmentObject.gameObject);
                return false;
            }

            HashSet<Vector2Int> expectedRiverCells = null;
            if (isRiverCrossing)
            {
                // The save stores all water cells, not the generated river membership.
                expectedRiverCells = new HashSet<Vector2Int>(waterCells);
                expectedRiverCells.IntersectWith(occupiedCells);
            }

            foreach (Vector2Int occupiedCell in occupiedCells)
            {
                if (IsCellOccupiedForResourceSpawn(
                        occupiedCell,
                        false,
                        null,
                        isRiverCrossing))
                {
                    Debug.LogError(
                        "A saved environment object overlaps another occupied map cell.",
                        environmentObject);
                    Destroy(environmentObject.gameObject);
                    return false;
                }
            }

            if (!TryRegisterEnvironmentObject(
                    environmentObject,
                    cell,
                    expectedRiverCells,
                    includeActors: false))
            {
                Debug.LogError(
                    "Could not register restored environment object '"
                    + savedObject.definitionId + "' across its occupied cells.",
                    environmentObject);
                Destroy(environmentObject.gameObject);
                return false;
            }

            PathfindingRevision++;
        }

        return true;
    }

    private bool RestoreCommunityStorages(GameSaveCommunityStorage[] savedStorages)
    {
        if (savedStorages.Length == 0)
        {
            return true;
        }

        GameOverlord gameOverlord = GameOverlord.Instance;
        if (gameOverlord == null || gameOverlord.RoadTilePrefab == null)
        {
            Debug.LogError("Loading saved community storage requires a road tile prefab.", this);
            return false;
        }

        SpriteRenderer roadTileRenderer =
            gameOverlord.RoadTilePrefab.GetComponentInChildren<SpriteRenderer>();
        if (roadTileRenderer != null)
        {
            communityStorageIconSortingLayerId = roadTileRenderer.sortingLayerID;
            communityStorageIconSortingOrder = roadTileRenderer.sortingOrder + 1;
        }

        foreach (GameSaveCommunityStorage savedStorage in savedStorages)
        {
            if (savedStorage == null
                || savedStorage.capacity <= 0
                || savedStorage.resources == null
                || !TryParseCell(savedStorage.originCell, out Vector2Int origin)
                || !TryParseCell(savedStorage.dimensions, out Vector2Int dimensions)
                || !TryParseCell(savedStorage.entranceCell, out Vector2Int entrance)
                || !TryParseSavePosition(savedStorage.position, out Vector3 position)
                || dimensions.x <= 0
                || dimensions.y <= 0)
            {
                Debug.LogError("A saved community storage has invalid placement data.", this);
                return false;
            }

            CommunityStorageRecord storageRecord = new CommunityStorageRecord
            {
                originCell = origin,
                dimensions = dimensions,
                entranceCell = entrance
            };
            GameObject storageObject = new GameObject("Community Storage");
            storageObject.transform.SetParent(transform, false);
            storageObject.transform.position = position;
            CommunityStorage storage = storageObject.AddComponent<CommunityStorage>();
            if (!storage.Initialize(storageRecord, savedStorage.capacity))
            {
                Destroy(storageObject);
                return false;
            }

            BoxCollider2D storageCollider = storageObject.AddComponent<BoxCollider2D>();
            storageCollider.isTrigger = true;
            storageCollider.size = new Vector2(
                dimensions.x * settings.gridCellSize,
                dimensions.y * settings.gridCellSize);
            communityStorages.Add(storage);
            communityStorageIconInstances.Add(
                storage,
                new Dictionary<ResourceType, List<GameObject>>());
            for (int x = 0; x < dimensions.x; x++)
            {
                for (int y = 0; y < dimensions.y; y++)
                {
                    Vector2Int cell = new Vector2Int(origin.x + x, origin.y + y);
                    if (roadCells.Contains(cell)
                        || IsCellWaterBlocked(cell)
                        || resourceObjectsByCell.ContainsKey(cell)
                        || environmentObjectsByCell.ContainsKey(cell)
                        || !communityStorageCells.Add(cell))
                    {
                        Debug.LogError("Saved community storage overlaps an occupied map cell.", storageObject);
                        return false;
                    }
                }
            }

            Vector3 bottomLeft = GridCellToWorldPosition(origin, settings.gridCellSize);
            bottomLeft.x -= settings.gridCellSize * 0.5f;
            bottomLeft.y -= settings.gridCellSize * 0.5f;
            int tileCountX = Mathf.Max(
                1,
                Mathf.CeilToInt(dimensions.x * settings.gridCellSize / settings.roadTileSpacing));
            int tileCountY = Mathf.Max(
                1,
                Mathf.CeilToInt(dimensions.y * settings.gridCellSize / settings.roadTileSpacing));
            for (int x = 0; x < tileCountX; x++)
            {
                for (int y = 0; y < tileCountY; y++)
                {
                    Vector3 tilePosition = bottomLeft + new Vector3(
                        (x + 0.5f) * dimensions.x * settings.gridCellSize / tileCountX,
                        (y + 0.5f) * dimensions.y * settings.gridCellSize / tileCountY,
                        0f);
                    tilePosition.z = transform.position.z;
                    Instantiate(
                        gameOverlord.RoadTilePrefab,
                        tilePosition,
                        Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)),
                        storageObject.transform);
                }
            }

            foreach (GameSaveResourceAmount savedAmount in savedStorage.resources)
            {
                if (savedAmount == null
                    || savedAmount.amount <= 0
                    || !Enum.TryParse(savedAmount.resourceType, out ResourceType resourceType)
                    || !Enum.IsDefined(typeof(ResourceType), resourceType)
                    || !storage.TryDeposit(resourceType, savedAmount.amount, out int depositedAmount)
                    || depositedAmount != savedAmount.amount)
                {
                    Debug.LogError("A saved community storage contains an invalid resource amount.", storageObject);
                    return false;
                }

                RefreshCommunityStorageIcons(storage, resourceType);
            }

            if (savedStorage.items != null)
            {
                foreach (GameSaveAmount savedItem in savedStorage.items)
                {
                    if (savedItem == null
                        || savedItem.amount <= 0
                        || !Enum.TryParse(savedItem.type, out VillagerItemType itemType)
                        || !Enum.IsDefined(typeof(VillagerItemType), itemType)
                        || !storage.RestoreItemAmount(itemType, savedItem.amount))
                    {
                        Debug.LogError(
                            "A saved community storage contains an invalid item amount.",
                            storageObject);
                        return false;
                    }
                }
            }
        }

        PathfindingRevision++;
        return true;
    }

    private ResourceObjectDefinition FindResourceObjectDefinition(string id)
    {
        ResourceObjectDefinition[] definitions = GameData.Instance.resourceObjectDefinitions;
        if (definitions == null || string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        foreach (ResourceObjectDefinition definition in definitions)
        {
            if (definition != null && string.Equals(definition.id, id, StringComparison.Ordinal))
            {
                return definition;
            }
        }

        return null;
    }

    private EnvironmentObjectDefinition FindEnvironmentObjectDefinition(string id)
    {
        EnvironmentObjectDefinition[] definitions =
            GameData.Instance.environmentObjectDefinitions;
        if (definitions == null || string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        foreach (EnvironmentObjectDefinition definition in definitions)
        {
            if (definition != null
                && string.Equals(definition.id, id, StringComparison.Ordinal))
            {
                return definition;
            }
        }

        return null;
    }

    private static bool TryParseCell(GameSaveCell savedCell, out Vector2Int cell)
    {
        cell = Vector2Int.zero;
        if (savedCell == null)
        {
            return false;
        }

        cell = new Vector2Int(savedCell.x, savedCell.y);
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

    public IReadOnlyList<Vector3> RoadKeyPoints
    {
        get { return roadKeyPoints; }
    }

    public int RoadRevision { get; private set; }
    public int PathfindingRevision { get; private set; }
    public int ResourceAvailabilityRevision { get; private set; }
    public int DroppedLootRevision { get; private set; }

    public bool IsRoadBuilding
    {
        get { return isRoadBuilding; }
    }

    public bool IsVillagerSummoning
    {
        get { return isVillagerSummoning; }
    }

    public bool IsWorldInteractionActive
    {
        get { return isRoadBuilding || isVillagerSummoning; }
    }

    public float GridCellSize
    {
        get { return settings != null ? settings.gridCellSize : 0f; }
    }

    public float RoadMovementSpeedMultiplier
    {
        get { return settings != null ? settings.roadMovementSpeedMultiplier : 1f; }
    }

    public Vector2 MapSize
    {
        get { return mapSize; }
    }

    public Vector3 MapCenter
    {
        get { return transform.position; }
    }

    public IEnumerable<Vector2Int> OccupiedPlacementCells
    {
        get
        {
            RefreshOccupiedPlacementCells();
            return occupiedPlacementCells;
        }
    }

    private void RefreshOccupiedPlacementCells()
    {
        if (occupiedPlacementCellsFrame == Time.frameCount)
        {
            return;
        }

        occupiedPlacementCells.Clear();
        if (settings == null || settings.gridCellSize <= 0f)
        {
            occupiedPlacementCellsFrame = Time.frameCount;
            return;
        }

        foreach (Vector2Int cell in waterCells)
        {
            if (!fordWalkableCells.Contains(cell))
            {
                occupiedPlacementCells.Add(cell);
            }
        }

        occupiedPlacementCells.UnionWith(resourceObjectsByCell.Keys);
        occupiedPlacementCells.UnionWith(environmentObjectsByCell.Keys);
        occupiedPlacementCells.UnionWith(roadCells);
        occupiedPlacementCells.UnionWith(claimedHouseCells);
        occupiedPlacementCells.UnionWith(communityStorageCells);

        foreach (HousePlotRecord housePlot in claimedHousePlots.Values)
        {
            AddHousePlotCells(occupiedPlacementCells, housePlot);
        }

        foreach (HousePlotRecord workplacePlot in claimedWorkplacePlots.Values)
        {
            AddHousePlotCells(occupiedPlacementCells, workplacePlot);
        }

        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (availableHouse != null)
            {
                AddHousePlotCells(occupiedPlacementCells, availableHouse.housePlot);
            }
        }

        foreach (AvailableHouseRecord workplaceHouse in claimedWorkplaceHouses.Values)
        {
            if (workplaceHouse != null)
            {
                AddHousePlotCells(occupiedPlacementCells, workplaceHouse.housePlot);
            }
        }

        Player player = Player.Instance;
        if (player != null)
        {
            foreach (VillagerRecord record in player.Villagers)
            {
                Villager villager = record != null ? record.Villager : null;
                if (villager != null && villager.gameObject.activeInHierarchy)
                {
                    occupiedPlacementCells.Add(WorldPositionToGridCell(
                        villager.transform.position,
                        settings.gridCellSize));
                }
            }
        }

        MonsterManager monsterManager = MonsterManager.Instance;
        if (monsterManager != null)
        {
            foreach (Monster monster in monsterManager.Monsters)
            {
                if (monster != null && monster.gameObject.activeInHierarchy)
                {
                    occupiedPlacementCells.Add(WorldPositionToGridCell(
                        monster.transform.position,
                        settings.gridCellSize));
                }
            }
        }

        occupiedPlacementCellsFrame = Time.frameCount;
    }

    private static void AddHousePlotCells(
        HashSet<Vector2Int> cells,
        HousePlotRecord housePlot)
    {
        if (cells == null
            || housePlot == null
            || housePlot.dimensions.x <= 0
            || housePlot.dimensions.y <= 0)
        {
            return;
        }

        for (int x = 0; x < housePlot.dimensions.x; x++)
        {
            for (int y = 0; y < housePlot.dimensions.y; y++)
            {
                cells.Add(new Vector2Int(
                    housePlot.originCell.x + x,
                    housePlot.originCell.y + y));
            }
        }
    }

    public int CompletedHouseCount
    {
        get
        {
            HashSet<GameObject> completedHouses = new HashSet<GameObject>();
            foreach (GameObject houseObject in completedHouseObjects.Values)
            {
                if (houseObject != null)
                {
                    completedHouses.Add(houseObject);
                }
            }

            foreach (AvailableHouseRecord house in availableHouses)
            {
                if (house != null && house.houseObject != null)
                {
                    completedHouses.Add(house.houseObject);
                }
            }

            foreach (AvailableHouseRecord house in claimedWorkplaceHouses.Values)
            {
                if (house != null && house.houseObject != null)
                {
                    completedHouses.Add(house.houseObject);
                }
            }

            return completedHouses.Count;
        }
    }

    public IReadOnlyList<CommunityStorage> CommunityStorages
    {
        get { return communityStorages; }
    }

    public bool HasCommunityStorageDepositCapacity(
        IReadOnlyList<VillagerResourceEntry> inventory)
    {
        return GetCommunityStorageDepositAmount(inventory) > 0;
    }

    public bool HasCommunityStorageItemDepositCapacity(int carriedItemAmount)
    {
        return GetCommunityStorageItemDepositAmount(carriedItemAmount) > 0;
    }

    public int GetCommunityStorageItemDepositAmount(int carriedItemAmount)
    {
        if (carriedItemAmount <= 0 || communityStorageSettings == null)
        {
            return 0;
        }

        int availableCapacity = communityStorageSettings.maximumAmountPerStorage;
        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage != null)
            {
                availableCapacity += storage.RemainingCapacity;
            }
        }

        return Mathf.Min(carriedItemAmount, Mathf.Max(0, availableCapacity));
    }

    public int GetCommunityStorageDepositAmount(
        IReadOnlyList<VillagerResourceEntry> inventory)
    {
        if (inventory == null || communityStorageSettings == null)
        {
            return 0;
        }

        int villagerAmount = 0;
        foreach (VillagerResourceEntry entry in inventory)
        {
            if (entry != null && GameData.Instance.IsCommunityStorageResource(entry.resourceType))
            {
                villagerAmount += Mathf.Max(0, entry.amount);
            }
        }

        int availableCapacity = communityStorageSettings.maximumAmountPerStorage;
        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage != null)
            {
                availableCapacity += storage.RemainingCapacity;
            }
        }

        return Mathf.Min(villagerAmount, Mathf.Max(0, availableCapacity));
    }

    public bool TryGetCommunityStorageEntrancePosition(
        CommunityStorage storage,
        out Vector3 position)
    {
        position = Vector3.zero;
        if (storage == null
            || !storage.IsInitialized
            || settings == null
            || settings.gridCellSize <= 0f)
        {
            return false;
        }

        position = GridCellToWorldPosition(storage.EntranceCell, settings.gridCellSize);
        position.z = transform.position.z;
        return true;
    }

    public bool HasActiveConstructionSiteFor(Villager helper)
    {
        if (helper == null)
        {
            return false;
        }

        foreach (HouseConstructionSite site in activeConstructionSites)
        {
            if (site != null && site.CanAcceptHelper(helper))
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGetActiveConstructionSiteForPlot(
        HousePlotRecord plot,
        out HouseConstructionSite constructionSite)
    {
        constructionSite = null;
        if (plot == null)
        {
            return false;
        }

        foreach (HouseConstructionSite candidate in activeConstructionSites)
        {
            HousePlotRecord candidatePlot = candidate != null ? candidate.Plot : null;
            if (candidate == null
                || !candidate.IsActive
                || candidatePlot == null
                || candidatePlot.originCell != plot.originCell
                || candidatePlot.dimensions != plot.dimensions
                || candidatePlot.entranceCell != plot.entranceCell)
            {
                continue;
            }

            constructionSite = candidate;
            return true;
        }

        return false;
    }

    public bool TryGetNearestActiveConstructionSite(
        Villager helper,
        out HouseConstructionSite nearestSite)
    {
        return TryGetNearestActiveConstructionSite(helper, out nearestSite, out _);
    }

    public bool TryGetNearestActiveConstructionSite(
        Villager helper,
        out HouseConstructionSite nearestSite,
        out PathResult selectedPath)
    {
        nearestSite = null;
        selectedPath = null;
        if (helper == null)
        {
            return false;
        }

        List<KeyValuePair<float, HouseConstructionSite>> candidates =
            new List<KeyValuePair<float, HouseConstructionSite>>();
        for (int index = activeConstructionSites.Count - 1; index >= 0; index--)
        {
            HouseConstructionSite candidate = activeConstructionSites[index];
            if (candidate == null || !candidate.IsActive)
            {
                activeConstructionSites.RemoveAt(index);
                continue;
            }

            if (!candidate.CanAcceptHelper(helper))
            {
                continue;
            }

            float straightLineDistance = Vector2.Distance(
                helper.transform.position,
                candidate.WorkPosition);
            candidates.Add(new KeyValuePair<float, HouseConstructionSite>(
                straightLineDistance,
                candidate));
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        HouseConstructionSite fallbackSite = null;
        PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(settings.targetPathSearchCandidateLimit, candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            HouseConstructionSite candidate = candidates[index].Value;
            if (!TryFindPath(
                    helper.transform.position,
                    candidate.WorkPosition,
                    0.1f,
                    out PathResult candidatePath,
                    helper.PrioritizesRoadPaths)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            float detourRatio = GetTargetPathDetourRatio(candidatePath);
            if (IsPathWithinTargetDetourRatio(candidatePath))
            {
                nearestSite = candidate;
                selectedPath = candidatePath;
                return true;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackSite = candidate;
                fallbackPath = candidatePath;
            }
        }

        nearestSite = fallbackSite;
        selectedPath = fallbackPath;
        return nearestSite != null;
    }

    public void RegisterActiveConstructionSite(HouseConstructionSite site)
    {
        if (site != null && site.IsActive && !activeConstructionSites.Contains(site))
        {
            activeConstructionSites.Add(site);
        }
    }

    public void UnregisterActiveConstructionSite(HouseConstructionSite site)
    {
        if (site != null)
        {
            activeConstructionSites.Remove(site);
        }
    }

    public bool TryClaimAvailableWorkplaceHouse(
        Villager villager,
        out HousePlotRecord housePlot,
        out GameObject houseObject)
    {
        housePlot = null;
        houseObject = null;
        if (villager == null || claimedWorkplaceHouses.ContainsKey(villager))
        {
            return false;
        }

        for (int annexedHousePass = 0; annexedHousePass < 2; annexedHousePass++)
        {
            for (int index = availableHouses.Count - 1; index >= 0; index--)
            {
                AvailableHouseRecord availableHouse = availableHouses[index];
                if (availableHouse.housePlot == null || availableHouse.houseObject == null)
                {
                    availableHouses.RemoveAt(index);
                    continue;
                }

                HouseWorkplace workplace = GetOrCreateHouseWorkplace(availableHouse.houseObject);
                if (workplace == null || workplace.HasAnnex != (annexedHousePass == 0))
                {
                    continue;
                }

                if (!workplace.TryReserve(villager))
                {
                    continue;
                }

                housePlot = availableHouse.housePlot;
                houseObject = availableHouse.houseObject;
                availableHouses.RemoveAt(index);
                claimedWorkplaceHouses.Add(villager, availableHouse);
                return true;
            }
        }

        return false;
    }

    public bool TryClaimWorkplaceHousePlot(
        Villager villager,
        Vector2Int dimensions,
        out HousePlotRecord housePlot)
    {
        housePlot = null;
        if (villager == null
            || dimensions.x <= 0
            || dimensions.y <= 0
            || GridCellSize <= 0f)
        {
            return false;
        }

        if (claimedWorkplacePlots.TryGetValue(villager, out housePlot))
        {
            return true;
        }

        housePlotQueue.RemoveAll(queuedVillager => queuedVillager == null);
        if (!housePlotQueue.Contains(villager))
        {
            housePlotQueue.Add(villager);
        }

        if (housePlotQueue.Count == 0 || housePlotQueue[0] != villager)
        {
            return false;
        }

        if (!TryFindAvailableHousePlot(dimensions, out housePlot))
        {
            return false;
        }

        housePlotQueue.RemoveAt(0);
        for (int x = 0; x < dimensions.x; x++)
        {
            for (int y = 0; y < dimensions.y; y++)
            {
                claimedHouseCells.Add(new Vector2Int(
                    housePlot.originCell.x + x,
                    housePlot.originCell.y + y));
            }
        }

        claimedWorkplacePlots.Add(villager, housePlot);
        return true;
    }

    public void SetWorkplaceHouseObject(Villager villager, GameObject houseObject)
    {
        if (villager == null
            || houseObject == null
            || !claimedWorkplacePlots.ContainsKey(villager))
        {
            Debug.LogError("Cannot set a workplace house object without a claimed workplace plot.", this);
            return;
        }

        workplacePlotObjects[villager] = houseObject;
    }

    public void NotifyWorkplaceConstructionStarted(Villager villager)
    {
        if (villager != null
            && claimedWorkplacePlots.TryGetValue(villager, out HousePlotRecord housePlot)
            && housePlot != null)
        {
            startedWorkplacePlots.Add(villager);
            RemoveBuildableOverResourceObjectsInPlot(housePlot);
            PathfindingRevision++;
        }
    }

    public bool RegisterCompletedWorkplaceHouse(
        Villager villager,
        HousePlotRecord housePlot,
        GameObject houseObject)
    {
        if (villager == null
            || housePlot == null
            || houseObject == null
            || !claimedWorkplacePlots.TryGetValue(villager, out HousePlotRecord claimedPlot)
            || claimedPlot != housePlot)
        {
            Debug.LogError(
                "Cannot register a completed workplace without its villager, plot, and house.",
                this);
            return false;
        }

        claimedWorkplacePlots.Remove(villager);
        workplacePlotObjects.Remove(villager);
        startedWorkplacePlots.Remove(villager);
        claimedWorkplaceHouses[villager] = new AvailableHouseRecord
        {
            housePlot = housePlot,
            houseObject = houseObject
        };
        GetOrCreateHouseWorkplace(houseObject);
        CreateHouseRoadConnection(housePlot);
        return true;
    }

    public void ReleaseWorkplaceHouse(Villager villager)
    {
        if (villager == null)
        {
            return;
        }

        housePlotQueue.Remove(villager);
        if (claimedWorkplacePlots.TryGetValue(villager, out HousePlotRecord activePlot))
        {
            bool constructionStarted = startedWorkplacePlots.Contains(villager);
            if (activePlot != null)
            {
                RemoveHousePlotCells(activePlot);
            }

            if (workplacePlotObjects.TryGetValue(villager, out GameObject unfinishedHouse)
                && unfinishedHouse != null)
            {
                Destroy(unfinishedHouse);
            }

            claimedWorkplacePlots.Remove(villager);
            workplacePlotObjects.Remove(villager);
            startedWorkplacePlots.Remove(villager);
            if (constructionStarted)
            {
                PathfindingRevision++;
            }
        }

        if (claimedWorkplaceHouses.TryGetValue(villager, out AvailableHouseRecord house))
        {
            claimedWorkplaceHouses.Remove(villager);
            if (house.housePlot != null && house.houseObject != null)
            {
                GetOrCreateHouseWorkplace(house.houseObject).Release(villager);
                availableHouses.Add(house);
            }
        }
    }

    public bool TryReserveWorkplaceAnnex(GameObject houseObject, Villager villager)
    {
        HouseVisual houseVisual = houseObject != null
            ? houseObject.GetComponent<HouseVisual>()
            : null;
        if (houseVisual == null)
        {
            Debug.LogError("A workplace requires a house with a HouseVisual component.", this);
            return false;
        }

        HouseWorkplace workplace = GetOrCreateHouseWorkplace(houseObject);
        return workplace != null && workplace.TryReserve(villager);
    }

    public void ReleaseWorkplaceAnnex(GameObject houseObject, Villager villager)
    {
        if (houseObject == null || villager == null)
        {
            return;
        }

        HouseWorkplace workplace = houseObject.GetComponent<HouseWorkplace>();
        if (workplace != null)
        {
            workplace.Release(villager);
        }
    }

    public HouseWorkplace GetOrCreateHouseWorkplace(GameObject houseObject)
    {
        if (houseObject == null)
        {
            return null;
        }

        if (houseStorageCapacity <= 0)
        {
            Debug.LogError("House storage capacity could not be loaded from GameData.", this);
            return null;
        }

        HouseWorkplace workplace = houseObject.GetComponent<HouseWorkplace>();
        if (workplace == null)
        {
            workplace = houseObject.AddComponent<HouseWorkplace>();
        }

        if (!workplace.IsInitialized && !workplace.Initialize(houseStorageCapacity))
        {
            return null;
        }

        if (productionProgressBarPrefab != null)
        {
            workplace.ConfigureProductionProgressBar(productionProgressBarPrefab);
        }

        return workplace;
    }

    public bool TryReserveHouseItem(
        Villager villager,
        VillagerItemType itemType,
        out HouseWorkplace workplace,
        out HousePlotRecord housePlot)
    {
        return TryReserveHouseItem(
            villager,
            itemType,
            out workplace,
            out housePlot,
            out _);
    }

    public bool TryReserveHouseItem(
        Villager villager,
        VillagerItemType itemType,
        out HouseWorkplace workplace,
        out HousePlotRecord housePlot,
        out PathResult path)
    {
        workplace = null;
        housePlot = null;
        path = null;
        if (villager == null
            || !Enum.IsDefined(typeof(VillagerItemType), itemType))
        {
            return false;
        }

        List<KeyValuePair<float, AvailableHouseRecord>> candidates =
            GetAvailableHouseItemCandidates(villager, itemType);
        foreach (KeyValuePair<float, AvailableHouseRecord> candidate in candidates)
        {
            HouseWorkplace candidateWorkplace =
                GetOrCreateHouseWorkplace(candidate.Value.houseObject);
            if (candidateWorkplace == null
                || !candidateWorkplace.TryReserveStoredItem(villager, itemType))
            {
                continue;
            }

            workplace = candidateWorkplace;
            housePlot = candidate.Value.housePlot;
            path = candidate.Value.path;
            return true;
        }

        return false;
    }

    public bool HasAvailableHouseItem(Villager villager, VillagerItemType itemType)
    {
        if (villager == null || !Enum.IsDefined(typeof(VillagerItemType), itemType))
        {
            return false;
        }

        HashSet<GameObject> inspectedHouses = new HashSet<GameObject>();
        foreach (KeyValuePair<Villager, GameObject> completedHouse in completedHouseObjects)
        {
            if (HasAvailableItemInHouse(completedHouse.Value, itemType, inspectedHouses))
            {
                return true;
            }
        }

        foreach (KeyValuePair<Villager, AvailableHouseRecord> workplaceHouse in claimedWorkplaceHouses)
        {
            if (workplaceHouse.Value != null
                && HasAvailableItemInHouse(
                    workplaceHouse.Value.houseObject,
                    itemType,
                    inspectedHouses))
            {
                return true;
            }
        }

        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (availableHouse != null
                && HasAvailableItemInHouse(
                    availableHouse.houseObject,
                    itemType,
                    inspectedHouses))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasAvailableItemInHouse(
        GameObject houseObject,
        VillagerItemType itemType,
        ISet<GameObject> inspectedHouses)
    {
        if (houseObject == null || !inspectedHouses.Add(houseObject))
        {
            return false;
        }

        HouseWorkplace workplace = houseObject.GetComponent<HouseWorkplace>();
        return workplace != null
            && workplace.GetAvailableStoredItemAmount(itemType) > 0;
    }

    private List<KeyValuePair<float, AvailableHouseRecord>> GetAvailableHouseItemCandidates(
        Villager villager,
        VillagerItemType itemType)
    {
        List<KeyValuePair<float, AvailableHouseRecord>> candidates =
            new List<KeyValuePair<float, AvailableHouseRecord>>();
        if (villager == null || !Enum.IsDefined(typeof(VillagerItemType), itemType))
        {
            return candidates;
        }

        HashSet<GameObject> addedHouseObjects = new HashSet<GameObject>();
        foreach (KeyValuePair<Villager, GameObject> completedHouse in completedHouseObjects)
        {
            if (claimedHousePlots.TryGetValue(completedHouse.Key, out HousePlotRecord plot))
            {
                AddHouseItemCandidate(
                    completedHouse.Value,
                    plot,
                    itemType,
                    villager.transform.position,
                    villager.PrioritizesRoadPaths,
                    addedHouseObjects,
                    candidates);
            }
        }

        foreach (KeyValuePair<Villager, AvailableHouseRecord> workplaceHouse in claimedWorkplaceHouses)
        {
            if (workplaceHouse.Value != null)
            {
                AddHouseItemCandidate(
                    workplaceHouse.Value.houseObject,
                    workplaceHouse.Value.housePlot,
                    itemType,
                    villager.transform.position,
                    villager.PrioritizesRoadPaths,
                    addedHouseObjects,
                    candidates);
            }
        }

        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (availableHouse != null)
            {
                AddHouseItemCandidate(
                    availableHouse.houseObject,
                    availableHouse.housePlot,
                    itemType,
                    villager.transform.position,
                    villager.PrioritizesRoadPaths,
                    addedHouseObjects,
                    candidates);
            }
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        List<KeyValuePair<float, AvailableHouseRecord>> reachableCandidates =
            new List<KeyValuePair<float, AvailableHouseRecord>>();
        AvailableHouseRecord fallbackHouse = null;
        PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(settings.targetPathSearchCandidateLimit, candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            AvailableHouseRecord candidate = candidates[index].Value;
            Vector3 entrancePosition = GetHouseEntrancePosition(candidate.housePlot);
            if (!TryFindPath(
                    villager.transform.position,
                    entrancePosition,
                    0.1f,
                    out PathResult path,
                    villager.PrioritizesRoadPaths)
                || path == null
                || path.Waypoints == null
                || path.Waypoints.Count == 0)
            {
                continue;
            }

            float detourRatio = GetTargetPathDetourRatio(path);
            if (IsPathWithinTargetDetourRatio(path))
            {
                reachableCandidates.Add(new KeyValuePair<float, AvailableHouseRecord>(
                    path.Length,
                    new AvailableHouseRecord
                    {
                        houseObject = candidate.houseObject,
                        housePlot = candidate.housePlot,
                        path = path
                    }));
                continue;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackHouse = candidate;
                fallbackPath = path;
            }
        }

        if (reachableCandidates.Count == 0 && fallbackHouse != null)
        {
            reachableCandidates.Add(new KeyValuePair<float, AvailableHouseRecord>(
                fallbackPath.Length,
                new AvailableHouseRecord
                {
                    houseObject = fallbackHouse.houseObject,
                    housePlot = fallbackHouse.housePlot,
                    path = fallbackPath
                }));
        }

        reachableCandidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        return reachableCandidates;
    }

    private void AddHouseItemCandidate(
        GameObject houseObject,
        HousePlotRecord housePlot,
        VillagerItemType itemType,
        Vector3 position,
        bool prioritizeRoads,
        ISet<GameObject> addedHouseObjects,
        ICollection<KeyValuePair<float, AvailableHouseRecord>> candidates)
    {
        if (houseObject == null
            || housePlot == null
            || !addedHouseObjects.Add(houseObject))
        {
            return;
        }

        HouseWorkplace workplace = houseObject.GetComponent<HouseWorkplace>();
        if (workplace == null || workplace.GetAvailableStoredItemAmount(itemType) <= 0)
        {
            return;
        }

        candidates.Add(new KeyValuePair<float, AvailableHouseRecord>(
            Vector2.Distance(position, GetHouseEntrancePosition(housePlot)),
            new AvailableHouseRecord
            {
                houseObject = houseObject,
                housePlot = housePlot
            }));
    }

    public HouseConstructionSite GetOrCreateHouseConstructionSite(GameObject houseObject)
    {
        if (houseObject == null)
        {
            return null;
        }

        HouseConstructionSite site = houseObject.GetComponent<HouseConstructionSite>();
        if (site == null)
        {
            site = houseObject.AddComponent<HouseConstructionSite>();
        }

        return site;
    }

    private void RemoveBuildableOverResourceObjectsOnRoadPath(
        IReadOnlyList<Vector3> roadPath,
        ISet<Vector2Int> roadCellsToAdd)
    {
        HashSet<ResourceObject> resourcesToRemove = new HashSet<ResourceObject>();
        foreach (KeyValuePair<Vector2Int, HashSet<ResourceObject>> occupiedCell in resourceObjectsByCell)
        {
            bool intersectsRoad = roadCellsToAdd.Contains(occupiedCell.Key);
            for (int index = 0; index < roadPath.Count && !intersectsRoad; index++)
            {
                intersectsRoad = WorldPositionToGridCell(
                    roadPath[index],
                    settings.gridCellSize) == occupiedCell.Key;
            }

            for (int index = 0; index < roadPath.Count - 1 && !intersectsRoad; index++)
            {
                intersectsRoad = SegmentIntersectsCell(
                    roadPath[index],
                    roadPath[index + 1],
                    occupiedCell.Key,
                    settings.gridCellSize);
            }

            if (intersectsRoad)
            {
                foreach (ResourceObject resourceObject in occupiedCell.Value)
                {
                    if (resourceObject != null && resourceObject.CanBeRemovedByConstruction)
                    {
                        resourcesToRemove.Add(resourceObject);
                    }
                }
            }
        }

        foreach (ResourceObject resourceObject in resourcesToRemove)
        {
            RemoveResourceObjectWithoutYield(resourceObject);
        }
    }

    public bool TryCreateCommunityStorage(
        Villager villager,
        Vector2Int dimensions,
        out CommunityStorage storage)
    {
        storage = null;
        if (villager == null
            || dimensions.x <= 0
            || dimensions.y <= 0
            || settings == null
            || settings.gridCellSize <= 0f)
        {
            return false;
        }

        GameOverlord gameOverlord = GameOverlord.Instance;
        if (gameOverlord == null || gameOverlord.RoadTilePrefab == null)
        {
            if (!loggedMissingCommunityStoragePrefab)
            {
                Debug.LogError(
                    "Community storage requires an active GameOverlord with a road tile prefab.",
                    this);
                loggedMissingCommunityStoragePrefab = true;
            }

            return false;
        }

        SpriteRenderer roadTileRenderer =
            gameOverlord.RoadTilePrefab.GetComponentInChildren<SpriteRenderer>();
        if (roadTileRenderer != null)
        {
            communityStorageIconSortingLayerId = roadTileRenderer.sortingLayerID;
            communityStorageIconSortingOrder = roadTileRenderer.sortingOrder + 1;
        }

        if (!TryFindAvailableHousePlot(dimensions, out HousePlotRecord availablePlot))
        {
            return false;
        }

        CommunityStorageRecord storageRecord = new CommunityStorageRecord
        {
            originCell = availablePlot.originCell,
            dimensions = availablePlot.dimensions,
            entranceCell = availablePlot.entranceCell
        };
        Vector3 firstCellPosition = GridCellToWorldPosition(
            storageRecord.originCell,
            settings.gridCellSize);
        Vector3 lastCellPosition = GridCellToWorldPosition(
            storageRecord.originCell + storageRecord.dimensions - Vector2Int.one,
            settings.gridCellSize);
        Vector3 storageCenter = (firstCellPosition + lastCellPosition) * 0.5f;
        storageCenter.z = transform.position.z;
        GameObject storageObject = new GameObject("Community Storage");
        storageObject.transform.SetParent(transform, false);
        storageObject.transform.position = storageCenter;
        storage = storageObject.AddComponent<CommunityStorage>();
        if (!storage.Initialize(
                storageRecord,
                communityStorageSettings.maximumAmountPerStorage))
        {
            Destroy(storageObject);
            storage = null;
            return false;
        }

        BoxCollider2D storageCollider = storageObject.AddComponent<BoxCollider2D>();
        storageCollider.isTrigger = true;
        storageCollider.size = new Vector2(
            dimensions.x * settings.gridCellSize,
            dimensions.y * settings.gridCellSize);

        RemoveBuildableOverResourceObjectsInPlot(availablePlot);
        for (int x = 0; x < dimensions.x; x++)
        {
            for (int y = 0; y < dimensions.y; y++)
            {
                Vector2Int cell = new Vector2Int(
                    storageRecord.originCell.x + x,
                    storageRecord.originCell.y + y);
                communityStorageCells.Add(cell);
            }
        }

        Vector3 bottomLeft = GridCellToWorldPosition(
            storageRecord.originCell,
            settings.gridCellSize);
        bottomLeft.x -= settings.gridCellSize * 0.5f;
        bottomLeft.y -= settings.gridCellSize * 0.5f;
        int tileCountX = Mathf.Max(
            1,
            Mathf.CeilToInt(dimensions.x * settings.gridCellSize / settings.roadTileSpacing));
        int tileCountY = Mathf.Max(
            1,
            Mathf.CeilToInt(dimensions.y * settings.gridCellSize / settings.roadTileSpacing));
        for (int x = 0; x < tileCountX; x++)
        {
            for (int y = 0; y < tileCountY; y++)
            {
                Vector3 tilePosition = bottomLeft + new Vector3(
                    (x + 0.5f) * dimensions.x * settings.gridCellSize / tileCountX,
                    (y + 0.5f) * dimensions.y * settings.gridCellSize / tileCountY,
                    0f);
                tilePosition.z = transform.position.z;
                Instantiate(
                    gameOverlord.RoadTilePrefab,
                    tilePosition,
                    Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)),
                    storageObject.transform);
            }
        }

        communityStorages.Add(storage);
        communityStorageIconInstances.Add(
            storage,
            new Dictionary<ResourceType, List<GameObject>>());
        PathfindingRevision++;
        return true;
    }

    public bool TryGetCommunityStorageAtWorldPosition(
        Vector3 worldPosition,
        out CommunityStorage storage)
    {
        storage = null;
        if (settings == null || settings.gridCellSize <= 0f)
        {
            return false;
        }

        Vector2Int cell = WorldPositionToGridCell(worldPosition, settings.gridCellSize);
        foreach (CommunityStorage candidate in communityStorages)
        {
            if (candidate != null && candidate.ContainsCell(cell))
            {
                storage = candidate;
                return true;
            }
        }

        return false;
    }

    public bool TryGetHouseAtWorldPosition(
        Vector3 worldPosition,
        out GameObject houseObject)
    {
        houseObject = null;
        if (settings == null || settings.gridCellSize <= 0f)
        {
            return false;
        }

        Vector2Int cell = WorldPositionToGridCell(worldPosition, settings.gridCellSize);
        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (TryGetFinishedHouseAtCell(
                    availableHouse.housePlot,
                    availableHouse.houseObject,
                    cell,
                    out houseObject))
            {
                return true;
            }
        }

        foreach (KeyValuePair<Villager, GameObject> residentHouse in completedHouseObjects)
        {
            if (claimedHousePlots.TryGetValue(residentHouse.Key, out HousePlotRecord housePlot)
                && TryGetFinishedHouseAtCell(
                    housePlot,
                    residentHouse.Value,
                    cell,
                    out houseObject))
            {
                return true;
            }
        }

        foreach (KeyValuePair<Villager, AvailableHouseRecord> workplace in claimedWorkplaceHouses)
        {
            if (workplace.Value != null
                && TryGetFinishedHouseAtCell(
                    workplace.Value.housePlot,
                    workplace.Value.houseObject,
                    cell,
                    out houseObject))
            {
                return true;
            }
        }

        return false;
    }

    public int GetCommunityStorageAmount(ResourceType resourceType)
    {
        if (!Enum.IsDefined(typeof(ResourceType), resourceType)
            || !GameData.Instance.IsCommunityStorageResource(resourceType))
        {
            return 0;
        }

        int total = 0;
        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage != null)
            {
                total += storage.GetAmount(resourceType);
            }
        }

        return total;
    }

    public int GetTownStoredResourceAmount(ResourceType resourceType)
    {
        if (!Enum.IsDefined(typeof(ResourceType), resourceType))
        {
            return 0;
        }

        int total = 0;
        HashSet<GameObject> countedHouses = new HashSet<GameObject>();
        foreach (KeyValuePair<Villager, GameObject> residentHouse in completedHouseObjects)
        {
            total += GetHouseStoredResourceAmount(
                residentHouse.Value,
                resourceType,
                countedHouses);
        }

        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (availableHouse != null)
            {
                total += GetHouseStoredResourceAmount(
                    availableHouse.houseObject,
                    resourceType,
                    countedHouses);
            }
        }

        foreach (AvailableHouseRecord workplaceHouse in claimedWorkplaceHouses.Values)
        {
            if (workplaceHouse != null)
            {
                total += GetHouseStoredResourceAmount(
                    workplaceHouse.houseObject,
                    resourceType,
                    countedHouses);
            }
        }

        foreach (GameObject workplaceObject in workplacePlotObjects.Values)
        {
            total += GetHouseStoredResourceAmount(
                workplaceObject,
                resourceType,
                countedHouses);
        }

        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage != null)
            {
                total += storage.GetAmount(resourceType);
            }
        }

        return total;
    }

    public int GetTownStoredItemAmount(VillagerItemType itemType)
    {
        if (!Enum.IsDefined(typeof(VillagerItemType), itemType))
        {
            return 0;
        }

        int total = 0;
        HashSet<GameObject> countedHouses = new HashSet<GameObject>();
        foreach (KeyValuePair<Villager, GameObject> residentHouse in completedHouseObjects)
        {
            total += GetHouseStoredItemAmount(
                residentHouse.Value,
                itemType,
                countedHouses);
        }

        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (availableHouse != null)
            {
                total += GetHouseStoredItemAmount(
                    availableHouse.houseObject,
                    itemType,
                    countedHouses);
            }
        }

        foreach (AvailableHouseRecord workplaceHouse in claimedWorkplaceHouses.Values)
        {
            if (workplaceHouse != null)
            {
                total += GetHouseStoredItemAmount(
                    workplaceHouse.houseObject,
                    itemType,
                    countedHouses);
            }
        }

        foreach (GameObject workplaceObject in workplacePlotObjects.Values)
        {
            total += GetHouseStoredItemAmount(
                workplaceObject,
                itemType,
                countedHouses);
        }

        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage != null)
            {
                total += storage.GetItemAmount(itemType);
            }
        }

        return total;
    }

    public int GetCommunityStorageItemAmount(VillagerItemType itemType)
    {
        if (!Enum.IsDefined(typeof(VillagerItemType), itemType))
        {
            return 0;
        }

        int total = 0;
        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage != null)
            {
                total += storage.GetItemAmount(itemType);
            }
        }

        return total;
    }

    private static int GetHouseStoredItemAmount(
        GameObject houseObject,
        VillagerItemType itemType,
        ISet<GameObject> countedHouses)
    {
        if (houseObject == null || !countedHouses.Add(houseObject))
        {
            return 0;
        }

        HouseWorkplace workplace = houseObject.GetComponent<HouseWorkplace>();
        return workplace != null ? workplace.GetStoredItemAmount(itemType) : 0;
    }

    private static int GetHouseStoredResourceAmount(
        GameObject houseObject,
        ResourceType resourceType,
        ISet<GameObject> countedHouses)
    {
        if (houseObject == null || !countedHouses.Add(houseObject))
        {
            return 0;
        }

        HouseWorkplace workplace = houseObject.GetComponent<HouseWorkplace>();
        return workplace != null ? workplace.GetStoredResourceAmount(resourceType) : 0;
    }

    public int GetCommunityStorageTotalAmount()
    {
        int totalAmount = 0;
        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage != null)
            {
                totalAmount += storage.GetTotalAmount();
            }
        }

        return totalAmount;
    }

    public bool TryWithdrawCommunityStorageAmount(
        ResourceType resourceType,
        int requestedAmount)
    {
        if (requestedAmount <= 0
            || GetCommunityStorageAmount(resourceType) < requestedAmount)
        {
            return false;
        }

        int remainingAmount = requestedAmount;
        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage == null
                || !storage.TryWithdraw(resourceType, remainingAmount, out int withdrawnAmount))
            {
                continue;
            }

            RefreshCommunityStorageIcons(storage, resourceType);
            remainingAmount -= withdrawnAmount;
            if (remainingAmount == 0)
            {
                return true;
            }
        }

        Debug.LogError(
            "Community storage amounts changed while withdrawing " + requestedAmount
            + " " + resourceType + ".");
        return false;
    }

    public bool TryWithdrawTownStoredResourceAmount(
        ResourceType resourceType,
        int requestedAmount)
    {
        if (requestedAmount <= 0
            || !Enum.IsDefined(typeof(ResourceType), resourceType)
            || GetTownStoredResourceAmount(resourceType) < requestedAmount)
        {
            return false;
        }

        int remainingAmount = requestedAmount;
        HashSet<GameObject> countedHouses = new HashSet<GameObject>();
        foreach (KeyValuePair<Villager, GameObject> residentHouse in completedHouseObjects)
        {
            remainingAmount -= WithdrawHouseResource(
                residentHouse.Value,
                resourceType,
                remainingAmount,
                countedHouses);
            if (remainingAmount == 0)
            {
                return true;
            }
        }

        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (availableHouse != null)
            {
                remainingAmount -= WithdrawHouseResource(
                    availableHouse.houseObject,
                    resourceType,
                    remainingAmount,
                    countedHouses);
                if (remainingAmount == 0)
                {
                    return true;
                }
            }
        }

        foreach (AvailableHouseRecord workplaceHouse in claimedWorkplaceHouses.Values)
        {
            if (workplaceHouse != null)
            {
                remainingAmount -= WithdrawHouseResource(
                    workplaceHouse.houseObject,
                    resourceType,
                    remainingAmount,
                    countedHouses);
                if (remainingAmount == 0)
                {
                    return true;
                }
            }
        }

        foreach (GameObject workplaceObject in workplacePlotObjects.Values)
        {
            remainingAmount -= WithdrawHouseResource(
                workplaceObject,
                resourceType,
                remainingAmount,
                countedHouses);
            if (remainingAmount == 0)
            {
                return true;
            }
        }

        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage == null
                || !storage.TryWithdraw(resourceType, remainingAmount, out int withdrawnAmount))
            {
                continue;
            }

            RefreshCommunityStorageIcons(storage, resourceType);
            remainingAmount -= withdrawnAmount;
            if (remainingAmount == 0)
            {
                return true;
            }
        }

        Debug.LogError(
            "Stored resource amounts changed while withdrawing " + requestedAmount
            + " " + resourceType + ".");
        return false;
    }

    private static int WithdrawHouseResource(
        GameObject houseObject,
        ResourceType resourceType,
        int requestedAmount,
        ISet<GameObject> countedHouses)
    {
        if (requestedAmount <= 0
            || houseObject == null
            || !countedHouses.Add(houseObject))
        {
            return 0;
        }

        HouseWorkplace workplace = houseObject.GetComponent<HouseWorkplace>();
        return workplace != null
            && workplace.TryWithdrawStoredResource(
                resourceType,
                requestedAmount,
                out int withdrawnAmount)
            ? withdrawnAmount
            : 0;
    }

    public bool TryDepositCommunityStorage(
        CommunityStorage storage,
        ResourceType resourceType,
        int requestedAmount,
        out int depositedAmount)
    {
        depositedAmount = 0;
        if (storage == null
            || !communityStorages.Contains(storage)
            || requestedAmount <= 0
            || !storage.TryDeposit(resourceType, requestedAmount, out depositedAmount))
        {
            return false;
        }

        RefreshCommunityStorageIcons(storage, resourceType);
        return true;
    }

    public bool TryDepositCommunityStorageItem(
        CommunityStorage storage,
        VillagerItemType itemType,
        int amount)
    {
        return storage != null
            && communityStorages.Contains(storage)
            && storage.TryDepositItem(itemType, amount);
    }

    public bool TryWithdrawCommunityStorageItem(
        CommunityStorage storage,
        VillagerItemType itemType,
        int requestedAmount,
        out int withdrawnAmount)
    {
        withdrawnAmount = 0;
        return storage != null
            && communityStorages.Contains(storage)
            && requestedAmount > 0
            && storage.TryWithdrawItem(itemType, requestedAmount, out withdrawnAmount);
    }

    public bool TryWithdrawCommunityStorage(
        CommunityStorage storage,
        ResourceType resourceType,
        int requestedAmount,
        out int withdrawnAmount)
    {
        withdrawnAmount = 0;
        if (storage == null
            || !communityStorages.Contains(storage)
            || requestedAmount <= 0
            || !storage.TryWithdraw(resourceType, requestedAmount, out withdrawnAmount))
        {
            return false;
        }

        RefreshCommunityStorageIcons(storage, resourceType);
        return true;
    }

    public Bounds GetGridCellBounds(Vector2Int cell)
    {
        float gridCellSize = GridCellSize;
        Vector3 center = GridCellToWorldPosition(cell, gridCellSize);
        center.z = MapCenter.z;
        return new Bounds(center, new Vector3(gridCellSize, gridCellSize, 0f));
    }

    public bool IsCellOccupiedByHouse(Vector2Int cell)
    {
        return IsOccupiedByStartedHouse(cell);
    }

    public bool IsCellAvailableForMovement(Vector2Int cell)
    {
        return settings != null
            && settings.gridCellSize > 0f
            && IsCellInsideMap(cell)
            && !IsCellBlocked(cell);
    }

    public bool IsPositionAvailableForMovement(Vector3 position)
    {
        return settings != null
            && settings.gridCellSize > 0f
            && IsCellAvailableForMovement(
                WorldPositionToGridCell(position, settings.gridCellSize));
    }

    public bool IsCellOccupiedByMapObject(Vector2Int cell)
    {
        return IsCellWaterBlocked(cell)
            || IsResourceCellOccupied(cell)
            || IsEnvironmentCellOccupied(cell);
    }

    public bool IsCellAvailableForPlayerDrop(
        Vector3 worldPosition,
        Villager carriedVillager,
        DroppedLoot carriedLoot)
    {
        if (settings == null || settings.gridCellSize <= 0f)
        {
            return false;
        }

        Vector2Int cell = WorldPositionToGridCell(worldPosition, settings.gridCellSize);
        if (IsCellOccupiedForResourceSpawn(cell, true, carriedVillager))
        {
            return false;
        }

        foreach (DroppedLoot candidate in droppedLoot)
        {
            if (candidate != null
                && candidate != carriedLoot
                && candidate.IsAvailable
                && WorldPositionToGridCell(
                    candidate.transform.position,
                    settings.gridCellSize) == cell)
            {
                return false;
            }
        }

        return true;
    }

    public bool TryGetNearestAvailableCellPosition(
        Vector2Int originCell,
        bool excludeOriginCell,
        bool chooseRandomNearestCell,
        out Vector3 position)
    {
        position = Vector3.zero;
        if (settings == null || settings.gridCellSize <= 0f || mapSize.x <= 0f || mapSize.y <= 0f)
        {
            return false;
        }

        Vector2 mapMinimum = (Vector2)MapCenter - mapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)MapCenter + mapSize * 0.5f;
        int minimumCellX = Mathf.FloorToInt(mapMinimum.x / settings.gridCellSize);
        int minimumCellY = Mathf.FloorToInt(mapMinimum.y / settings.gridCellSize);
        int maximumCellX = Mathf.CeilToInt(mapMaximum.x / settings.gridCellSize) - 1;
        int maximumCellY = Mathf.CeilToInt(mapMaximum.y / settings.gridCellSize) - 1;
        int nearestDistanceSquared = int.MaxValue;
        List<Vector2Int> nearestCells = new List<Vector2Int>();
        HashSet<Vector2Int> occupiedActorCells = GetOccupiedActorCells();

        for (int x = minimumCellX; x <= maximumCellX; x++)
        {
            for (int y = minimumCellY; y <= maximumCellY; y++)
            {
                Vector2Int candidate = new Vector2Int(x, y);
                if ((excludeOriginCell && candidate == originCell)
                    || !IsCellInsideMap(candidate)
                    || IsCellOccupiedForResourceSpawn(candidate, false)
                    || occupiedActorCells.Contains(candidate))
                {
                    continue;
                }

                int deltaX = candidate.x - originCell.x;
                int deltaY = candidate.y - originCell.y;
                int distanceSquared = deltaX * deltaX + deltaY * deltaY;
                if (distanceSquared < nearestDistanceSquared)
                {
                    nearestDistanceSquared = distanceSquared;
                    nearestCells.Clear();
                    nearestCells.Add(candidate);
                }
                else if (distanceSquared == nearestDistanceSquared)
                {
                    nearestCells.Add(candidate);
                }
            }
        }

        if (nearestCells.Count == 0)
        {
            return false;
        }

        int selectedIndex = chooseRandomNearestCell
            ? UnityEngine.Random.Range(0, nearestCells.Count)
            : 0;
        position = GridCellToWorldPosition(nearestCells[selectedIndex], settings.gridCellSize);
        position.z = MapCenter.z;
        return true;
    }

    public bool TryGetNearestAvailableCellPosition(
        Vector3 originPosition,
        bool excludeOriginCell,
        bool chooseRandomNearestCell,
        out Vector3 position)
    {
        position = Vector3.zero;
        if (settings == null || settings.gridCellSize <= 0f)
        {
            return false;
        }

        Vector2Int originCell = WorldPositionToGridCell(
            originPosition,
            settings.gridCellSize);
        return TryGetNearestAvailableCellPosition(
            originCell,
            excludeOriginCell,
            chooseRandomNearestCell,
            out position);
    }

    public bool TryGetRandomAvailableMapCellPosition(out Vector3 position)
    {
        position = Vector3.zero;
        if (settings == null || settings.gridCellSize <= 0f || mapSize.x <= 0f || mapSize.y <= 0f)
        {
            return false;
        }

        Vector2 mapMinimum = (Vector2)MapCenter - mapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)MapCenter + mapSize * 0.5f;
        int minimumCellX = Mathf.FloorToInt(mapMinimum.x / settings.gridCellSize);
        int minimumCellY = Mathf.FloorToInt(mapMinimum.y / settings.gridCellSize);
        int maximumCellX = Mathf.CeilToInt(mapMaximum.x / settings.gridCellSize) - 1;
        int maximumCellY = Mathf.CeilToInt(mapMaximum.y / settings.gridCellSize) - 1;
        if (maximumCellX < minimumCellX || maximumCellY < minimumCellY)
        {
            return false;
        }

        const int randomAttempts = 64;
        for (int attempt = 0; attempt < randomAttempts; attempt++)
        {
            Vector2Int candidate = new Vector2Int(
                UnityEngine.Random.Range(minimumCellX, maximumCellX + 1),
                UnityEngine.Random.Range(minimumCellY, maximumCellY + 1));
            if (!IsCellInsideMap(candidate)
                || IsCellOccupiedForResourceSpawn(candidate))
            {
                continue;
            }

            position = GridCellToWorldPosition(candidate, settings.gridCellSize);
            position.z = MapCenter.z;
            return true;
        }

        HashSet<Vector2Int> occupiedActorCells = GetOccupiedActorCells();
        int availableCellCount = 0;
        Vector2Int selectedCell = Vector2Int.zero;
        for (int x = minimumCellX; x <= maximumCellX; x++)
        {
            for (int y = minimumCellY; y <= maximumCellY; y++)
            {
                Vector2Int candidate = new Vector2Int(x, y);
                if (!IsCellInsideMap(candidate)
                    || IsCellOccupiedForResourceSpawn(candidate, false)
                    || occupiedActorCells.Contains(candidate))
                {
                    continue;
                }

                availableCellCount++;
                if (UnityEngine.Random.Range(0, availableCellCount) == 0)
                {
                    selectedCell = candidate;
                }
            }
        }

        if (availableCellCount == 0)
        {
            return false;
        }

        position = GridCellToWorldPosition(selectedCell, settings.gridCellSize);
        position.z = MapCenter.z;
        return true;
    }

    public bool TryGetRandomAttackSpawnPosition(
        Vector3 destination,
        int edgePositionAttempts,
        out Vector3 position)
    {
        position = Vector3.zero;
        if (settings == null
            || settings.gridCellSize <= 0f
            || mapSize.x <= 0f
            || mapSize.y <= 0f
            || edgePositionAttempts <= 0)
        {
            return false;
        }

        Vector2 mapMinimum = (Vector2)MapCenter - mapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)MapCenter + mapSize * 0.5f;
        int minimumCellX = Mathf.FloorToInt(mapMinimum.x / settings.gridCellSize);
        int minimumCellY = Mathf.FloorToInt(mapMinimum.y / settings.gridCellSize);
        int maximumCellX = Mathf.CeilToInt(mapMaximum.x / settings.gridCellSize) - 1;
        int maximumCellY = Mathf.CeilToInt(mapMaximum.y / settings.gridCellSize) - 1;
        if (maximumCellX < minimumCellX || maximumCellY < minimumCellY)
        {
            return false;
        }

        List<Vector2Int> edgeCells = new List<Vector2Int>();
        for (int x = minimumCellX; x <= maximumCellX; x++)
        {
            edgeCells.Add(new Vector2Int(x, minimumCellY));
            if (maximumCellY != minimumCellY)
            {
                edgeCells.Add(new Vector2Int(x, maximumCellY));
            }
        }

        for (int y = minimumCellY + 1; y < maximumCellY; y++)
        {
            edgeCells.Add(new Vector2Int(minimumCellX, y));
            if (maximumCellX != minimumCellX)
            {
                edgeCells.Add(new Vector2Int(maximumCellX, y));
            }
        }

        if (edgeCells.Count == 0)
        {
            return false;
        }

        HashSet<Vector2Int> occupiedActorCells = GetOccupiedActorCells();
        Vector2Int centerCell = WorldPositionToGridCell(MapCenter, settings.gridCellSize);
        int attemptCount = Mathf.Min(edgePositionAttempts, edgeCells.Count);
        int pathChecks = 0;
        for (int attempt = 0; attempt < attemptCount; attempt++)
        {
            int edgeIndex = UnityEngine.Random.Range(0, edgeCells.Count);
            Vector2Int edgeCell = edgeCells[edgeIndex];
            edgeCells.RemoveAt(edgeIndex);
            Vector2Int inwardStep = new Vector2Int(
                Math.Sign(centerCell.x - edgeCell.x),
                Math.Sign(centerCell.y - edgeCell.y));
            if (inwardStep == Vector2Int.zero)
            {
                inwardStep = new Vector2Int(0, 1);
            }

            Vector2Int candidate = edgeCell;
            while (candidate.x >= minimumCellX
                && candidate.x <= maximumCellX
                && candidate.y >= minimumCellY
                && candidate.y <= maximumCellY)
            {
                if (TryGetAttackSpawnPosition(
                        candidate,
                        destination,
                        occupiedActorCells,
                        ref pathChecks,
                        out position))
                {
                    return true;
                }

                if (pathChecks >= settings.targetPathSearchCandidateLimit)
                {
                    return false;
                }

                candidate += inwardStep;
            }
        }

        return false;
    }

    private bool TryGetAttackSpawnPosition(
        Vector2Int cell,
        Vector3 destination,
        HashSet<Vector2Int> occupiedActorCells,
        ref int pathChecks,
        out Vector3 position)
    {
        position = Vector3.zero;
        if (!IsCellInsideMap(cell)
            || !IsCellAvailableForMovement(cell)
            || IsCellOccupiedForResourceSpawn(cell, false)
            || occupiedActorCells.Contains(cell))
        {
            return false;
        }

        if (pathChecks >= settings.targetPathSearchCandidateLimit)
        {
            return false;
        }

        pathChecks++;
        Vector3 candidatePosition = GridCellToWorldPosition(cell, settings.gridCellSize);
        candidatePosition.z = MapCenter.z;
        if (!TryFindPath(
                candidatePosition,
                destination,
                0f,
                out List<Vector3> _,
                false))
        {
            return false;
        }

        position = candidatePosition;
        return true;
    }

    private HashSet<Vector2Int> GetOccupiedActorCells()
    {
        HashSet<Vector2Int> occupiedActorCells = new HashSet<Vector2Int>();
        if (settings == null || settings.gridCellSize <= 0f)
        {
            return occupiedActorCells;
        }

        Player player = Player.Instance;
        if (player != null)
        {
            foreach (VillagerRecord record in player.Villagers)
            {
                Villager villager = record != null ? record.Villager : null;
                if (villager != null && villager.gameObject.activeInHierarchy)
                {
                    occupiedActorCells.Add(
                        WorldPositionToGridCell(villager.transform.position, settings.gridCellSize));
                }
            }
        }

        MonsterManager monsterManager = MonsterManager.Instance;
        if (monsterManager != null)
        {
            foreach (Monster monster in monsterManager.Monsters)
            {
                if (monster != null && monster.gameObject.activeInHierarchy)
                {
                    occupiedActorCells.Add(
                        WorldPositionToGridCell(monster.transform.position, settings.gridCellSize));
                }
            }
        }

        return occupiedActorCells;
    }

    public bool TryFindPath(
        Vector3 startPosition,
        Vector3 destination,
        float arrivalDistance,
        out List<Vector3> waypoints,
        bool prioritizeRoads = false)
    {
        waypoints = null;
        if (!IsExecutingPathfindingRequest)
        {
            Debug.LogError(
                "Pathfinding must run within a MapManager pathfinding request.",
                this);
            return false;
        }

        if (settings == null || settings.gridCellSize <= 0f || arrivalDistance < 0f)
        {
            return false;
        }

        Vector2Int startCell = WorldPositionToGridCell(startPosition, settings.gridCellSize);
        Vector2Int destinationCell = WorldPositionToGridCell(destination, settings.gridCellSize);
        if (!IsCellBlocked(destinationCell))
        {
            if (!TryFindCellPath(
                    startCell,
                    destinationCell,
                    prioritizeRoads,
                    out List<Vector2Int> cellPath))
            {
                return false;
            }

            waypoints = CreateWorldPath(cellPath, destination);
            return true;
        }

        return TryFindApproachPath(
            startCell,
            destinationCell,
            destination,
            arrivalDistance,
            prioritizeRoads,
            out waypoints);
    }

    public bool TryFindPath(
        Vector3 startPosition,
        Vector3 destination,
        float arrivalDistance,
        out PathResult path,
        bool prioritizeRoads = false)
    {
        path = null;
        if (!TryFindPath(
                startPosition,
                destination,
                arrivalDistance,
                out List<Vector3> waypoints,
                prioritizeRoads)
            || waypoints == null)
        {
            return false;
        }

        path = new PathResult(
            startPosition,
            destination,
            arrivalDistance,
            prioritizeRoads,
            PathfindingRevision,
            GetPathLength(startPosition, waypoints),
            waypoints);
        return true;
    }

    private static float GetPathLength(Vector3 startPosition, List<Vector3> waypoints)
    {
        float pathLength = 0f;
        Vector2 previousPosition = startPosition;
        foreach (Vector3 waypoint in waypoints)
        {
            Vector2 waypointPosition = waypoint;
            pathLength += Vector2.Distance(previousPosition, waypointPosition);
            previousPosition = waypointPosition;
        }

        return pathLength;
    }

    private bool IsPathWithinTargetDetourRatio(PathResult path)
    {
        return path != null
            && GetTargetPathDetourRatio(path) <= settings.targetPathDetourRatio;
    }

    private float GetTargetPathDetourRatio(PathResult path)
    {
        float straightLineDistance = Vector2.Distance(path.StartPosition, path.Destination);
        if (straightLineDistance <= Mathf.Epsilon)
        {
            return path.Length <= Mathf.Epsilon ? 1f : float.PositiveInfinity;
        }

        return path.Length / straightLineDistance;
    }

    private bool TryFindApproachPath(
        Vector2Int startCell,
        Vector2Int blockedCell,
        Vector3 destination,
        float arrivalDistance,
        bool prioritizeRoads,
        out List<Vector3> waypoints)
    {
        waypoints = null;
        float gridCellSize = settings.gridCellSize;
        float minimumX = blockedCell.x * gridCellSize;
        float minimumY = blockedCell.y * gridCellSize;
        float maximumX = minimumX + gridCellSize;
        float maximumY = minimumY + gridCellSize;
        float inset = Mathf.Min(0.02f, gridCellSize * 0.01f);
        Vector2Int[] directions =
        {
            Vector2Int.left,
            Vector2Int.right,
            Vector2Int.down,
            Vector2Int.up
        };
        List<Vector2Int> bestCellPath = null;
        Vector3 bestApproachPoint = Vector3.zero;
        float bestPathLength = float.PositiveInfinity;
        int checkedApproachCount = 0;

        foreach (Vector2Int direction in directions)
        {
            Vector2Int approachCell = blockedCell + direction;
            if (!IsCellInsideMap(approachCell)
                || IsCellBlocked(approachCell))
            {
                continue;
            }

            checkedApproachCount++;
            if (checkedApproachCount > settings.targetPathSearchCandidateLimit)
            {
                break;
            }

            Vector3 approachPoint = GridCellToWorldPosition(approachCell, gridCellSize);
            if (direction == Vector2Int.left)
            {
                approachPoint.x = minimumX - inset;
                approachPoint.y = Mathf.Clamp(destination.y, minimumY + inset, maximumY - inset);
            }
            else if (direction == Vector2Int.right)
            {
                approachPoint.x = maximumX + inset;
                approachPoint.y = Mathf.Clamp(destination.y, minimumY + inset, maximumY - inset);
            }
            else if (direction == Vector2Int.down)
            {
                approachPoint.y = minimumY - inset;
                approachPoint.x = Mathf.Clamp(destination.x, minimumX + inset, maximumX - inset);
            }
            else
            {
                approachPoint.y = maximumY + inset;
                approachPoint.x = Mathf.Clamp(destination.x, minimumX + inset, maximumX - inset);
            }

            if (Vector2.Distance(approachPoint, destination) > arrivalDistance
                || !TryFindCellPath(
                    startCell,
                    approachCell,
                    prioritizeRoads,
                    out List<Vector2Int> candidatePath))
            {
                continue;
            }

            float candidateLength = GetPathCost(candidatePath, prioritizeRoads) * gridCellSize
                + Vector2.Distance(GridCellToWorldPosition(approachCell, gridCellSize), approachPoint);
            if (candidateLength >= bestPathLength)
            {
                continue;
            }

            bestPathLength = candidateLength;
            bestCellPath = candidatePath;
            bestApproachPoint = approachPoint;
        }

        if (bestCellPath == null)
        {
            return false;
        }

        waypoints = CreateWorldPath(bestCellPath, bestApproachPoint);
        return true;
    }

    private bool TryFindCellPath(
        Vector2Int startCell,
        Vector2Int goalCell,
        bool prioritizeRoads,
        out List<Vector2Int> path)
    {
        path = null;
        if (!IsCellInsideMap(startCell)
            || !IsCellInsideMap(goalCell)
            || IsCellBlocked(goalCell))
        {
            return false;
        }

        if (!IsCellBlocked(startCell)
            && pathComponentIds != null
            && pathComponentRevision == PathfindingRevision)
        {
            int startComponent = GetPathComponentId(startCell);
            int goalComponent = GetPathComponentId(goalCell);
            if (startComponent == 0
                || goalComponent == 0
                || startComponent != goalComponent)
            {
                return false;
            }
        }

        PathfindingMinHeap openCells = new PathfindingMinHeap();
        openCells.Enqueue(new PathfindingNode
        {
            cell = startCell,
            movementCost = 0f,
            estimatedTotalCost = GetHeuristicCost(startCell, goalCell, prioritizeRoads)
        });
        HashSet<Vector2Int> closedCells = new HashSet<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> previousCells = new Dictionary<Vector2Int, Vector2Int>();
        Dictionary<Vector2Int, float> movementCosts = new Dictionary<Vector2Int, float>
        {
            { startCell, 0 }
        };

        while (openCells.Count > 0)
        {
            PathfindingNode currentNode = openCells.Dequeue();
            Vector2Int currentCell = currentNode.cell;
            if (closedCells.Contains(currentCell)
                || !movementCosts.TryGetValue(currentCell, out float currentMovementCost)
                || currentNode.movementCost > currentMovementCost)
            {
                continue;
            }

            if (currentCell == goalCell)
            {
                path = ReconstructCellPath(previousCells, startCell, goalCell);
                return path != null;
            }

            closedCells.Add(currentCell);
            foreach (Vector2Int direction in PathfindingDirections)
            {
                Vector2Int neighbor = currentCell + direction;
                bool isDiagonal = direction.x != 0 && direction.y != 0;
                if (closedCells.Contains(neighbor)
                    || !IsCellInsideMap(neighbor)
                    || (neighbor != startCell
                        && IsCellBlocked(neighbor)))
                {
                    continue;
                }

                if (isDiagonal
                    && (IsCellBlocked(currentCell + new Vector2Int(direction.x, 0))
                        || IsCellBlocked(currentCell + new Vector2Int(0, direction.y))))
                {
                    continue;
                }

                float candidateCost = currentMovementCost
                    + GetCellTraversalCost(neighbor, prioritizeRoads, isDiagonal);
                if (movementCosts.TryGetValue(neighbor, out float knownCost)
                    && candidateCost >= knownCost)
                {
                    continue;
                }

                previousCells[neighbor] = currentCell;
                movementCosts[neighbor] = candidateCost;
                openCells.Enqueue(new PathfindingNode
                {
                    cell = neighbor,
                    movementCost = candidateCost,
                    estimatedTotalCost = candidateCost
                        + GetHeuristicCost(neighbor, goalCell, prioritizeRoads)
                });
            }
        }

        return false;
    }

    private void UpdatePathComponentCacheBuild()
    {
        if (pathComponentRevision == PathfindingRevision)
        {
            isPathComponentCacheBuilding = false;
            return;
        }

        if (settings == null || settings.gridCellSize <= 0f)
        {
            return;
        }

        if (!isPathComponentCacheBuilding
            || pathComponentBuildRevision != PathfindingRevision)
        {
            if (!BeginPathComponentCacheBuild())
            {
                return;
            }
        }

        int workRemaining = PathComponentCacheWorkBudgetPerFrame;
        int cellCount = pathComponentIds.Length;
        int cellsToClear = Mathf.Min(workRemaining, cellCount - pathComponentBuildClearIndex);
        if (cellsToClear > 0)
        {
            System.Array.Clear(pathComponentIds, pathComponentBuildClearIndex, cellsToClear);
            pathComponentBuildClearIndex += cellsToClear;
            workRemaining -= cellsToClear;
        }

        while (workRemaining > 0
            && pathComponentBuildClearIndex >= cellCount
            && (pathComponentBuildQueueHead < pathComponentBuildQueueTail
                || pathComponentBuildScanIndex < cellCount))
        {
            if (pathComponentBuildQueueHead < pathComponentBuildQueueTail)
            {
                ProcessPathComponentBuildCell();
                workRemaining--;
                continue;
            }

            int startIndex = pathComponentBuildScanIndex++;
            workRemaining--;
            if (pathComponentIds[startIndex] != 0)
            {
                continue;
            }

            int startX = startIndex % pathComponentBuildWidth;
            int startY = startIndex / pathComponentBuildWidth;
            Vector2Int startCell = new Vector2Int(
                pathComponentBuildMinimumCellX + startX,
                pathComponentBuildMinimumCellY + startY);
            if (IsCellBlocked(startCell))
            {
                continue;
            }

            pathComponentBuildComponentId++;
            pathComponentIds[startIndex] = pathComponentBuildComponentId;
            pathComponentBuildQueueHead = 0;
            pathComponentBuildQueueTail = 0;
            pathComponentBuildQueue[pathComponentBuildQueueTail++] = startIndex;
        }

        if (pathComponentBuildClearIndex >= cellCount
            && pathComponentBuildScanIndex >= cellCount
            && pathComponentBuildQueueHead >= pathComponentBuildQueueTail)
        {
            pathComponentRevision = pathComponentBuildRevision;
            pathComponentMinimumCellX = pathComponentBuildMinimumCellX;
            pathComponentMinimumCellY = pathComponentBuildMinimumCellY;
            pathComponentWidth = pathComponentBuildWidth;
            pathComponentHeight = pathComponentBuildHeight;
            isPathComponentCacheBuilding = false;
        }
    }

    private bool BeginPathComponentCacheBuild()
    {
        Vector2 mapMinimum = (Vector2)transform.position - mapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)transform.position + mapSize * 0.5f;
        int minimumCellX = Mathf.CeilToInt(mapMinimum.x / settings.gridCellSize);
        int minimumCellY = Mathf.CeilToInt(mapMinimum.y / settings.gridCellSize);
        int maximumCellX = Mathf.FloorToInt(mapMaximum.x / settings.gridCellSize) - 1;
        int maximumCellY = Mathf.FloorToInt(mapMaximum.y / settings.gridCellSize) - 1;
        int width = maximumCellX - minimumCellX + 1;
        int height = maximumCellY - minimumCellY + 1;
        long cellCount = (long)width * height;
        if (width <= 0 || height <= 0 || cellCount <= 0 || cellCount > int.MaxValue)
        {
            return false;
        }

        int requiredCellCount = (int)cellCount;
        if (pathComponentIds == null || pathComponentIds.Length != requiredCellCount)
        {
            pathComponentIds = new int[requiredCellCount];
        }

        if (pathComponentBuildQueue == null
            || pathComponentBuildQueue.Length != requiredCellCount)
        {
            pathComponentBuildQueue = new int[requiredCellCount];
        }

        pathComponentRevision = -1;
        pathComponentBuildRevision = PathfindingRevision;
        pathComponentBuildMinimumCellX = minimumCellX;
        pathComponentBuildMinimumCellY = minimumCellY;
        pathComponentBuildWidth = width;
        pathComponentBuildHeight = height;
        pathComponentBuildClearIndex = 0;
        pathComponentBuildScanIndex = 0;
        pathComponentBuildQueueHead = 0;
        pathComponentBuildQueueTail = 0;
        pathComponentBuildComponentId = 0;
        isPathComponentCacheBuilding = true;
        return true;
    }

    private void ProcessPathComponentBuildCell()
    {
        int currentIndex = pathComponentBuildQueue[pathComponentBuildQueueHead++];
        int currentX = currentIndex % pathComponentBuildWidth;
        int currentY = currentIndex / pathComponentBuildWidth;
        Vector2Int currentCell = new Vector2Int(
            pathComponentBuildMinimumCellX + currentX,
            pathComponentBuildMinimumCellY + currentY);
        foreach (Vector2Int direction in PathfindingDirections)
        {
            int neighborX = currentX + direction.x;
            int neighborY = currentY + direction.y;
            if (neighborX < 0 || neighborX >= pathComponentBuildWidth
                || neighborY < 0 || neighborY >= pathComponentBuildHeight)
            {
                continue;
            }

            int neighborIndex = neighborY * pathComponentBuildWidth + neighborX;
            if (pathComponentIds[neighborIndex] != 0)
            {
                continue;
            }

            Vector2Int neighborCell = new Vector2Int(
                pathComponentBuildMinimumCellX + neighborX,
                pathComponentBuildMinimumCellY + neighborY);
            if (IsCellBlocked(neighborCell))
            {
                continue;
            }

            bool isDiagonal = direction.x != 0 && direction.y != 0;
            if (isDiagonal
                && (IsCellBlocked(currentCell + new Vector2Int(direction.x, 0))
                    || IsCellBlocked(currentCell + new Vector2Int(0, direction.y))))
            {
                continue;
            }

            pathComponentIds[neighborIndex] = pathComponentBuildComponentId;
            pathComponentBuildQueue[pathComponentBuildQueueTail++] = neighborIndex;
        }
    }

    private int GetPathComponentId(Vector2Int cell)
    {
        int x = cell.x - pathComponentMinimumCellX;
        int y = cell.y - pathComponentMinimumCellY;
        if (x < 0 || x >= pathComponentWidth || y < 0 || y >= pathComponentHeight)
        {
            return 0;
        }

        return pathComponentIds[y * pathComponentWidth + x];
    }

    private float GetPathCost(IReadOnlyList<Vector2Int> path, bool prioritizeRoads)
    {
        float totalCost = 0f;
        for (int index = 1; index < path.Count; index++)
        {
            Vector2Int delta = path[index] - path[index - 1];
            totalCost += GetCellTraversalCost(
                path[index],
                prioritizeRoads,
                delta.x != 0 && delta.y != 0);
        }

        return totalCost;
    }

    private float GetCellTraversalCost(
        Vector2Int cell,
        bool prioritizeRoads,
        bool isDiagonal = false)
    {
        float stepLength = isDiagonal ? Mathf.Sqrt(2f) : 1f;
        Vector3 cellCenter = GridCellToWorldPosition(cell, settings.gridCellSize);
        bool receivesRoadPriority = prioritizeRoads
            && IsWithinRoadMovementRange(cellCenter);
        return stepLength
            * (receivesRoadPriority ? 1f / settings.roadMovementSpeedMultiplier : 1f);
    }

    private float GetHeuristicCost(Vector2Int currentCell, Vector2Int goalCell, bool prioritizeRoads)
    {
        float minimumStepCost = prioritizeRoads
            ? 1f / settings.roadMovementSpeedMultiplier
            : 1f;
        int deltaX = Mathf.Abs(currentCell.x - goalCell.x);
        int deltaY = Mathf.Abs(currentCell.y - goalCell.y);
        int diagonalSteps = Mathf.Min(deltaX, deltaY);
        int straightSteps = Mathf.Max(deltaX, deltaY) - diagonalSteps;
        return (diagonalSteps * Mathf.Sqrt(2f) + straightSteps) * minimumStepCost;
    }

    private static List<Vector2Int> ReconstructCellPath(
        Dictionary<Vector2Int, Vector2Int> previousCells,
        Vector2Int startCell,
        Vector2Int goalCell)
    {
        List<Vector2Int> path = new List<Vector2Int> { goalCell };
        Vector2Int currentCell = goalCell;
        while (currentCell != startCell)
        {
            if (path.Count > previousCells.Count
                || !previousCells.TryGetValue(currentCell, out Vector2Int previousCell)
                || previousCell == currentCell)
            {
                return null;
            }

            currentCell = previousCell;
            path.Add(currentCell);
        }

        path.Reverse();
        return path;
    }

    private List<Vector3> CreateWorldPath(IReadOnlyList<Vector2Int> cellPath, Vector3 destination)
    {
        List<Vector3> waypoints = new List<Vector3>();
        for (int index = 1; index < cellPath.Count; index++)
        {
            Vector3 waypoint = GridCellToWorldPosition(cellPath[index], settings.gridCellSize);
            waypoint.z = destination.z;
            waypoints.Add(waypoint);
        }

        if (waypoints.Count == 0
            || (waypoints[waypoints.Count - 1] - destination).sqrMagnitude > Mathf.Epsilon)
        {
            waypoints.Add(destination);
        }

        return waypoints;
    }

    private bool IsCellBlocked(Vector2Int cell)
    {
        return IsCellOccupiedByMapObject(cell)
            || communityStorageCells.Contains(cell)
            || IsOccupiedByStartedHouse(cell);
    }

    private bool IsCellWaterBlocked(Vector2Int cell)
    {
        return waterCells.Contains(cell) && !fordWalkableCells.Contains(cell);
    }

    private bool IsResourceCellOccupied(Vector2Int cell)
    {
        return resourceObjectsByCell.TryGetValue(
                cell,
                out HashSet<ResourceObject> resources)
            && resources.Count > 0;
    }

    private bool IsEnvironmentCellOccupied(Vector2Int cell)
    {
        return environmentObjectsByCell.TryGetValue(
                cell,
                out HashSet<EnvironmentObject> environmentObjects)
            && environmentObjects.Count > 0;
    }

    private void RefreshCommunityStorageIcons(
        CommunityStorage storage,
        ResourceType resourceType)
    {
        if (storage == null
            || !communityStorageIconInstances.TryGetValue(
                storage,
                out Dictionary<ResourceType, List<GameObject>> iconsByType))
        {
            return;
        }

        if (!iconsByType.TryGetValue(resourceType, out List<GameObject> instances))
        {
            instances = new List<GameObject>();
            iconsByType.Add(resourceType, instances);
        }

        for (int index = instances.Count - 1; index >= 0; index--)
        {
            if (instances[index] == null)
            {
                instances.RemoveAt(index);
            }
        }

        int resourceAmount = storage.GetAmount(resourceType);
        int iconCount = resourceAmount > 0
            ? 1 + resourceAmount / communityStorageSettings.unitsPerAdditionalIcon
            : 0;
        while (instances.Count > iconCount)
        {
            int lastIndex = instances.Count - 1;
            Destroy(instances[lastIndex]);
            instances.RemoveAt(lastIndex);
        }

        if (instances.Count >= iconCount)
        {
            return;
        }

        UIManager uiManager = UIManager.Instance;
        if (uiManager == null)
        {
            if (!loggedMissingCommunityStorageIconManager)
            {
                Debug.LogError(
                    "Community storage contains resources, but UIManager is unavailable to provide resource icons.",
                    this);
                loggedMissingCommunityStorageIconManager = true;
            }

            return;
        }

        Sprite iconSprite = uiManager.GetResourceIcon(resourceType);
        if (iconSprite == null)
        {
            Debug.LogError(
                "No resource icon is configured for community storage resource " + resourceType + ".",
                this);
            return;
        }

        float iconWidth = settings.gridCellSize * 0.35f
            * GameData.Instance.uiSettings.uiIconScaleOnWorld;
        float spriteWidth = iconSprite.bounds.size.x;
        float iconScale = spriteWidth > 0f ? iconWidth / spriteWidth : 1f;
        float iconRadius = iconWidth * 0.5f;
        Vector3 bottomLeft = GridCellToWorldPosition(
            storage.OriginCell,
            settings.gridCellSize);
        bottomLeft.x -= settings.gridCellSize * 0.5f;
        bottomLeft.y -= settings.gridCellSize * 0.5f;
        float width = storage.Dimensions.x * settings.gridCellSize;
        float height = storage.Dimensions.y * settings.gridCellSize;
        List<Vector2> occupiedPositions = new List<Vector2>();
        foreach (KeyValuePair<ResourceType, List<GameObject>> entry in iconsByType)
        {
            foreach (GameObject existingIcon in entry.Value)
            {
                if (existingIcon != null)
                {
                    occupiedPositions.Add(existingIcon.transform.position);
                }
            }
        }

        for (int index = instances.Count; index < iconCount; index++)
        {
            Vector2 position = Vector2.zero;
            bool foundPosition = false;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                position = new Vector2(
                    UnityEngine.Random.Range(
                        bottomLeft.x + iconRadius,
                        bottomLeft.x + width - iconRadius),
                    UnityEngine.Random.Range(
                        bottomLeft.y + iconRadius,
                        bottomLeft.y + height - iconRadius));
                bool overlaps = false;
                foreach (Vector2 occupiedPosition in occupiedPositions)
                {
                    if ((position - occupiedPosition).sqrMagnitude < iconWidth * iconWidth)
                    {
                        overlaps = true;
                        break;
                    }
                }

                if (!overlaps)
                {
                    foundPosition = true;
                    break;
                }
            }

            if (!foundPosition)
            {
                position = new Vector2(
                    UnityEngine.Random.Range(bottomLeft.x + iconRadius, bottomLeft.x + width - iconRadius),
                    UnityEngine.Random.Range(bottomLeft.y + iconRadius, bottomLeft.y + height - iconRadius));
            }

            GameObject iconObject = new GameObject("Community Storage " + resourceType + " Icon");
            iconObject.transform.SetParent(storage.transform, true);
            iconObject.transform.position = new Vector3(
                position.x,
                position.y,
                storage.transform.position.z);
            iconObject.transform.localScale = Vector3.one * iconScale;
            SpriteRenderer spriteRenderer = iconObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = iconSprite;
            spriteRenderer.sortingLayerID = communityStorageIconSortingLayerId;
            spriteRenderer.sortingOrder = communityStorageIconSortingOrder;
            instances.Add(iconObject);
            occupiedPositions.Add(position);
        }
    }

    public void NotifyHouseConstructionStarted(Villager villager)
    {
        if (villager != null
            && claimedHousePlots.TryGetValue(villager, out HousePlotRecord housePlot)
            && housePlot != null)
        {
            RemoveBuildableOverResourceObjectsInPlot(housePlot);
            PathfindingRevision++;
        }
    }

    private void RemoveBuildableOverResourceObjectsInPlot(HousePlotRecord housePlot)
    {
        HashSet<ResourceObject> resourcesToRemove = new HashSet<ResourceObject>();
        for (int x = 0; x < housePlot.dimensions.x; x++)
        {
            for (int y = 0; y < housePlot.dimensions.y; y++)
            {
                Vector2Int cell = new Vector2Int(
                    housePlot.originCell.x + x,
                    housePlot.originCell.y + y);
                if (resourceObjectsByCell.TryGetValue(
                        cell,
                        out HashSet<ResourceObject> cellResources))
                {
                    foreach (ResourceObject resourceObject in cellResources)
                    {
                        if (resourceObject != null && resourceObject.CanBeRemovedByConstruction)
                        {
                            resourcesToRemove.Add(resourceObject);
                        }
                    }
                }
            }
        }

        foreach (ResourceObject resourceObject in resourcesToRemove)
        {
            RemoveResourceObjectWithoutYield(resourceObject);
        }
    }

    private void RemoveResourceObjectWithoutYield(ResourceObject resourceObject)
    {
        if (resourceObject == null
            || !resourceObject.HasGridCell
            || !registeredResourceObjects.Contains(resourceObject))
        {
            return;
        }

        resourceReservations.Remove(resourceObject);
        foreach (Vector2Int cell in resourceObject.OccupiedGridCells)
        {
            RemoveResourceObjectFromCell(cell, resourceObject);
        }

        registeredResourceObjects.Remove(resourceObject);
        OutcropInstance outcrop = resourceObject.OutcropOwner;
        if (outcrop != null && outcrop.RemoveResourceObject(resourceObject))
        {
            UnregisterOutcrop(outcrop);
        }

        ResourceAvailabilityRevision++;
        PathfindingRevision++;
        Destroy(resourceObject.gameObject);
    }

    private bool IsCellInsideMap(Vector2Int cell)
    {
        Bounds cellBounds = GetGridCellBounds(cell);
        Vector2 mapMinimum = (Vector2)transform.position - mapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)transform.position + mapSize * 0.5f;
        Vector2 cellMinimum = (Vector2)cellBounds.min;
        Vector2 cellMaximum = (Vector2)cellBounds.max;
        return cellMinimum.x >= mapMinimum.x
            && cellMinimum.y >= mapMinimum.y
            && cellMaximum.x <= mapMaximum.x
            && cellMaximum.y <= mapMaximum.y;
    }

    public bool TryGetResourceObjectAtCell(Vector2Int cell, out ResourceObject resourceObject)
    {
        resourceObject = null;
        if (!resourceObjectsByCell.TryGetValue(cell, out HashSet<ResourceObject> resources))
        {
            return false;
        }

        foreach (ResourceObject candidate in resources)
        {
            if (candidate != null)
            {
                resourceObject = candidate;
                return true;
            }
        }

        return false;
    }

    private bool TryRegisterResourceObject(
        ResourceObject resourceObject,
        Vector2Int? anchorCell = null)
    {
        if (resourceObject == null
            || settings == null
            || settings.gridCellSize <= 0f)
        {
            return false;
        }

        Vector2Int anchor = anchorCell.HasValue
            ? anchorCell.Value
            : WorldPositionToGridCell(resourceObject.transform.position, settings.gridCellSize);
        if (!resourceObject.TryGetOccupiedGridCells(
                settings.gridCellSize,
                out Vector2Int[] occupiedCells,
                anchor))
        {
            return false;
        }

        foreach (Vector2Int cell in occupiedCells)
        {
            if (IsCellWaterBlocked(cell))
            {
                return false;
            }
        }

        resourceObject.SetGridCells(anchor, occupiedCells);
        registeredResourceObjects.Add(resourceObject);
        foreach (Vector2Int cell in occupiedCells)
        {
            AddResourceObjectToCell(cell, resourceObject);
        }

        if (resourceObject.OutcropOwner != null
            && !outcropInstances.Contains(resourceObject.OutcropOwner))
        {
            outcropInstances.Add(resourceObject.OutcropOwner);
        }

        return true;
    }

    private bool UpdateResourceObjectCells(ResourceObject resourceObject)
    {
        if (resourceObject == null
            || settings == null
            || settings.gridCellSize <= 0f
            || !registeredResourceObjects.Contains(resourceObject))
        {
            return false;
        }

        Vector2Int anchor = WorldPositionToGridCell(
            resourceObject.transform.position,
            settings.gridCellSize);
        if (!resourceObject.TryGetOccupiedGridCells(
                settings.gridCellSize,
                out Vector2Int[] newCells,
                anchor))
        {
            return false;
        }

        List<Vector2Int> previousCells =
            new List<Vector2Int>(resourceObject.OccupiedGridCells);
        resourceObject.SetGridCells(anchor, newCells);
        bool changed = previousCells.Count != newCells.Length;
        if (!changed)
        {
            foreach (Vector2Int cell in previousCells)
            {
                if (!ArrayContains(newCells, cell))
                {
                    changed = true;
                    break;
                }
            }
        }

        foreach (Vector2Int cell in previousCells)
        {
            RemoveResourceObjectFromCell(cell, resourceObject);
        }

        foreach (Vector2Int cell in newCells)
        {
            AddResourceObjectToCell(cell, resourceObject);
        }

        if (changed)
        {
            PathfindingRevision++;
        }

        return changed;
    }

    private static bool ArrayContains(Vector2Int[] cells, Vector2Int cell)
    {
        foreach (Vector2Int candidate in cells)
        {
            if (candidate == cell)
            {
                return true;
            }
        }

        return false;
    }

    private void AddResourceObjectToCell(Vector2Int cell, ResourceObject resourceObject)
    {
        if (!resourceObjectsByCell.TryGetValue(cell, out HashSet<ResourceObject> resources))
        {
            resources = new HashSet<ResourceObject>();
            resourceObjectsByCell.Add(cell, resources);
        }

        resources.Add(resourceObject);
    }

    private void RemoveResourceObjectFromCell(Vector2Int cell, ResourceObject resourceObject)
    {
        if (resourceObjectsByCell.TryGetValue(cell, out HashSet<ResourceObject> resources))
        {
            resources.Remove(resourceObject);
            if (resources.Count == 0)
            {
                resourceObjectsByCell.Remove(cell);
            }
        }
    }

    public bool TryGetEnvironmentObjectAtCell(
        Vector2Int cell,
        out EnvironmentObject environmentObject)
    {
        environmentObject = null;
        if (!environmentObjectsByCell.TryGetValue(
                cell,
                out HashSet<EnvironmentObject> environmentObjects))
        {
            return false;
        }

        foreach (EnvironmentObject candidate in environmentObjects)
        {
            if (candidate != null)
            {
                environmentObject = candidate;
                return true;
            }
        }

        return false;
    }

    private bool TryRegisterEnvironmentObject(
        EnvironmentObject environmentObject,
        Vector2Int? anchorCell = null,
        HashSet<Vector2Int> expectedRiverCells = null,
        bool includeActors = true)
    {
        if (environmentObject == null
            || settings == null
            || settings.gridCellSize <= 0f)
        {
            return false;
        }

        Vector2Int anchor = anchorCell.HasValue
            ? anchorCell.Value
            : WorldPositionToGridCell(environmentObject.transform.position, settings.gridCellSize);
        if (!environmentObject.TryGetOccupiedGridCells(
                settings.gridCellSize,
                out Vector2Int[] occupiedCells,
                anchor))
        {
            return false;
        }

        HashSet<Vector2Int> fordWaterCells = new HashSet<Vector2Int>();
        bool isRiverCrossing =
            environmentObject.PlacementMode == EnvironmentObjectPlacementMode.RiverCrossing;
        if (isRiverCrossing)
        {
            EnvironmentObjectDefinition definition =
                FindEnvironmentObjectDefinition(environmentObject.DefinitionId);
            if (definition == null
                || !TryGetRiverCrossingWaterCells(
                    anchor,
                    environmentObject.transform.right,
                    definition.riverCrossingSpanCells,
                    settings.gridCellSize,
                    expectedRiverCells ?? waterCells,
                    occupiedCells,
                    out Vector2Int[] crossingCells))
            {
                return false;
            }

            fordWaterCells.UnionWith(crossingCells);
            foreach (Vector2Int cell in fordWaterCells)
            {
                if (fordWalkableCells.Contains(cell))
                {
                    return false;
                }
            }
        }

        if (isRiverCrossing)
        {
            foreach (Vector2Int cell in fordWaterCells)
            {
                if (IsCellOccupiedForResourceSpawn(cell, includeActors, null, true))
                {
                    return false;
                }
            }
        }
        else
        {
            foreach (Vector2Int cell in occupiedCells)
            {
                if (!IsCellInsideMap(cell) || IsCellWaterBlocked(cell))
                {
                    return false;
                }
            }
        }

        if (isRiverCrossing && fordWaterCells.Count == 0)
        {
            return false;
        }

        if (isRiverCrossing)
        {
            occupiedCells = new Vector2Int[fordWaterCells.Count];
            fordWaterCells.CopyTo(occupiedCells);
        }

        environmentObject.SetGridCells(anchor, occupiedCells);
        registeredEnvironmentObjects.Add(environmentObject);
        if (isRiverCrossing)
        {
            fordWalkableCells.UnionWith(fordWaterCells);
        }
        else
        {
            foreach (Vector2Int cell in occupiedCells)
            {
                AddEnvironmentObjectToCell(cell, environmentObject);
            }
        }

        return true;
    }

    private bool UpdateEnvironmentObjectCells(EnvironmentObject environmentObject)
    {
        if (environmentObject == null
            || settings == null
            || settings.gridCellSize <= 0f
            || !registeredEnvironmentObjects.Contains(environmentObject))
        {
            return false;
        }

        bool isRiverCrossing =
            environmentObject.PlacementMode == EnvironmentObjectPlacementMode.RiverCrossing;
        Vector2Int anchor = isRiverCrossing
            ? environmentObject.GridCell
            : WorldPositionToGridCell(
                environmentObject.transform.position,
                settings.gridCellSize);
        if (!environmentObject.TryGetOccupiedGridCells(
                settings.gridCellSize,
                out Vector2Int[] newCells,
                anchor))
        {
            return false;
        }

        if (environmentObject.PlacementMode == EnvironmentObjectPlacementMode.RiverCrossing)
        {
            EnvironmentObjectDefinition definition =
                FindEnvironmentObjectDefinition(environmentObject.DefinitionId);
            if (definition == null
                || !TryGetRiverCrossingWaterCells(
                    anchor,
                    environmentObject.transform.right,
                    definition.riverCrossingSpanCells,
                    settings.gridCellSize,
                    waterCells,
                    newCells,
                    out Vector2Int[] crossingCells))
            {
                return false;
            }

            newCells = crossingCells;
        }

        List<Vector2Int> previousCells =
            new List<Vector2Int>(environmentObject.OccupiedGridCells);
        if (isRiverCrossing)
        {
            foreach (Vector2Int cell in newCells)
            {
                if (fordWalkableCells.Contains(cell) && !previousCells.Contains(cell))
                {
                    return false;
                }
            }
        }

        environmentObject.SetGridCells(anchor, newCells);
        bool changed = previousCells.Count != newCells.Length;
        if (!changed)
        {
            foreach (Vector2Int cell in previousCells)
            {
                if (!ArrayContains(newCells, cell))
                {
                    changed = true;
                    break;
                }
            }
        }

        foreach (Vector2Int cell in previousCells)
        {
            if (environmentObject.PlacementMode == EnvironmentObjectPlacementMode.RiverCrossing)
            {
                fordWalkableCells.Remove(cell);
            }
            else
            {
                RemoveEnvironmentObjectFromCell(cell, environmentObject);
            }
        }

        foreach (Vector2Int cell in newCells)
        {
            if (environmentObject.PlacementMode == EnvironmentObjectPlacementMode.RiverCrossing)
            {
                if (waterCells.Contains(cell))
                {
                    fordWalkableCells.Add(cell);
                }
            }
            else
            {
                AddEnvironmentObjectToCell(cell, environmentObject);
            }
        }

        if (changed)
        {
            PathfindingRevision++;
        }

        return changed;
    }

    private void AddEnvironmentObjectToCell(
        Vector2Int cell,
        EnvironmentObject environmentObject)
    {
        if (!environmentObjectsByCell.TryGetValue(
                cell,
                out HashSet<EnvironmentObject> environmentObjects))
        {
            environmentObjects = new HashSet<EnvironmentObject>();
            environmentObjectsByCell.Add(cell, environmentObjects);
        }

        environmentObjects.Add(environmentObject);
    }

    private void RemoveEnvironmentObjectFromCell(
        Vector2Int cell,
        EnvironmentObject environmentObject)
    {
        if (environmentObjectsByCell.TryGetValue(
                cell,
                out HashSet<EnvironmentObject> environmentObjects))
        {
            environmentObjects.Remove(environmentObject);
            if (environmentObjects.Count == 0)
            {
                environmentObjectsByCell.Remove(cell);
            }
        }
    }

    private void UnregisterEnvironmentObject(EnvironmentObject environmentObject)
    {
        if (environmentObject == null
            || !registeredEnvironmentObjects.Remove(environmentObject))
        {
            return;
        }

        foreach (Vector2Int cell in environmentObject.OccupiedGridCells)
        {
            if (environmentObject.PlacementMode == EnvironmentObjectPlacementMode.RiverCrossing)
            {
                fordWalkableCells.Remove(cell);
            }
            else
            {
                RemoveEnvironmentObjectFromCell(cell, environmentObject);
            }
        }

        PathfindingRevision++;
        Destroy(environmentObject.gameObject);
    }

    private void UnregisterOutcrop(OutcropInstance outcrop)
    {
        if (outcrop == null)
        {
            return;
        }

        outcropInstances.Remove(outcrop);
        Destroy(outcrop.gameObject);
    }

    private void UnregisterOutcropResources(OutcropInstance outcrop)
    {
        if (outcrop == null)
        {
            return;
        }

        foreach (ResourceObject resourceObject in outcrop.GetResourceObjects())
        {
            if (resourceObject == null
                || !registeredResourceObjects.Remove(resourceObject))
            {
                continue;
            }

            resourceReservations.Remove(resourceObject);
            foreach (Vector2Int cell in resourceObject.OccupiedGridCells)
            {
                RemoveResourceObjectFromCell(cell, resourceObject);
            }
        }

        outcropInstances.Remove(outcrop);
    }

    public bool IsRoadCell(Vector2Int cell)
    {
        return roadCells.Contains(cell);
    }

    public bool IsWithinRoadMovementRange(Vector3 position)
    {
        if (settings == null || settings.gridCellSize <= 0f || roadCells.Count == 0)
        {
            return false;
        }

        float gridCellSize = settings.gridCellSize;
        float range = settings.roadMovementBonusRange;
        float rangeSquared = range * range;
        int minimumX = Mathf.CeilToInt((position.x - range) / gridCellSize) - 1;
        int maximumX = Mathf.FloorToInt((position.x + range) / gridCellSize);
        int minimumY = Mathf.CeilToInt((position.y - range) / gridCellSize) - 1;
        int maximumY = Mathf.FloorToInt((position.y + range) / gridCellSize);
        float halfCellSize = gridCellSize * 0.5f;

        for (int x = minimumX; x <= maximumX; x++)
        {
            for (int y = minimumY; y <= maximumY; y++)
            {
                if (!roadCells.Contains(new Vector2Int(x, y)))
                {
                    continue;
                }

                float centerX = x * gridCellSize + halfCellSize;
                float centerY = y * gridCellSize + halfCellSize;
                float distanceX = Mathf.Max(Mathf.Abs(position.x - centerX) - halfCellSize, 0f);
                float distanceY = Mathf.Max(Mathf.Abs(position.y - centerY) - halfCellSize, 0f);
                if (distanceX * distanceX + distanceY * distanceY <= rangeSquared)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public Vector3 GetHouseEntrancePosition(HousePlotRecord housePlot)
    {
        if (housePlot == null || GridCellSize <= 0f)
        {
            Debug.LogError("Cannot get a house entrance position without a valid house plot and grid.", this);
            return Vector3.zero;
        }

        Vector3 position = GridCellToWorldPosition(housePlot.entranceCell, GridCellSize);
        position.z = housePlot.center.z;
        return position;
    }

    public bool IsCellInsideHousePlot(HousePlotRecord housePlot, Vector2Int cell)
    {
        return ContainsHouseCell(housePlot, cell);
    }

    public bool TryGetClosestRoadCellPosition(Vector3 position, out Vector3 roadPosition)
    {
        roadPosition = Vector3.zero;
        if (roadCells.Count == 0 || settings == null || settings.gridCellSize <= 0f)
        {
            return false;
        }

        float closestDistanceSquared = float.PositiveInfinity;
        foreach (Vector2Int roadCell in roadCells)
        {
            Vector3 candidate = GridCellToWorldPosition(roadCell, settings.gridCellSize);
            float distanceSquared = ((Vector2)(candidate - position)).sqrMagnitude;
            if (distanceSquared >= closestDistanceSquared)
            {
                continue;
            }

            closestDistanceSquared = distanceSquared;
            roadPosition = candidate;
        }

        roadPosition.z = position.z;
        return true;
    }

    public bool TryGetResourceObjectAtWorldPosition(
        Vector3 worldPosition,
        out ResourceObject resourceObject)
    {
        resourceObject = null;
        if (settings == null || settings.gridCellSize <= 0f)
        {
            return false;
        }

        Vector2Int cell = WorldPositionToGridCell(worldPosition, settings.gridCellSize);
        return TryGetResourceObjectAtCell(cell, out resourceObject)
            && resourceObject != null;
    }

    public void NotifyResourceAvailabilityChanged(ResourceObject resourceObject)
    {
        if (resourceObject == null || !registeredResourceObjects.Contains(resourceObject))
        {
            return;
        }

        UpdateResourceObjectCells(resourceObject);
        ResourceAvailabilityRevision++;
    }

    public void NotifyEnvironmentObjectChanged(EnvironmentObject environmentObject)
    {
        if (environmentObject == null
            || !registeredEnvironmentObjects.Contains(environmentObject))
        {
            return;
        }

        UpdateEnvironmentObjectCells(environmentObject);
    }

    public bool TryGetClosestResourceObject(
        Villager villager,
        ResourceType resourceType,
        Vector3 position,
        bool hasAxe,
        out ResourceObject closestResource)
    {
        return TryGetClosestResourceObject(
            villager,
            resourceType,
            position,
            hasAxe,
            null,
            false,
            0f,
            false,
            out closestResource);
    }

    public bool TryGetClosestReachableResourceObject(
        Villager villager,
        ResourceType resourceType,
        Vector3 position,
        bool hasAxe,
        ISet<ResourceObject> excludedResources,
        float arrivalDistance,
        bool mustRequireTool,
        out ResourceObject closestResource)
    {
        return TryGetClosestReachableResourceObject(
            villager,
            resourceType,
            position,
            hasAxe,
            excludedResources,
            arrivalDistance,
            mustRequireTool,
            out closestResource,
            out _);
    }

    public bool TryGetClosestReachableResourceObject(
        Villager villager,
        ResourceType resourceType,
        Vector3 position,
        bool hasAxe,
        ISet<ResourceObject> excludedResources,
        float arrivalDistance,
        bool mustRequireTool,
        out ResourceObject closestResource,
        out PathResult path)
    {
        return TryGetClosestResourceObject(
            villager,
            resourceType,
            position,
            hasAxe,
            excludedResources,
            true,
            arrivalDistance,
            mustRequireTool,
            out closestResource,
            out path);
    }

    public bool TryGetClosestReachableBareHandResourceObject(
        Villager villager,
        Vector3 position,
        ISet<ResourceObject> excludedResources,
        ISet<ResourceType> allowedResourceTypes,
        float arrivalDistance,
        out ResourceObject closestResource,
        out ResourceType closestResourceType)
    {
        return TryGetClosestReachableBareHandResourceObject(
            villager,
            position,
            excludedResources,
            allowedResourceTypes,
            arrivalDistance,
            out closestResource,
            out closestResourceType,
            out _);
    }

    public bool TryGetClosestReachableBareHandResourceObject(
        Villager villager,
        Vector3 position,
        ISet<ResourceObject> excludedResources,
        ISet<ResourceType> allowedResourceTypes,
        float arrivalDistance,
        out ResourceObject closestResource,
        out ResourceType closestResourceType,
        out PathResult selectedPath)
    {
        closestResource = null;
        closestResourceType = default(ResourceType);
        selectedPath = null;
        if (villager == null)
        {
            return false;
        }

        List<KeyValuePair<float, KeyValuePair<ResourceObject, ResourceType>>> candidates =
            new List<KeyValuePair<float, KeyValuePair<ResourceObject, ResourceType>>>();
        foreach (ResourceObject resourceObject in registeredResourceObjects)
        {
            if (resourceObject == null
                || (excludedResources != null && excludedResources.Contains(resourceObject)))
            {
                continue;
            }

            if (resourceReservations.TryGetValue(resourceObject, out Villager reservingVillager))
            {
                if (reservingVillager != null && reservingVillager != villager)
                {
                    continue;
                }

                if (reservingVillager == null)
                {
                    resourceReservations.Remove(resourceObject);
                }
            }

            foreach (ResourceType resourceType in resourceObject.AvailableResourceTypes)
            {
                if ((allowedResourceTypes != null && !allowedResourceTypes.Contains(resourceType))
                    || !resourceObject.CanGather(resourceType, false))
                {
                    continue;
                }

                float distance = Vector2.Distance(position, resourceObject.transform.position);
                candidates.Add(new KeyValuePair<float, KeyValuePair<ResourceObject, ResourceType>>(
                    distance,
                    new KeyValuePair<ResourceObject, ResourceType>(resourceObject, resourceType)));
            }
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        ResourceObject fallbackResource = null;
        ResourceType fallbackResourceType = default(ResourceType);
        PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(settings.targetPathSearchCandidateLimit, candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            ResourceObject candidateResource = candidates[index].Value.Key;
            ResourceType candidateType = candidates[index].Value.Value;
            if (!TryGetResourceInteractionPath(
                    candidateResource,
                    candidateType,
                    position,
                    arrivalDistance,
                    villager.PrioritizesRoadPaths,
                    out PathResult candidatePath)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            float detourRatio = GetTargetPathDetourRatio(candidatePath);
            if (IsPathWithinTargetDetourRatio(candidatePath))
            {
                closestResource = candidateResource;
                closestResourceType = candidateType;
                selectedPath = candidatePath;
                break;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackResource = candidateResource;
                fallbackResourceType = candidateType;
                fallbackPath = candidatePath;
            }
        }

        if (closestResource == null)
        {
            closestResource = fallbackResource;
            closestResourceType = fallbackResourceType;
            selectedPath = fallbackPath;
        }

        if (closestResource == null)
        {
            return false;
        }

        resourceReservations[closestResource] = villager;
        return true;
    }

    private bool TryGetClosestResourceObject(
        Villager villager,
        ResourceType resourceType,
        Vector3 position,
        bool hasAxe,
        ISet<ResourceObject> excludedResources,
        bool requireReachable,
        float arrivalDistance,
        bool mustRequireTool,
        out ResourceObject closestResource)
    {
        return TryGetClosestResourceObject(
            villager,
            resourceType,
            position,
            hasAxe,
            excludedResources,
            requireReachable,
            arrivalDistance,
            mustRequireTool,
            out closestResource,
            out _);
    }

    private bool TryGetClosestResourceObject(
        Villager villager,
        ResourceType resourceType,
        Vector3 position,
        bool hasAxe,
        ISet<ResourceObject> excludedResources,
        bool requireReachable,
        float arrivalDistance,
        bool mustRequireTool,
        out ResourceObject closestResource,
        out PathResult selectedPath)
    {
        closestResource = null;
        selectedPath = null;
        if (villager == null)
        {
            return false;
        }

        float closestDistanceSquared = float.PositiveInfinity;
        List<KeyValuePair<float, ResourceObject>> candidates =
            new List<KeyValuePair<float, ResourceObject>>();
        foreach (ResourceObject resourceObject in registeredResourceObjects)
        {
            if (resourceObject == null
                || (excludedResources != null && excludedResources.Contains(resourceObject))
                || !resourceObject.CanGather(resourceType, hasAxe)
                || (mustRequireTool
                    && resourceObject.CanBeFullyGatheredByBareHand(resourceType)))
            {
                continue;
            }

            if (resourceReservations.TryGetValue(resourceObject, out Villager reservingVillager))
            {
                if (reservingVillager != null && reservingVillager != villager)
                {
                    continue;
                }

                if (reservingVillager == null)
                {
                    resourceReservations.Remove(resourceObject);
                }
            }

            float distanceSquared = (resourceObject.transform.position - position).sqrMagnitude;
            if (requireReachable)
            {
                candidates.Add(new KeyValuePair<float, ResourceObject>(
                    distanceSquared,
                    resourceObject));
                continue;
            }

            if (distanceSquared < closestDistanceSquared)
            {
                closestDistanceSquared = distanceSquared;
                closestResource = resourceObject;
            }
        }

        if (requireReachable)
        {
            candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
            ResourceObject fallbackResource = null;
            PathResult fallbackPath = null;
            float fallbackRatio = float.PositiveInfinity;
            int candidateCount = Mathf.Min(settings.targetPathSearchCandidateLimit, candidates.Count);
            for (int index = 0; index < candidateCount; index++)
            {
                ResourceObject candidateResource = candidates[index].Value;
                if (!TryGetResourceInteractionPath(
                        candidateResource,
                        resourceType,
                        position,
                        arrivalDistance,
                        villager.PrioritizesRoadPaths,
                        out PathResult candidatePath)
                    || candidatePath == null
                    || candidatePath.Waypoints == null
                    || candidatePath.Waypoints.Count == 0)
                {
                    continue;
                }

                float detourRatio = GetTargetPathDetourRatio(candidatePath);
                if (IsPathWithinTargetDetourRatio(candidatePath))
                {
                    closestResource = candidateResource;
                    selectedPath = candidatePath;
                    break;
                }

                if (detourRatio < fallbackRatio)
                {
                    fallbackRatio = detourRatio;
                    fallbackResource = candidateResource;
                    fallbackPath = candidatePath;
                }
            }

            if (closestResource == null)
            {
                closestResource = fallbackResource;
                selectedPath = fallbackPath;
            }
        }

        if (closestResource == null)
        {
            return false;
        }

        resourceReservations[closestResource] = villager;
        return true;
    }

    public void GetResourceInteractionTarget(
        ResourceObject resourceObject,
        ResourceType resourceType,
        Vector3 fromPosition,
        float arrivalDistance,
        out Vector3 targetPosition,
        out float targetArrivalDistance)
    {
        if (TryGetResourceInteractionPath(
                resourceObject,
                resourceType,
                fromPosition,
                arrivalDistance,
                false,
                out PathResult path)
            && path != null)
        {
            targetPosition = path.Destination;
            targetArrivalDistance = path.ArrivalDistance;
            return;
        }

        targetPosition = resourceObject != null
            ? resourceObject.transform.position
            : fromPosition;
        targetArrivalDistance = arrivalDistance;
    }

    public bool TryGetResourceInteractionPath(
        ResourceObject resourceObject,
        ResourceType resourceType,
        Vector3 fromPosition,
        float arrivalDistance,
        bool prioritizeRoads,
        out PathResult path)
    {
        path = null;
        if (resourceObject == null)
        {
            return false;
        }

        Vector2Int interactionOffset = resourceObject.GetInteractionOffset(resourceType);
        if (interactionOffset != Vector2Int.zero)
        {
            Vector3 targetPosition =
                GetGridCellBounds(resourceObject.GridCell + interactionOffset).center;
            return TryFindPath(
                fromPosition,
                targetPosition,
                0.1f,
                out path,
                prioritizeRoads);
        }

        if (resourceObject.OutcropOwner == null)
        {
            return TryFindPath(
                fromPosition,
                resourceObject.transform.position,
                arrivalDistance,
                out path,
                prioritizeRoads);
        }

        HashSet<Vector2Int> checkedCells = new HashSet<Vector2Int>();
        Vector2Int[] directions =
        {
            Vector2Int.up,
            Vector2Int.right,
            Vector2Int.down,
            Vector2Int.left
        };
        List<KeyValuePair<float, Vector2Int>> approachCandidates =
            new List<KeyValuePair<float, Vector2Int>>();
        foreach (Vector2Int occupiedCell in resourceObject.OccupiedGridCells)
        {
            foreach (Vector2Int direction in directions)
            {
                Vector2Int approachCell = occupiedCell + direction;
                if (!checkedCells.Add(approachCell)
                    || IsCellBlocked(approachCell))
                {
                    continue;
                }

                Vector3 approachPosition = GetGridCellBounds(approachCell).center;
                approachCandidates.Add(new KeyValuePair<float, Vector2Int>(
                    Vector2.Distance(fromPosition, approachPosition),
                    approachCell));
            }
        }

        approachCandidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        int candidateCount = Mathf.Min(settings.targetPathSearchCandidateLimit, approachCandidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            Vector3 approachPosition =
                GetGridCellBounds(approachCandidates[index].Value).center;
            if (!TryFindPath(
                    fromPosition,
                    approachPosition,
                    0.1f,
                    out PathResult candidatePath,
                    prioritizeRoads)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0
                || (path != null && candidatePath.Length >= path.Length))
                {
                    continue;
                }

            path = candidatePath;
        }

        return path != null;
    }

    public void ReleaseResourceReservation(ResourceObject resourceObject, Villager villager)
    {
        if (ReferenceEquals(resourceObject, null)
            || !resourceReservations.TryGetValue(resourceObject, out Villager reservingVillager)
            || reservingVillager != villager)
        {
            return;
        }

        resourceReservations.Remove(resourceObject);
    }

    public bool TryGatherResource(
        Villager villager,
        ResourceObject resourceObject,
        int requestedAmount,
        bool hasAxe,
        out int gatheredAmount)
    {
        return TryGatherResource(
            villager,
            resourceObject,
            resourceObject != null ? resourceObject.Type : default(ResourceType),
            requestedAmount,
            hasAxe,
            out gatheredAmount);
    }

    public bool TryGatherResource(
        Villager villager,
        ResourceObject resourceObject,
        ResourceType resourceType,
        int requestedAmount,
        bool hasAxe,
        out int gatheredAmount)
    {
        gatheredAmount = 0;
        if (villager == null
            || resourceObject == null
            || requestedAmount <= 0
            || !resourceReservations.TryGetValue(resourceObject, out Villager reservingVillager)
            || reservingVillager != villager
            || !resourceObject.HasGridCell
            || !registeredResourceObjects.Contains(resourceObject))
        {
            return false;
        }

        gatheredAmount = resourceObject.Take(resourceType, requestedAmount, hasAxe);
        if (!resourceObject.HasAnyResources || resourceObject.IsPrimaryResourceDepleted)
        {
            ReleaseResourceReservation(resourceObject, villager);
            if (!resourceObject.CanRegenerateAnyResource || resourceObject.IsPrimaryResourceDepleted)
            {
                RemoveResourceObjectWithoutYield(resourceObject);
            }
        }
        else
        {
            NotifyResourceAvailabilityChanged(resourceObject);
        }

        return gatheredAmount > 0;
    }

    public bool TryClaimHousePlot(
        Villager villager,
        Vector2Int dimensions,
        out HousePlotRecord housePlot)
    {
        housePlot = null;
        if (villager == null || dimensions.x <= 0 || dimensions.y <= 0 || GridCellSize <= 0f)
        {
            return false;
        }

        if (claimedHousePlots.TryGetValue(villager, out housePlot))
        {
            return true;
        }

        housePlotQueue.RemoveAll(queuedVillager => queuedVillager == null);
        if (!housePlotQueue.Contains(villager))
        {
            housePlotQueue.Add(villager);
        }

        if (housePlotQueue.Count == 0 || housePlotQueue[0] != villager)
        {
            return false;
        }

        if (!TryFindAvailableHousePlot(dimensions, out housePlot, villager))
        {
            return false;
        }

        housePlotQueue.RemoveAt(0);
        for (int x = 0; x < dimensions.x; x++)
        {
            for (int y = 0; y < dimensions.y; y++)
            {
                claimedHouseCells.Add(new Vector2Int(
                    housePlot.originCell.x + x,
                    housePlot.originCell.y + y));
            }
        }

        claimedHousePlots.Add(villager, housePlot);
        return true;
    }

    public bool HasAvailableHouse(Vector2Int dimensions)
    {
        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (availableHouse.housePlot != null
                && availableHouse.houseObject != null
                && availableHouse.housePlot.dimensions == dimensions)
            {
                return true;
            }
        }

        return false;
    }

    public bool TryClaimAvailableHouse(
        Villager villager,
        Vector2Int dimensions,
        out HousePlotRecord housePlot,
        out GameObject houseObject)
    {
        housePlot = null;
        houseObject = null;
        if (villager == null || dimensions.x <= 0 || dimensions.y <= 0)
        {
            return false;
        }

        if (claimedHousePlots.ContainsKey(villager))
        {
            Debug.LogError(
                "A villager must release their unstarted house plot before claiming an available house.",
                villager);
            return false;
        }

        for (int index = availableHouses.Count - 1; index >= 0; index--)
        {
            AvailableHouseRecord availableHouse = availableHouses[index];
            if (availableHouse.housePlot == null || availableHouse.houseObject == null)
            {
                availableHouses.RemoveAt(index);
                continue;
            }

            if (availableHouse.housePlot.dimensions != dimensions)
            {
                continue;
            }

            HouseWorkplace workplace = GetOrCreateHouseWorkplace(availableHouse.houseObject);
            if (workplace == null || !workplace.TrySetResident(villager))
            {
                Debug.LogError(
                    "Could not register the villager as a house resident.",
                    availableHouse.houseObject);
                continue;
            }

            housePlot = availableHouse.housePlot;
            houseObject = availableHouse.houseObject;
            availableHouses.RemoveAt(index);
            housePlotQueue.Remove(villager);
            claimedHousePlots.Add(villager, housePlot);
            completedHouseObjects[villager] = houseObject;
            return true;
        }

        return false;
    }

    public void RegisterCompletedHouse(Villager villager, GameObject houseObject)
    {
        if (villager == null
            || houseObject == null
            || !claimedHousePlots.TryGetValue(villager, out HousePlotRecord housePlot)
            || housePlot == null)
        {
            Debug.LogError("Cannot register a completed house without its villager and plot.", this);
            return;
        }

        completedHouseObjects[villager] = houseObject;
        HouseWorkplace workplace = GetOrCreateHouseWorkplace(houseObject);
        if (workplace == null || !workplace.TrySetResident(villager))
        {
            Debug.LogError("Could not register the villager as a house resident.", houseObject);
        }

        CreateHouseRoadConnection(housePlot);
    }

    private void CreateHouseRoadConnection(HousePlotRecord housePlot)
    {
        GameOverlord gameOverlord = GameOverlord.Instance;
        if (gameOverlord == null || gameOverlord.RoadTilePrefab == null)
        {
            Debug.LogError(
                "A completed house requires an active GameOverlord with a road tile prefab "
                + "to create its entrance path.",
                this);
            return;
        }

        Vector3 entrancePosition = GridCellToWorldPosition(
            housePlot.entranceCell,
            settings.gridCellSize);
        entrancePosition.z = housePlot.center.z;
        PlaceRoadTilesAlongSegment(
            gameOverlord.RoadTilePrefab,
            housePlot.center,
            entrancePosition);
    }

    public void ReleaseCompletedHouse(Villager villager)
    {
        if (villager == null
            || !claimedHousePlots.TryGetValue(villager, out HousePlotRecord housePlot)
            || housePlot == null
            || !completedHouseObjects.TryGetValue(villager, out GameObject houseObject)
            || houseObject == null)
        {
            return;
        }

        claimedHousePlots.Remove(villager);
        completedHouseObjects.Remove(villager);
        HouseWorkplace workplace = houseObject.GetComponent<HouseWorkplace>();
        if (workplace != null)
        {
            workplace.ReleaseResident(villager);
        }

        availableHouses.Add(new AvailableHouseRecord
        {
            housePlot = housePlot,
            houseObject = houseObject
        });
    }

    public void ReleaseHousePlot(Villager villager)
    {
        if (villager == null)
        {
            return;
        }

        housePlotQueue.Remove(villager);
        if (!claimedHousePlots.TryGetValue(villager, out HousePlotRecord housePlot))
        {
            return;
        }

        RemoveHousePlotCells(housePlot);

        claimedHousePlots.Remove(villager);
        completedHouseObjects.Remove(villager);
    }

    private void RemoveHousePlotCells(HousePlotRecord housePlot)
    {
        if (housePlot == null)
        {
            return;
        }

        for (int x = 0; x < housePlot.dimensions.x; x++)
        {
            for (int y = 0; y < housePlot.dimensions.y; y++)
            {
                claimedHouseCells.Remove(new Vector2Int(
                    housePlot.originCell.x + x,
                    housePlot.originCell.y + y));
            }
        }
    }

    private void CancelUnstartedHousePlotsIntersecting(HashSet<Vector2Int> roadCellsToAdd)
    {
        List<Villager> villagersToCancel = new List<Villager>();
        List<Villager> workplacePlotsToCancel = new List<Villager>();
        foreach (KeyValuePair<Villager, HousePlotRecord> claimedPlot in claimedHousePlots)
        {
            Villager villager = claimedPlot.Key;
            HousePlotRecord housePlot = claimedPlot.Value;
            if (villager == null
                || housePlot == null
                || IsHouseConstructionStarted(villager.HousingState))
            {
                continue;
            }

            bool intersectsRoad = false;
            for (int x = 0; x < housePlot.dimensions.x && !intersectsRoad; x++)
            {
                for (int y = 0; y < housePlot.dimensions.y; y++)
                {
                    if (roadCellsToAdd.Contains(new Vector2Int(
                            housePlot.originCell.x + x,
                            housePlot.originCell.y + y)))
                    {
                        intersectsRoad = true;
                        break;
                    }
                }
            }

            if (intersectsRoad)
            {
                villagersToCancel.Add(villager);
            }
        }

        foreach (Villager villager in villagersToCancel)
        {
            villager.CancelHousePlotForRoad();
        }

        foreach (KeyValuePair<Villager, HousePlotRecord> workplacePlot in claimedWorkplacePlots)
        {
            Villager villager = workplacePlot.Key;
            if (villager != null
                && !startedWorkplacePlots.Contains(villager)
                && IntersectsRoad(workplacePlot.Value, roadCellsToAdd))
            {
                workplacePlotsToCancel.Add(villager);
            }
        }

        foreach (Villager villager in workplacePlotsToCancel)
        {
            villager.CancelWorkplacePlotForRoad();
        }
    }

    private bool IsOccupiedByStartedHouse(Vector2Int cell)
    {
        foreach (AvailableHouseRecord availableHouse in availableHouses)
        {
            if (ContainsHouseCell(availableHouse.housePlot, cell))
            {
                return true;
            }
        }

        foreach (KeyValuePair<Villager, HousePlotRecord> claimedPlot in claimedHousePlots)
        {
            Villager villager = claimedPlot.Key;
            HousePlotRecord housePlot = claimedPlot.Value;
            if (villager == null
                || housePlot == null
                || !IsHouseConstructionStarted(villager.HousingState))
            {
                continue;
            }

            if (ContainsHouseCell(housePlot, cell))
            {
                return true;
            }
        }

        foreach (KeyValuePair<Villager, AvailableHouseRecord> workplace in claimedWorkplaceHouses)
        {
            if (ContainsHouseCell(workplace.Value.housePlot, cell))
            {
                return true;
            }
        }

        foreach (KeyValuePair<Villager, HousePlotRecord> workplacePlot in claimedWorkplacePlots)
        {
            if (startedWorkplacePlots.Contains(workplacePlot.Key)
                && ContainsHouseCell(workplacePlot.Value, cell))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IntersectsRoad(HousePlotRecord housePlot, HashSet<Vector2Int> roadCellsToAdd)
    {
        if (housePlot == null)
        {
            return false;
        }

        for (int x = 0; x < housePlot.dimensions.x; x++)
        {
            for (int y = 0; y < housePlot.dimensions.y; y++)
            {
                if (roadCellsToAdd.Contains(new Vector2Int(
                        housePlot.originCell.x + x,
                        housePlot.originCell.y + y)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool ContainsHouseCell(HousePlotRecord housePlot, Vector2Int cell)
    {
        return housePlot != null
            && cell.x >= housePlot.originCell.x
            && cell.x < housePlot.originCell.x + housePlot.dimensions.x
            && cell.y >= housePlot.originCell.y
            && cell.y < housePlot.originCell.y + housePlot.dimensions.y;
    }

    private static bool TryGetFinishedHouseAtCell(
        HousePlotRecord housePlot,
        GameObject candidate,
        Vector2Int cell,
        out GameObject houseObject)
    {
        houseObject = null;
        if (candidate == null || !ContainsHouseCell(housePlot, cell))
        {
            return false;
        }

        HouseVisual houseVisual = candidate.GetComponent<HouseVisual>();
        if (houseVisual == null || houseVisual.Definition == null)
        {
            return false;
        }

        houseObject = candidate;
        return true;
    }

    private static bool IsHouseConstructionStarted(VillagerHousingState housingState)
    {
        return housingState == VillagerHousingState.BuildingHouseStageOne
            || housingState == VillagerHousingState.HouseConstructionBreak
            || housingState == VillagerHousingState.BuildingHouseStageTwo
            || housingState == VillagerHousingState.Housed;
    }

    private bool TryFindAvailableHousePlot(
        Vector2Int dimensions,
        out HousePlotRecord housePlot,
        Villager claimant = null)
    {
        bool prioritizeDistance = claimant != null
            && claimant.HasPersonality(VillagerPersonalityType.Loner);
        List<HousePlotRecord> existingPlots = prioritizeDistance
            ? GetExistingPlotsForLoner()
            : null;
        HousePlotRecord farthestPlot = null;
        float farthestDistanceSquared = float.NegativeInfinity;

        foreach (Vector2Int roadCell in roadCells)
        {
            Vector2Int centeredHorizontalOrigin = new Vector2Int(
                roadCell.x - (dimensions.x - 1) / 2,
                roadCell.y);
            Vector2Int centeredVerticalOrigin = new Vector2Int(
                roadCell.x,
                roadCell.y - (dimensions.y - 1) / 2);

            Vector2Int[] candidateOrigins =
            {
                new Vector2Int(centeredHorizontalOrigin.x, roadCell.y - dimensions.y),
                new Vector2Int(centeredHorizontalOrigin.x, roadCell.y + 1),
                new Vector2Int(roadCell.x - dimensions.x, centeredVerticalOrigin.y),
                new Vector2Int(roadCell.x + 1, centeredVerticalOrigin.y),
                new Vector2Int(roadCell.x - dimensions.x, roadCell.y - dimensions.y),
                new Vector2Int(roadCell.x - dimensions.x, roadCell.y + 1),
                new Vector2Int(roadCell.x + 1, roadCell.y - dimensions.y),
                new Vector2Int(roadCell.x + 1, roadCell.y + 1)
            };

            foreach (Vector2Int origin in candidateOrigins)
            {
                if (!IsHousePlotAvailable(origin, dimensions)
                    || !TrySelectHouseEntranceCell(origin, dimensions, out Vector2Int entranceCell))
                {
                    continue;
                }

                float gridCellSize = GridCellSize;
                Vector3 bottomLeft = GridCellToWorldPosition(origin, gridCellSize);
                Vector3 center = bottomLeft + new Vector3(
                    (dimensions.x - 1) * gridCellSize * 0.5f,
                    (dimensions.y - 1) * gridCellSize * 0.5f,
                    0f);
                center.z = transform.position.z;
                HousePlotRecord candidatePlot = new HousePlotRecord
                {
                    originCell = origin,
                    dimensions = dimensions,
                    entranceCell = entranceCell,
                    center = center
                };

                if (!prioritizeDistance)
                {
                    housePlot = candidatePlot;
                    return true;
                }

                float distanceSquared = GetMinimumPlotSeparationSquared(
                    candidatePlot,
                    existingPlots);
                if (farthestPlot == null || distanceSquared > farthestDistanceSquared)
                {
                    farthestPlot = candidatePlot;
                    farthestDistanceSquared = distanceSquared;
                }
            }
        }

        if (farthestPlot != null)
        {
            housePlot = farthestPlot;
            return true;
        }

        housePlot = null;
        return false;
    }

    private List<HousePlotRecord> GetExistingPlotsForLoner()
    {
        List<HousePlotRecord> existingPlots = new List<HousePlotRecord>();
        foreach (HousePlotRecord plot in claimedHousePlots.Values)
        {
            AddExistingPlot(existingPlots, plot);
        }

        foreach (HousePlotRecord plot in claimedWorkplacePlots.Values)
        {
            AddExistingPlot(existingPlots, plot);
        }

        foreach (AvailableHouseRecord house in claimedWorkplaceHouses.Values)
        {
            if (house != null)
            {
                AddExistingPlot(existingPlots, house.housePlot);
            }
        }

        foreach (AvailableHouseRecord house in availableHouses)
        {
            if (house != null)
            {
                AddExistingPlot(existingPlots, house.housePlot);
            }
        }

        foreach (CommunityStorage storage in communityStorages)
        {
            if (storage != null)
            {
                AddExistingPlot(existingPlots, new HousePlotRecord
                {
                    originCell = storage.OriginCell,
                    dimensions = storage.Dimensions
                });
            }
        }

        return existingPlots;
    }

    private static void AddExistingPlot(
        List<HousePlotRecord> existingPlots,
        HousePlotRecord plot)
    {
        if (plot != null && plot.dimensions.x > 0 && plot.dimensions.y > 0)
        {
            existingPlots.Add(plot);
        }
    }

    private static float GetMinimumPlotSeparationSquared(
        HousePlotRecord candidate,
        List<HousePlotRecord> existingPlots)
    {
        if (existingPlots == null || existingPlots.Count == 0)
        {
            return 0f;
        }

        float minimumDistanceSquared = float.PositiveInfinity;
        foreach (HousePlotRecord existingPlot in existingPlots)
        {
            int horizontalGap = Mathf.Max(
                0,
                Mathf.Max(
                    existingPlot.originCell.x
                        - (candidate.originCell.x + candidate.dimensions.x),
                    candidate.originCell.x
                        - (existingPlot.originCell.x + existingPlot.dimensions.x)));
            int verticalGap = Mathf.Max(
                0,
                Mathf.Max(
                    existingPlot.originCell.y
                        - (candidate.originCell.y + candidate.dimensions.y),
                    candidate.originCell.y
                        - (existingPlot.originCell.y + existingPlot.dimensions.y)));
            float distanceSquared = horizontalGap * horizontalGap + verticalGap * verticalGap;
            minimumDistanceSquared = Mathf.Min(minimumDistanceSquared, distanceSquared);
        }

        return minimumDistanceSquared;
    }

    private bool TrySelectHouseEntranceCell(
        Vector2Int origin,
        Vector2Int dimensions,
        out Vector2Int entranceCell)
    {
        List<Vector2Int> adjacentRoadCells = new List<Vector2Int>();

        for (int x = origin.x; x < origin.x + dimensions.x; x++)
        {
            Vector2Int southCell = new Vector2Int(x, origin.y - 1);
            Vector2Int northCell = new Vector2Int(x, origin.y + dimensions.y);
            if (roadCells.Contains(southCell))
            {
                adjacentRoadCells.Add(southCell);
            }

            if (roadCells.Contains(northCell))
            {
                adjacentRoadCells.Add(northCell);
            }
        }

        for (int y = origin.y; y < origin.y + dimensions.y; y++)
        {
            Vector2Int westCell = new Vector2Int(origin.x - 1, y);
            Vector2Int eastCell = new Vector2Int(origin.x + dimensions.x, y);
            if (roadCells.Contains(westCell))
            {
                adjacentRoadCells.Add(westCell);
            }

            if (roadCells.Contains(eastCell))
            {
                adjacentRoadCells.Add(eastCell);
            }
        }

        Vector2Int[] cornerCells =
        {
            new Vector2Int(origin.x - 1, origin.y - 1),
            new Vector2Int(origin.x - 1, origin.y + dimensions.y),
            new Vector2Int(origin.x + dimensions.x, origin.y - 1),
            new Vector2Int(origin.x + dimensions.x, origin.y + dimensions.y)
        };
        foreach (Vector2Int cornerCell in cornerCells)
        {
            if (roadCells.Contains(cornerCell))
            {
                adjacentRoadCells.Add(cornerCell);
            }
        }

        if (adjacentRoadCells.Count == 0)
        {
            entranceCell = Vector2Int.zero;
            return false;
        }

        entranceCell = adjacentRoadCells[UnityEngine.Random.Range(0, adjacentRoadCells.Count)];
        return true;
    }

    private bool IsHousePlotAvailable(Vector2Int origin, Vector2Int dimensions)
    {
        float gridCellSize = GridCellSize;
        Vector2 mapMinimum = (Vector2)transform.position - mapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)transform.position + mapSize * 0.5f;
        float halfCellSize = gridCellSize * 0.5f;

        for (int x = 0; x < dimensions.x; x++)
        {
            for (int y = 0; y < dimensions.y; y++)
            {
                Vector2Int cell = new Vector2Int(origin.x + x, origin.y + y);
                Vector3 cellCenter = GridCellToWorldPosition(cell, gridCellSize);
                Vector2 cellMinimum = (Vector2)cellCenter - Vector2.one * halfCellSize;
                Vector2 cellMaximum = (Vector2)cellCenter + Vector2.one * halfCellSize;
                if (cellMinimum.x < mapMinimum.x
                    || cellMinimum.y < mapMinimum.y
                    || cellMaximum.x > mapMaximum.x
                    || cellMaximum.y > mapMaximum.y
                    || roadCells.Contains(cell)
                    || IsCellWaterBlocked(cell)
                    || claimedHouseCells.Contains(cell)
                    || communityStorageCells.Contains(cell)
                    || IsEnvironmentCellOccupied(cell)
                    || IsBlockingResourceObject(cell))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool IsBlockingResourceObject(Vector2Int cell)
    {
        if (!resourceObjectsByCell.TryGetValue(cell, out HashSet<ResourceObject> resources))
        {
            return false;
        }

        foreach (ResourceObject resourceObject in resources)
        {
            if (resourceObject == null || !resourceObject.CanBeRemovedByConstruction)
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGetResourceObjectOnPath(
        Vector3 startPosition,
        Vector3 endPosition,
        out ResourceObject resourceObject)
    {
        resourceObject = null;
        if (settings == null || settings.gridCellSize <= 0f)
        {
            return false;
        }

        float gridCellSize = settings.gridCellSize;
        Vector2 start = startPosition;
        Vector2 end = endPosition;
        Vector2Int startCell = WorldPositionToGridCell(startPosition, gridCellSize);
        foreach (KeyValuePair<Vector2Int, HashSet<ResourceObject>> occupiedCell in resourceObjectsByCell)
        {
            if (occupiedCell.Key == startCell)
            {
                continue;
            }

            if (SegmentIntersectsCell(start, end, occupiedCell.Key, gridCellSize))
            {
                foreach (ResourceObject candidate in occupiedCell.Value)
                {
                    if (candidate != null)
                    {
                        resourceObject = candidate;
                        return true;
                    }
                }
            }
        }

        resourceObject = null;
        return false;
    }

    private static bool SegmentIntersectsCell(
        Vector2 start,
        Vector2 end,
        Vector2Int cell,
        float gridCellSize)
    {
        float minimumX = cell.x * gridCellSize;
        float minimumY = cell.y * gridCellSize;
        float maximumX = minimumX + gridCellSize;
        float maximumY = minimumY + gridCellSize;
        Vector2 direction = end - start;
        float minimumParameter = 0f;
        float maximumParameter = 1f;

        return ClipSegmentAxis(
                start.x,
                direction.x,
                minimumX,
                maximumX,
                ref minimumParameter,
                ref maximumParameter)
            && ClipSegmentAxis(
                start.y,
                direction.y,
                minimumY,
                maximumY,
                ref minimumParameter,
                ref maximumParameter);
    }

    private static bool ClipSegmentAxis(
        float origin,
        float direction,
        float minimum,
        float maximum,
        ref float minimumParameter,
        ref float maximumParameter)
    {
        const float tolerance = 0.0001f;
        if (Mathf.Abs(direction) <= tolerance)
        {
            return origin >= minimum - tolerance && origin <= maximum + tolerance;
        }

        float firstIntersection = (minimum - origin) / direction;
        float secondIntersection = (maximum - origin) / direction;
        if (firstIntersection > secondIntersection)
        {
            float swap = firstIntersection;
            firstIntersection = secondIntersection;
            secondIntersection = swap;
        }

        minimumParameter = Mathf.Max(minimumParameter, firstIntersection);
        maximumParameter = Mathf.Min(maximumParameter, secondIntersection);
        return minimumParameter <= maximumParameter + tolerance;
    }

    private bool TryGetResourceObjectOnRoadPath(
        IReadOnlyList<Vector3> roadPath,
        out ResourceObject resourceObject)
    {
        resourceObject = null;
        if (roadPath == null
            || roadPath.Count == 0
            || settings == null
            || settings.gridCellSize <= 0f)
        {
            return false;
        }

        foreach (Vector3 pathPoint in roadPath)
        {
            Vector2Int cell = WorldPositionToGridCell(pathPoint, settings.gridCellSize);
            if (TryGetResourceObjectAtCell(cell, out resourceObject)
                && resourceObject != null
                && !resourceObject.CanBeRemovedByConstruction)
            {
                return true;
            }
        }

        for (int index = 0; index < roadPath.Count - 1; index++)
        {
            if (TryGetResourceObjectOnRoadSegment(
                    roadPath[index],
                    roadPath[index + 1],
                    out resourceObject))
            {
                return true;
            }
        }

        resourceObject = null;
        return false;
    }

    private bool TryGetEnvironmentObjectOnRoadPath(
        IReadOnlyList<Vector3> roadPath,
        out EnvironmentObject environmentObject)
    {
        environmentObject = null;
        if (roadPath == null
            || roadPath.Count == 0
            || settings == null
            || settings.gridCellSize <= 0f)
        {
            return false;
        }

        foreach (Vector3 pathPoint in roadPath)
        {
            Vector2Int cell = WorldPositionToGridCell(pathPoint, settings.gridCellSize);
            if (TryGetEnvironmentObjectAtCell(cell, out environmentObject))
            {
                return true;
            }
        }

        for (int index = 0; index < roadPath.Count - 1; index++)
        {
            Vector2 start = roadPath[index];
            Vector2 end = roadPath[index + 1];
            foreach (KeyValuePair<Vector2Int, HashSet<EnvironmentObject>> occupiedCell
                in environmentObjectsByCell)
            {
                if (!SegmentIntersectsCell(
                        start,
                        end,
                        occupiedCell.Key,
                        settings.gridCellSize))
                {
                    continue;
                }

                foreach (EnvironmentObject candidate in occupiedCell.Value)
                {
                    if (candidate != null)
                    {
                        environmentObject = candidate;
                        return true;
                    }
                }
            }
        }

        environmentObject = null;
        return false;
    }

    private bool TryGetResourceObjectOnRoadSegment(
        Vector3 startPosition,
        Vector3 endPosition,
        out ResourceObject resourceObject)
    {
        resourceObject = null;
        if (settings == null || settings.gridCellSize <= 0f)
        {
            return false;
        }

        Vector2 start = startPosition;
        Vector2 end = endPosition;
        float gridCellSize = settings.gridCellSize;
        foreach (KeyValuePair<Vector2Int, HashSet<ResourceObject>> occupiedCell in resourceObjectsByCell)
        {
            if (!SegmentIntersectsCell(start, end, occupiedCell.Key, gridCellSize))
            {
                continue;
            }

            foreach (ResourceObject candidate in occupiedCell.Value)
            {
                if (candidate == null || !candidate.CanBeRemovedByConstruction)
                {
                    resourceObject = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    public bool TryGetClosestRoadPoint(
        Vector3 position,
        out Vector3 closestPoint,
        out float distance)
    {
        bool foundSegment = TryGetClosestRoadSegment(
            position,
            out _,
            out _,
            out closestPoint,
            out distance);
        return foundSegment;
    }

    public bool TryGetClosestReachableRoadPoint(
        Vector3 position,
        bool prioritizeRoads,
        out Vector3 closestPoint,
        out float distance,
        out PathResult selectedPath)
    {
        closestPoint = Vector3.zero;
        distance = float.PositiveInfinity;
        selectedPath = null;
        List<KeyValuePair<float, Vector3>> candidates = new List<KeyValuePair<float, Vector3>>();
        foreach (RoadRecord road in roads)
        {
            if (road == null || road.keyPoints == null)
            {
                continue;
            }

            for (int index = 0; index < road.keyPoints.Count - 1; index++)
            {
                Vector3 segmentStart = road.keyPoints[index];
                Vector3 segmentEnd = road.keyPoints[index + 1];
                Vector2 segment = (Vector2)(segmentEnd - segmentStart);
                float segmentLengthSquared = segment.sqrMagnitude;
                if (segmentLengthSquared <= Mathf.Epsilon)
                {
                    continue;
                }

                float interpolation = Mathf.Clamp01(
                    Vector2.Dot((Vector2)(position - segmentStart), segment)
                    / segmentLengthSquared);
                Vector3 candidate = Vector3.Lerp(segmentStart, segmentEnd, interpolation);
                float straightLineDistance = Vector2.Distance(position, candidate);
                candidates.Add(new KeyValuePair<float, Vector3>(
                    straightLineDistance,
                    candidate));
            }
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        Vector3 fallbackPoint = Vector3.zero;
        PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(settings.targetPathSearchCandidateLimit, candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            Vector3 candidate = candidates[index].Value;
            if (!TryFindPath(
                    position,
                    candidate,
                    0f,
                    out PathResult candidatePath,
                    prioritizeRoads)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            float detourRatio = GetTargetPathDetourRatio(candidatePath);
            if (IsPathWithinTargetDetourRatio(candidatePath))
            {
                closestPoint = candidate;
                distance = candidates[index].Key;
                selectedPath = candidatePath;
                return true;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackPoint = candidate;
                fallbackPath = candidatePath;
            }
        }

        if (fallbackPath != null)
        {
            closestPoint = fallbackPoint;
            distance = Vector2.Distance(position, fallbackPoint);
            selectedPath = fallbackPath;
        }

        return selectedPath != null;
    }

    public bool TryGetRoadWanderTarget(
        Vector3 position,
        float maxTravelDistance,
        out Vector3 target)
    {
        target = Vector3.zero;
        if (maxTravelDistance <= 0f)
        {
            return false;
        }

        if (!TryGetClosestRoadSegment(
                position,
                out Vector3 closestSegmentStart,
                out Vector3 closestSegmentEnd,
                out Vector3 closestPoint,
                out _))
        {
            return false;
        }

        Vector2 segmentDirection = (Vector2)(closestSegmentEnd - closestSegmentStart);
        float segmentLength = segmentDirection.magnitude;
        if (segmentLength <= Mathf.Epsilon)
        {
            return false;
        }

        segmentDirection /= segmentLength;
        float distanceAlongSegment = Vector2.Dot(
            (Vector2)(closestPoint - closestSegmentStart),
            segmentDirection);
        bool moveForward = UnityEngine.Random.value >= 0.5f;
        float availableDistance = moveForward
            ? segmentLength - distanceAlongSegment
            : distanceAlongSegment;
        if (availableDistance <= 0.01f)
        {
            moveForward = !moveForward;
            availableDistance = moveForward
                ? segmentLength - distanceAlongSegment
                : distanceAlongSegment;
        }

        float travelDistance = Mathf.Min(maxTravelDistance, availableDistance);
        if (travelDistance <= 0.01f)
        {
            target = closestPoint;
            return true;
        }

        float directionSign = moveForward ? 1f : -1f;
        Vector2 target2D = (Vector2)closestSegmentStart
            + segmentDirection * (distanceAlongSegment + directionSign * travelDistance);
        target = new Vector3(target2D.x, target2D.y, closestPoint.z);
        return true;
    }

    private bool TryGetClosestRoadSegment(
        Vector3 position,
        out Vector3 closestSegmentStart,
        out Vector3 closestSegmentEnd,
        out Vector3 closestPoint,
        out float distance)
    {
        closestSegmentStart = Vector3.zero;
        closestSegmentEnd = Vector3.zero;
        closestPoint = Vector3.zero;
        distance = float.PositiveInfinity;
        float closestDistanceSquared = float.PositiveInfinity;
        Vector2 position2D = position;

        foreach (RoadRecord road in roads)
        {
            if (road == null || road.keyPoints == null)
            {
                continue;
            }

            for (int index = 0; index < road.keyPoints.Count - 1; index++)
            {
                Vector3 segmentStart = road.keyPoints[index];
                Vector3 segmentEnd = road.keyPoints[index + 1];
                Vector2 segment = (Vector2)(segmentEnd - segmentStart);
                float segmentLengthSquared = segment.sqrMagnitude;
                if (segmentLengthSquared <= Mathf.Epsilon)
                {
                    continue;
                }

                float interpolation = Mathf.Clamp01(
                    Vector2.Dot(position2D - (Vector2)segmentStart, segment)
                    / segmentLengthSquared);
                Vector3 candidate = Vector3.Lerp(segmentStart, segmentEnd, interpolation);
                float distanceSquared = (position2D - (Vector2)candidate).sqrMagnitude;
                if (distanceSquared < closestDistanceSquared - 0.0001f)
                {
                    closestDistanceSquared = distanceSquared;
                    closestSegmentStart = segmentStart;
                    closestSegmentEnd = segmentEnd;
                    closestPoint = candidate;
                }
            }
        }

        if (float.IsPositiveInfinity(closestDistanceSquared))
        {
            return false;
        }

        distance = Mathf.Sqrt(closestDistanceSquared);
        return true;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogError("Only one MapManager can be active at a time.", this);
            enabled = false;
            return;
        }

        instance = this;
        droppedLoot.Clear();
        DroppedLootRevision++;
        roadKeyPoints.Clear();
        roads.Clear();
        roadCells.Clear();
        waterCells.Clear();
        fordWalkableCells.Clear();
        occupiedPlacementCells.Clear();
        occupiedPlacementCellsFrame = -1;
        generatedRivers.Clear();
        waterTileObjects.Clear();
        resourceObjectsByCell.Clear();
        registeredResourceObjects.Clear();
        environmentObjectsByCell.Clear();
        registeredEnvironmentObjects.Clear();
        outcropInstances.Clear();
        claimedHouseCells.Clear();
        communityStorageCells.Clear();
        communityStorages.Clear();
        activeConstructionSites.Clear();
        communityStorageIconInstances.Clear();
        runtimeEnvironmentSpawnDefinitions.Clear();
        runtimeEnvironmentSpawnTimers.Clear();
        loggedRuntimeEnvironmentSpawnPositionFailures.Clear();
        loggedMissingCommunityStoragePrefab = false;
        housePlotQueue.Clear();
        claimedHousePlots.Clear();
        claimedWorkplacePlots.Clear();
        workplacePlotObjects.Clear();
        startedWorkplacePlots.Clear();
        claimedWorkplaceHouses.Clear();
        completedHouseObjects.Clear();
        availableHouses.Clear();

        GameData gameData = GameData.Instance;
        settings = gameData.mapSettings;
        houseStorageCapacity = gameData.houseSettings != null
            ? gameData.houseSettings.storageCapacity
            : 0;
        communityStorageSettings = gameData.communityStorageSettings;
        droppedLootSettings = gameData.droppedLootSettings;
        if (settings == null)
        {
            Debug.LogError("Map settings could not be loaded from GameData.", this);
            enabled = false;
            return;
        }

        if (communityStorageSettings == null
            || communityStorageSettings.maximumAmountPerStorage <= 0
            || communityStorageSettings.unitsPerAdditionalIcon <= 0)
        {
            Debug.LogError(
                "Community storage settings must define a positive per-storage capacity and icon threshold.",
                this);
            enabled = false;
            return;
        }

        if (droppedLootSettings == null
            || droppedLootSettings.lifetimeSeconds <= 0f
            || droppedLootSettings.pickupDistance <= 0f)
        {
            Debug.LogError(
                "Dropped loot settings must define a positive lifetime and pickup distance.",
                this);
            enabled = false;
            return;
        }

        if (houseStorageCapacity <= 0)
        {
            Debug.LogError("House settings must define a positive storage capacity.", this);
            enabled = false;
            return;
        }

        loggedMissingCommunityStorageIconManager = false;
        mapCamera = UnityEngine.Camera.main;
        if (!InitializeWaterCells())
        {
            enabled = false;
        }
    }

    private void Update()
    {
        UpdateRuntimeResourceSpawning();
        UpdateRuntimeEnvironmentSpawning();
        UpdatePathComponentCacheBuild();
        ProcessNextPathfindingRequest(villagerPathfindingQueue);
        ProcessNextPathfindingRequest(monsterPathfindingQueue);
        if (!IsWorldInteractionActive)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
        {
            StopWorldInteraction();
            return;
        }

        if (isRoadBuilding
            && TryGetMouseWorldPosition(Input.mousePosition, out Vector3 mouseWorldPosition))
        {
            UpdateRoadPreview(ResolveRoadEndpoint(mouseWorldPosition));
        }

        if (Input.GetMouseButtonDown(0))
        {
            pointerDownPosition = Input.mousePosition;
            isTrackingClick = !IsPointerOverUI();
        }

        if (Input.GetMouseButtonUp(0))
        {
            bool isClick = isTrackingClick
                && Vector2.Distance(pointerDownPosition, Input.mousePosition) <= settings.clickDragThresholdPixels
                && !IsPointerOverUI();
            isTrackingClick = false;

            if (isClick && TryGetMouseWorldPosition(Input.mousePosition, out mouseWorldPosition))
            {
                if (isRoadBuilding)
                {
                    HandleRoadClick(ResolveRoadEndpoint(mouseWorldPosition), mouseWorldPosition);
                }
                else if (isVillagerSummoning)
                {
                    HandleVillagerSummoningClick(mouseWorldPosition);
                }
            }
        }
    }

    public bool EnqueuePathfindingRequest(
        MonoBehaviour requester,
        string requestKey,
        Action action)
    {
        PathfindingQueueType queueType = requester is Monster
            ? PathfindingQueueType.Monster
            : PathfindingQueueType.Villager;
        return EnqueuePathfindingRequest(queueType, requester, requestKey, action);
    }

    public bool EnqueuePathfindingRequest(
        PathfindingQueueType queueType,
        MonoBehaviour requester,
        string requestKey,
        Action action)
    {
        if (requester == null
            || string.IsNullOrWhiteSpace(requestKey)
            || action == null)
        {
            Debug.LogError(
                "Pathfinding requests require an active requester, key, and action.",
                this);
            return false;
        }

        PathfindingRequestQueue queue = GetPathfindingRequestQueue(queueType);
        if (queue == null)
        {
            Debug.LogError("A pathfinding request requires a valid queue type.", this);
            return false;
        }

        foreach (PathfindingRequest request in queue.requests)
        {
            if (request.requester == requester && request.key == requestKey)
            {
                request.action = action;
                return true;
            }
        }

        queue.requests.Add(new PathfindingRequest
        {
            requester = requester,
            key = requestKey,
            action = action
        });
        return true;
    }

    public void CancelPathfindingRequests(MonoBehaviour requester)
    {
        if (requester == null)
        {
            return;
        }

        CancelPathfindingRequests(villagerPathfindingQueue, requester);
        CancelPathfindingRequests(monsterPathfindingQueue, requester);
    }

    public void CancelPathfindingRequest(MonoBehaviour requester, string requestKey)
    {
        if (requester == null || string.IsNullOrWhiteSpace(requestKey))
        {
            return;
        }

        CancelPathfindingRequest(villagerPathfindingQueue, requester, requestKey);
        CancelPathfindingRequest(monsterPathfindingQueue, requester, requestKey);
    }

    public bool HasQueuedPathfindingRequest(MonoBehaviour requester)
    {
        if (requester == null)
        {
            return false;
        }

        return HasQueuedPathfindingRequest(villagerPathfindingQueue, requester)
            || HasQueuedPathfindingRequest(monsterPathfindingQueue, requester);
    }

    public bool TryExecuteCombatPathfindingRequest(
        Combatant requester,
        Action action)
    {
        if (requester == null
            || !requester.isActiveAndEnabled
            || !requester.IsCombatEngaged
            || action == null)
        {
            Debug.LogError(
                "Direct combat pathfinding requires an active combatant and an action.",
                this);
            return false;
        }

        if (settings == null)
        {
            Debug.LogError(
                "Direct combat pathfinding requires loaded map settings.",
                this);
            return false;
        }

        if (!requester.TryBeginDirectPathfindingRequest(
                settings.combatPathfindingRequestCooldownSeconds))
        {
            return false;
        }

        ExecutePathfindingAction(action);
        return true;
    }

    private static void CancelPathfindingRequests(
        PathfindingRequestQueue queue,
        MonoBehaviour requester)
    {
        for (int index = queue.requests.Count - 1; index >= 0; index--)
        {
            if (queue.requests[index].requester == requester)
            {
                queue.requests.RemoveAt(index);
            }
        }
    }

    private static void CancelPathfindingRequest(
        PathfindingRequestQueue queue,
        MonoBehaviour requester,
        string requestKey)
    {
        for (int index = queue.requests.Count - 1; index >= 0; index--)
        {
            PathfindingRequest request = queue.requests[index];
            if (request.requester == requester && request.key == requestKey)
            {
                queue.requests.RemoveAt(index);
            }
        }
    }

    private static bool HasQueuedPathfindingRequest(
        PathfindingRequestQueue queue,
        MonoBehaviour requester)
    {
        foreach (PathfindingRequest request in queue.requests)
        {
            if (request.requester == requester)
            {
                return true;
            }
        }

        return false;
    }

    private PathfindingRequestQueue GetPathfindingRequestQueue(
        PathfindingQueueType queueType)
    {
        switch (queueType)
        {
            case PathfindingQueueType.Villager:
                return villagerPathfindingQueue;
            case PathfindingQueueType.Monster:
                return monsterPathfindingQueue;
            default:
                return null;
        }
    }

    private void ProcessNextPathfindingRequest(PathfindingRequestQueue queue)
    {
        if (queue.isExecuting
            || settings == null
            || Time.time < queue.nextExecutionTime)
        {
            return;
        }

        while (queue.requests.Count > 0)
        {
            PathfindingRequest request = queue.requests[0];
            queue.requests.RemoveAt(0);
            if (request.requester == null || !request.requester.isActiveAndEnabled)
            {
                continue;
            }

            queue.nextExecutionTime = Time.time + settings.pathfindingRequestIntervalSeconds;
            queue.isExecuting = true;
            try
            {
                ExecutePathfindingAction(request.action);
            }
            finally
            {
                queue.isExecuting = false;
            }

            return;
        }
    }

    private void ExecutePathfindingAction(Action action)
    {
        pathfindingExecutionDepth++;
        try
        {
            action();
        }
        finally
        {
            pathfindingExecutionDepth--;
        }
    }

    private void SpawnResourceObjects()
    {
        ResourceObjectDefinition[] definitions = GameData.Instance.resourceObjectDefinitions;
        if (definitions == null)
        {
            Debug.LogError("Resource object definitions could not be loaded from GameData.", this);
            return;
        }

        foreach (ResourceObjectDefinition definition in definitions)
        {
            SpawnResourceObjects(definition);
        }
    }

    private void SpawnResourceObjects(ResourceObjectDefinition definition)
    {
        if (definition == null)
        {
            Debug.LogError("A resource object definition is missing.", this);
            return;
        }

        if (definition.spawnSettings == null)
        {
            return;
        }

        MapObjectSpawnSettings spawnSettings = definition.spawnSettings;
        if (spawnSettings.count == 0)
        {
            return;
        }

        if (mapSize.x <= 0f
            || mapSize.y <= 0f
            || spawnSettings.edgePadding < 0f
            || spawnSettings.edgePadding * 2f >= mapSize.x
            || spawnSettings.edgePadding * 2f >= mapSize.y
            || spawnSettings.minimumSpacing < 0f
            || spawnSettings.placementAttemptsPerObject < 1
            || spawnSettings.scaleRange.x <= 0f
            || spawnSettings.scaleRange.y < spawnSettings.scaleRange.x)
        {
            Debug.LogError("Resource object spawn settings are invalid for '" + definition.id + "'.", this);
            return;
        }

        GameObject prefab = GetResourceObjectPrefab();
        if (prefab == null)
        {
            Debug.LogError(
                "No shared resource object prefab is assigned.",
                this);
            return;
        }

        if (prefab.GetComponent<ResourceObject>() == null)
        {
            Debug.LogError(
                "The prefab for resource object '" + definition.id
                + "' must have a ResourceObject component.",
                this);
            return;
        }

        if (settings == null || settings.gridCellSize <= 0f)
        {
            Debug.LogError("A positive gridCellSize is required to place resource objects on map cells.", this);
            return;
        }

        System.Random random = new System.Random(
            spawnSettings.randomSeed == 0 ? Environment.TickCount : spawnSettings.randomSeed);
        float gridCellSize = settings.gridCellSize;
        Vector2 halfMapSize = mapSize * 0.5f;
        Vector2 spawnCenter = transform.position;
        float minX = spawnCenter.x - halfMapSize.x + spawnSettings.edgePadding;
        float maxX = spawnCenter.x + halfMapSize.x - spawnSettings.edgePadding;
        float minY = spawnCenter.y - halfMapSize.y + spawnSettings.edgePadding;
        float maxY = spawnCenter.y + halfMapSize.y - spawnSettings.edgePadding;
        int minCellX = Mathf.CeilToInt(minX / gridCellSize);
        int maxCellX = Mathf.FloorToInt(maxX / gridCellSize);
        int minCellY = Mathf.CeilToInt(minY / gridCellSize);
        int maxCellY = Mathf.FloorToInt(maxY / gridCellSize);

        if (minCellX > maxCellX || minCellY > maxCellY)
        {
            Debug.LogError(
                "The map is too small to contain grid cells for resource object '" + definition.id + "'.",
                this);
            return;
        }

        float minimumDistanceSquared = spawnSettings.minimumSpacing * spawnSettings.minimumSpacing;
        HashSet<Vector2Int> occupiedCells = new HashSet<Vector2Int>(resourceObjectsByCell.Keys);
        occupiedCells.UnionWith(waterCells);
        List<Vector3> existingResourcePositions = new List<Vector3>();
        foreach (ResourceObject existingResource in registeredResourceObjects)
        {
            if (existingResource != null)
            {
                existingResourcePositions.Add(existingResource.transform.position);
            }
        }

        int spawnedCount = 0;

        for (int objectIndex = 0; objectIndex < spawnSettings.count; objectIndex++)
        {
            bool foundPosition = false;
            Vector2Int cell = Vector2Int.zero;
            Vector3 cellPosition = Vector3.zero;

            for (int attempt = 0; attempt < spawnSettings.placementAttemptsPerObject; attempt++)
            {
                cell = new Vector2Int(
                    random.Next(minCellX, maxCellX + 1),
                    random.Next(minCellY, maxCellY + 1));

                if (occupiedCells.Contains(cell))
                {
                    continue;
                }

                cellPosition = GridCellToGridIntersectionPosition(cell, gridCellSize);
                cellPosition.z = transform.position.z;
                bool isTooClose = false;
                foreach (Vector3 existingPosition in existingResourcePositions)
                {
                    if ((cellPosition - existingPosition).sqrMagnitude < minimumDistanceSquared)
                    {
                        isTooClose = true;
                        break;
                    }
                }

                if (!isTooClose)
                {
                    foundPosition = true;
                    break;
                }
            }

            if (!foundPosition)
            {
                continue;
            }

            float rotation = spawnSettings.randomizeRotation
                ? RandomRange(random, 0f, 360f)
                : 0f;
            float scale = RandomRange(random, spawnSettings.scaleRange.x, spawnSettings.scaleRange.y);
            if (!TryCreateResourceObject(
                    definition,
                    prefab,
                    cellPosition,
                    Quaternion.Euler(0f, 0f, rotation),
                    false,
                    Vector3.zero,
                    scale,
                    out ResourceObject resourceObject,
                    definition.finalStage))
            {
                continue;
            }

            if (!TryRegisterResourceObject(resourceObject, cell))
            {
                Debug.LogError(
                    "Could not register resource object '" + definition.id + "' on its occupied cells.",
                    resourceObject);
                Destroy(resourceObject.gameObject);
                continue;
            }

            foreach (Vector2Int occupiedCell in resourceObject.OccupiedGridCells)
            {
                occupiedCells.Add(occupiedCell);
            }

            existingResourcePositions.Add(resourceObject.transform.position);
            PathfindingRevision++;
            spawnedCount++;
        }

        if (spawnedCount < spawnSettings.count)
        {
            Debug.LogWarning(
                "Placed " + spawnedCount + " of " + spawnSettings.count
                + " requested '" + definition.id
                + "' resource objects. Increase the map size or placement attempts, or reduce minimum spacing.",
                this);
        }
    }

    private void SpawnEnvironmentObjects()
    {
        EnvironmentObjectDefinition[] definitions =
            GameData.Instance.environmentObjectDefinitions;
        if (definitions == null)
        {
            Debug.LogError(
                "Environment object definitions could not be loaded from GameData.",
                this);
            return;
        }

        foreach (EnvironmentObjectDefinition definition in definitions)
        {
            SpawnEnvironmentObjects(definition);
        }
    }

    private void SpawnEnvironmentObjects(EnvironmentObjectDefinition definition)
    {
        if (definition == null)
        {
            Debug.LogError("An environment object definition is missing.", this);
            return;
        }

        MapObjectSpawnSettings spawnSettings = definition.spawnSettings;
        if (spawnSettings == null || spawnSettings.count == 0)
        {
            return;
        }

        if (mapSize.x <= 0f
            || mapSize.y <= 0f
            || spawnSettings.edgePadding < 0f
            || spawnSettings.edgePadding * 2f >= mapSize.x
            || spawnSettings.edgePadding * 2f >= mapSize.y
            || spawnSettings.minimumSpacing < 0f
            || spawnSettings.placementAttemptsPerObject < 1
            || spawnSettings.scaleRange.x <= 0f
            || spawnSettings.scaleRange.y < spawnSettings.scaleRange.x)
        {
            Debug.LogError(
                "Environment object spawn settings are invalid for '"
                + definition.id + "'.",
                this);
            return;
        }

        GameObject prefab = GetEnvironmentObjectPrefab();
        if (prefab == null || prefab.GetComponent<EnvironmentObject>() == null)
        {
            Debug.LogError(
                "Environment object '" + definition.id
                + "' requires the environment object prefab with an EnvironmentObject component.",
                this);
            return;
        }

        if (settings == null || settings.gridCellSize <= 0f)
        {
            Debug.LogError(
                "A positive gridCellSize is required to place environment objects.",
                this);
            return;
        }

        System.Random random = new System.Random(
            spawnSettings.randomSeed == 0
                ? Environment.TickCount
                : spawnSettings.randomSeed);
        float gridCellSize = settings.gridCellSize;
        Vector2 halfMapSize = mapSize * 0.5f;
        Vector2 spawnCenter = transform.position;
        float minX = spawnCenter.x - halfMapSize.x + spawnSettings.edgePadding;
        float maxX = spawnCenter.x + halfMapSize.x - spawnSettings.edgePadding;
        float minY = spawnCenter.y - halfMapSize.y + spawnSettings.edgePadding;
        float maxY = spawnCenter.y + halfMapSize.y - spawnSettings.edgePadding;
        int minCellX = Mathf.CeilToInt(minX / gridCellSize);
        int maxCellX = Mathf.FloorToInt(maxX / gridCellSize);
        int minCellY = Mathf.CeilToInt(minY / gridCellSize);
        int maxCellY = Mathf.FloorToInt(maxY / gridCellSize);
        if (minCellX > maxCellX || minCellY > maxCellY)
        {
            Debug.LogError(
                "The map is too small to contain grid cells for environment object '"
                + definition.id + "'.",
                this);
            return;
        }

        float minimumDistanceSquared =
            spawnSettings.minimumSpacing * spawnSettings.minimumSpacing;
        List<Vector3> existingObjectPositions = new List<Vector3>();
        foreach (ResourceObject resourceObject in registeredResourceObjects)
        {
            if (resourceObject != null)
            {
                existingObjectPositions.Add(resourceObject.transform.position);
            }
        }

        foreach (EnvironmentObject environmentObject in registeredEnvironmentObjects)
        {
            if (environmentObject != null)
            {
                existingObjectPositions.Add(environmentObject.transform.position);
            }
        }

        if (definition.placementMode == EnvironmentObjectPlacementMode.RiverCrossing)
        {
            SpawnRiverCrossingEnvironmentObjects(
                definition,
                prefab,
                spawnSettings,
                random,
                gridCellSize,
                minimumDistanceSquared,
                existingObjectPositions);
            return;
        }

        int spawnedCount = 0;
        for (int objectIndex = 0; objectIndex < spawnSettings.count; objectIndex++)
        {
            bool foundPosition = false;
            Vector2Int cell = Vector2Int.zero;
            Vector3 cellPosition = Vector3.zero;

            for (int attempt = 0;
                attempt < spawnSettings.placementAttemptsPerObject;
                attempt++)
            {
                cell = new Vector2Int(
                    random.Next(minCellX, maxCellX + 1),
                    random.Next(minCellY, maxCellY + 1));
                if (IsCellOccupiedForResourceSpawn(cell))
                {
                    continue;
                }

                cellPosition = GridCellToGridIntersectionPosition(cell, gridCellSize);
                cellPosition.z = transform.position.z;
                bool isTooClose = false;
                foreach (Vector3 existingPosition in existingObjectPositions)
                {
                    if ((cellPosition - existingPosition).sqrMagnitude
                        < minimumDistanceSquared)
                    {
                        isTooClose = true;
                        break;
                    }
                }

                if (!isTooClose)
                {
                    foundPosition = true;
                    break;
                }
            }

            if (!foundPosition)
            {
                continue;
            }

            float rotation = spawnSettings.randomizeRotation
                ? RandomRange(random, 0f, 360f)
                : 0f;
            float scale = RandomRange(
                random,
                spawnSettings.scaleRange.x,
                spawnSettings.scaleRange.y);
            int stage = random.Next(definition.initialStage, definition.finalStage + 1);
            if (!TryCreateEnvironmentObject(
                    definition,
                    prefab,
                    cellPosition,
                    Quaternion.Euler(0f, 0f, rotation),
                    false,
                    Vector3.zero,
                    scale,
                    out EnvironmentObject environmentObject,
                    stage))
            {
                continue;
            }

            if (!environmentObject.TryGetOccupiedGridCells(
                    gridCellSize,
                    out Vector2Int[] occupiedCells,
                    cell))
            {
                Debug.LogError(
                    "Could not calculate occupied cells for environment object '"
                    + definition.id + "'.",
                    environmentObject);
                Destroy(environmentObject.gameObject);
                continue;
            }

            bool overlaps = false;
            foreach (Vector2Int occupiedCell in occupiedCells)
            {
                if (IsCellOccupiedForResourceSpawn(occupiedCell))
                {
                    overlaps = true;
                    break;
                }
            }

            if (overlaps || !TryRegisterEnvironmentObject(environmentObject, cell))
            {
                Destroy(environmentObject.gameObject);
                continue;
            }

            PathfindingRevision++;
            existingObjectPositions.Add(environmentObject.transform.position);
            spawnedCount++;
        }

        if (spawnedCount < spawnSettings.count)
        {
            Debug.LogWarning(
                "Placed " + spawnedCount + " of " + spawnSettings.count
                + " requested environment objects for '" + definition.id
                + "'. Increase placement attempts or reduce count/spacing.",
                this);
        }
    }

    private void SpawnRiverCrossingEnvironmentObjects(
        EnvironmentObjectDefinition definition,
        GameObject prefab,
        MapObjectSpawnSettings spawnSettings,
        System.Random random,
        float gridCellSize,
        float minimumDistanceSquared,
        List<Vector3> existingObjectPositions)
    {
        int spawnedCount = 0;
        for (int objectIndex = 0; objectIndex < spawnSettings.count; objectIndex++)
        {
            if (generatedRivers.Count == 0)
            {
                break;
            }

            GeneratedRiver river = generatedRivers[objectIndex % generatedRivers.Count];
            if (!TrySpawnRiverCrossingOnRiver(
                    definition,
                    prefab,
                    spawnSettings,
                    river,
                    random,
                    gridCellSize,
                    minimumDistanceSquared,
                    existingObjectPositions,
                    out EnvironmentObject environmentObject))
            {
                continue;
            }

            existingObjectPositions.Add(environmentObject.transform.position);
            spawnedCount++;
        }

        if (spawnedCount < spawnSettings.count)
        {
            Debug.LogWarning(
                "Placed " + spawnedCount + " of " + spawnSettings.count
                + " requested river crossings for '" + definition.id
                + "'. Check that the configured scale covers the river width and increase placement attempts.",
                this);
        }
    }

    private bool TrySpawnRiverCrossingOnRiver(
        EnvironmentObjectDefinition definition,
        GameObject prefab,
        MapObjectSpawnSettings spawnSettings,
        GeneratedRiver river,
        System.Random random,
        float gridCellSize,
        float minimumDistanceSquared,
        List<Vector3> existingObjectPositions,
        out EnvironmentObject spawnedObject)
    {
        spawnedObject = null;
        if (river == null || river.centerline == null || river.centerline.Count < 3)
        {
            return false;
        }

        for (int attempt = 0; attempt < spawnSettings.placementAttemptsPerObject; attempt++)
        {
            int centerlineIndex = random.Next(1, river.centerline.Count - 1);
            Vector2Int cell = river.centerline[centerlineIndex];
            Vector2 flowDirection = (Vector2)(
                river.centerline[centerlineIndex + 1]
                - river.centerline[centerlineIndex - 1]);
            if (flowDirection.sqrMagnitude <= Mathf.Epsilon)
            {
                continue;
            }

            flowDirection.Normalize();
            float rotation = Mathf.Atan2(flowDirection.y, flowDirection.x) * Mathf.Rad2Deg;
            Vector3 position = GridCellToWorldPosition(cell, gridCellSize);
            position.z = transform.position.z;
            bool isTooClose = false;
            foreach (Vector3 existingPosition in existingObjectPositions)
            {
                if ((position - existingPosition).sqrMagnitude < minimumDistanceSquared)
                {
                    isTooClose = true;
                    break;
                }
            }

            if (isTooClose)
            {
                continue;
            }

            float scale = RandomRange(
                random,
                spawnSettings.scaleRange.x,
                spawnSettings.scaleRange.y);
            int stage = random.Next(definition.initialStage, definition.finalStage + 1);
            if (!TryCreateEnvironmentObject(
                    definition,
                    prefab,
                    position,
                    Quaternion.Euler(0f, 0f, rotation),
                    false,
                    Vector3.zero,
                    scale,
                    out EnvironmentObject candidate,
                    stage))
            {
                continue;
            }

            if (!TryCenterEnvironmentObjectVisual(candidate, position)
                || !candidate.TryGetOccupiedGridCells(
                        gridCellSize,
                        out Vector2Int[] occupiedCells,
                        cell))
            {
                Destroy(candidate.gameObject);
                continue;
            }

            if (!TryGetRiverCrossingWaterCells(
                    cell,
                    flowDirection,
                    definition.riverCrossingSpanCells,
                    gridCellSize,
                    river.cells,
                    occupiedCells,
                    out Vector2Int[] fordWaterCells))
            {
                Destroy(candidate.gameObject);
                continue;
            }

            bool overlaps = false;
            foreach (Vector2Int occupiedCell in fordWaterCells)
            {
                if (IsCellOccupiedForResourceSpawn(occupiedCell, true, null, true)
                    || fordWalkableCells.Contains(occupiedCell))
                {
                    overlaps = true;
                    break;
                }
            }

            if (overlaps
                || !TryRegisterEnvironmentObject(candidate, cell, river.cells))
            {
                Destroy(candidate.gameObject);
                continue;
            }

            PathfindingRevision++;
            spawnedObject = candidate;
            return true;
        }

        return false;
    }

    private bool TryGetRiverCrossingWaterCells(
        Vector2Int centerCell,
        Vector2 flowDirection,
        int spanCells,
        float gridCellSize,
        IEnumerable<Vector2Int> riverCells,
        Vector2Int[] spriteBoundsCells,
        out Vector2Int[] fordWaterCells)
    {
        fordWaterCells = null;
        if (spanCells <= 0
            || gridCellSize <= 0f
            || flowDirection.sqrMagnitude <= Mathf.Epsilon
            || riverCells == null
            || spriteBoundsCells == null)
        {
            return false;
        }

        flowDirection.Normalize();
        Vector3 center = GridCellToWorldPosition(centerCell, gridCellSize);
        float halfSpan = spanCells * gridCellSize * 0.5f;
        float centerOffset = spanCells % 2 == 0 ? gridCellSize * 0.5f : 0f;
        float minimumFlowOffset = centerOffset - halfSpan;
        float maximumFlowOffset = centerOffset + halfSpan;
        List<Vector2Int> coveredWaterCells = new List<Vector2Int>();
        foreach (Vector2Int riverCell in riverCells)
        {
            if (!waterCells.Contains(riverCell))
            {
                continue;
            }

            Vector3 riverCellPosition = GridCellToWorldPosition(riverCell, gridCellSize);
            Vector2 offset = riverCellPosition - center;
            float flowOffset = Vector2.Dot(offset, flowDirection);
            if (flowOffset < minimumFlowOffset || flowOffset >= maximumFlowOffset)
            {
                continue;
            }

            if (!IsCellInsideMap(riverCell)
                || !ArrayContains(spriteBoundsCells, riverCell))
            {
                return false;
            }

            coveredWaterCells.Add(riverCell);
        }

        if (coveredWaterCells.Count == 0)
        {
            return false;
        }

        fordWaterCells = coveredWaterCells.ToArray();
        return true;
    }

    private static bool TryCenterEnvironmentObjectVisual(
        EnvironmentObject environmentObject,
        Vector3 targetVisualCenter)
    {
        if (environmentObject == null)
        {
            return false;
        }

        SpriteRenderer visualRenderer =
            environmentObject.GetComponentInChildren<SpriteRenderer>();
        if (visualRenderer == null)
        {
            return false;
        }

        Vector3 visualOffset = visualRenderer.bounds.center
            - environmentObject.transform.position;
        environmentObject.transform.position = targetVisualCenter - visualOffset;
        return true;
    }

    private void SpawnOutcrops()
    {
        OutcropDefinition[] definitions = GameData.Instance.outcropDefinitions;
        if (definitions == null)
        {
            Debug.LogError("Outcrop definitions could not be loaded from GameData.", this);
            return;
        }

        foreach (OutcropDefinition definition in definitions)
        {
            SpawnOutcrops(definition);
        }
    }

    private void SpawnOutcrops(OutcropDefinition definition)
    {
        if (definition == null
            || definition.prefab == null
            || definition.spawnSettings == null
            || definition.resourceObjects == null
            || definition.resourceObjects.Length == 0)
        {
            Debug.LogError("An outcrop definition is incomplete.", this);
            return;
        }

        OutcropSpawnSettings spawnSettings = definition.spawnSettings;
        if (spawnSettings.count == 0)
        {
            return;
        }

        if (settings == null
            || settings.gridCellSize <= 0f
            || mapSize.x <= 0f
            || mapSize.y <= 0f
            || spawnSettings.edgePadding * 2f >= mapSize.x
            || spawnSettings.edgePadding * 2f >= mapSize.y)
        {
            Debug.LogError("Outcrop spawn settings are invalid for '" + definition.id + "'.", this);
            return;
        }

        System.Random random = new System.Random(
            spawnSettings.randomSeed == 0
                ? Environment.TickCount
                : spawnSettings.randomSeed);
        float gridCellSize = settings.gridCellSize;
        Vector2 mapMinimum = (Vector2)transform.position - mapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)transform.position + mapSize * 0.5f;
        int minimumCellX = Mathf.CeilToInt(
            (mapMinimum.x + spawnSettings.edgePadding) / gridCellSize);
        int maximumCellX = Mathf.FloorToInt(
            (mapMaximum.x - spawnSettings.edgePadding) / gridCellSize);
        int minimumCellY = Mathf.CeilToInt(
            (mapMinimum.y + spawnSettings.edgePadding) / gridCellSize);
        int maximumCellY = Mathf.FloorToInt(
            (mapMaximum.y - spawnSettings.edgePadding) / gridCellSize);
        if (minimumCellX > maximumCellX || minimumCellY > maximumCellY)
        {
            Debug.LogError("The map is too small to place outcrops.", this);
            return;
        }

        float minimumDistanceSquared =
            spawnSettings.minimumSpacing * spawnSettings.minimumSpacing;
        List<Vector3> spawnedOutcropPositions = new List<Vector3>();
        int spawnedCount = 0;
        for (int outcropIndex = 0; outcropIndex < spawnSettings.count; outcropIndex++)
        {
            OutcropInstance outcrop = Instantiate(
                definition.prefab,
                transform.position,
                Quaternion.identity,
                transform).GetComponent<OutcropInstance>();
            if (outcrop == null || !outcrop.Initialize(definition))
            {
                if (outcrop != null)
                {
                    Destroy(outcrop.gameObject);
                }

                Debug.LogError("Could not initialize outcrop '" + definition.id + "'.", this);
                continue;
            }

            float scale = RandomRange(
                random,
                spawnSettings.scaleRange.x,
                spawnSettings.scaleRange.y);
            if (!outcrop.SetResourceScale(new Vector3(
                    spawnSettings.baseResourceScale.x * scale,
                    spawnSettings.baseResourceScale.y * scale,
                    scale)))
            {
                Debug.LogError(
                    "Could not scale resources or refresh ground shadows for outcrop '"
                    + definition.id + "'.",
                    outcrop);
                Destroy(outcrop.gameObject);
                continue;
            }
            bool foundPosition = false;
            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            List<Vector2Int> occupiedCells = new List<Vector2Int>();

            for (int attempt = 0;
                attempt < spawnSettings.placementAttemptsPerOutcrop;
                attempt++)
            {
                Vector2Int candidateCell = new Vector2Int(
                    random.Next(minimumCellX, maximumCellX + 1),
                    random.Next(minimumCellY, maximumCellY + 1));
                position = GridCellToGridIntersectionPosition(candidateCell, gridCellSize);
                position.z = transform.position.z;
                rotation = spawnSettings.randomizeRotation
                    ? Quaternion.Euler(0f, 0f, RandomRange(random, 0f, 360f))
                    : Quaternion.identity;
                outcrop.transform.SetPositionAndRotation(position, rotation);

                bool overlaps = false;
                occupiedCells.Clear();
                HashSet<Vector2Int> outcropCells = new HashSet<Vector2Int>();
                foreach (ResourceObject resourceObject in outcrop.GetResourceObjects())
                {
                    if (resourceObject == null
                        || !resourceObject.TryGetOccupiedGridCells(
                            gridCellSize,
                            out Vector2Int[] resourceCells))
                    {
                        overlaps = true;
                        break;
                    }

                    foreach (Vector2Int resourceCell in resourceCells)
                    {
                        if (!outcropCells.Add(resourceCell))
                        {
                            continue;
                        }

                        occupiedCells.Add(resourceCell);
                        if (!IsCellInsideMap(resourceCell)
                            || IsCellOccupiedForResourceSpawn(resourceCell))
                        {
                            overlaps = true;
                            break;
                        }
                    }

                    if (overlaps)
                    {
                        break;
                    }
                }

                if (overlaps)
                {
                    continue;
                }

                foreach (ResourceObject resourceObject in registeredResourceObjects)
                {
                    if (resourceObject != null
                        && (resourceObject.transform.position - position).sqrMagnitude
                            < minimumDistanceSquared)
                    {
                        overlaps = true;
                        break;
                    }
                }

                for (int existingIndex = 0;
                    existingIndex < spawnedOutcropPositions.Count && !overlaps;
                    existingIndex++)
                {
                    overlaps = (spawnedOutcropPositions[existingIndex] - position).sqrMagnitude
                        < minimumDistanceSquared;
                }

                if (!overlaps)
                {
                    foundPosition = true;
                    break;
                }
            }

            if (!foundPosition)
            {
                Destroy(outcrop.gameObject);
                continue;
            }

            bool registeredAllResources = true;
            foreach (ResourceObject resourceObject in outcrop.GetResourceObjects())
            {
                if (!TryRegisterResourceObject(resourceObject))
                {
                    Debug.LogError(
                        "Could not register a resource object in outcrop '" + definition.id + "'.",
                        outcrop);
                    registeredAllResources = false;
                    break;
                }

                PathfindingRevision++;
                ResourceAvailabilityRevision++;
            }

            if (!registeredAllResources)
            {
                UnregisterOutcropResources(outcrop);
                Destroy(outcrop.gameObject);
                continue;
            }

            spawnedOutcropPositions.Add(position);
            spawnedCount++;
        }

        if (spawnedCount < spawnSettings.count)
        {
            Debug.LogWarning(
                "Placed " + spawnedCount + " of " + spawnSettings.count + " requested '"
                + definition.id + "' outcrops. Increase placement attempts or reduce count/spacing.",
                this);
        }
    }

    private void InitializeRuntimeResourceSpawning()
    {
        runtimeSpawnDefinitions.Clear();
        runtimeSpawnTimers.Clear();
        loggedRuntimeSpawnPositionFailures.Clear();

        ResourceObjectDefinition[] definitions = GameData.Instance.resourceObjectDefinitions;
        if (definitions == null)
        {
            return;
        }

        foreach (ResourceObjectDefinition definition in definitions)
        {
            if (definition == null
                || definition.spawnSettings == null
                || definition.spawnSettings.runtimeSpawning == null
                || definition.spawnSettings.runtimeSpawning.maximumTotalAmount == 0)
            {
                continue;
            }

            runtimeSpawnDefinitions.Add(definition);
            runtimeSpawnTimers[definition] =
                definition.spawnSettings.runtimeSpawning.spawnIntervalSeconds;
        }
    }

    private void ResetRuntimeResourceSpawnTimers()
    {
        foreach (ResourceObjectDefinition definition in runtimeSpawnDefinitions)
        {
            runtimeSpawnTimers[definition] =
                definition.spawnSettings.runtimeSpawning.spawnIntervalSeconds;
        }
    }

    private void UpdateRuntimeResourceSpawning()
    {
        foreach (ResourceObjectDefinition definition in runtimeSpawnDefinitions)
        {
            MapObjectRuntimeSpawningSettings runtimeSettings =
                definition.spawnSettings.runtimeSpawning;
            float timeRemaining = runtimeSpawnTimers[definition] - Time.deltaTime;
            if (timeRemaining > 0f)
            {
                runtimeSpawnTimers[definition] = timeRemaining;
                continue;
            }

            runtimeSpawnTimers[definition] = runtimeSettings.spawnIntervalSeconds;
            TrySpawnRuntimeResourceObject(definition, runtimeSettings);
        }
    }

    private void InitializeRuntimeEnvironmentSpawning()
    {
        runtimeEnvironmentSpawnDefinitions.Clear();
        runtimeEnvironmentSpawnTimers.Clear();
        loggedRuntimeEnvironmentSpawnPositionFailures.Clear();

        EnvironmentObjectDefinition[] definitions =
            GameData.Instance.environmentObjectDefinitions;
        if (definitions == null)
        {
            return;
        }

        foreach (EnvironmentObjectDefinition definition in definitions)
        {
            if (definition == null
                || definition.spawnSettings == null
                || definition.spawnSettings.runtimeSpawning == null
                || definition.spawnSettings.runtimeSpawning.maximumTotalAmount == 0)
            {
                continue;
            }

            runtimeEnvironmentSpawnDefinitions.Add(definition);
            runtimeEnvironmentSpawnTimers[definition] =
                definition.spawnSettings.runtimeSpawning.spawnIntervalSeconds;
        }
    }

    private void ResetRuntimeEnvironmentSpawnTimers()
    {
        foreach (EnvironmentObjectDefinition definition in runtimeEnvironmentSpawnDefinitions)
        {
            runtimeEnvironmentSpawnTimers[definition] =
                definition.spawnSettings.runtimeSpawning.spawnIntervalSeconds;
        }
    }

    private void UpdateRuntimeEnvironmentSpawning()
    {
        foreach (EnvironmentObjectDefinition definition in runtimeEnvironmentSpawnDefinitions)
        {
            MapObjectRuntimeSpawningSettings runtimeSettings =
                definition.spawnSettings.runtimeSpawning;
            float timeRemaining =
                runtimeEnvironmentSpawnTimers[definition] - Time.deltaTime;
            if (timeRemaining > 0f)
            {
                runtimeEnvironmentSpawnTimers[definition] = timeRemaining;
                continue;
            }

            runtimeEnvironmentSpawnTimers[definition] =
                runtimeSettings.spawnIntervalSeconds;
            TrySpawnRuntimeEnvironmentObject(definition, runtimeSettings);
        }
    }

    private void TrySpawnRuntimeEnvironmentObject(
        EnvironmentObjectDefinition definition,
        MapObjectRuntimeSpawningSettings runtimeSettings)
    {
        int environmentObjectCount = 0;
        foreach (EnvironmentObject environmentObject in registeredEnvironmentObjects)
        {
            if (environmentObject != null
                && environmentObject.DefinitionId == definition.id)
            {
                environmentObjectCount++;
            }
        }

        if (environmentObjectCount >= runtimeSettings.maximumTotalAmount)
        {
            return;
        }

        MapObjectSpawnSettings spawnSettings = definition.spawnSettings;
        float gridCellSize = settings != null ? settings.gridCellSize : 0f;
        if (spawnSettings == null
            || settings == null
            || gridCellSize <= 0f
            || mapSize.x <= 0f
            || mapSize.y <= 0f)
        {
            Debug.LogError(
                "Cannot runtime-spawn environment object '" + definition.id
                + "' because its map or spawn settings are invalid.",
                this);
            return;
        }

        if (!TryFindRuntimeObjectSpawnCell(
                spawnSettings,
                gridCellSize,
                out Vector2Int cell,
                out Vector3 position))
        {
            if (loggedRuntimeEnvironmentSpawnPositionFailures.Add(definition))
            {
                Debug.LogWarning(
                    "Could not find an unoccupied cell for runtime-spawned environment object '"
                    + definition.id + "'.",
                    this);
            }

            return;
        }

        GameObject prefab = GetEnvironmentObjectPrefab();
        if (prefab == null || prefab.GetComponent<EnvironmentObject>() == null)
        {
            Debug.LogError(
                "Runtime-spawned environment object '" + definition.id
                + "' requires the environment object prefab with an EnvironmentObject component.",
                this);
            return;
        }

        float rotation = spawnSettings.randomizeRotation
            ? RandomRange(runtimeSpawnRandom, 0f, 360f)
            : 0f;
        float scale = RandomRange(
            runtimeSpawnRandom,
            spawnSettings.scaleRange.x,
            spawnSettings.scaleRange.y);
        int stage = runtimeSpawnRandom.Next(
            definition.initialStage,
            definition.finalStage + 1);
        if (!TryCreateEnvironmentObject(
                definition,
                prefab,
                position,
                Quaternion.Euler(0f, 0f, rotation),
                false,
                Vector3.zero,
                scale,
                out EnvironmentObject gameEnvironmentObject,
                stage))
        {
            return;
        }

        if (!gameEnvironmentObject.TryGetOccupiedGridCells(
                gridCellSize,
                out Vector2Int[] occupiedCells,
                cell))
        {
            Debug.LogError(
                "Could not calculate occupied cells for runtime environment object '"
                + definition.id + "'.",
                gameEnvironmentObject);
            Destroy(gameEnvironmentObject.gameObject);
            return;
        }

        foreach (Vector2Int occupiedCell in occupiedCells)
        {
            if (IsCellOccupiedForResourceSpawn(occupiedCell))
            {
                Destroy(gameEnvironmentObject.gameObject);
                return;
            }
        }

        if (!TryRegisterEnvironmentObject(gameEnvironmentObject, cell))
        {
            Destroy(gameEnvironmentObject.gameObject);
            return;
        }

        PathfindingRevision++;
        loggedRuntimeEnvironmentSpawnPositionFailures.Remove(definition);
    }

    private void TrySpawnRuntimeResourceObject(
        ResourceObjectDefinition definition,
        MapObjectRuntimeSpawningSettings runtimeSettings)
    {
        int resourceObjectCount = 0;
        foreach (ResourceObject resourceObject in registeredResourceObjects)
        {
            if (resourceObject != null && resourceObject.DefinitionId == definition.id)
            {
                resourceObjectCount++;
            }
        }

        if (resourceObjectCount >= runtimeSettings.maximumTotalAmount)
        {
            return;
        }

        MapObjectSpawnSettings spawnSettings = definition.spawnSettings;
        float gridCellSize = settings != null ? settings.gridCellSize : 0f;
        if (spawnSettings == null
            || settings == null
            || gridCellSize <= 0f
            || mapSize.x <= 0f
            || mapSize.y <= 0f)
        {
            Debug.LogError(
                "Cannot runtime-spawn resource object '" + definition.id
                + "' because its map or spawn settings are invalid.",
                this);
            return;
        }

        if (!TryFindRuntimeObjectSpawnCell(
                spawnSettings,
                gridCellSize,
                out Vector2Int cell,
                out Vector3 position))
        {
            if (loggedRuntimeSpawnPositionFailures.Add(definition))
            {
                Debug.LogWarning(
                    "Could not find an unoccupied cell for runtime-spawned resource object '"
                    + definition.id + "'.",
                    this);
            }

            return;
        }

        GameObject prefab = GetResourceObjectPrefab();
        if (prefab == null || prefab.GetComponent<ResourceObject>() == null)
        {
            Debug.LogError(
                "Runtime-spawned resource object '" + definition.id
                + "' requires the shared resource object prefab with a ResourceObject component.",
                this);
            return;
        }

        float rotation = spawnSettings.randomizeRotation
            ? RandomRange(runtimeSpawnRandom, 0f, 360f)
            : 0f;
        float scale = RandomRange(
            runtimeSpawnRandom,
            spawnSettings.scaleRange.x,
            spawnSettings.scaleRange.y);
        if (!TryCreateResourceObject(
                definition,
                prefab,
                position,
                Quaternion.Euler(0f, 0f, rotation),
                false,
                Vector3.zero,
                scale,
                out ResourceObject gameResourceObject,
                definition.initialStage))
        {
            return;
        }

        if (!gameResourceObject.TryGetOccupiedGridCells(
                gridCellSize,
                out Vector2Int[] occupiedCells,
                cell))
        {
            Debug.LogError(
                "Could not calculate occupied cells for runtime resource object '"
                + definition.id + "'.",
                gameResourceObject);
            Destroy(gameResourceObject.gameObject);
            return;
        }

        foreach (Vector2Int occupiedCell in occupiedCells)
        {
            if (IsCellOccupiedForResourceSpawn(occupiedCell))
            {
                Destroy(gameResourceObject.gameObject);
                return;
            }
        }

        if (!TryRegisterResourceObject(gameResourceObject, cell))
        {
            Destroy(gameResourceObject.gameObject);
            return;
        }

        PathfindingRevision++;
        NotifyResourceAvailabilityChanged(gameResourceObject);
        loggedRuntimeSpawnPositionFailures.Remove(definition);
    }

    private bool TryFindRuntimeObjectSpawnCell(
        MapObjectSpawnSettings spawnSettings,
        float gridCellSize,
        out Vector2Int cell,
        out Vector3 position)
    {
        cell = Vector2Int.zero;
        position = Vector3.zero;
        Vector2 mapMinimum = (Vector2)transform.position - mapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)transform.position + mapSize * 0.5f;
        int minimumCellX = Mathf.CeilToInt(
            (mapMinimum.x + spawnSettings.edgePadding) / gridCellSize);
        int maximumCellX = Mathf.FloorToInt(
            (mapMaximum.x - spawnSettings.edgePadding) / gridCellSize);
        int minimumCellY = Mathf.CeilToInt(
            (mapMinimum.y + spawnSettings.edgePadding) / gridCellSize);
        int maximumCellY = Mathf.FloorToInt(
            (mapMaximum.y - spawnSettings.edgePadding) / gridCellSize);

        if (minimumCellX > maximumCellX || minimumCellY > maximumCellY)
        {
            return false;
        }

        for (int attempt = 0; attempt < spawnSettings.placementAttemptsPerObject; attempt++)
        {
            Vector2Int candidateCell = new Vector2Int(
                runtimeSpawnRandom.Next(minimumCellX, maximumCellX + 1),
                runtimeSpawnRandom.Next(minimumCellY, maximumCellY + 1));
            if (IsCellOccupiedForResourceSpawn(candidateCell))
            {
                continue;
            }

            cell = candidateCell;
            position = GridCellToGridIntersectionPosition(candidateCell, gridCellSize);
            position.z = transform.position.z;
            return true;
        }

        return false;
    }

    private bool IsCellOccupiedForResourceSpawn(
        Vector2Int cell,
        bool includeActors = true,
        Villager ignoredVillager = null,
        bool allowWaterCell = false)
    {
        if (!IsCellInsideMap(cell)
            || (!allowWaterCell && IsCellWaterBlocked(cell))
            || resourceObjectsByCell.ContainsKey(cell)
            || environmentObjectsByCell.ContainsKey(cell)
            || roadCells.Contains(cell)
            || claimedHouseCells.Contains(cell)
            || communityStorageCells.Contains(cell)
            || IsOccupiedByStartedHouse(cell))
        {
            return true;
        }

        foreach (HousePlotRecord housePlot in claimedHousePlots.Values)
        {
            if (ContainsHouseCell(housePlot, cell))
            {
                return true;
            }
        }

        foreach (HousePlotRecord workplacePlot in claimedWorkplacePlots.Values)
        {
            if (ContainsHouseCell(workplacePlot, cell))
            {
                return true;
            }
        }

        Player player = Player.Instance;
        if (includeActors && player != null)
        {
            foreach (VillagerRecord record in player.Villagers)
            {
                Villager villager = record != null ? record.Villager : null;
                if (villager != null
                    && villager != ignoredVillager
                    && villager.gameObject.activeInHierarchy
                    && WorldPositionToGridCell(villager.transform.position, settings.gridCellSize) == cell)
                {
                    return true;
                }
            }
        }

        MonsterManager monsterManager = MonsterManager.Instance;
        if (includeActors && monsterManager != null)
        {
            foreach (Monster monster in monsterManager.Monsters)
            {
                if (monster != null
                    && monster.gameObject.activeInHierarchy
                    && WorldPositionToGridCell(monster.transform.position, settings.gridCellSize) == cell)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryCreateResourceObject(
        ResourceObjectDefinition definition,
        GameObject prefab,
        Vector3 position,
        Quaternion rotation,
        bool useSavedLocalScale,
        Vector3 savedLocalScale,
        float scaleMultiplier,
        out ResourceObject resourceObject,
        int stage = 0,
        float elapsedGrowthSeconds = 0f)
    {
        resourceObject = null;
        GameObject resourceInstance = Instantiate(prefab, position, rotation, transform);
        if (useSavedLocalScale)
        {
            resourceInstance.transform.localScale = savedLocalScale;
        }
        else
        {
            resourceInstance.transform.localScale *= scaleMultiplier;
        }

        resourceObject = resourceInstance.GetComponent<ResourceObject>();
        if (resourceObject == null)
        {
            Debug.LogError(
                "Resource object prefab '" + definition.id + "' is missing ResourceObject.",
                resourceInstance);
            Destroy(resourceInstance);
            return false;
        }

        if (definition.spawnSettings != null
            && !ApplyResourceObjectVisualOffset(resourceObject, definition.spawnSettings.visualOffset))
        {
            Destroy(resourceInstance);
            resourceObject = null;
            return false;
        }

        if (!resourceObject.Initialize(definition, stage, elapsedGrowthSeconds))
        {
            Debug.LogError(
                "Could not initialize resource object '" + definition.id + "'.",
                resourceInstance);
            Destroy(resourceInstance);
            resourceObject = null;
            return false;
        }

        return true;
    }

    private bool TryCreateEnvironmentObject(
        EnvironmentObjectDefinition definition,
        GameObject prefab,
        Vector3 position,
        Quaternion rotation,
        bool useSavedLocalScale,
        Vector3 savedLocalScale,
        float scaleMultiplier,
        out EnvironmentObject environmentObject,
        int stage = 0,
        float elapsedGrowthSeconds = 0f)
    {
        environmentObject = null;
        GameObject environmentInstance =
            Instantiate(prefab, position, rotation, transform);
        if (useSavedLocalScale)
        {
            environmentInstance.transform.localScale = savedLocalScale;
        }
        else
        {
            environmentInstance.transform.localScale *= scaleMultiplier;
        }

        environmentObject = environmentInstance.GetComponent<EnvironmentObject>();
        if (environmentObject == null)
        {
            Debug.LogError(
                "Environment object prefab '" + definition.id
                + "' is missing EnvironmentObject.",
                environmentInstance);
            Destroy(environmentInstance);
            return false;
        }

        if (!environmentObject.Initialize(definition, stage, elapsedGrowthSeconds))
        {
            Debug.LogError(
                "Could not initialize environment object '" + definition.id + "'.",
                environmentInstance);
            Destroy(environmentInstance);
            environmentObject = null;
            return false;
        }

        return true;
    }

    private GameObject GetResourceObjectPrefab()
    {
        return resourceObjectPrefab;
    }

    private GameObject GetEnvironmentObjectPrefab()
    {
        return environmentObjectPrefab;
    }

    private static bool ApplyResourceObjectVisualOffset(
        ResourceObject resourceObject,
        Vector2 visualOffset)
    {
        if (visualOffset == Vector2.zero)
        {
            return true;
        }

        if (resourceObject == null || resourceObject.VisualRoot == null)
        {
            Debug.LogError("Resource object prefab requires a SortingAnchor/Visuals hierarchy.", resourceObject);
            return false;
        }

        Vector3 worldOffset = new Vector3(visualOffset.x, visualOffset.y, 0f);
        resourceObject.VisualRoot.position += worldOffset;
        return true;
    }

    private static float RandomRange(System.Random random, float minimum, float maximum)
    {
        return minimum + (float)random.NextDouble() * (maximum - minimum);
    }

    public void ToggleRoadBuilding(string skillId)
    {
        if (isRoadBuilding)
        {
            StopWorldInteraction();
            return;
        }

        StartRoadBuilding(skillId);
    }

    public void CancelWorldInteraction()
    {
        StopWorldInteraction();
    }

    private void StartRoadBuilding(string skillId)
    {
        GameOverlord gameOverlord = GameOverlord.Instance;
        UIManager uiManager = UIManager.Instance;
        if (gameOverlord == null || gameOverlord.RoadTilePrefab == null)
        {
            Debug.LogError("Road building requires an active GameOverlord with a road tile prefab.", this);
            return;
        }

        if (uiManager == null
            || uiManager.RoadEndpointPrefab == null
            || uiManager.RoadPreviewPrefab == null)
        {
            Debug.LogError("Road building requires UIManager road endpoint and preview references.", this);
            return;
        }

        if (settings.gridCellSize <= 0f
            || settings.roadMovementSpeedMultiplier < 1f
            || settings.keyPointSelectionRadius <= 0f
            || settings.roadEndpointKeyPointTolerance < 0f
            || settings.clickDragThresholdPixels < 0f
            || settings.maxRoadKeyPointDistance <= 0f
            || settings.roadTileSpacing <= 0f
            || settings.manaCostPerKeyPoint < 0)
        {
            Debug.LogError("Map settings contain an invalid road distance, grid distance, or mana cost.", this);
            return;
        }

        if (mapCamera == null)
        {
            mapCamera = UnityEngine.Camera.main;
        }

        if (mapCamera == null)
        {
            Debug.LogError("Road building requires a MainCamera-tagged camera.", this);
            return;
        }

        if (isVillagerSummoning)
        {
            StopVillagerSummoning();
        }

        if (!uiManager.SetSkillCursor(skillId))
        {
            return;
        }

        isRoadBuilding = true;
        hasRoadStartPoint = false;
        isTrackingClick = false;
    }

    public void ToggleVillagerSummoning(string skillId)
    {
        if (isVillagerSummoning)
        {
            StopWorldInteraction();
            return;
        }

        StartVillagerSummoning(skillId);
    }

    private void StartVillagerSummoning(string skillId)
    {
        UIManager uiManager = UIManager.Instance;
        if (uiManager == null)
        {
            Debug.LogError("Villager summoning requires an active UIManager.", this);
            return;
        }

        Player player = Player.Instance;
        if (player == null)
        {
            Debug.LogError("Villager summoning requires an active Player.", this);
            return;
        }

        if (!player.CanSummonVillager)
        {
            MessageSystem.SendSystemMessage(
                "Villager summoning requires " + player.SummonVillagerManaCost + " Mana.",
                this);
            return;
        }

        if (settings.clickDragThresholdPixels < 0f)
        {
            Debug.LogError("Map settings contain an invalid click/drag threshold.", this);
            return;
        }

        if (mapCamera == null)
        {
            mapCamera = UnityEngine.Camera.main;
        }

        if (mapCamera == null)
        {
            Debug.LogError("Villager summoning requires a MainCamera-tagged camera.", this);
            return;
        }

        if (isRoadBuilding)
        {
            StopRoadBuilding();
        }

        if (!uiManager.SetSkillCursor(skillId))
        {
            return;
        }

        isVillagerSummoning = true;
        isTrackingClick = false;
    }

    private void HandleVillagerSummoningClick(Vector3 position)
    {
        Player player = Player.Instance;
        if (player == null)
        {
            Debug.LogError("Villager summoning requires an active Player.", this);
            StopWorldInteraction();
            return;
        }

        if (!player.TrySummonVillager(position))
        {
            if (!player.CanSummonVillager)
            {
                MessageSystem.SendSystemMessage(
                    "Villager summoning requires " + player.SummonVillagerManaCost + " Mana.",
                    this);
            }
        }
        StopVillagerSummoning();
    }

    private void HandleRoadClick(Vector3 endpoint, Vector3 mouseWorldPosition)
    {
        if (!hasRoadStartPoint)
        {
            Vector3 candidateStartPoint;
            if (roadKeyPoints.Count == 0)
            {
                candidateStartPoint = SnapToGrid(mouseWorldPosition);
            }
            else if (!TryGetRoadKeyPoint(mouseWorldPosition, settings.keyPointSelectionRadius, out roadStartPoint))
            {
                MessageSystem.SendSystemMessage(
                    "A new road must start within " + settings.keyPointSelectionRadius
                    + " world units of an existing road keyPoint.",
                    this);
                return;
            }
            else
            {
                candidateStartPoint = roadStartPoint;
            }

            Vector2Int startCell = WorldPositionToGridCell(candidateStartPoint, settings.gridCellSize);
            if (TryGetResourceObjectAtCell(startCell, out ResourceObject blockingResource)
                && blockingResource != null)
            {
                MessageSystem.SendSystemMessage(
                    "Road start rejected: grid cell " + startCell
                    + " is occupied by " + blockingResource.Type + ".",
                    this);
                return;
            }

            roadStartPoint = candidateStartPoint;
            if (roadKeyPoints.Count == 0)
            {
                startMarkerInstance = Instantiate(
                    UIManager.Instance.RoadEndpointPrefab,
                    roadStartPoint,
                    Quaternion.identity);
            }

            BeginRoadSegment(roadStartPoint);
            return;
        }

        if ((endpoint - roadStartPoint).sqrMagnitude <= Mathf.Epsilon)
        {
            return;
        }

        if (!BuildRoad(roadStartPoint, endpoint, out List<Vector3> addedKeyPoints))
        {
            return;
        }

        foreach (Vector3 keyPoint in addedKeyPoints)
        {
            if (startMarkerInstance != null && (keyPoint - roadStartPoint).sqrMagnitude <= Mathf.Epsilon)
            {
                continue;
            }

            Instantiate(UIManager.Instance.RoadEndpointPrefab, keyPoint, Quaternion.identity);
        }

        ResetRoadPlacement();
        BeginRoadSegment(endpoint);
    }

    private void BeginRoadSegment(Vector3 startPoint)
    {
        roadStartPoint = startPoint;
        roadPreviewInstance = Instantiate(UIManager.Instance.RoadPreviewPrefab);
        roadPreviewInstance.useWorldSpace = true;
        roadPreviewInstance.textureMode = LineTextureMode.Tile;
        roadPreviewInstance.positionCount = 2;
        hasRoadStartPoint = true;
        UpdateRoadPreview(startPoint);
    }

    private void UpdateRoadPreview(Vector3 endpoint)
    {
        if (roadPreviewInstance == null)
        {
            return;
        }

        if (TryGetRoadKeyPointPath(roadStartPoint, endpoint, out List<Vector3> roadPath))
        {
            roadPreviewInstance.positionCount = roadPath.Count;
            for (int index = 0; index < roadPath.Count; index++)
            {
                roadPreviewInstance.SetPosition(index, roadPath[index]);
            }

            SetRoadPreviewColor(TryValidateRoad(roadStartPoint, endpoint, out _, out _));
        }
        else
        {
            roadPreviewInstance.positionCount = 2;
            roadPreviewInstance.SetPosition(0, roadStartPoint);
            roadPreviewInstance.SetPosition(1, endpoint);
            SetRoadPreviewColor(false);
        }
    }

    private void SetRoadPreviewColor(bool isValid)
    {
        Color color = isValid ? settings.validRoadPreviewColor : settings.invalidRoadPreviewColor;
        roadPreviewInstance.startColor = color;
        roadPreviewInstance.endColor = color;
    }

    private Vector3 ResolveRoadEndpoint(Vector3 mouseWorldPosition)
    {
        float tolerance = Mathf.Max(
            settings.roadEndpointKeyPointTolerance,
            settings.roadEndpointKeyPointClearance);
        if (TryGetRoadKeyPoint(mouseWorldPosition, tolerance, out Vector3 matchedKeyPoint))
        {
            return matchedKeyPoint;
        }

        return SnapToGrid(mouseWorldPosition);
    }

    private bool TryGetRoadKeyPoint(Vector3 position, float selectionRadius, out Vector3 keyPoint)
    {
        keyPoint = Vector3.zero;
        float closestDistanceSquared = selectionRadius * selectionRadius;
        bool foundKeyPoint = false;

        foreach (Vector3 candidate in roadKeyPoints)
        {
            float distanceSquared = (new Vector2(candidate.x, candidate.y)
                - new Vector2(position.x, position.y)).sqrMagnitude;
            if (distanceSquared <= closestDistanceSquared)
            {
                closestDistanceSquared = distanceSquared;
                keyPoint = candidate;
                foundKeyPoint = true;
            }
        }

        return foundKeyPoint;
    }

    private bool BuildRoad(Vector3 startPoint, Vector3 endPoint, out List<Vector3> addedKeyPoints)
    {
        addedKeyPoints = new List<Vector3>();
        if (!TryValidateRoad(startPoint, endPoint, out List<Vector3> roadPath, out string failureReason))
        {
            MessageSystem.SendSystemMessage("Road build rejected: " + failureReason, this);
            return false;
        }

        int newKeyPointCount = 0;
        foreach (Vector3 point in roadPath)
        {
            if (!ContainsRoadKeyPoint(point))
            {
                newKeyPointCount++;
            }
        }

        long manaCost = (long)newKeyPointCount * settings.manaCostPerKeyPoint;
        if (manaCost > int.MaxValue)
        {
            Debug.LogError("Road build mana cost exceeds the supported resource amount.", this);
            return false;
        }

        if (manaCost > 0)
        {
            Player player = Player.Instance;
            if (player == null)
            {
                Debug.LogError("Road building requires an active Player to spend mana.", this);
                return false;
            }

            int manaCostAmount = (int)manaCost;
            if (!player.TrySpendResourceCosts(new[]
            {
                new ResourceCost
                {
                    resourceType = ResourceType.Mana,
                    amount = manaCostAmount
                }
            }))
            {
                MessageSystem.SendSystemMessage(
                    "Road build rejected: building " + newKeyPointCount + " KeyPoint(s) requires "
                    + manaCostAmount + " Mana.",
                    this);
                return false;
            }
        }

        HashSet<Vector2Int> cellsToAdd = new HashSet<Vector2Int>();
        for (int pathIndex = 0; pathIndex < roadPath.Count - 1; pathIndex++)
        {
            List<Vector2Int> cells = CreateGridCellPath(
                WorldPositionToGridCell(roadPath[pathIndex], settings.gridCellSize),
                WorldPositionToGridCell(roadPath[pathIndex + 1], settings.gridCellSize),
                false);
            foreach (Vector2Int cell in cells)
            {
                cellsToAdd.Add(cell);
            }
        }

        RemoveBuildableOverResourceObjectsOnRoadPath(roadPath, cellsToAdd);
        CancelUnstartedHousePlotsIntersecting(cellsToAdd);

        GameOverlord gameOverlord = GameOverlord.Instance;
        for (int segmentIndex = 0; segmentIndex < roadPath.Count - 1; segmentIndex++)
        {
            PlaceRoadTilesAlongSegment(
                gameOverlord.RoadTilePrefab,
                roadPath[segmentIndex],
                roadPath[segmentIndex + 1]);
        }

        foreach (Vector3 point in roadPath)
        {
            if (!ContainsRoadKeyPoint(point))
            {
                roadKeyPoints.Add(point);
                addedKeyPoints.Add(point);
            }
        }

        foreach (Vector2Int cell in cellsToAdd)
        {
            roadCells.Add(cell);
        }

        roads.Add(new RoadRecord { keyPoints = new List<Vector3>(roadPath) });
        RoadRevision++;
        return true;
    }

    private void PlaceRoadTilesAlongSegment(
        GameObject roadTilePrefab,
        Vector3 segmentStart,
        Vector3 segmentEnd)
    {
        float segmentLength = Vector3.Distance(segmentStart, segmentEnd);
        int tileCount = Mathf.Max(1, Mathf.CeilToInt(segmentLength / settings.roadTileSpacing));
        for (int tileIndex = 0; tileIndex < tileCount; tileIndex++)
        {
            float interpolation = (tileIndex + 0.5f) / tileCount;
            Vector3 tilePosition = Vector3.Lerp(segmentStart, segmentEnd, interpolation);
            Quaternion tileRotation =
                Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            Instantiate(roadTilePrefab, tilePosition, tileRotation, transform);
        }
    }

    private bool TryGetRoadKeyPointPath(Vector3 startPoint, Vector3 endPoint, out List<Vector3> roadPath)
    {
        roadPath = CreateRoadKeyPointPath(startPoint, endPoint);
        return roadPath != null;
    }

    private bool TryValidateRoad(
        Vector3 startPoint,
        Vector3 endPoint,
        out List<Vector3> roadPath,
        out string failureReason)
    {
        roadPath = null;
        failureReason = null;
        if ((endPoint - startPoint).sqrMagnitude <= Mathf.Epsilon)
        {
            failureReason = "The road must have distinct start and end points.";
            return false;
        }

        if (!TryGetRoadKeyPointPath(startPoint, endPoint, out roadPath))
        {
            failureReason = "Could not create a grid-aligned path within maxRoadKeyPointDistance.";
            return false;
        }

        if (TryGetResourceObjectOnRoadPath(roadPath, out ResourceObject blockingResource))
        {
            failureReason = "The road intersects an occupied resource cell ("
                + blockingResource.Type + ").";
            return false;
        }

        if (TryGetEnvironmentObjectOnRoadPath(
                roadPath,
                out EnvironmentObject blockingEnvironmentObject))
        {
            failureReason = "The road intersects environment object '"
                + blockingEnvironmentObject.DefinitionId + "'.";
            return false;
        }

        foreach (Vector3 pathPoint in roadPath)
        {
            Vector2Int pathCell = WorldPositionToGridCell(pathPoint, settings.gridCellSize);
            if (communityStorageCells.Contains(pathCell))
            {
                failureReason = "The road intersects community storage.";
                return false;
            }

            if (IsOccupiedByStartedHouse(pathCell))
            {
                failureReason = "The road intersects a claimed house plot.";
                return false;
            }
        }

        for (int pathIndex = 0; pathIndex < roadPath.Count - 1; pathIndex++)
        {
            List<Vector2Int> cells = CreateGridCellPath(
                WorldPositionToGridCell(roadPath[pathIndex], settings.gridCellSize),
                WorldPositionToGridCell(roadPath[pathIndex + 1], settings.gridCellSize),
                false);
            foreach (Vector2Int cell in cells)
            {
                if (IsCellWaterBlocked(cell))
                {
                    failureReason = "The road intersects an occupied water cell.";
                    return false;
                }

                if (communityStorageCells.Contains(cell))
                {
                    failureReason = "The road intersects community storage.";
                    return false;
                }

                if (IsOccupiedByStartedHouse(cell))
                {
                    failureReason = "The road intersects a claimed house plot.";
                    return false;
                }
            }
        }

        if (!IsEndpointClearOfKeyPoints(endPoint))
        {
            failureReason = "The road endpoint is too close to an existing keyPoint.";
            return false;
        }

        if (IntersectsExistingRoad(roadPath))
        {
            failureReason = "The road crosses or overlaps an existing road away from a shared keyPoint.";
            return false;
        }

        return true;
    }

    private bool IsEndpointClearOfKeyPoints(Vector3 endpoint)
    {
        float clearance = Mathf.Max(0f, settings.roadEndpointKeyPointClearance);
        float clearanceSquared = clearance * clearance;
        foreach (Vector3 keyPoint in roadKeyPoints)
        {
            Vector2 delta = new Vector2(endpoint.x - keyPoint.x, endpoint.y - keyPoint.y);
            if (delta.sqrMagnitude <= 0.000001f)
            {
                return true;
            }
        }

        foreach (Vector3 keyPoint in roadKeyPoints)
        {
            Vector2 delta = new Vector2(endpoint.x - keyPoint.x, endpoint.y - keyPoint.y);
            if (delta.sqrMagnitude < clearanceSquared)
            {
                return false;
            }
        }

        return true;
    }

    private bool IntersectsExistingRoad(List<Vector3> proposedPath)
    {
        for (int proposedIndex = 0; proposedIndex < proposedPath.Count - 1; proposedIndex++)
        {
            Vector2 proposedStart = proposedPath[proposedIndex];
            Vector2 proposedEnd = proposedPath[proposedIndex + 1];
            foreach (RoadRecord existingRoad in roads)
            {
                if (existingRoad == null || existingRoad.keyPoints == null)
                {
                    continue;
                }

                for (int existingIndex = 0; existingIndex < existingRoad.keyPoints.Count - 1; existingIndex++)
                {
                    Vector2 existingStart = existingRoad.keyPoints[existingIndex];
                    Vector2 existingEnd = existingRoad.keyPoints[existingIndex + 1];
                    if (!TryGetSegmentIntersection(
                        proposedStart,
                        proposedEnd,
                        existingStart,
                        existingEnd,
                        out Vector2 intersection,
                        out bool overlapping))
                    {
                        continue;
                    }

                    if (overlapping || !ContainsRoadKeyPoint(intersection))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool TryGetSegmentIntersection(
        Vector2 firstStart,
        Vector2 firstEnd,
        Vector2 secondStart,
        Vector2 secondEnd,
        out Vector2 intersection,
        out bool overlapping)
    {
        const float tolerance = 0.0001f;
        intersection = Vector2.zero;
        overlapping = false;
        Vector2 firstDirection = firstEnd - firstStart;
        Vector2 secondDirection = secondEnd - secondStart;
        float denominator = Cross(firstDirection, secondDirection);
        Vector2 startOffset = secondStart - firstStart;

        if (Mathf.Abs(denominator) <= tolerance)
        {
            if (Mathf.Abs(Cross(startOffset, firstDirection)) > tolerance)
            {
                return false;
            }

            float lengthSquared = firstDirection.sqrMagnitude;
            if (lengthSquared <= tolerance * tolerance)
            {
                return (firstStart - secondStart).sqrMagnitude <= tolerance * tolerance
                    || (firstStart - secondEnd).sqrMagnitude <= tolerance * tolerance;
            }

            float firstProjection = Vector2.Dot(secondStart - firstStart, firstDirection) / lengthSquared;
            float secondProjection = Vector2.Dot(secondEnd - firstStart, firstDirection) / lengthSquared;
            float overlapStart = Mathf.Max(0f, Mathf.Min(firstProjection, secondProjection));
            float overlapEnd = Mathf.Min(1f, Mathf.Max(firstProjection, secondProjection));
            if (overlapEnd < overlapStart - tolerance)
            {
                return false;
            }

            overlapping = overlapEnd - overlapStart > tolerance;
            intersection = firstStart + firstDirection * ((overlapStart + overlapEnd) * 0.5f);
            return true;
        }

        float firstParameter = Cross(startOffset, secondDirection) / denominator;
        float secondParameter = Cross(startOffset, firstDirection) / denominator;
        if (firstParameter < -tolerance || firstParameter > 1f + tolerance
            || secondParameter < -tolerance || secondParameter > 1f + tolerance)
        {
            return false;
        }

        intersection = firstStart + firstDirection * firstParameter;
        return true;
    }

    private static float Cross(Vector2 first, Vector2 second)
    {
        return first.x * second.y - first.y * second.x;
    }

    private List<Vector3> CreateRoadKeyPointPath(Vector3 startPoint, Vector3 endPoint)
    {
        float gridCellSize = settings.gridCellSize;
        Vector2Int startCell = WorldPositionToGridCell(startPoint, gridCellSize);
        Vector2Int endCell = WorldPositionToGridCell(endPoint, gridCellSize);
        bool allowDiagonalSteps = settings.maxRoadKeyPointDistance >= gridCellSize * Mathf.Sqrt(2f);
        List<Vector2Int> cells = CreateGridCellPath(startCell, endCell, allowDiagonalSteps);
        List<Vector3> path = new List<Vector3> { startPoint };
        int currentCellIndex = 0;

        while (currentCellIndex < cells.Count - 1)
        {
            int nextCellIndex = currentCellIndex + 1;
            Vector3 currentPoint = GridCellToWorldPosition(cells[currentCellIndex], gridCellSize);
            Vector3 firstCandidate = GridCellToWorldPosition(cells[nextCellIndex], gridCellSize);
            if ((firstCandidate - currentPoint).sqrMagnitude
                > settings.maxRoadKeyPointDistance * settings.maxRoadKeyPointDistance + Mathf.Epsilon)
            {
                return null;
            }

            while (nextCellIndex + 1 < cells.Count)
            {
                Vector3 candidate = GridCellToWorldPosition(cells[nextCellIndex + 1], gridCellSize);
                if ((candidate - currentPoint).sqrMagnitude
                    > settings.maxRoadKeyPointDistance * settings.maxRoadKeyPointDistance + Mathf.Epsilon)
                {
                    break;
                }

                nextCellIndex++;
            }

            Vector3 nextPoint = GridCellToWorldPosition(cells[nextCellIndex], gridCellSize);
            if (nextCellIndex == cells.Count - 1)
            {
                nextPoint = endPoint;
            }

            if ((nextPoint - path[path.Count - 1]).sqrMagnitude > Mathf.Epsilon)
            {
                path.Add(nextPoint);
            }

            currentCellIndex = nextCellIndex;
        }

        if ((endPoint - path[path.Count - 1]).sqrMagnitude > Mathf.Epsilon)
        {
            if ((endPoint - path[path.Count - 1]).sqrMagnitude
                > settings.maxRoadKeyPointDistance * settings.maxRoadKeyPointDistance + Mathf.Epsilon)
            {
                return null;
            }

            path.Add(endPoint);
        }

        return path;
    }

    private List<Vector2Int> CreateGridCellPath(
        Vector2Int startCell,
        Vector2Int endCell,
        bool allowDiagonalSteps)
    {
        List<Vector2Int> cells = new List<Vector2Int> { startCell };
        int x = startCell.x;
        int y = startCell.y;
        int deltaX = Mathf.Abs(endCell.x - x);
        int deltaY = Mathf.Abs(endCell.y - y);
        int stepX = x < endCell.x ? 1 : -1;
        int stepY = y < endCell.y ? 1 : -1;

        if (allowDiagonalSteps)
        {
            int error = deltaX - deltaY;
            while (x != endCell.x || y != endCell.y)
            {
                int doubledError = 2 * error;
                if (doubledError >= -deltaY)
                {
                    error -= deltaY;
                    x += stepX;
                }

                if (doubledError <= deltaX)
                {
                    error += deltaX;
                    y += stepY;
                }

                cells.Add(new Vector2Int(x, y));
            }

            return cells;
        }

        int stepsX = 0;
        int stepsY = 0;
        while (stepsX < deltaX || stepsY < deltaY)
        {
            if (stepsX == deltaX)
            {
                y += stepY;
                stepsY++;
            }
            else if (stepsY == deltaY)
            {
                x += stepX;
                stepsX++;
            }
            else if ((1 + 2 * stepsX) * deltaY <= (1 + 2 * stepsY) * deltaX)
            {
                x += stepX;
                stepsX++;
            }
            else
            {
                y += stepY;
                stepsY++;
            }

            cells.Add(new Vector2Int(x, y));
        }

        return cells;
    }

    private static Vector2Int WorldPositionToGridCell(Vector3 position, float gridCellSize)
    {
        return new Vector2Int(
            Mathf.FloorToInt(position.x / gridCellSize),
            Mathf.FloorToInt(position.y / gridCellSize));
    }

    private static Vector3 GridCellToWorldPosition(Vector2Int cell, float gridCellSize)
    {
        float halfCellSize = gridCellSize * 0.5f;
        return new Vector3(
            cell.x * gridCellSize + halfCellSize,
            cell.y * gridCellSize + halfCellSize,
            0f);
    }

    private static Vector3 GridCellToGridIntersectionPosition(
        Vector2Int cell,
        float gridCellSize)
    {
        return new Vector3(
            cell.x * gridCellSize,
            cell.y * gridCellSize,
            0f);
    }

    private Vector3 SnapToGrid(Vector3 worldPosition)
    {
        float gridCellSize = settings.gridCellSize;
        float halfCellSize = gridCellSize * 0.5f;
        return new Vector3(
            Mathf.Floor(worldPosition.x / gridCellSize) * gridCellSize + halfCellSize,
            Mathf.Floor(worldPosition.y / gridCellSize) * gridCellSize + halfCellSize,
            0f);
    }

    private bool ContainsRoadKeyPoint(Vector3 point)
    {
        foreach (Vector3 existingPoint in roadKeyPoints)
        {
            if ((existingPoint - point).sqrMagnitude <= Mathf.Epsilon)
            {
                return true;
            }
        }

        return false;
    }

    private bool ContainsRoadKeyPoint(Vector2 point)
    {
        foreach (Vector3 existingPoint in roadKeyPoints)
        {
            Vector2 delta = new Vector2(existingPoint.x - point.x, existingPoint.y - point.y);
            if (delta.sqrMagnitude <= 0.0000001f)
            {
                return true;
            }
        }

        return false;
    }

    private bool TryGetMouseWorldPosition(Vector3 screenPosition, out Vector3 worldPosition)
    {
        worldPosition = Vector3.zero;
        if (mapCamera == null)
        {
            return false;
        }

        Ray pointerRay = mapCamera.ScreenPointToRay(screenPosition);
        Plane mapPlane = new Plane(Vector3.forward, Vector3.zero);
        if (!mapPlane.Raycast(pointerRay, out float distance))
        {
            return false;
        }

        worldPosition = pointerRay.GetPoint(distance);
        return true;
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void ResetRoadPlacement()
    {
        hasRoadStartPoint = false;
        isTrackingClick = false;
        if (roadPreviewInstance != null)
        {
            Destroy(roadPreviewInstance.gameObject);
            roadPreviewInstance = null;
        }

        startMarkerInstance = null;
    }

    private void StopRoadBuilding()
    {
        isRoadBuilding = false;
        hasRoadStartPoint = false;
        isTrackingClick = false;
        if (startMarkerInstance != null)
        {
            Destroy(startMarkerInstance);
            startMarkerInstance = null;
        }

        if (roadPreviewInstance != null)
        {
            Destroy(roadPreviewInstance.gameObject);
            roadPreviewInstance = null;
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetDefaultCursor();
        }
    }

    private void StopVillagerSummoning()
    {
        isVillagerSummoning = false;
        isTrackingClick = false;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetDefaultCursor();
        }
    }

    private void StopWorldInteraction()
    {
        StopRoadBuilding();
        StopVillagerSummoning();
    }

    private void OnDisable()
    {
        StopWorldInteraction();
        if (instance == this)
        {
            instance = null;
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            StopWorldInteraction();
            instance = null;
        }

        if (waterEffectMaterial != null)
        {
            Destroy(waterEffectMaterial);
            waterEffectMaterial = null;
        }
    }
}
