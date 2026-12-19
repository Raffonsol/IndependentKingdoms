using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class EnvironmentObject : MonoBehaviour
{
    public Vector2Int GridCell { get; private set; }
    public IReadOnlyList<Vector2Int> OccupiedGridCells
    {
        get { return occupiedGridCells; }
    }

    public bool HasGridCell { get; private set; }
    public string DefinitionId { get; private set; }
    public EnvironmentObjectPlacementMode PlacementMode { get; private set; }
    public int CurrentStage
    {
        get { return currentStage; }
    }

    public float GrowthElapsedSeconds
    {
        get { return growthElapsedSeconds; }
    }

    private readonly List<Vector2Int> occupiedGridCells = new List<Vector2Int>();
    private readonly List<SpriteRenderer> stageVisualRenderers = new List<SpriteRenderer>();
    private EnvironmentObjectDefinition definition;
    private Transform sortingAnchor;
    private Transform visualRoot;
    private SortingGroup sortingGroup;
    private GroundShadow groundShadow;
    private Vector2Int? gridCellAnchor;
    private int currentStage;
    private float growthElapsedSeconds;
    private bool isConfigured;

    private void Awake()
    {
        InitializeVisualHierarchy();
    }

    private void Update()
    {
        if (isConfigured)
        {
            UpdateGrowth(Time.deltaTime);
        }
    }

    private void InitializeVisualHierarchy()
    {
        sortingAnchor = transform.Find("SortingAnchor");
        if (sortingAnchor == null)
        {
            GameObject anchorObject = new GameObject("SortingAnchor");
            sortingAnchor = anchorObject.transform;
            sortingAnchor.SetParent(transform, false);
        }

        sortingGroup = sortingAnchor.GetComponent<SortingGroup>();
        if (sortingGroup == null)
        {
            sortingGroup = sortingAnchor.gameObject.AddComponent<SortingGroup>();
        }

        visualRoot = sortingAnchor.Find("Visuals");
        if (visualRoot == null)
        {
            GameObject visualsObject = new GameObject("Visuals");
            visualRoot = visualsObject.transform;
            visualRoot.SetParent(sortingAnchor, false);
        }

        stageVisualRenderers.Clear();
        stageVisualRenderers.AddRange(visualRoot.GetComponentsInChildren<SpriteRenderer>(true));
        groundShadow = GetComponentInChildren<GroundShadow>(true);
    }

    public bool Initialize(
        EnvironmentObjectDefinition objectDefinition,
        int stage = 0,
        float elapsedGrowthSeconds = 0f)
    {
        if (objectDefinition == null
            || string.IsNullOrWhiteSpace(objectDefinition.id)
            || objectDefinition.stages == null
            || objectDefinition.initialStage < 1
            || objectDefinition.finalStage < objectDefinition.initialStage
            || objectDefinition.finalStage > objectDefinition.stages.Length)
        {
            Debug.LogError("Cannot initialize an environment object without a valid definition.", this);
            return false;
        }

        if (stage == 0)
        {
            stage = UnityEngine.Random.Range(
                objectDefinition.initialStage,
                objectDefinition.finalStage + 1);
        }

        if (stage < objectDefinition.initialStage
            || stage > objectDefinition.finalStage
            || objectDefinition.stages[stage - 1] == null
            || !IsValidGrowthElapsedTime(objectDefinition, stage, elapsedGrowthSeconds))
        {
            Debug.LogError(
                "Cannot initialize environment object '" + objectDefinition.id
                + "' at an invalid stage.",
                this);
            return false;
        }

        if (sortingAnchor == null || visualRoot == null || sortingGroup == null)
        {
            InitializeVisualHierarchy();
        }

        if (sortingAnchor == null || visualRoot == null || sortingGroup == null)
        {
            Debug.LogError(
                "Environment object prefab is missing its sorting hierarchy.",
                this);
            return false;
        }

        definition = objectDefinition;
        DefinitionId = objectDefinition.id;
        PlacementMode = objectDefinition.placementMode;
        return ConfigureStage(stage, elapsedGrowthSeconds);
    }

    private bool ConfigureStage(int stage, float elapsedSeconds)
    {
        EnvironmentObjectStageDefinition stageDefinition = definition.stages[stage - 1];
        if (stageDefinition == null
            || stageDefinition.visuals == null
            || stageDefinition.visuals.Length == 0
            || float.IsNaN(elapsedSeconds)
            || float.IsInfinity(elapsedSeconds)
            || elapsedSeconds < 0f)
        {
            return false;
        }

        MapObjectSpawnSettings spawnSettings = definition.spawnSettings;
        Vector2 visualOffset = spawnSettings != null ? spawnSettings.visualOffset : Vector2.zero;
        sortingAnchor.localPosition = new Vector3(
            definition.sortingAnchorOffset.x,
            definition.sortingAnchorOffset.y,
            0f);
        sortingGroup.sortingLayerName = definition.sortingLayerName;
        visualRoot.position = transform.position
            + new Vector3(visualOffset.x, visualOffset.y, 0f);

        if (stageDefinition.shadowSprite != null)
        {
            if (!EnsureGroundShadow()
                || !groundShadow.Configure(stageDefinition.shadowSprite, visualOffset))
            {
                return false;
            }

            groundShadow.gameObject.SetActive(true);
        }
        else if (groundShadow != null)
        {
            groundShadow.gameObject.SetActive(false);
        }

        ClearStageVisuals();
        for (int visualIndex = 0; visualIndex < stageDefinition.visuals.Length; visualIndex++)
        {
            EnvironmentObjectVisualDefinition visual = stageDefinition.visuals[visualIndex];
            if (visual == null || visual.sprite == null)
            {
                return false;
            }

            CreateVisualRenderer(visual.sprite, visual.color, visual.sortingOrder, visualIndex);
        }

        currentStage = stage;
        growthElapsedSeconds = elapsedSeconds;
        isConfigured = true;
        return true;
    }

    private SpriteRenderer CreateVisualRenderer(
        Sprite sprite,
        Color color,
        int sortingOrder,
        int visualIndex)
    {
        SpriteRenderer renderer;
        if (visualIndex >= stageVisualRenderers.Count)
        {
            GameObject visualObject = new GameObject("EnvironmentVisual" + visualIndex);
            visualObject.transform.SetParent(visualRoot, false);
            renderer = visualObject.AddComponent<SpriteRenderer>();
            stageVisualRenderers.Add(renderer);
        }
        else
        {
            renderer = stageVisualRenderers[visualIndex];
        }

        renderer.gameObject.SetActive(true);
        renderer.enabled = true;
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        return renderer;
    }

    private void ClearStageVisuals()
    {
        foreach (SpriteRenderer renderer in stageVisualRenderers)
        {
            if (renderer != null)
            {
                renderer.sprite = null;
                renderer.enabled = false;
            }
        }
    }

    private bool EnsureGroundShadow()
    {
        if (groundShadow == null)
        {
            groundShadow = GetComponentInChildren<GroundShadow>(true);
        }

        if (groundShadow == null)
        {
            GameObject shadowObject = new GameObject("GroundShadow");
            shadowObject.transform.SetParent(transform, false);
            groundShadow = shadowObject.AddComponent<GroundShadow>();
        }

        if (groundShadow.transform.parent != transform)
        {
            groundShadow.transform.SetParent(transform, false);
        }

        return groundShadow != null;
    }

    private void UpdateGrowth(float deltaTime)
    {
        if (deltaTime <= 0f || currentStage >= definition.finalStage)
        {
            return;
        }

        growthElapsedSeconds += deltaTime;
        bool advanced = false;
        while (currentStage < definition.finalStage)
        {
            EnvironmentObjectStageDefinition stageDefinition =
                definition.stages[currentStage - 1];
            if (stageDefinition == null
                || growthElapsedSeconds < stageDefinition.secondsToNextStage)
            {
                break;
            }

            growthElapsedSeconds -= stageDefinition.secondsToNextStage;
            if (!ConfigureStage(currentStage + 1, growthElapsedSeconds))
            {
                Debug.LogError(
                    "Environment object '" + DefinitionId
                    + "' could not advance to stage " + (currentStage + 1) + ".",
                    this);
                return;
            }

            advanced = true;
        }

        if (currentStage >= definition.finalStage)
        {
            growthElapsedSeconds = 0f;
        }

        if (advanced)
        {
            MapManager mapManager = MapManager.Instance;
            if (mapManager != null)
            {
                mapManager.NotifyEnvironmentObjectChanged(this);
            }
        }
    }

    public bool TryGetOccupiedGridCells(
        float gridCellSize,
        out Vector2Int[] gridCells,
        Vector2Int? singleCellAnchor = null)
    {
        Vector2Int? anchor = singleCellAnchor ?? gridCellAnchor;
        if (definition != null
            && definition.occupancyMode == MapObjectOccupancyMode.ConfiguredCells)
        {
            if (definition.stages == null
                || currentStage < 1
                || currentStage > definition.stages.Length
                || definition.stages[currentStage - 1] == null)
            {
                gridCells = null;
                return false;
            }

            return MapObjectGridOccupancy.TryGetConfiguredGridCells(
                transform,
                gridCellSize,
                definition.stages[currentStage - 1].occupancyMaskRows,
                definition.stages[currentStage - 1].occupancyMaskOffset,
                out gridCells);
        }

        return MapObjectGridOccupancy.TryGetOccupiedGridCells(
            transform,
            definition != null
                ? definition.occupancyMode
                : MapObjectOccupancyMode.SpriteBounds,
            gridCellSize,
            out gridCells,
            anchor);
    }

    public void SetGridCells(Vector2Int anchorCell, IList<Vector2Int> gridCells)
    {
        GridCell = anchorCell;
        HasGridCell = true;
        gridCellAnchor = anchorCell;
        occupiedGridCells.Clear();
        if (gridCells != null)
        {
            for (int index = 0; index < gridCells.Count; index++)
            {
                if (!occupiedGridCells.Contains(gridCells[index]))
                {
                    occupiedGridCells.Add(gridCells[index]);
                }
            }
        }
    }

    private static bool IsValidGrowthElapsedTime(
        EnvironmentObjectDefinition objectDefinition,
        int stage,
        float elapsedSeconds)
    {
        if (float.IsNaN(elapsedSeconds)
            || float.IsInfinity(elapsedSeconds)
            || elapsedSeconds < 0f)
        {
            return false;
        }

        if (stage == objectDefinition.finalStage)
        {
            return elapsedSeconds == 0f;
        }

        EnvironmentObjectStageDefinition stageDefinition =
            objectDefinition.stages[stage - 1];
        return stageDefinition != null
            && elapsedSeconds < stageDefinition.secondsToNextStage;
    }
}
