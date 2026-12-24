using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    private sealed class DamagePopupState
    {
        public RectTransform rectTransform;
        public TextMeshProUGUI text;
        public float elapsed;
    }

    private static UIManager instance;

    public static UIManager Instance
    {
        get { return instance; }
    }

    [SerializeField] private GameObject[] buildingPrefabs;
    [SerializeField] private GameObject[] panels;
    [SerializeField] private int villagerDetailsPanelIndex = -1;
    [SerializeField] private int villagerJobAssignmentPanelIndex = 2;
    [SerializeField] private int villagerInfoPanelIndex = 4;
    [SerializeField] private GameObject topPanel;
    [SerializeField] private GameObject bottomPanel;
    [SerializeField] private Sprite[] resourceIcons;
    [SerializeField] private Sprite[] itemIcons;
    [SerializeField] private Sprite populationIcon;
    [SerializeField] private Sprite storageIcon;
    [SerializeField] private StorageSummaryPanel storageSummaryPanel;
    [SerializeField] private GameObject skillButtonPrefab;
    [SerializeField] private RectTransform skillButtonContainer;
    [SerializeField] private Sprite[] skillIcons;
    [SerializeField] private Texture2D defaultCursorImage;
    [SerializeField] private GameObject roadEndpointPrefab;
    [SerializeField] private LineRenderer roadPreviewPrefab;
    [SerializeField] private Sprite villagerOffscreenIndicatorSprite;
    [SerializeField] private Sprite incomingMonsterIcon;
    [SerializeField] private Sprite ongoingBattleIcon;
    [SerializeField] private VillagerHoverTooltip villagerHoverTooltipPrefab;
    [SerializeField] private ResourceHoverTooltip resourceHoverTooltipPrefab;
    [SerializeField] private ResourceHoverTooltip communityStorageHoverTooltipPrefab;
    [SerializeField] private HouseHoverTooltip houseHoverTooltipPrefab;
    [SerializeField] private SkillHoverTooltip skillHoverTooltipPrefab;
    [SerializeField] private SkillActionHandler[] skillActionHandlers;
    [SerializeField] private bool showDebugGrid;
    [SerializeField] private Color debugGridColor = new Color(0.1f, 0.85f, 1f, 0.55f);
    [SerializeField] private Color debugOccupiedCellFillColor = new Color(1f, 0.2f, 0.1f, 0.3f);
    [SerializeField, Min(1f)] private float debugGridLineWidth = 1f;

    private UISettings settings;
    private UnityEngine.Camera villagerTrackingCamera;
    private Canvas uiCanvas;
    private TextMeshProUGUI calendarText;
    private Image nightOverlay;
    private SkillHoverTooltip activeSkillHoverTooltip;
    private UIButton hoveredSkillButton;
    private readonly Dictionary<string, SkillActionHandler> skillActionHandlersById =
        new Dictionary<string, SkillActionHandler>(System.StringComparer.OrdinalIgnoreCase);
    private readonly List<Image> villagerOffscreenIndicators = new List<Image>();
    private readonly List<Image> incomingMonsterOffscreenIndicators = new List<Image>();
    private readonly List<Image> ongoingBattleOffscreenIndicators = new List<Image>();
    private readonly List<Vector2> visibleIndicatorScreenPositions = new List<Vector2>();
    private readonly HashSet<Monster> ongoingBattleMonsters = new HashSet<Monster>();
    private readonly List<DamagePopupState> damagePopups = new List<DamagePopupState>();
    private const int InitialResourceDisplayCount = 3;
    private const float TopBarActionButtonWidth = 120f;
    private const float TopBarActionValueWidth = 80f;
    private bool loggedMissingVillagerIndicator;
    private bool loggedMissingIncomingMonsterIndicator;
    private bool loggedMissingOngoingBattleIndicator;
    private bool loggedMissingVillagerCamera;
    private bool loggedMissingIncomingMonsterCamera;
    private bool loggedMissingOngoingBattleCamera;
    private bool loggedMissingVillagerPlayer;
    private bool loggedMissingOngoingBattlePlayer;
    private bool loggedInvalidVillagerDetailsPanel;
    private bool loggedInvalidUICanvas;
    private bool loggedMissingDamagePopupCamera;
    private bool loggedMissingDamagePopupFont;

    public GameObject RoadEndpointPrefab
    {
        get { return roadEndpointPrefab; }
    }

    public LineRenderer RoadPreviewPrefab
    {
        get { return roadPreviewPrefab; }
    }

    public Sprite GetResourceIcon(ResourceType resourceType)
    {
        GameData gameData = GameData.Instance;
        ResourceDefinition[] definitions = gameData.resourceDefinitions;
        if (definitions == null)
        {
            Debug.LogError("Resource definitions could not be loaded from GameData.", this);
            return null;
        }

        foreach (ResourceDefinition definition in definitions)
        {
            if (definition == null || definition.type != resourceType)
            {
                continue;
            }

            if (resourceIcons == null
                || definition.iconIndex < 0
                || definition.iconIndex >= resourceIcons.Length)
            {
                Debug.LogError(
                    "Resource icon index " + definition.iconIndex + " for " + resourceType
                    + " is outside the configured resource icon range.",
                    this);
                return null;
            }

            Sprite icon = resourceIcons[definition.iconIndex];
            if (icon == null)
            {
                Debug.LogError("No resource icon is assigned at index " + definition.iconIndex + ".", this);
            }

            return icon;
        }

        Debug.LogError("No resource definition is configured for " + resourceType + ".", this);
        return null;
    }

    public void ShowSkillTooltip(string skillId, UIButton sourceButton)
    {
        if (sourceButton == null || string.IsNullOrWhiteSpace(skillId))
        {
            Debug.LogError("Cannot show a skill tooltip without a skill ID and source button.", this);
            return;
        }

        hoveredSkillButton = sourceButton;
        GameData gameData = GameData.Instance;
        if (!gameData.TryGetSkillDefinition(skillId, out SkillDefinition skill))
        {
            Debug.LogError("No skill definition is configured for '" + skillId + "'.", this);
            HideSkillTooltip(sourceButton);
            return;
        }

        if (skillHoverTooltipPrefab == null)
        {
            Debug.LogError("A skill hover tooltip prefab is required.", this);
            HideSkillTooltip(sourceButton);
            return;
        }

        if (!TryGetUICanvas())
        {
            HideSkillTooltip(sourceButton);
            return;
        }

        Sprite manaIcon = null;
        int manaCost = 0;
        if (skill.showManaCost)
        {
            if (!TryGetSkillActionHandler(skill, out SkillActionHandler handler)
                || !handler.TryGetManaCost(skill.id, out manaCost)
                || manaCost < 0)
            {
                Debug.LogError(
                    "Skill '" + skill.id
                    + "' displays a mana cost but its action handler cannot provide a valid cost.",
                    this);
                HideSkillTooltip(sourceButton);
                return;
            }

            manaIcon = GetResourceIcon(ResourceType.Mana);
            if (manaIcon == null)
            {
                HideSkillTooltip(sourceButton);
                return;
            }
        }

        if (activeSkillHoverTooltip == null)
        {
            activeSkillHoverTooltip = Instantiate(
                skillHoverTooltipPrefab,
                uiCanvas.transform,
                false);
            if (activeSkillHoverTooltip == null)
            {
                Debug.LogError("Could not instantiate the skill hover tooltip.", this);
                HideSkillTooltip(sourceButton);
                return;
            }

            RectTransform tooltipRect = activeSkillHoverTooltip.transform as RectTransform;
            if (tooltipRect == null || tooltipRect.rect.width <= 0f || tooltipRect.rect.height <= 0f)
            {
                Debug.LogError(
                    "The skill hover tooltip prefab must have a RectTransform with positive dimensions.",
                    activeSkillHoverTooltip);
                Destroy(activeSkillHoverTooltip.gameObject);
                activeSkillHoverTooltip = null;
                HideSkillTooltip(sourceButton);
                return;
            }

            tooltipRect.anchorMin = new Vector2(0.5f, 0.5f);
            tooltipRect.anchorMax = new Vector2(0.5f, 0.5f);
            tooltipRect.pivot = new Vector2(0.5f, 0f);
            tooltipRect.localRotation = Quaternion.identity;
            activeSkillHoverTooltip.gameObject.SetActive(false);
        }

        if (!activeSkillHoverTooltip.SetSkill(skill, manaIcon, manaCost))
        {
            HideSkillTooltip(sourceButton);
            return;
        }

        RectTransform buttonRect = sourceButton.transform as RectTransform;
        if (buttonRect == null)
        {
            Debug.LogError("A skill button must have a RectTransform.", sourceButton);
            HideSkillTooltip(sourceButton);
            return;
        }

        Vector3[] buttonCorners = new Vector3[4];
        buttonRect.GetWorldCorners(buttonCorners);
        Vector3 buttonTopCenter = (buttonCorners[1] + buttonCorners[2]) * 0.5f;
        UnityEngine.Camera canvasCamera = uiCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : uiCanvas.worldCamera != null ? uiCanvas.worldCamera : UnityEngine.Camera.main;
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
            canvasCamera,
            buttonTopCenter);
        screenPosition.y += 8f;
        if (!activeSkillHoverTooltip.TrySetScreenPosition(
                uiCanvas,
                screenPosition,
                canvasCamera))
        {
            Debug.LogError("Could not position the skill hover tooltip on the Canvas.", this);
            HideSkillTooltip(sourceButton);
            return;
        }

        activeSkillHoverTooltip.transform.SetAsLastSibling();
        activeSkillHoverTooltip.gameObject.SetActive(true);
    }

    public void HideSkillTooltip(UIButton sourceButton)
    {
        if (sourceButton == null || hoveredSkillButton != sourceButton)
        {
            return;
        }

        hoveredSkillButton = null;
        if (activeSkillHoverTooltip != null && activeSkillHoverTooltip.gameObject.activeSelf)
        {
            activeSkillHoverTooltip.gameObject.SetActive(false);
        }
    }

    public Sprite GetItemIcon(VillagerItemType itemType)
    {
        GameData gameData = GameData.Instance;
        if (!gameData.TryGetItemDefinition(itemType, out ItemDefinition definition))
        {
            Debug.LogError("No item definition is configured for " + itemType + ".", this);
            return null;
        }

        if (itemIcons == null
            || definition.iconIndex < 0
            || definition.iconIndex >= itemIcons.Length)
        {
            Debug.LogError(
                "Item icon index " + definition.iconIndex + " for " + itemType
                + " is outside the configured item icon range.",
                this);
            return null;
        }

        Sprite icon = itemIcons[definition.iconIndex];
        if (icon == null)
        {
            Debug.LogError("No item icon is assigned at index " + definition.iconIndex + ".", this);
        }

        return icon;
    }

    public void ShowDamagePopup(Vector3 worldPosition, float damageAmount)
    {
        if (settings == null || damageAmount <= 0f || float.IsNaN(damageAmount)
            || float.IsInfinity(damageAmount))
        {
            Debug.LogError("Cannot display damage without valid UI settings and a positive damage amount.", this);
            return;
        }

        if (!TryGetUICanvas())
        {
            return;
        }

        UnityEngine.Camera worldCamera = UnityEngine.Camera.main;
        if (worldCamera == null)
        {
            if (!loggedMissingDamagePopupCamera)
            {
                Debug.LogError("Damage popups require a camera tagged MainCamera.", this);
                loggedMissingDamagePopupCamera = true;
            }

            return;
        }

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
        {
            if (!loggedMissingDamagePopupFont)
            {
                Debug.LogError("Damage popups require a default TextMeshPro font asset.", this);
                loggedMissingDamagePopupFont = true;
            }

            return;
        }

        Vector3 screenPosition = worldCamera.WorldToScreenPoint(
            worldPosition + (Vector3)settings.damagePopupWorldOffset);
        if (screenPosition.z <= 0f)
        {
            return;
        }

        RectTransform canvasRect = uiCanvas.transform as RectTransform;
        if (canvasRect == null)
        {
            Debug.LogError("The UIManager Canvas must have a RectTransform for damage popups.", this);
            return;
        }

        UnityEngine.Camera canvasCamera = uiCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : uiCanvas.worldCamera != null ? uiCanvas.worldCamera : worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                screenPosition,
                canvasCamera,
                out Vector2 canvasPosition))
        {
            return;
        }

        GameObject popupObject = new GameObject(
            "DamagePopup",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        popupObject.transform.SetParent(uiCanvas.transform, false);

        RectTransform popupRect = popupObject.GetComponent<RectTransform>();
        popupRect.anchorMin = new Vector2(0.5f, 0.5f);
        popupRect.anchorMax = new Vector2(0.5f, 0.5f);
        popupRect.pivot = new Vector2(0.5f, 0.5f);
        popupRect.sizeDelta = new Vector2(120f, 40f);
        popupRect.anchoredPosition = canvasPosition;

        TextMeshProUGUI popupText = popupObject.GetComponent<TextMeshProUGUI>();
        popupText.font = font;
        popupText.fontSize = settings.damagePopupFontSize;
        popupText.alignment = TextAlignmentOptions.Center;
        popupText.textWrappingMode = TextWrappingModes.NoWrap;
        popupText.raycastTarget = false;
        popupText.text = "-" + damageAmount.ToString("0.#");
        popupText.color = settings.damagePopupColor;
        damagePopups.Add(new DamagePopupState
        {
            rectTransform = popupRect,
            text = popupText
        });
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogError("Only one UIManager can be active at a time.", this);
            enabled = false;
            return;
        }

        instance = this;
        GameData gameData = GameData.Instance;
        settings = gameData.uiSettings;
        if (settings == null)
        {
            Debug.LogError("UI settings could not be loaded from GameData.", this);
            enabled = false;
            return;
        }

        InitializeSkillActionHandlers();
        SetDefaultCursor();

        if (villagerHoverTooltipPrefab != null
            || resourceHoverTooltipPrefab != null
            || communityStorageHoverTooltipPrefab != null
            || houseHoverTooltipPrefab != null)
        {
            Transform canvasTransform = transform.Find("Canvas");
            Canvas hoverTooltipCanvas = canvasTransform != null
                ? canvasTransform.GetComponent<Canvas>()
                : null;
            HoverTooltipController tooltipController =
                GetComponent<HoverTooltipController>();
            if (tooltipController == null)
            {
                tooltipController = gameObject.AddComponent<HoverTooltipController>();
            }

            tooltipController.Initialize(
                villagerHoverTooltipPrefab,
                resourceHoverTooltipPrefab,
                communityStorageHoverTooltipPrefab,
                houseHoverTooltipPrefab,
                hoverTooltipCanvas,
                settings.hoverTooltipWorldOffset);
        }
    }

    private void Start()
    {
        CreateSkillButtons();
        CreateInitialResourceDisplays();
        CreateCalendarDisplay();
        CreateNightOverlay();
        HideUnusedVillagerIndicators(0);
    }

    private void CreateSkillButtons()
    {
        if (skillButtonPrefab == null || skillButtonContainer == null)
        {
            Debug.LogError("UIManager requires a skill button prefab and scene container.", this);
            return;
        }

        GameData gameData = GameData.Instance;
        if (gameData.skillDefinitions == null || gameData.skillDefinitions.Length == 0)
        {
            Debug.LogError("No skill definitions are available to build the Skills panel.", this);
            return;
        }

        Transform skillsPanel = skillButtonContainer.parent;
        if (skillsPanel == null)
        {
            Debug.LogError("The skill button container must be parented to the Skills panel.", this);
            return;
        }

        for (int childIndex = skillsPanel.childCount - 1; childIndex >= 0; childIndex--)
        {
            Transform child = skillsPanel.GetChild(childIndex);
            if (child == skillButtonContainer)
            {
                continue;
            }

            UIButton legacySkillButton = child.GetComponent<UIButton>();
            if (legacySkillButton != null && legacySkillButton.IsSkillButton)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        for (int childIndex = skillButtonContainer.childCount - 1; childIndex >= 0; childIndex--)
        {
            Destroy(skillButtonContainer.GetChild(childIndex).gameObject);
        }

        int buttonIndex = 0;
        foreach (SkillDefinition skill in gameData.skillDefinitions)
        {
            if (skill == null
                || !TryGetSkillActionHandler(skill, out _))
            {
                Debug.LogError(
                    "Cannot create a button for skill '" + (skill != null ? skill.id : "null")
                    + "' because its action handler is not registered.",
                    this);
                continue;
            }

            if (skillIcons == null || skill.iconIndex < 0 || skill.iconIndex >= skillIcons.Length)
            {
                Debug.LogError(
                    "Skill icon index " + skill.iconIndex + " for '" + skill.id
                    + "' is outside the configured skill icon range.",
                    this);
                continue;
            }

            Sprite icon = skillIcons[skill.iconIndex];
            if (icon == null)
            {
                Debug.LogError("No skill icon is assigned at index " + skill.iconIndex + ".", this);
                continue;
            }

            GameObject buttonObject = Instantiate(skillButtonPrefab, skillButtonContainer, false);
            if (buttonObject == null)
            {
                Debug.LogError("Could not instantiate the button for skill '" + skill.id + "'.", this);
                continue;
            }

            UIButton button = buttonObject.GetComponent<UIButton>();
            if (button == null || !button.ConfigureSkill(skill.id, icon))
            {
                Debug.LogError(
                    "The skill button prefab could not be configured for '" + skill.id + "'.",
                    buttonObject);
                Destroy(buttonObject);
                continue;
            }

            RectTransform buttonRect = buttonObject.transform as RectTransform;
            if (buttonRect == null)
            {
                Debug.LogError("The skill button prefab must use a RectTransform.", buttonObject);
                Destroy(buttonObject);
                continue;
            }

            buttonRect.anchorMin = Vector2.zero;
            buttonRect.anchorMax = Vector2.zero;
            buttonRect.pivot = Vector2.zero;
            buttonRect.anchoredPosition = new Vector2(buttonIndex * 62f, 0f);
            buttonObject.name = skill.id + "SkillButton";
            buttonIndex++;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            HandleEscapePressed();
            return;
        }

        if (Input.GetMouseButtonDown(1) && IsSkillWorldInteractionActive())
        {
            CancelSkillWorldInteractions(null);
            return;
        }

        if (!Input.GetMouseButtonDown(0)
            || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            || (MapManager.Instance != null && MapManager.Instance.IsWorldInteractionActive)
            || IsSkillWorldInteractionActive())
        {
            return;
        }

        UnityEngine.Camera mainCamera = UnityEngine.Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        Ray pointerRay = mainCamera.ScreenPointToRay(Input.mousePosition);
        Plane villagerPlane = new Plane(Vector3.forward, Vector3.zero);
        if (!villagerPlane.Raycast(pointerRay, out float rayDistance))
        {
            return;
        }

        Collider2D collider = Physics2D.OverlapPoint(pointerRay.GetPoint(rayDistance));
        Villager villager = collider != null ? collider.GetComponentInParent<Villager>() : null;
        if (villager != null && villager.isActiveAndEnabled)
        {
            ShowVillagerDetails(villager);
        }
    }

    private void HandleEscapePressed()
    {
        CancelSkillWorldInteractions(null);
        if (panels == null)
        {
            Debug.LogError("Cannot handle Escape because no game panels are configured.", this);
            return;
        }

        GameObject gameMenuPanel = null;
        bool closedOpenPanel = false;
        foreach (GameObject panel in panels)
        {
            if (panel == null)
            {
                continue;
            }

            if (panel.GetComponent<GamePanelController>() != null)
            {
                gameMenuPanel = panel;
            }

            if (panel.activeSelf)
            {
                panel.SetActive(false);
                closedOpenPanel = true;
            }
        }

        if (closedOpenPanel)
        {
            return;
        }

        if (gameMenuPanel == null)
        {
            Debug.LogError("Cannot open the Game Menu because it is not in the configured panel list.", this);
            return;
        }

        gameMenuPanel.SetActive(true);
    }

    private void LateUpdate()
    {
        UpdateDamagePopups();
        UpdateCalendarDisplay();
        visibleIndicatorScreenPositions.Clear();
        UpdateVillagerOffscreenIndicators();
        UpdateIncomingMonsterIndicators();
        UpdateOngoingBattleIndicators();
    }

    private void UpdateCalendarDisplay()
    {
        GameCalendar calendar = GameCalendar.Instance;
        if (calendar == null)
        {
            if (nightOverlay != null)
            {
                nightOverlay.enabled = false;
            }

            return;
        }

        if (calendarText != null)
        {
            string displayText = calendar.GetDisplayText();
            if (calendarText.text != displayText)
            {
                calendarText.text = displayText;
            }
        }

        if (nightOverlay != null)
        {
            nightOverlay.enabled = calendar.IsNight;
        }
    }

    private void UpdateVillagerOffscreenIndicators()
    {
        if (!settings.trackVillagers)
        {
            HideUnusedVillagerIndicators(0);
            return;
        }

        Villager selectedVillager = null;
        if (!showDebugGrid && !TryGetSelectedVillagerForIndicator(out selectedVillager))
        {
            HideUnusedVillagerIndicators(0);
            return;
        }

        if (villagerTrackingCamera == null)
        {
            villagerTrackingCamera = UnityEngine.Camera.main;
        }

        if (villagerTrackingCamera == null)
        {
            if (!loggedMissingVillagerCamera)
            {
                Debug.LogError(
                    "Villager tracking requires a camera tagged MainCamera.",
                    this);
                loggedMissingVillagerCamera = true;
            }

            HideUnusedVillagerIndicators(0);
            return;
        }

        Player player = Player.Instance;
        if (player == null || player.Villagers == null)
        {
            if (!loggedMissingVillagerPlayer)
            {
                Debug.LogError("Villager tracking requires an active Player with a villager registry.", this);
                loggedMissingVillagerPlayer = true;
            }

            HideUnusedVillagerIndicators(0);
            return;
        }

        Rect cameraBounds = villagerTrackingCamera.pixelRect;
        int visibleIndicatorCount = 0;

        foreach (VillagerRecord record in player.Villagers)
        {
            Villager villager = record != null ? record.Villager : null;
            if (villager == null
                || !villager.isActiveAndEnabled
                || (!showDebugGrid && villager != selectedVillager))
            {
                continue;
            }

            if (!TryGetOffscreenIndicatorPosition(
                    villager.transform.position,
                    cameraBounds,
                    out Vector2 indicatorScreenPosition))
            {
                continue;
            }

            if (!TryCreateVillagerIndicator(visibleIndicatorCount))
            {
                HideUnusedVillagerIndicators(visibleIndicatorCount);
                return;
            }

            Image indicator = villagerOffscreenIndicators[visibleIndicatorCount];
            if (TryPositionOffscreenIndicator(indicator, indicatorScreenPosition))
            {
                SetIndicatorVisible(indicator, true);
                visibleIndicatorScreenPositions.Add(indicatorScreenPosition);
                visibleIndicatorCount++;
            }
            else
            {
                SetIndicatorVisible(indicator, false);
            }
        }

        HideUnusedVillagerIndicators(visibleIndicatorCount);
    }

    private void UpdateIncomingMonsterIndicators()
    {
        MonsterManager monsterManager = MonsterManager.Instance;
        if (monsterManager == null)
        {
            HideUnusedIncomingMonsterIndicators(0);
            return;
        }

        if (villagerTrackingCamera == null)
        {
            villagerTrackingCamera = UnityEngine.Camera.main;
        }

        if (villagerTrackingCamera == null)
        {
            if (!loggedMissingIncomingMonsterCamera)
            {
                Debug.LogError(
                    "Incoming monster tracking requires a camera tagged MainCamera.",
                    this);
                loggedMissingIncomingMonsterCamera = true;
            }

            HideUnusedIncomingMonsterIndicators(0);
            return;
        }

        Rect cameraBounds = villagerTrackingCamera.pixelRect;
        int visibleIndicatorCount = 0;

        foreach (Monster monster in monsterManager.Monsters)
        {
            if (monster == null
                || !monster.isActiveAndEnabled
                || !monsterManager.IsAttackSpawned(monster)
                || !monster.IsIncomingToRoad)
            {
                continue;
            }

            if (!TryGetOffscreenIndicatorPosition(
                    monster.transform.position,
                    cameraBounds,
                    out Vector2 indicatorScreenPosition))
            {
                continue;
            }

            if (!TryCreateIncomingMonsterIndicator(visibleIndicatorCount))
            {
                HideUnusedIncomingMonsterIndicators(visibleIndicatorCount);
                return;
            }

            Image indicator = incomingMonsterOffscreenIndicators[visibleIndicatorCount];
            if (TryPositionOffscreenIndicator(indicator, indicatorScreenPosition))
            {
                SetIndicatorVisible(indicator, true);
                visibleIndicatorScreenPositions.Add(indicatorScreenPosition);
                visibleIndicatorCount++;
            }
            else
            {
                SetIndicatorVisible(indicator, false);
            }
        }

        HideUnusedIncomingMonsterIndicators(visibleIndicatorCount);
    }

    private void UpdateOngoingBattleIndicators()
    {
        ongoingBattleMonsters.Clear();
        MonsterManager monsterManager = MonsterManager.Instance;
        Player player = Player.Instance;
        if (monsterManager == null)
        {
            HideUnusedOngoingBattleIndicators(0);
            return;
        }

        if (player == null || player.Villagers == null)
        {
            if (!loggedMissingOngoingBattlePlayer)
            {
                Debug.LogError(
                    "Ongoing battle indicators require an active Player with a villager registry.",
                    this);
                loggedMissingOngoingBattlePlayer = true;
            }

            HideUnusedOngoingBattleIndicators(0);
            return;
        }

        if (villagerTrackingCamera == null)
        {
            villagerTrackingCamera = UnityEngine.Camera.main;
        }

        if (villagerTrackingCamera == null)
        {
            if (!loggedMissingOngoingBattleCamera)
            {
                Debug.LogError(
                    "Ongoing battle indicators require a camera tagged MainCamera.",
                    this);
                loggedMissingOngoingBattleCamera = true;
            }

            HideUnusedOngoingBattleIndicators(0);
            return;
        }

        foreach (VillagerRecord record in player.Villagers)
        {
            Villager villager = record != null ? record.Villager : null;
            if (villager == null
                || !villager.isActiveAndEnabled
                || !villager.IsCombatEngaged
                || !(villager.CurrentCombatTarget is Monster targetMonster)
                || targetMonster == null
                || !targetMonster.IsAlive
                || !targetMonster.isActiveAndEnabled)
            {
                continue;
            }

            ongoingBattleMonsters.Add(targetMonster);
        }

        foreach (Monster monster in monsterManager.Monsters)
        {
            if (monster != null
                && monster.isActiveAndEnabled
                && monster.IsAlive
                && monster.IsCombatEngaged
                && monster.CurrentCombatTarget is Villager targetVillager
                && targetVillager != null
                && targetVillager.isActiveAndEnabled
                && targetVillager.IsAlive)
            {
                ongoingBattleMonsters.Add(monster);
            }
        }

        Rect cameraBounds = villagerTrackingCamera.pixelRect;
        int visibleIndicatorCount = 0;
        foreach (Monster monster in monsterManager.Monsters)
        {
            if (monster == null
                || !monster.isActiveAndEnabled
                || !monster.IsAlive
                || !ongoingBattleMonsters.Contains(monster)
                || !TryGetOffscreenIndicatorPosition(
                    monster.transform.position,
                    cameraBounds,
                    out Vector2 indicatorScreenPosition))
            {
                continue;
            }

            if (!TryCreateOngoingBattleIndicator(visibleIndicatorCount))
            {
                HideUnusedOngoingBattleIndicators(visibleIndicatorCount);
                return;
            }

            Image indicator = ongoingBattleOffscreenIndicators[visibleIndicatorCount];
            if (TryPositionOffscreenIndicator(indicator, indicatorScreenPosition))
            {
                SetIndicatorVisible(indicator, true);
                visibleIndicatorScreenPositions.Add(indicatorScreenPosition);
                visibleIndicatorCount++;
            }
            else
            {
                SetIndicatorVisible(indicator, false);
            }
        }

        HideUnusedOngoingBattleIndicators(visibleIndicatorCount);
    }

    private bool TryGetSelectedVillagerForIndicator(out Villager villager)
    {
        villager = null;
        if (panels == null
            || villagerDetailsPanelIndex < 0
            || villagerDetailsPanelIndex >= panels.Length
            || panels[villagerDetailsPanelIndex] == null)
        {
            if (!loggedInvalidVillagerDetailsPanel)
            {
                Debug.LogError(
                    "Off-screen villager tracking requires a configured villager details panel.",
                    this);
                loggedInvalidVillagerDetailsPanel = true;
            }

            return false;
        }

        GameObject panelObject = panels[villagerDetailsPanelIndex];
        if (!panelObject.activeInHierarchy)
        {
            return false;
        }

        VillagerDetailsPanel detailsPanel =
            panelObject.GetComponentInChildren<VillagerDetailsPanel>(true);
        if (detailsPanel == null)
        {
            if (!loggedInvalidVillagerDetailsPanel)
            {
                Debug.LogError(
                    "The villager details panel must contain a VillagerDetailsPanel component.",
                    panelObject);
                loggedInvalidVillagerDetailsPanel = true;
            }

            return false;
        }

        villager = detailsPanel.SelectedVillager;
        return villager != null && villager.isActiveAndEnabled;
    }

    private void OnGUI()
    {
        if (!showDebugGrid || Event.current.type != EventType.Repaint)
        {
            return;
        }

        MapManager mapManager = MapManager.Instance;
        UnityEngine.Camera mapCamera = UnityEngine.Camera.main;
        if (mapManager == null || mapCamera == null || mapManager.GridCellSize <= 0f)
        {
            return;
        }

        Vector2 mapSize = mapManager.MapSize;
        if (mapSize.x <= 0f || mapSize.y <= 0f)
        {
            return;
        }

        Vector3 mapCenter = mapManager.MapCenter;
        float minX = mapCenter.x - mapSize.x * 0.5f;
        float maxX = mapCenter.x + mapSize.x * 0.5f;
        float minY = mapCenter.y - mapSize.y * 0.5f;
        float maxY = mapCenter.y + mapSize.y * 0.5f;
        float gridCellSize = mapManager.GridCellSize;
        Color previousColor = GUI.color;
        DrawOccupiedPlacementCells(mapManager, mapCamera);
        GUI.color = debugGridColor;

        DrawDebugGridAxis(
            mapCamera,
            minX,
            maxX,
            minY,
            maxY,
            mapCenter.z,
            gridCellSize,
            true);
        DrawDebugGridAxis(
            mapCamera,
            minY,
            maxY,
            minX,
            maxX,
            mapCenter.z,
            gridCellSize,
            false);

        GUI.color = previousColor;
    }

    private void DrawOccupiedPlacementCells(
        MapManager mapManager,
        UnityEngine.Camera mapCamera)
    {
        Color previousColor = GUI.color;
        GUI.color = debugOccupiedCellFillColor;
        foreach (Vector2Int cell in mapManager.OccupiedPlacementCells)
        {
            DrawGridCellFill(mapManager, mapCamera, cell);
        }

        GUI.color = previousColor;
    }

    private void DrawGridCellFill(
        MapManager mapManager,
        UnityEngine.Camera mapCamera,
        Vector2Int cell)
    {
        Bounds cellBounds = mapManager.GetGridCellBounds(cell);
        Vector3 screenBottomLeft = mapCamera.WorldToScreenPoint(cellBounds.min);
        Vector3 screenTopRight = mapCamera.WorldToScreenPoint(cellBounds.max);
        if (screenBottomLeft.z <= 0f || screenTopRight.z <= 0f)
        {
            return;
        }

        float left = Mathf.Min(screenBottomLeft.x, screenTopRight.x);
        float right = Mathf.Max(screenBottomLeft.x, screenTopRight.x);
        float top = Screen.height - Mathf.Max(screenBottomLeft.y, screenTopRight.y);
        float bottom = Screen.height - Mathf.Min(screenBottomLeft.y, screenTopRight.y);
        if (right <= left || bottom <= top)
        {
            return;
        }

        GUI.DrawTexture(new Rect(left, top, right - left, bottom - top), Texture2D.whiteTexture);
    }

    private void DrawDebugGridAxis(
        UnityEngine.Camera mapCamera,
        float axisMinimum,
        float axisMaximum,
        float crossAxisMinimum,
        float crossAxisMaximum,
        float worldZ,
        float gridCellSize,
        bool isVertical)
    {
        DrawProjectedDebugGridLine(
            mapCamera,
            axisMinimum,
            crossAxisMinimum,
            axisMinimum,
            crossAxisMaximum,
            worldZ,
            isVertical);

        float firstGridLine = Mathf.Ceil(axisMinimum / gridCellSize) * gridCellSize;
        for (float axisPosition = firstGridLine;
             axisPosition < axisMaximum;
             axisPosition += gridCellSize)
        {
            if (axisPosition <= axisMinimum)
            {
                continue;
            }

            DrawProjectedDebugGridLine(
                mapCamera,
                axisPosition,
                crossAxisMinimum,
                axisPosition,
                crossAxisMaximum,
                worldZ,
                isVertical);
        }

        DrawProjectedDebugGridLine(
            mapCamera,
            axisMaximum,
            crossAxisMinimum,
            axisMaximum,
            crossAxisMaximum,
            worldZ,
            isVertical);
    }

    private void DrawProjectedDebugGridLine(
        UnityEngine.Camera mapCamera,
        float axisStart,
        float crossAxisStart,
        float axisEnd,
        float crossAxisEnd,
        float worldZ,
        bool isVertical)
    {
        Vector3 worldStart = isVertical
            ? new Vector3(axisStart, crossAxisStart, worldZ)
            : new Vector3(crossAxisStart, axisStart, worldZ);
        Vector3 worldEnd = isVertical
            ? new Vector3(axisEnd, crossAxisEnd, worldZ)
            : new Vector3(crossAxisEnd, axisEnd, worldZ);

        Vector3 screenStart = mapCamera.WorldToScreenPoint(worldStart);
        Vector3 screenEnd = mapCamera.WorldToScreenPoint(worldEnd);
        if (screenStart.z <= 0f || screenEnd.z <= 0f)
        {
            return;
        }

        Vector2 guiStart = new Vector2(screenStart.x, Screen.height - screenStart.y);
        Vector2 guiEnd = new Vector2(screenEnd.x, Screen.height - screenEnd.y);
        Vector2 difference = guiEnd - guiStart;
        float length = difference.magnitude;
        if (length <= Mathf.Epsilon)
        {
            return;
        }

        Matrix4x4 previousMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(difference.y, difference.x) * Mathf.Rad2Deg, guiStart);
        GUI.DrawTexture(
            new Rect(guiStart.x, guiStart.y - debugGridLineWidth * 0.5f, length, debugGridLineWidth),
            Texture2D.whiteTexture);
        GUI.matrix = previousMatrix;
    }

    private bool TryGetOffscreenIndicatorPosition(
        Vector3 worldPosition,
        Rect cameraBounds,
        out Vector2 indicatorScreenPosition)
    {
        indicatorScreenPosition = Vector2.zero;
        if (villagerTrackingCamera == null)
        {
            return false;
        }

        Vector3 screenPosition = villagerTrackingCamera.WorldToScreenPoint(worldPosition);
        bool isOffscreen = screenPosition.z <= 0f
            || screenPosition.x < cameraBounds.xMin
            || screenPosition.x > cameraBounds.xMax
            || screenPosition.y < cameraBounds.yMin
            || screenPosition.y > cameraBounds.yMax;
        if (!isOffscreen)
        {
            return false;
        }

        Vector2 screenCenter = cameraBounds.center;
        Vector2 direction = new Vector2(screenPosition.x, screenPosition.y) - screenCenter;
        if (screenPosition.z <= 0f)
        {
            direction = -direction;
        }

        if (direction.sqrMagnitude <= Mathf.Epsilon)
        {
            return false;
        }

        direction.Normalize();
        Vector2 halfBounds = new Vector2(
            Mathf.Max(0f, cameraBounds.width * 0.5f - settings.villagerIndicatorEdgeInset),
            Mathf.Max(0f, cameraBounds.height * 0.5f - settings.villagerIndicatorEdgeInset));
        float distanceToEdge = Mathf.Min(
            Mathf.Abs(direction.x) > Mathf.Epsilon
                ? halfBounds.x / Mathf.Abs(direction.x)
                : float.PositiveInfinity,
            Mathf.Abs(direction.y) > Mathf.Epsilon
                ? halfBounds.y / Mathf.Abs(direction.y)
                : float.PositiveInfinity);
        indicatorScreenPosition = FindAvailableIndicatorPosition(
            screenCenter + direction * distanceToEdge,
            direction,
            cameraBounds);
        return true;
    }

    private Vector2 FindAvailableIndicatorPosition(
        Vector2 basePosition,
        Vector2 direction,
        Rect cameraBounds)
    {
        float marginX = Mathf.Min(
            Mathf.Max(settings.villagerIndicatorEdgeInset, settings.villagerIndicatorSize.x * 0.5f),
            cameraBounds.width * 0.5f);
        float marginY = Mathf.Min(
            Mathf.Max(settings.villagerIndicatorEdgeInset, settings.villagerIndicatorSize.y * 0.5f),
            cameraBounds.height * 0.5f);
        Vector2 tangent = new Vector2(-direction.y, direction.x);
        float spacing = Mathf.Max(settings.villagerIndicatorSize.x, settings.villagerIndicatorSize.y) + 4f;
        int candidateCount = visibleIndicatorScreenPositions.Count * 2 + 1;

        for (int candidateIndex = 0; candidateIndex < candidateCount; candidateIndex++)
        {
            int offsetIndex = (candidateIndex + 1) / 2;
            float offset = candidateIndex == 0
                ? 0f
                : ((candidateIndex % 2 == 1) ? offsetIndex : -offsetIndex) * spacing;
            Vector2 candidate = basePosition + tangent * offset;
            candidate.x = Mathf.Clamp(
                candidate.x,
                cameraBounds.xMin + marginX,
                cameraBounds.xMax - marginX);
            candidate.y = Mathf.Clamp(
                candidate.y,
                cameraBounds.yMin + marginY,
                cameraBounds.yMax - marginY);

            bool overlapsExistingIndicator = false;
            foreach (Vector2 existingPosition in visibleIndicatorScreenPositions)
            {
                bool overlapsHorizontally = Mathf.Abs(candidate.x - existingPosition.x)
                    < settings.villagerIndicatorSize.x + 4f;
                bool overlapsVertically = Mathf.Abs(candidate.y - existingPosition.y)
                    < settings.villagerIndicatorSize.y + 4f;
                if (overlapsHorizontally && overlapsVertically)
                {
                    overlapsExistingIndicator = true;
                    break;
                }
            }

            if (!overlapsExistingIndicator)
            {
                return candidate;
            }
        }

        return basePosition;
    }

    private bool TryPositionOffscreenIndicator(Image indicator, Vector2 screenPosition)
    {
        Canvas canvas = indicator.canvas;
        RectTransform parentRectTransform = indicator.transform.parent as RectTransform;
        if (canvas == null || parentRectTransform == null)
        {
            if (!loggedInvalidUICanvas)
            {
                Debug.LogError(
                    "Off-screen indicators must be UI Images under a Canvas.",
                    this);
                loggedInvalidUICanvas = true;
            }

            return false;
        }

        UnityEngine.Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera != null ? canvas.worldCamera : villagerTrackingCamera;
        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(
                parentRectTransform,
                screenPosition,
                canvasCamera,
                out Vector3 worldPosition))
        {
            return false;
        }

        RectTransform indicatorRectTransform = indicator.rectTransform;
        indicatorRectTransform.position = worldPosition;
        return true;
    }

    private bool TryCreateVillagerIndicator(int index)
    {
        return TryCreateOffscreenIndicator(
            villagerOffscreenIndicators,
            villagerOffscreenIndicatorSprite,
            "Villager",
            index,
            ref loggedMissingVillagerIndicator);
    }

    private bool TryCreateIncomingMonsterIndicator(int index)
    {
        return TryCreateOffscreenIndicator(
            incomingMonsterOffscreenIndicators,
            incomingMonsterIcon,
            "IncomingMonster",
            index,
            ref loggedMissingIncomingMonsterIndicator);
    }

    private bool TryCreateOngoingBattleIndicator(int index)
    {
        return TryCreateOffscreenIndicator(
            ongoingBattleOffscreenIndicators,
            ongoingBattleIcon,
            "OngoingBattle",
            index,
            ref loggedMissingOngoingBattleIndicator);
    }

    private bool TryCreateOffscreenIndicator(
        List<Image> indicators,
        Sprite sprite,
        string indicatorName,
        int index,
        ref bool loggedMissingSprite)
    {
        if (index < indicators.Count)
        {
            return indicators[index] != null;
        }

        if (sprite == null)
        {
            if (!loggedMissingSprite)
            {
                Debug.LogError(
                    indicatorName + " tracking is enabled, but no off-screen indicator Sprite is assigned.",
                    this);
                loggedMissingSprite = true;
            }

            return false;
        }

        if (!TryGetUICanvas())
        {
            return false;
        }

        GameObject indicatorObject = new GameObject(
            indicatorName + "OffscreenIndicator_" + index,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        indicatorObject.transform.SetParent(uiCanvas.transform, false);

        RectTransform indicatorRectTransform = indicatorObject.GetComponent<RectTransform>();
        indicatorRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        indicatorRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        indicatorRectTransform.pivot = new Vector2(0.5f, 0.5f);
        indicatorRectTransform.sizeDelta = settings.villagerIndicatorSize;
        indicatorRectTransform.localRotation = Quaternion.identity;

        Image indicator = indicatorObject.GetComponent<Image>();
        indicator.sprite = sprite;
        indicator.preserveAspect = true;
        indicator.raycastTarget = false;
        indicatorObject.SetActive(false);
        indicators.Add(indicator);
        return true;
    }

    private bool TryGetUICanvas()
    {
        if (uiCanvas == null)
        {
            Transform canvasTransform = transform.Find("Canvas");
            if (canvasTransform == null)
            {
                if (!loggedInvalidUICanvas)
                {
                    Debug.LogError(
                        "The UIManager requires an immediate child named Canvas.",
                        this);
                    loggedInvalidUICanvas = true;
                }

                return false;
            }

            uiCanvas = canvasTransform.GetComponent<Canvas>();
        }

        if (uiCanvas == null)
        {
            if (!loggedInvalidUICanvas)
            {
                Debug.LogError(
                    "The immediate child named Canvas under the UIManager GameObject must have a Canvas component.",
                    this);
                loggedInvalidUICanvas = true;
            }

            return false;
        }

        return true;
    }

    private void UpdateDamagePopups()
    {
        for (int index = damagePopups.Count - 1; index >= 0; index--)
        {
            DamagePopupState popup = damagePopups[index];
            if (popup == null || popup.rectTransform == null || popup.text == null)
            {
                damagePopups.RemoveAt(index);
                continue;
            }

            popup.elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(
                popup.elapsed / settings.damagePopupDurationSeconds);
            popup.rectTransform.anchoredPosition += Vector2.up
                * settings.damagePopupRiseSpeedPixelsPerSecond
                * Time.deltaTime;
            Color popupColor = settings.damagePopupColor;
            popupColor.a *= 1f - progress;
            popup.text.color = popupColor;

            if (progress >= 1f)
            {
                Destroy(popup.text.gameObject);
                damagePopups.RemoveAt(index);
            }
        }
    }

    private void HideUnusedVillagerIndicators(int firstHiddenIndex)
    {
        for (int index = firstHiddenIndex; index < villagerOffscreenIndicators.Count; index++)
        {
            SetIndicatorVisible(villagerOffscreenIndicators[index], false);
        }
    }

    private void HideUnusedIncomingMonsterIndicators(int firstHiddenIndex)
    {
        for (int index = firstHiddenIndex;
            index < incomingMonsterOffscreenIndicators.Count;
            index++)
        {
            SetIndicatorVisible(incomingMonsterOffscreenIndicators[index], false);
        }
    }

    private void HideUnusedOngoingBattleIndicators(int firstHiddenIndex)
    {
        for (int index = firstHiddenIndex;
            index < ongoingBattleOffscreenIndicators.Count;
            index++)
        {
            SetIndicatorVisible(ongoingBattleOffscreenIndicators[index], false);
        }
    }

    private void SetIndicatorVisible(Image indicator, bool isVisible)
    {
        if (indicator != null && indicator.gameObject.activeSelf != isVisible)
        {
            indicator.gameObject.SetActive(isVisible);
        }
    }

    private void CreateInitialResourceDisplays()
    {
        if (topPanel == null)
        {
            Debug.LogError("A top panel must be assigned to display player resources.", this);
            return;
        }

        Player player = Player.Instance;
        if (player == null || player.resources == null)
        {
            Debug.LogError("Player resources are not available to create resource displays.", this);
            return;
        }

        int displayCount = Mathf.Min(InitialResourceDisplayCount, player.resources.Length);

        GameObject containerObject = new GameObject("PlayerResourceDisplays", typeof(RectTransform));
        RectTransform container = containerObject.GetComponent<RectTransform>();
        container.SetParent(topPanel.transform, false);
        container.anchorMin = new Vector2(0f, 1f);
        container.anchorMax = new Vector2(0f, 1f);
        container.pivot = new Vector2(0f, 1f);
        container.anchoredPosition = new Vector2(12f, -12f);
        container.sizeDelta = new Vector2(
            displayCount * 112f + TopBarActionButtonWidth * 2f + 8f,
            40f);

        HorizontalLayoutGroup containerLayout = containerObject.AddComponent<HorizontalLayoutGroup>();
        containerLayout.childAlignment = TextAnchor.MiddleLeft;
        containerLayout.spacing = 8f;
        containerLayout.childControlWidth = false;
        containerLayout.childControlHeight = false;
        containerLayout.childForceExpandWidth = false;
        containerLayout.childForceExpandHeight = false;

        for (int index = 0; index < displayCount; index++)
        {
            ResourceRecord resource = player.resources[index];
            if (resource == null)
            {
                Debug.LogError("Player resource entry " + index + " is null.", this);
                continue;
            }

            Sprite icon = GetResourceIcon(resource.type);
            if (icon == null)
            {
                continue;
            }

            CreateResourceDisplay(container, resource.type, icon);
        }

        CreateStorageDisplay(container);
        CreatePopulationDisplay(container);
    }

    private void CreateCalendarDisplay()
    {
        if (topPanel == null)
        {
            Debug.LogError("A top panel must be assigned to display the calendar.", this);
            return;
        }

        GameCalendar calendar = GameCalendar.Instance;
        if (calendar == null)
        {
            Debug.LogError("A GameCalendar must be active to display the calendar.", this);
            return;
        }

        GameObject textObject = new GameObject(
            "CalendarDisplay",
            typeof(RectTransform),
            typeof(TextMeshProUGUI));
        RectTransform textTransform = textObject.GetComponent<RectTransform>();
        textTransform.SetParent(topPanel.transform, false);
        textTransform.anchorMin = new Vector2(1f, 1f);
        textTransform.anchorMax = new Vector2(1f, 1f);
        textTransform.pivot = new Vector2(1f, 0.5f);
        textTransform.anchoredPosition = new Vector2(-164f, -42f);
        textTransform.sizeDelta = new Vector2(240f, 40f);

        calendarText = textObject.GetComponent<TextMeshProUGUI>();
        calendarText.font = TMP_Settings.defaultFontAsset;
        calendarText.fontSize = 16f;
        calendarText.alignment = TextAlignmentOptions.MidlineRight;
        calendarText.color = Color.white;
        calendarText.raycastTarget = false;
        calendarText.text = calendar.GetDisplayText();
    }

    private void CreateNightOverlay()
    {
        if (!TryGetUICanvas())
        {
            return;
        }

        GameCalendar calendar = GameCalendar.Instance;
        if (calendar == null)
        {
            Debug.LogError("A GameCalendar must be active to create the night overlay.", this);
            return;
        }

        GameObject overlayObject = new GameObject(
            "NightOverlay",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        RectTransform overlayTransform = overlayObject.GetComponent<RectTransform>();
        overlayTransform.SetParent(uiCanvas.transform, false);
        overlayTransform.SetAsFirstSibling();
        overlayTransform.anchorMin = Vector2.zero;
        overlayTransform.anchorMax = Vector2.one;
        overlayTransform.offsetMin = Vector2.zero;
        overlayTransform.offsetMax = Vector2.zero;

        nightOverlay = overlayObject.GetComponent<Image>();
        nightOverlay.color = new Color(0f, 0f, 0f, calendar.NightOverlayOpacity);
        nightOverlay.raycastTarget = false;
        nightOverlay.enabled = calendar.IsNight;
    }

    private void CreateStorageDisplay(Transform parent)
    {
        if (storageIcon == null)
        {
            Debug.LogError("A storage icon must be assigned in the UIManager.", this);
            return;
        }

        if (storageSummaryPanel == null
            || !TryGetPanelIndex(storageSummaryPanel.gameObject, out int panelIndex))
        {
            Debug.LogError(
                "The storage summary panel must be registered in UIManager.panels.",
                this);
            return;
        }

        GameObject rowObject = new GameObject(
            "CommunityStorage",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(LayoutElement),
            typeof(UIButton));
        RectTransform rowTransform = rowObject.GetComponent<RectTransform>();
        rowTransform.SetParent(parent, false);
        rowTransform.sizeDelta = new Vector2(TopBarActionButtonWidth, 36f);

        HorizontalLayoutGroup rowLayoutGroup = rowObject.AddComponent<HorizontalLayoutGroup>();
        rowLayoutGroup.childAlignment = TextAnchor.MiddleLeft;
        rowLayoutGroup.spacing = 6f;
        rowLayoutGroup.childControlWidth = false;
        rowLayoutGroup.childControlHeight = false;
        rowLayoutGroup.childForceExpandWidth = false;
        rowLayoutGroup.childForceExpandHeight = false;

        Image background = rowObject.GetComponent<Image>();
        background.color = Color.white;
        Button button = rowObject.GetComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0.08f);
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.2f);
        colors.pressedColor = new Color(1f, 1f, 1f, 0.3f);
        button.colors = colors;
        rowObject.GetComponent<UIButton>().ConfigurePanelToggle(panelIndex);

        LayoutElement rowLayout = rowObject.GetComponent<LayoutElement>();
        rowLayout.preferredWidth = TopBarActionButtonWidth;
        rowLayout.preferredHeight = 36f;

        GameObject iconObject = new GameObject(
            "Icon",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(LayoutElement));
        RectTransform iconTransform = iconObject.GetComponent<RectTransform>();
        iconTransform.SetParent(rowTransform, false);
        iconTransform.sizeDelta = new Vector2(28f, 28f);
        Image iconImage = iconObject.GetComponent<Image>();
        iconImage.sprite = storageIcon;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        LayoutElement iconLayout = iconObject.GetComponent<LayoutElement>();
        iconLayout.preferredWidth = 28f;
        iconLayout.preferredHeight = 28f;

        GameObject valueObject = new GameObject(
            "Value",
            typeof(RectTransform),
            typeof(TextMeshProUGUI),
            typeof(UITextValue),
            typeof(LayoutElement));
        RectTransform valueTransform = valueObject.GetComponent<RectTransform>();
        valueTransform.SetParent(rowTransform, false);
        valueTransform.sizeDelta = new Vector2(TopBarActionValueWidth, 32f);

        TextMeshProUGUI valueText = valueObject.GetComponent<TextMeshProUGUI>();
        valueText.font = TMP_Settings.defaultFontAsset;
        valueText.fontSize = 17f;
        valueText.alignment = TextAlignmentOptions.MidlineLeft;
        valueText.color = Color.white;
        valueText.raycastTarget = false;

        LayoutElement valueLayout = valueObject.GetComponent<LayoutElement>();
        valueLayout.preferredWidth = TopBarActionValueWidth;
        valueLayout.preferredHeight = 32f;

        valueObject.GetComponent<UITextValue>().SetValueDefinition(new UIValueDefinition
        {
            type = UIValueType.CommunityStorage
        });
    }

    private void CreatePopulationDisplay(Transform parent)
    {
        GameObject rowObject = new GameObject(
            "Population",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(LayoutElement));
        RectTransform rowTransform = rowObject.GetComponent<RectTransform>();
        rowTransform.SetParent(parent, false);
        rowTransform.sizeDelta = new Vector2(TopBarActionButtonWidth, 36f);

        HorizontalLayoutGroup rowLayoutGroup = rowObject.AddComponent<HorizontalLayoutGroup>();
        rowLayoutGroup.childAlignment = TextAnchor.MiddleLeft;
        rowLayoutGroup.padding = new RectOffset(0, 0, 0, 0);
        rowLayoutGroup.spacing = 6f;
        rowLayoutGroup.childControlWidth = false;
        rowLayoutGroup.childControlHeight = false;
        rowLayoutGroup.childForceExpandWidth = false;
        rowLayoutGroup.childForceExpandHeight = false;

        Image background = rowObject.GetComponent<Image>();
        background.color = Color.white;
        Button button = rowObject.GetComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0.08f);
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.2f);
        colors.pressedColor = new Color(1f, 1f, 1f, 0.3f);
        button.colors = colors;
        button.onClick.AddListener(ShowVillagerInfoPanel);

        LayoutElement rowLayout = rowObject.GetComponent<LayoutElement>();
        rowLayout.preferredWidth = TopBarActionButtonWidth;
        rowLayout.preferredHeight = 36f;

        GameObject iconObject = new GameObject(
            "Icon",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(LayoutElement));
        RectTransform iconTransform = iconObject.GetComponent<RectTransform>();
        iconTransform.SetParent(rowTransform, false);
        iconTransform.sizeDelta = new Vector2(28f, 28f);
        Image iconImage = iconObject.GetComponent<Image>();
        if (populationIcon == null)
        {
            Debug.LogError("A population icon must be assigned in the UIManager.", this);
        }

        iconImage.sprite = populationIcon;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        LayoutElement iconLayout = iconObject.GetComponent<LayoutElement>();
        iconLayout.preferredWidth = 28f;
        iconLayout.preferredHeight = 28f;

        GameObject valueObject = new GameObject(
            "Value",
            typeof(RectTransform),
            typeof(TextMeshProUGUI),
            typeof(UITextValue),
            typeof(LayoutElement));
        RectTransform valueTransform = valueObject.GetComponent<RectTransform>();
        valueTransform.SetParent(rowTransform, false);
        valueTransform.sizeDelta = new Vector2(TopBarActionValueWidth, 32f);

        TextMeshProUGUI valueText = valueObject.GetComponent<TextMeshProUGUI>();
        valueText.font = TMP_Settings.defaultFontAsset;
        valueText.fontSize = 18f;
        valueText.alignment = TextAlignmentOptions.MidlineLeft;
        valueText.color = Color.white;
        valueText.raycastTarget = false;

        LayoutElement valueLayout = valueObject.GetComponent<LayoutElement>();
        valueLayout.preferredWidth = TopBarActionValueWidth;
        valueLayout.preferredHeight = 32f;

        valueObject.GetComponent<UITextValue>().SetValueDefinition(new UIValueDefinition
        {
            type = UIValueType.Population
        });
    }

    private void CreateResourceDisplay(Transform parent, ResourceType resourceType, Sprite icon)
    {
        GameObject rowObject = new GameObject("Resource_" + resourceType, typeof(RectTransform));
        RectTransform rowTransform = rowObject.GetComponent<RectTransform>();
        rowTransform.SetParent(parent, false);
        rowTransform.sizeDelta = new Vector2(104f, 36f);

        HorizontalLayoutGroup rowLayout = rowObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.spacing = 6f;
        rowLayout.childControlWidth = false;
        rowLayout.childControlHeight = false;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        GameObject iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        RectTransform iconTransform = iconObject.GetComponent<RectTransform>();
        iconTransform.SetParent(rowTransform, false);
        iconTransform.sizeDelta = new Vector2(28f, 28f);
        Image image = iconObject.GetComponent<Image>();
        image.sprite = icon;
        image.preserveAspect = true;
        LayoutElement iconLayout = iconObject.GetComponent<LayoutElement>();
        iconLayout.preferredWidth = 28f;
        iconLayout.preferredHeight = 28f;

        GameObject valueObject = new GameObject(
            "Value",
            typeof(RectTransform),
            typeof(TextMeshProUGUI),
            typeof(UITextValue),
            typeof(LayoutElement));
        RectTransform valueTransform = valueObject.GetComponent<RectTransform>();
        valueTransform.SetParent(rowTransform, false);
        valueTransform.sizeDelta = new Vector2(64f, 32f);

        TextMeshProUGUI text = valueObject.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = 18f;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = Color.white;

        LayoutElement textLayout = valueObject.GetComponent<LayoutElement>();
        textLayout.preferredWidth = 64f;
        textLayout.preferredHeight = 32f;

        UITextValue textValue = valueObject.GetComponent<UITextValue>();
        textValue.SetValueDefinition(new UIValueDefinition
        {
            type = UIValueType.Resource,
            resourceType = resourceType
        });
    }

    public void TogglePanel(int panelIndex)
    {
        if (panels == null || panelIndex < 0 || panelIndex >= panels.Length)
        {
            Debug.LogError("Panel index " + panelIndex + " is outside the configured panel range.", this);
            return;
        }

        GameObject panel = panels[panelIndex];
        if (panel == null)
        {
            Debug.LogError("No panel is configured at index " + panelIndex + ".", this);
            return;
        }

        if (!panel.activeSelf)
        {
            CancelSkillWorldInteractions(null);
            if (MapManager.Instance != null)
            {
                MapManager.Instance.CancelWorldInteraction();
            }
        }

        panel.SetActive(!panel.activeSelf);
        if (panel.activeSelf
            && storageSummaryPanel != null
            && panel == storageSummaryPanel.gameObject)
        {
            storageSummaryPanel.Refresh();
        }
    }

    public bool TryGetPanelIndex(GameObject panelObject, out int panelIndex)
    {
        panelIndex = -1;
        if (panelObject == null || panels == null)
        {
            return false;
        }

        for (int index = 0; index < panels.Length; index++)
        {
            if (panels[index] == panelObject)
            {
                panelIndex = index;
                return true;
            }
        }

        return false;
    }

    public void ShowVillagerDetails(Villager villager)
    {
        if (villager == null)
        {
            Debug.LogError("Cannot show villager details for a null villager.", this);
            return;
        }

        if (!TryGetPanel(villagerDetailsPanelIndex, out GameObject panelObject))
        {
            return;
        }

        VillagerDetailsPanel detailsPanel =
            panelObject.GetComponentInChildren<VillagerDetailsPanel>(true);
        if (detailsPanel == null)
        {
            Debug.LogError(
                "The configured villager details panel does not contain a VillagerDetailsPanel component.",
                panelObject);
            return;
        }

        detailsPanel.SetVillager(villager);
        panelObject.SetActive(true);
    }

    public void ShowVillagerJobAssignment(Villager villager)
    {
        if (villager == null)
        {
            Debug.LogError("Cannot show job assignment for a null villager.", this);
            return;
        }

        if (!TryGetPanel(villagerJobAssignmentPanelIndex, out GameObject panelObject))
        {
            return;
        }

        VillagerJobAssignmentPanel jobPanel =
            panelObject.GetComponentInChildren<VillagerJobAssignmentPanel>(true);
        if (jobPanel == null)
        {
            Debug.LogError(
                "The configured villager job panel does not contain a VillagerJobAssignmentPanel component.",
                panelObject);
            return;
        }

        jobPanel.SetVillager(villager);
        panelObject.SetActive(true);
    }

    public void ShowVillagerInfoPanel()
    {
        if (!TryGetPanel(villagerInfoPanelIndex, out GameObject panelObject))
        {
            return;
        }

        VillagerInfoPanel infoPanel =
            panelObject.GetComponentInChildren<VillagerInfoPanel>(true);
        if (infoPanel == null)
        {
            Debug.LogError(
                "The configured villager information panel does not contain a VillagerInfoPanel component.",
                panelObject);
            return;
        }

        infoPanel.Refresh();
        panelObject.SetActive(true);
    }

    public bool CanActivateSkill(string skillId)
    {
        return TryGetSkillDefinition(skillId, out SkillDefinition skill)
            && TryGetSkillActionHandler(skill, out SkillActionHandler handler)
            && handler.CanActivate(skill.id);
    }

    public void ActivateSkill(string skillId)
    {
        if (!TryGetSkillDefinition(skillId, out SkillDefinition skill))
        {
            Debug.LogError("Cannot activate missing skill definition '" + skillId + "'.", this);
            return;
        }

        if (!TryGetSkillActionHandler(skill, out SkillActionHandler handler))
        {
            Debug.LogError(
                "No skill action handler is registered for action '" + skill.actionId
                + "' used by skill '" + skill.id + "'.",
                this);
            return;
        }

        if (!handler.CanActivate(skill.id))
        {
            return;
        }

        CancelSkillWorldInteractions(handler);
        handler.Activate(skill.id);
    }

    private bool IsSkillWorldInteractionActive()
    {
        if (skillActionHandlers == null)
        {
            return false;
        }

        foreach (SkillActionHandler handler in skillActionHandlers)
        {
            if (handler != null && handler.IsWorldInteractionActive)
            {
                return true;
            }
        }

        return false;
    }

    private void CancelSkillWorldInteractions(SkillActionHandler except)
    {
        if (skillActionHandlers == null)
        {
            return;
        }

        foreach (SkillActionHandler handler in skillActionHandlers)
        {
            if (handler != null
                && handler != except
                && handler.IsWorldInteractionActive)
            {
                handler.Cancel();
            }
        }
    }

    public bool SetSkillCursor(string skillId)
    {
        if (!TryGetSkillDefinition(skillId, out SkillDefinition skill)
            || !TryGetSkillActionHandler(skill, out SkillActionHandler handler))
        {
            Debug.LogError("Cannot set a cursor for unregistered skill '" + skillId + "'.", this);
            return false;
        }

        if (handler.CastingCursorImage == null
            || !IsFiniteNonNegative(handler.CastingCursorHotspot.x)
            || !IsFiniteNonNegative(handler.CastingCursorHotspot.y)
            || handler.CastingCursorHotspot.x > handler.CastingCursorImage.width
            || handler.CastingCursorHotspot.y > handler.CastingCursorImage.height)
        {
            Debug.LogError(
                "Skill action handler '" + skill.actionId
                + "' requires a cursor and an in-bounds, non-negative hotspot.",
                handler);
            return false;
        }

        SetCursor(handler.CastingCursorImage, handler.CastingCursorHotspot);
        return true;
    }

    private bool TryGetPanel(int panelIndex, out GameObject panel)
    {
        panel = null;
        if (panels == null || panelIndex < 0 || panelIndex >= panels.Length)
        {
            Debug.LogError(
                "Panel index " + panelIndex + " is outside the configured panel range.",
                this);
            return false;
        }

        panel = panels[panelIndex];
        if (panel == null)
        {
            Debug.LogError("No panel is configured at index " + panelIndex + ".", this);
            return false;
        }

        return true;
    }

    public void SetDefaultCursor()
    {
        if (settings == null)
        {
            return;
        }

        SetCursor(defaultCursorImage, settings.defaultCursorHotspot);
    }

    private void InitializeSkillActionHandlers()
    {
        skillActionHandlersById.Clear();
        if (skillActionHandlers == null)
        {
            Debug.LogError("UIManager requires skill action handler references.", this);
            return;
        }

        foreach (SkillActionHandler handler in skillActionHandlers)
        {
            if (handler == null || string.IsNullOrWhiteSpace(handler.ActionId))
            {
                Debug.LogError(
                    "UIManager skill action handlers must be assigned and have a non-empty action ID.",
                    this);
                continue;
            }

            string actionId = handler.ActionId.Trim();
            if (skillActionHandlersById.ContainsKey(actionId))
            {
                Debug.LogError(
                    "More than one skill action handler is registered for action '"
                    + handler.ActionId + "'.",
                    handler);
                continue;
            }

            skillActionHandlersById.Add(actionId, handler);
        }

        SkillDefinition[] skillDefinitions = GameData.Instance.skillDefinitions;
        if (skillDefinitions == null)
        {
            Debug.LogError("Skill definitions could not be loaded from GameData.", this);
            return;
        }

        foreach (SkillDefinition skill in skillDefinitions)
        {
            if (skill != null && !skillActionHandlersById.ContainsKey(skill.actionId))
            {
                Debug.LogError(
                    "No skill action handler is registered for action '" + skill.actionId
                    + "' used by skill '" + skill.id + "'.",
                    this);
            }
        }
    }

    private bool TryGetSkillDefinition(string skillId, out SkillDefinition skill)
    {
        if (string.IsNullOrWhiteSpace(skillId))
        {
            skill = null;
            return false;
        }

        return GameData.Instance.TryGetSkillDefinition(skillId, out skill);
    }

    private bool TryGetSkillActionHandler(
        SkillDefinition skill,
        out SkillActionHandler handler)
    {
        handler = null;
        return skill != null
            && !string.IsNullOrWhiteSpace(skill.actionId)
            && skillActionHandlersById.TryGetValue(skill.actionId, out handler);
    }

    private static bool IsFiniteNonNegative(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
    }

    private static void SetCursor(Texture2D cursorImage, Vector2 hotspot)
    {
        Cursor.SetCursor(cursorImage, hotspot, CursorMode.Auto);
        Cursor.visible = true;
    }
}
