using System.Collections.Generic;
using UnityEngine;

public class Mover : MonoBehaviour
{
    [SerializeField] private float movementSpeed = 2f;
    [SerializeField] private Vector2 movementDurationRange = new Vector2(1f, 3f);
    [SerializeField] private Vector2 idleDurationRange = new Vector2(1f, 3f);
    
    [SerializeField] private float idleHeaveHeight = 0.05f;
    [SerializeField] private float idleHeaveSpeed = 1.5f;

    private float runningSpeed;
    [SerializeField] private LegDefinitions[] legs;
    [SerializeField] private GameObject torso;

    private float defaultMovementSpeed;
    private Vector2 movementDirection;
    private bool facingLeft = true;
    private Vector2Int facingDirection = Vector2Int.left;
    private readonly List<Vector3> pathWaypoints = new List<Vector3>();
    private int nextWaypointIndex;
    private Vector3 requestedDestination;
    private Vector2Int requestedDestinationCell;
    private float requestedArrivalDistance;
    private bool requestedRoadPriority;
    private HousePlotRecord annexWorkHousePlotException;
    private int pathfindingRevision = -1;
    private bool pathCompleted;
    private bool hasPathRequest;
    private bool pathIsCombatNavigation;
    private bool isWaitingForPathfinding;
    private bool isFollowingDirectPath;
    private bool loggedMissingMapManagerForPathfinding;
    private bool loggedMissingRecoveryCell;
    private bool movementAnimationSuppressed;
    private Quaternion[] legStartingRotations;
    private Vector3[] legPivotLocalOffsets;
    private Vector3 torsoStartingLocalPosition;
    private Vector3 lastMovementProgressPosition;
    private float movementStuckTimer;
    private MapSettings mapSettings;
    private SortingAnchor sortingAnchor;
    private GroundShadow groundShadow;

    protected Vector2 MovementDurationRange
    {
        get { return movementDurationRange; }
    }

    protected Vector2 IdleDurationRange
    {
        get { return idleDurationRange; }
    }

    protected float MovementSpeed
    {
        get { return movementSpeed; }
    }

    protected float DefaultMovementSpeed
    {
        get { return defaultMovementSpeed; }
    }

    protected float RunningSpeed
    {
        get { return runningSpeed; }
    }

    protected Vector2Int FacingDirection
    {
        get { return facingDirection; }
    }

    protected virtual bool PrioritizeRoadPaths
    {
        get { return true; }
    }

    internal bool PrioritizesRoadPaths
    {
        get { return PrioritizeRoadPaths; }
    }

    protected virtual bool CanUseRoadMovementSpeedBonus
    {
        get { return true; }
    }

    protected bool HasFailedPathRequest
    {
        get
        {
            return hasPathRequest
                && !pathCompleted
                && !isWaitingForPathfinding
                && pathWaypoints.Count == 0;
        }
    }

    protected bool IsWaitingForPathfinding
    {
        get { return isWaitingForPathfinding; }
    }

    protected bool HasEstablishedPath
    {
        get
        {
            return hasPathRequest
                && !pathCompleted
                && nextWaypointIndex < pathWaypoints.Count;
        }
    }

    protected bool HasPathRequest
    {
        get { return hasPathRequest; }
    }

    protected Vector3 RequestedDestination
    {
        get { return requestedDestination; }
    }

    protected bool IsMoving
    {
        get { return movementDirection.sqrMagnitude > 0f; }
    }

    protected bool HasSettledMovement
    {
        get
        {
            return !IsMoving
                && (!hasPathRequest
                    || pathCompleted
                    || Vector2.Distance(transform.position, requestedDestination)
                        <= requestedArrivalDistance + 0.0001f);
        }
    }

    protected virtual void Awake()
    {
        defaultMovementSpeed = movementSpeed;
        sortingAnchor = GetComponent<SortingAnchor>();
        if (sortingAnchor == null)
        {
            sortingAnchor = gameObject.AddComponent<SortingAnchor>();
        }

        groundShadow = GetComponentInChildren<GroundShadow>(true);
        mapSettings = GameData.Instance.mapSettings;
        if (mapSettings == null || mapSettings.stuckMovementTimeoutSeconds <= 0f)
        {
            Debug.LogError("Mover stuck-movement settings could not be loaded from GameData.", this);
            enabled = false;
            return;
        }

        CombatSettings combatSettings = GameData.Instance.combatSettings;
        if (combatSettings == null)
        {
            Debug.LogError("Mover running speed could not be loaded from GameData.", this);
            enabled = false;
            return;
        }

        runningSpeed = combatSettings.runningSpeed;
        lastMovementProgressPosition = transform.position;
        InitializeRuntimeState();
        UpdateFacingScale();
    }

    protected virtual void Update()
    {
        if (isFollowingDirectPath)
        {
            FollowPath(Time.deltaTime);
            UpdateMovementAnimation();
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager != null && RecoverFromBlockedCell(mapManager))
        {
            FollowPath(Time.deltaTime);
            UpdateMovementAnimation();
            return;
        }

        FollowPath(Time.deltaTime);
        UpdateStuckMovement(Time.deltaTime, mapManager);

        UpdateMovementAnimation();
    }

    private void UpdateMovementAnimation()
    {
        if (movementAnimationSuppressed)
        {
            ResetLegs();
            if (torso != null)
            {
                torso.transform.localPosition = torsoStartingLocalPosition;
            }

            return;
        }

        if (movementDirection.sqrMagnitude > 0f && movementSpeed > 0f)
        {
            AnimateLegs();
        }
        else
        {
            ResetLegs();
            AnimateIdleHeaving();
        }
    }

    private bool RecoverFromBlockedCell(MapManager mapManager)
    {
        if (mapManager.GridCellSize <= 0f)
        {
            return false;
        }

        Vector2Int currentCell = WorldPositionToGridCell(transform.position, mapManager.GridCellSize);
        if (annexWorkHousePlotException != null
            && mapManager.IsCellInsideHousePlot(annexWorkHousePlotException, currentCell)
            && mapManager.IsCellOccupiedByHouse(currentCell))
        {
            return false;
        }

        if (mapManager.IsCellAvailableForMovement(currentCell))
        {
            loggedMissingRecoveryCell = false;
            return false;
        }

        if (!mapManager.TryGetNearestAvailableCellPosition(
                currentCell,
                true,
                false,
                out Vector3 availablePosition))
        {
            LogMissingRecoveryCell();
            return true;
        }

        transform.position = availablePosition;
        ResetMovementProgressTracking();
        RebuildPathAfterRelocation(mapManager);
        return true;
    }

    private void UpdateStuckMovement(float deltaTime, MapManager mapManager)
    {
        if (mapManager == null
            || mapManager.GridCellSize <= 0f
            || !hasPathRequest
            || pathCompleted
            || pathWaypoints.Count == 0
            || movementSpeed <= 0f)
        {
            ResetMovementProgressTracking();
            return;
        }

        const float minimumProgressDistance = 0.05f;
        if ((transform.position - lastMovementProgressPosition).sqrMagnitude
            >= minimumProgressDistance * minimumProgressDistance)
        {
            ResetMovementProgressTracking();
            return;
        }

        movementStuckTimer += deltaTime;
        if (movementStuckTimer < mapSettings.stuckMovementTimeoutSeconds)
        {
            return;
        }

        movementStuckTimer = 0f;
        Vector2Int currentCell = WorldPositionToGridCell(transform.position, mapManager.GridCellSize);
        if (RecoverFromBlockedCell(mapManager))
        {
            return;
        }

        if (!mapManager.TryGetNearestAvailableCellPosition(
                currentCell,
                true,
                true,
                out Vector3 availablePosition))
        {
            LogMissingRecoveryCell();
            lastMovementProgressPosition = transform.position;
            return;
        }

        transform.position = availablePosition;
        ResetMovementProgressTracking();
        RebuildPathAfterRelocation(mapManager);
    }

    private void RebuildPathAfterRelocation(MapManager mapManager)
    {
        loggedMissingRecoveryCell = false;
        movementDirection = Vector2.zero;
        if (!hasPathRequest)
        {
            return;
        }

        pathCompleted = false;
        hasPathRequest = false;
        MoveTo(requestedDestination, requestedArrivalDistance, 0f, pathIsCombatNavigation);
    }

    private void ResetMovementProgressTracking()
    {
        movementStuckTimer = 0f;
        lastMovementProgressPosition = transform.position;
    }

    private void LogMissingRecoveryCell()
    {
        if (!loggedMissingRecoveryCell)
        {
            Debug.LogError("Mover could not find an available map cell for unstuck recovery.", this);
            loggedMissingRecoveryCell = true;
        }
    }

    public void Configure(
        Body bodyData,
        GameObject bodyTorso,
        LegDefinitions[] bodyLegs,
        Vector2 bodyScaleMultiplier)
    {
        if (bodyData == null)
        {
            Debug.LogError("Cannot configure Mover without body data.", this);
            return;
        }

        movementSpeed = bodyData.movementSpeed;
        defaultMovementSpeed = bodyData.movementSpeed;
        movementDurationRange = new Vector2(bodyData.movementDurationRangeX, bodyData.movementDurationRangeY);
        idleDurationRange = new Vector2(bodyData.idleDurationRangeX, bodyData.idleDurationRangeY);
        idleHeaveHeight = bodyData.idleHeaveHeight;
        idleHeaveSpeed = bodyData.idleHeaveSpeed;
        torso = bodyTorso;
        legs = bodyLegs;
        sortingAnchor.Configure(bodyData.sortingAnchorOffset);
        ConfigureShadow(
            new Vector2(
                bodyData.shadowSize.x,
                bodyData.shadowSize.y),
            new Vector2(
                bodyData.shadowOffset.x * bodyScaleMultiplier.x,
                bodyData.shadowOffset.y * bodyScaleMultiplier.y));

        InitializeRuntimeState();
    }

    protected bool ConfigureShadow(Vector2 worldSize, Vector2 worldOffset)
    {
        if (groundShadow == null)
        {
            groundShadow = GetComponentInChildren<GroundShadow>(true);
        }

        if (groundShadow == null)
        {
            Debug.LogError("Mover prefab is missing its GroundShadow child.", this);
            return false;
        }

        return groundShadow.Configure(worldSize, worldOffset);
    }

    protected void ConfigureMovement(
        float speed,
        float configuredRunningSpeed,
        Vector2 movementDurations,
        Vector2 idleDurations)
    {
        movementSpeed = speed;
        defaultMovementSpeed = speed;
        runningSpeed = configuredRunningSpeed;
        movementDurationRange = movementDurations;
        idleDurationRange = idleDurations;
    }

    protected void ConfigureLegDefinitions(LegDefinitions[] bodyLegs)
    {
        legs = bodyLegs;
        InitializeRuntimeState();
    }

    private void InitializeRuntimeState()
    {
        torsoStartingLocalPosition = torso != null ? torso.transform.localPosition : Vector3.zero;

        int legCount = legs != null ? legs.Length : 0;
        legStartingRotations = new Quaternion[legCount];
        legPivotLocalOffsets = new Vector3[legCount];
        if (legs == null)
        {
            return;
        }

        for (int index = 0; index < legs.Length; index++)
        {
            LegDefinitions definition = legs[index];
            if (definition == null || definition.leg == null)
            {
                continue;
            }

            Transform legTransform = definition.leg.transform;
            legStartingRotations[index] = legTransform.localRotation;

            SpriteRenderer spriteRenderer = definition.leg.GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && spriteRenderer.sprite != null)
            {
                Sprite sprite = spriteRenderer.sprite;
                Vector2 pivotInPixels = Vector2.Scale(sprite.rect.size, definition.legPivotOffset);
                Vector2 pivotOffsetInPixels = pivotInPixels - sprite.pivot;
                legPivotLocalOffsets[index] = pivotOffsetInPixels / sprite.pixelsPerUnit;
            }
        }
    }

    private void AnimateIdleHeaving()
    {
        if (torso == null)
        {
            return;
        }

        Vector3 localPosition = torsoStartingLocalPosition;
        localPosition.y += Mathf.Sin(Time.time * idleHeaveSpeed) * idleHeaveHeight;
        torso.transform.localPosition = localPosition;
    }

    /// <summary>Sets the movement heading in degrees, where 0 points right and 90 points up.</summary>
    public void Move(float direction)
    {
        TryMoveInDirection(direction);
    }

    protected bool MoveRandomly()
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            if (TryMoveInDirection(UnityEngine.Random.Range(0f, 360f)))
            {
                return true;
            }
        }

        StopMoving();
        return false;
    }

    private bool TryMoveInDirection(float direction)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || mapManager.GridCellSize <= 0f)
        {
            LogMissingMapManager();
            StopMoving();
            return false;
        }

        float radians = direction * Mathf.Deg2Rad;
        Vector2 heading = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        float travelDistance = Mathf.Max(
            mapManager.GridCellSize,
            movementSpeed * Mathf.Max(1f, movementDurationRange.y));
        Vector2 destination = (Vector2)transform.position + heading * travelDistance;
        Vector2 mapMinimum = (Vector2)mapManager.MapCenter - mapManager.MapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)mapManager.MapCenter + mapManager.MapSize * 0.5f;
        float mapInset = mapManager.GridCellSize * 0.5f;
        destination.x = Mathf.Clamp(destination.x, mapMinimum.x + mapInset, mapMaximum.x - mapInset);
        destination.y = Mathf.Clamp(destination.y, mapMinimum.y + mapInset, mapMaximum.y - mapInset);

        Vector3 worldDestination = new Vector3(
            destination.x,
            destination.y,
            transform.position.z);
        if (Vector2.Distance(transform.position, worldDestination) <= Mathf.Epsilon
            || !IsDirectMovementPathClear(mapManager, worldDestination))
        {
            return false;
        }

        MoveDirectlyAlongPath(new List<Vector3> { worldDestination });
        return true;
    }

    private bool IsDirectMovementPathClear(
        MapManager mapManager,
        Vector3 destination)
    {
        float gridCellSize = mapManager.GridCellSize;
        float distance = Vector2.Distance(transform.position, destination);
        int sampleCount = Mathf.Max(1, Mathf.CeilToInt(distance / (gridCellSize * 0.25f)));
        for (int sampleIndex = 1; sampleIndex <= sampleCount; sampleIndex++)
        {
            float progress = (float)sampleIndex / sampleCount;
            Vector3 samplePosition = Vector3.Lerp(transform.position, destination, progress);
            if (!mapManager.IsPositionAvailableForMovement(samplePosition))
            {
                return false;
            }
        }

        return true;
    }

    protected void UpdateFacingFromDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude <= 0.00000001f)
        {
            return;
        }

        if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y))
        {
            facingDirection = direction.x < 0f ? Vector2Int.left : Vector2Int.right;
            facingLeft = direction.x < 0f;
            UpdateFacingScale();
        }
        else
        {
            facingDirection = direction.y < 0f ? Vector2Int.down : Vector2Int.up;
        }
    }

    protected void StopMoving()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null)
        {
            mapManager.CancelPathfindingRequest(this, "movement-route");
        }

        hasPathRequest = false;
        pathIsCombatNavigation = false;
        isWaitingForPathfinding = false;
        isFollowingDirectPath = false;
        pathWaypoints.Clear();
        nextWaypointIndex = 0;
        movementDirection = Vector2.zero;
    }

    protected void SetMovementAnimationSuppressed(bool suppressed)
    {
        movementAnimationSuppressed = suppressed;
        if (suppressed)
        {
            movementDirection = Vector2.zero;
            ResetLegs();
            if (torso != null)
            {
                torso.transform.localPosition = torsoStartingLocalPosition;
            }
        }
    }

    protected void MoveTo(Vector3 targetPosition)
    {
        MoveTo(targetPosition, 0f);
    }

    protected void MoveTo(Vector3 targetPosition, float arrivalDistance)
    {
        MoveTo(targetPosition, arrivalDistance, 0f);
    }

    protected void MoveToCombatTarget(Vector3 targetPosition)
    {
        MoveTo(targetPosition, 0f, 0f, true);
    }

    protected void MoveToPrecomputedPath(MapManager.PathResult path)
    {
        MoveToPrecomputedPath(path, false);
    }

    protected void MoveToPrecomputedCombatPath(MapManager.PathResult path)
    {
        MoveToPrecomputedPath(path, true);
    }

    private void MoveToPrecomputedPath(
        MapManager.PathResult path,
        bool isCombatNavigation)
    {
        MapManager mapManager = MapManager.Instance;
        if (path == null)
        {
            Debug.LogError("Cannot follow a missing precomputed path.", this);
            return;
        }

        if (mapManager == null)
        {
            LogMissingMapManager();
            StopMoving();
            return;
        }

        Vector2Int destinationCell =
            WorldPositionToGridCell(path.Destination, mapManager.GridCellSize);
        bool matchesCurrentRequest = hasPathRequest
            && pathIsCombatNavigation == isCombatNavigation
            && requestedDestinationCell == destinationCell
            && Mathf.Approximately(requestedArrivalDistance, path.ArrivalDistance)
            && requestedRoadPriority == path.PrioritizeRoads
            && pathfindingRevision == mapManager.PathfindingRevision;
        if (matchesCurrentRequest && !DoesPathNeedRebuild(mapManager))
        {
            return;
        }

        bool routeIsCurrent = path.PathfindingRevision == mapManager.PathfindingRevision
            && path.PrioritizeRoads == PrioritizeRoadPaths
            && WorldPositionToGridCell(path.StartPosition, mapManager.GridCellSize)
                == WorldPositionToGridCell(transform.position, mapManager.GridCellSize);
        if (!routeIsCurrent)
        {
            MoveTo(path.Destination, path.ArrivalDistance, 0f, isCombatNavigation);
            return;
        }

        requestedDestination = path.Destination;
        requestedDestinationCell = destinationCell;
        requestedArrivalDistance = path.ArrivalDistance;
        requestedRoadPriority = path.PrioritizeRoads;
        pathfindingRevision = path.PathfindingRevision;
        hasPathRequest = true;
        pathIsCombatNavigation = isCombatNavigation;
        isWaitingForPathfinding = false;
        mapManager.CancelPathfindingRequest(this, "movement-route");
        isFollowingDirectPath = false;
        pathCompleted = false;
        pathWaypoints.Clear();
        pathWaypoints.AddRange(path.Waypoints);
        nextWaypointIndex = 0;
        if (pathWaypoints.Count == 0)
        {
            movementDirection = Vector2.zero;
            pathCompleted = true;
            return;
        }

        UpdateFacingFromDirection(pathWaypoints[0] - transform.position);
    }

    protected void MoveToMovingTarget(Vector3 targetPosition, float arrivalDistance)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            MoveTo(targetPosition, arrivalDistance, 0f);
            return;
        }

        float destinationReplanThreshold =
            mapManager.GridCellSize * mapSettings.movingDestinationReplanThresholdCells;
        MoveTo(targetPosition, arrivalDistance, destinationReplanThreshold);
    }

    protected void MoveToMovingCombatTarget(Vector3 targetPosition, float arrivalDistance)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            MoveTo(targetPosition, arrivalDistance, 0f, true);
            return;
        }

        float destinationReplanThreshold =
            mapManager.GridCellSize * mapSettings.movingDestinationReplanThresholdCells;
        MoveTo(targetPosition, arrivalDistance, destinationReplanThreshold, true);
    }

    protected void MoveDirectlyAlongPath(List<Vector3> waypoints)
    {
        StopMoving();
        if (waypoints == null || waypoints.Count == 0)
        {
            pathCompleted = true;
            return;
        }

        pathWaypoints.AddRange(waypoints);
        requestedDestination = pathWaypoints[pathWaypoints.Count - 1];
        requestedDestinationCell = Vector2Int.zero;
        requestedArrivalDistance = 0f;
        requestedRoadPriority = false;
        pathCompleted = false;
        hasPathRequest = true;
        pathIsCombatNavigation = false;
        isFollowingDirectPath = true;
        UpdateFacingFromDirection(pathWaypoints[0] - transform.position);
    }

    private void MoveTo(
        Vector3 targetPosition,
        float arrivalDistance,
        float destinationReplanThreshold)
    {
        MoveTo(targetPosition, arrivalDistance, destinationReplanThreshold, false);
    }

    private void MoveTo(
        Vector3 targetPosition,
        float arrivalDistance,
        float destinationReplanThreshold,
        bool isCombatNavigation)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            LogMissingMapManager();
            StopMoving();
            return;
        }

        arrivalDistance = Mathf.Max(0f, arrivalDistance);
        Vector2Int destinationCell = WorldPositionToGridCell(targetPosition, mapManager.GridCellSize);
        bool prioritizeRoads = PrioritizeRoadPaths;
        bool destinationMovedEnough = destinationReplanThreshold > 0f
            && Vector2.Distance(targetPosition, requestedDestination)
                >= destinationReplanThreshold;
        bool destinationChanged = !hasPathRequest
            || (destinationReplanThreshold > 0f
                ? destinationMovedEnough
                : destinationCell != requestedDestinationCell)
            || !Mathf.Approximately(requestedArrivalDistance, arrivalDistance)
            || requestedRoadPriority != prioritizeRoads
            || (pathCompleted
                && Vector2.Distance(transform.position, targetPosition) > arrivalDistance);
        bool mapChanged = pathfindingRevision != mapManager.PathfindingRevision;
        bool pathInvalidated = mapChanged && DoesPathNeedRebuild(mapManager);
        if (mapChanged && !pathInvalidated)
        {
            pathfindingRevision = mapManager.PathfindingRevision;
        }

        if (!destinationChanged && !pathInvalidated)
        {
            return;
        }

        if (pathInvalidated || !HasEstablishedPath)
        {
            pathWaypoints.Clear();
            nextWaypointIndex = 0;
            movementDirection = Vector2.zero;
        }

        requestedDestination = targetPosition;
        requestedDestinationCell = destinationCell;
        requestedArrivalDistance = arrivalDistance;
        requestedRoadPriority = prioritizeRoads;
        hasPathRequest = true;
        pathIsCombatNavigation = isCombatNavigation;
        pathCompleted = false;
        isWaitingForPathfinding = true;
        if (isCombatNavigation)
        {
            mapManager.CancelPathfindingRequest(this, "movement-route");
            if (!mapManager.TryExecuteCombatPathfindingRequest(
                    this as Combatant,
                    () => RebuildPath(mapManager)))
            {
                isWaitingForPathfinding = false;
                if (!HasEstablishedPath)
                {
                    hasPathRequest = false;
                }
            }
        }
        else
        {
            mapManager.EnqueuePathfindingRequest(
                this,
                "movement-route",
                () => RebuildPath(mapManager));
        }
    }

    private void RebuildPath(MapManager mapManager)
    {
        if (mapManager == null
            || !isActiveAndEnabled
            || !hasPathRequest)
        {
            isWaitingForPathfinding = false;
            return;
        }

        isWaitingForPathfinding = false;
        if (!mapManager.TryFindPath(
                transform.position,
                requestedDestination,
                requestedArrivalDistance,
                out MapManager.PathResult path,
                PrioritizeRoadPaths))
        {
            if (!HasEstablishedPath)
            {
                pathWaypoints.Clear();
                nextWaypointIndex = 0;
                movementDirection = Vector2.zero;
            }

            pathfindingRevision = mapManager.PathfindingRevision;
            return;
        }

        if (path == null || path.Waypoints == null)
        {
            movementDirection = Vector2.zero;
            return;
        }

        pathfindingRevision = path.PathfindingRevision;
        pathWaypoints.Clear();
        pathWaypoints.AddRange(path.Waypoints);
        nextWaypointIndex = 0;
        pathCompleted = pathWaypoints.Count == 0;
        if (!pathCompleted)
        {
            UpdateFacingFromDirection(pathWaypoints[0] - transform.position);
        }
    }

    protected void SetAnnexWorkHousePlotException(HousePlotRecord housePlot)
    {
        annexWorkHousePlotException = housePlot;
    }

    protected void TeleportToPosition(Vector3 position, bool rebuildActivePath)
    {
        transform.position = position;
        ResetMovementProgressTracking();
        if (!rebuildActivePath)
        {
            StopMoving();
            return;
        }

        if (!hasPathRequest)
        {
            movementDirection = Vector2.zero;
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            LogMissingMapManager();
            StopMoving();
            return;
        }

        hasPathRequest = false;
        MoveTo(requestedDestination, requestedArrivalDistance, 0f, pathIsCombatNavigation);
    }

    private void FollowPath(float deltaTime)
    {
        movementDirection = Vector2.zero;
        if (!hasPathRequest)
        {
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (!isFollowingDirectPath
            && mapManager != null
            && pathfindingRevision != mapManager.PathfindingRevision)
        {
            if (DoesPathNeedRebuild(mapManager))
            {
                MoveTo(
                    requestedDestination,
                    requestedArrivalDistance,
                    0f,
                    pathIsCombatNavigation);
            }
            else
            {
                pathfindingRevision = mapManager.PathfindingRevision;
            }
        }

        if (movementSpeed <= 0f || pathWaypoints.Count == 0)
        {
            return;
        }

        float currentMovementSpeed = movementSpeed;
        if (CanUseRoadMovementSpeedBonus
            && mapManager != null
            && mapManager.GridCellSize > 0f
            && mapManager.IsWithinRoadMovementRange(transform.position))
        {
            currentMovementSpeed *= mapManager.RoadMovementSpeedMultiplier;
        }

        float remainingDistance = currentMovementSpeed * deltaTime;
        while (nextWaypointIndex < pathWaypoints.Count)
        {
            Vector3 waypoint = pathWaypoints[nextWaypointIndex];
            Vector2 offset = (Vector2)(waypoint - transform.position);
            float distance = offset.magnitude;
            if (distance <= remainingDistance || distance <= Mathf.Epsilon)
            {
                transform.position = new Vector3(waypoint.x, waypoint.y, transform.position.z);
                remainingDistance = Mathf.Max(0f, remainingDistance - distance);
                nextWaypointIndex++;
                if (remainingDistance <= 0f)
                {
                    break;
                }

                continue;
            }

            movementDirection = offset / distance;
            transform.position += (Vector3)(movementDirection * remainingDistance);
            UpdateFacingFromDirection(movementDirection);
            break;
        }

        if (nextWaypointIndex >= pathWaypoints.Count)
        {
            movementDirection = Vector2.zero;
            pathWaypoints.Clear();
            pathCompleted = true;
            if (isFollowingDirectPath)
            {
                isFollowingDirectPath = false;
                hasPathRequest = false;
            }
        }
    }

    private bool DoesPathNeedRebuild(MapManager mapManager)
    {
        if (!hasPathRequest || pathCompleted)
        {
            return false;
        }

        if (pathWaypoints.Count == 0 || mapManager.GridCellSize <= 0f)
        {
            return true;
        }

        Vector2Int previousCell = nextWaypointIndex > 0
            ? WorldPositionToGridCell(
                pathWaypoints[nextWaypointIndex - 1],
                mapManager.GridCellSize)
            : WorldPositionToGridCell(transform.position, mapManager.GridCellSize);
        for (int index = nextWaypointIndex; index < pathWaypoints.Count; index++)
        {
            Vector2Int cell = WorldPositionToGridCell(
                pathWaypoints[index],
                mapManager.GridCellSize);
            if (!mapManager.IsCellAvailableForMovement(cell))
            {
                return true;
            }

            Vector2Int direction = cell - previousCell;
            if (direction.x != 0
                && direction.y != 0
                && (!mapManager.IsCellAvailableForMovement(
                        previousCell + new Vector2Int(direction.x, 0))
                    || !mapManager.IsCellAvailableForMovement(
                        previousCell + new Vector2Int(0, direction.y))))
            {
                return true;
            }

            previousCell = cell;
        }

        return false;
    }

    private static Vector2Int WorldPositionToGridCell(Vector3 position, float gridCellSize)
    {
        return new Vector2Int(
            Mathf.FloorToInt(position.x / gridCellSize),
            Mathf.FloorToInt(position.y / gridCellSize));
    }

    private void LogMissingMapManager()
    {
        if (!loggedMissingMapManagerForPathfinding)
        {
            Debug.LogError("Movement pathfinding requires an active MapManager.", this);
            loggedMissingMapManagerForPathfinding = true;
        }
    }

    protected void SetMovementSpeed(float speed)
    {
        movementSpeed = Mathf.Max(0f, speed);
    }

    /// <summary>Swings opposing legs in alternating phases to imitate walking.</summary>
    public void AnimateLegs()
    {
        if (legs == null || legStartingRotations == null)
        {
            return;
        }

        bool isRunning = movementSpeed > defaultMovementSpeed + 0.0001f;
        for (int index = 0; index < legs.Length; index++)
        {
            LegDefinitions definition = legs[index];
            if (definition == null)
            {
                continue;
            }

            float angle = isRunning
                ? definition.legSwingRunningAngle
                : definition.legSwingAngle;
            float speed = isRunning
                ? definition.legSwingRunningSpeed
                : definition.legSwingSpeed;
            float swing = Mathf.Sin(Time.time * speed) * angle;
            SetLegRotation(index, swing * GetLegSwingDirection(index));
        }
    }

    private float GetLegSwingDirection(int index)
    {
        if (legs.Length == 4)
        {
            return index == 0 || index == 3 ? 1f : -1f;
        }

        return index % 2 == 0 ? 1f : -1f;
    }

    private void SetLegRotation(int index, float angle)
    {
        if (legs == null || legStartingRotations == null || legPivotLocalOffsets == null
            || index < 0 || index >= legs.Length || index >= legStartingRotations.Length)
        {
            return;
        }

        LegDefinitions definition = legs[index];
        if (definition != null && definition.leg != null)
        {
            Transform legTransform = definition.leg.transform;
            Vector3 pivotPosition = legTransform.TransformPoint(legPivotLocalOffsets[index]);
            legTransform.localRotation = legStartingRotations[index] * Quaternion.Euler(0f, 0f, angle);
            legTransform.position += pivotPosition - legTransform.TransformPoint(legPivotLocalOffsets[index]);
        }
    }

    private void ResetLegs()
    {
        if (legs == null || legStartingRotations == null)
        {
            return;
        }

        for (int index = 0; index < legs.Length; index++)
        {
            SetLegRotation(index, 0f);
        }
    }

    private void UpdateFacingScale()
    {
        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * (facingLeft ? 1f : -1f);
        transform.localScale = scale;
    }

}
