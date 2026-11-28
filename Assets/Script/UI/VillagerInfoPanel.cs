using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class VillagerInfoPanel : MonoBehaviour
{
    private const float RefreshIntervalSeconds = 0.5f;

    private readonly Dictionary<JobType, List<Villager>> villagersByJob =
        new Dictionary<JobType, List<Villager>>();
    private readonly List<GameObject> jobSections = new List<GameObject>();

    [SerializeField] private Sprite closeIcon;
    private TMP_Text summaryText;
    private RectTransform jobList;
    private float nextRefreshTime;
    private string lastSummary;
    private string lastJobList;
    private bool initialized;

    private void OnEnable()
    {
        Refresh();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefreshTime)
        {
            return;
        }

        nextRefreshTime = Time.unscaledTime + RefreshIntervalSeconds;
        Refresh();
    }

    public void Refresh()
    {
        Initialize();

        Player player = Player.Instance;
        MapManager mapManager = MapManager.Instance;
        if (player == null || player.Villagers == null)
        {
            Debug.LogError("Villager information requires an active Player registry.", this);
            return;
        }

        if (mapManager == null)
        {
            Debug.LogError("Villager information requires an active MapManager.", this);
            return;
        }

        villagersByJob.Clear();
        int housedCount = 0;
        foreach (VillagerRecord record in player.Villagers)
        {
            Villager villager = record != null ? record.Villager : null;
            if (villager == null || !villager.isActiveAndEnabled)
            {
                continue;
            }

            if (villager.HasHome)
            {
                housedCount++;
            }

            JobType job = villager.JobAssignment;
            if (!Enum.IsDefined(typeof(JobType), job))
            {
                Debug.LogError("A villager has an invalid job assignment.", villager);
                continue;
            }

            if (!villagersByJob.TryGetValue(job, out List<Villager> villagers))
            {
                villagers = new List<Villager>();
                villagersByJob.Add(job, villagers);
            }

            villagers.Add(villager);
        }

        int population = player.ActiveVillagerCount;
        int homelessCount = population - housedCount;
        string nextSummary = "Population: " + population
            + "\nCompleted houses: " + mapManager.CompletedHouseCount
            + "\nHoused villagers: " + housedCount
            + "\nHomeless villagers: " + homelessCount;
        if (nextSummary != lastSummary)
        {
            summaryText.text = nextSummary;
            lastSummary = nextSummary;
        }

        StringBuilder nextJobList = new StringBuilder();
        AppendJobSnapshot(nextJobList, JobType.None, "Unemployed");
        Array jobTypes = Enum.GetValues(typeof(JobType));
        foreach (JobType job in jobTypes)
        {
            if (job != JobType.None)
            {
                AppendJobSnapshot(nextJobList, job, job.ToString());
            }
        }

        string jobSnapshot = nextJobList.ToString();
        if (jobSnapshot != lastJobList)
        {
            RebuildJobList();
            lastJobList = jobSnapshot;
        }
    }

    private void Initialize()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        CreateText(
            "Title",
            transform,
            "Villager Information",
            new Vector2(0f, 264f),
            new Vector2(500f, 36f),
            24f,
            TextAlignmentOptions.Center);
        summaryText = CreateText(
            "Summary",
            transform,
            string.Empty,
            new Vector2(0f, 207f),
            new Vector2(480f, 76f),
            17f,
            TextAlignmentOptions.TopLeft);
        CreateJobList();
        CreateCloseButton();
    }

    private void CreateJobList()
    {
        GameObject scrollObject = new GameObject(
            "VillagerListScrollView",
            typeof(RectTransform),
            typeof(ScrollRect));
        RectTransform scrollRect = scrollObject.GetComponent<RectTransform>();
        scrollRect.SetParent(transform, false);
        scrollRect.anchorMin = new Vector2(0.5f, 0.5f);
        scrollRect.anchorMax = new Vector2(0.5f, 0.5f);
        scrollRect.anchoredPosition = new Vector2(0f, -20f);
        scrollRect.sizeDelta = new Vector2(480f, 360f);

        GameObject viewportObject = new GameObject(
            "Viewport",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(RectMask2D));
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        viewport.SetParent(scrollRect, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = Vector2.zero;
        viewportObject.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);

        GameObject contentObject = new GameObject("Content", typeof(RectTransform));
        jobList = contentObject.GetComponent<RectTransform>();
        jobList.SetParent(viewport, false);
        jobList.anchorMin = new Vector2(0f, 1f);
        jobList.anchorMax = new Vector2(1f, 1f);
        jobList.pivot = new Vector2(0.5f, 1f);
        jobList.anchoredPosition = Vector2.zero;
        jobList.sizeDelta = Vector2.zero;

        VerticalLayoutGroup layout = contentObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.spacing = 4f;
        layout.padding = new RectOffset(4, 4, 2, 2);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter sizeFitter = contentObject.AddComponent<ContentSizeFitter>();
        sizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        sizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
        scroll.content = jobList;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24f;
    }

    private void CreateCloseButton()
    {
        GameObject buttonObject = new GameObject(
            "CloseButton",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        RectTransform buttonTransform = buttonObject.GetComponent<RectTransform>();
        buttonTransform.SetParent(transform, false);
        buttonTransform.anchorMin = Vector2.one;
        buttonTransform.anchorMax = Vector2.one;
        buttonTransform.pivot = Vector2.one;
        buttonTransform.anchoredPosition = new Vector2(-14f, -14f);
        buttonTransform.sizeDelta = new Vector2(24f, 24f);

        Image image = buttonObject.GetComponent<Image>();
        if (closeIcon == null)
        {
            Debug.LogError("Villager information panel requires a close icon.", this);
        }

        image.sprite = closeIcon;
        image.preserveAspect = true;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        if (UIManager.Instance == null
            || !UIManager.Instance.TryGetPanelIndex(gameObject, out int panelIndex))
        {
            Debug.LogError(
                "The villager information panel must be registered in UIManager before its close button is created.",
                this);
            return;
        }

        UIButton uiButton = buttonObject.AddComponent<UIButton>();
        uiButton.ConfigurePanelToggle(panelIndex);
    }

    private void AppendJobSnapshot(StringBuilder snapshot, JobType job, string title)
    {
        if (!villagersByJob.TryGetValue(job, out List<Villager> villagers))
        {
            villagers = new List<Villager>();
        }

        if (job != JobType.None && villagers.Count == 0 && !IsJobAssignable(job))
        {
            return;
        }

        snapshot.Append(title).Append(" (").Append(villagers.Count).AppendLine(")");
        foreach (Villager villager in villagers)
        {
            if (villager != null)
            {
                snapshot.Append(GetVillagerName(villager)).AppendLine();
            }
        }
    }

    private void RebuildJobList()
    {
        foreach (GameObject section in jobSections)
        {
            if (section != null)
            {
                Destroy(section);
            }
        }

        jobSections.Clear();
        CreateJobSection(JobType.None, "Unemployed");
        Array jobTypes = Enum.GetValues(typeof(JobType));
        foreach (JobType job in jobTypes)
        {
            if (job == JobType.None)
            {
                continue;
            }

            bool hasVillagers = villagersByJob.TryGetValue(
                job,
                out List<Villager> villagers)
                && villagers.Count > 0;
            if (hasVillagers || IsJobAssignable(job))
            {
                CreateJobSection(job, job.ToString());
            }
        }
    }

    private void CreateJobSection(JobType job, string title)
    {
        if (!villagersByJob.TryGetValue(job, out List<Villager> villagers))
        {
            villagers = new List<Villager>();
        }

        GameObject sectionObject = new GameObject(
            "Job_" + job,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter),
            typeof(LayoutElement),
            typeof(VillagerInfoJobDropTarget));
        RectTransform sectionTransform = sectionObject.GetComponent<RectTransform>();
        sectionTransform.SetParent(jobList, false);

        Image sectionImage = sectionObject.GetComponent<Image>();
        sectionImage.color = new Color(1f, 1f, 1f, 0.025f);
        sectionImage.raycastTarget = true;

        VerticalLayoutGroup sectionLayout = sectionObject.GetComponent<VerticalLayoutGroup>();
        sectionLayout.childAlignment = TextAnchor.UpperLeft;
        sectionLayout.spacing = 2f;
        sectionLayout.padding = new RectOffset(4, 4, 4, 4);
        sectionLayout.childControlWidth = true;
        sectionLayout.childControlHeight = true;
        sectionLayout.childForceExpandWidth = true;
        sectionLayout.childForceExpandHeight = false;

        ContentSizeFitter sectionSize = sectionObject.GetComponent<ContentSizeFitter>();
        sectionSize.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        sectionSize.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        VillagerInfoJobDropTarget dropTarget =
            sectionObject.GetComponent<VillagerInfoJobDropTarget>();
        bool canAcceptDrops = job == JobType.None || IsJobAssignable(job);
        dropTarget.Initialize(this, job, canAcceptDrops);

        sectionObject.GetComponent<LayoutElement>().minHeight = 32f;
        jobSections.Add(sectionObject);

        CreateListText(
            sectionTransform,
            title + " (" + villagers.Count + ")",
            18f,
            FontStyles.Bold,
            25f,
            Color.white);
        foreach (Villager villager in villagers)
        {
            if (villager != null)
            {
                GameObject nameRow = CreateListText(
                    sectionTransform,
                    "- " + GetVillagerName(villager),
                    16f,
                    FontStyles.Normal,
                    22f,
                    Color.white,
                    true);
                nameRow.AddComponent<VillagerInfoVillagerDragSource>().Initialize(this, villager);
            }
        }

        if (canAcceptDrops)
        {
            CreateListText(
                sectionTransform,
                villagers.Count == 0 ? "Drop villager here" : "Drop here",
                14f,
                FontStyles.Italic,
                22f,
                new Color(0.7f, 0.7f, 0.7f, 0.8f));
        }
    }

    private static GameObject CreateListText(
        Transform parent,
        string textValue,
        float fontSize,
        FontStyles fontStyle,
        float height,
        Color color,
        bool raycastTarget = false)
    {
        GameObject textObject = new GameObject(
            "VillagerListEntry",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI),
            typeof(LayoutElement));
        RectTransform textTransform = textObject.GetComponent<RectTransform>();
        textTransform.SetParent(parent, false);
        textTransform.sizeDelta = new Vector2(0f, height);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = color;
        text.text = textValue;
        text.raycastTarget = raycastTarget;

        LayoutElement layout = textObject.GetComponent<LayoutElement>();
        layout.preferredHeight = height;
        return textObject;
    }

    public bool TryAssignVillagerToJob(Villager villager, JobType job)
    {
        if (villager == null || !villager.isActiveAndEnabled)
        {
            Debug.LogError("Cannot assign a job to an unavailable villager.", this);
            return false;
        }

        if (!Enum.IsDefined(typeof(JobType), job)
            || (job != JobType.None && !IsJobAssignable(job)))
        {
            Debug.LogError("The drop target is not an assignable job: " + job + ".", this);
            return false;
        }

        if (villager.JobAssignment == job)
        {
            return true;
        }

        if (!villager.AssignJob(job))
        {
            Debug.LogError("Could not assign the villager to " + job + ".", villager);
            return false;
        }

        Refresh();
        return true;
    }

    private static bool IsJobAssignable(JobType job)
    {
        GameData gameData = GameData.Instance;
        return gameData.CanAssignJob(job, out JobDefinition definition)
            && (definition.workType == JobWorkType.FieldGathering
                || definition.workType == JobWorkType.Production);
    }

    private static TMP_Text CreateText(
        string objectName,
        Transform parent,
        string textValue,
        Vector2 position,
        Vector2 size,
        float fontSize,
        TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        RectTransform textTransform = textObject.GetComponent<RectTransform>();
        textTransform.SetParent(parent, false);
        textTransform.anchorMin = new Vector2(0.5f, 0.5f);
        textTransform.anchorMax = new Vector2(0.5f, 0.5f);
        textTransform.anchoredPosition = position;
        textTransform.sizeDelta = size;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.text = textValue;
        text.raycastTarget = false;
        return text;
    }

    private static string GetVillagerName(Villager villager)
    {
        Person person = villager.Person;
        string fullName = person != null
            ? ((person.name ?? string.Empty) + " " + (person.familyName ?? string.Empty)).Trim()
            : string.Empty;
        return string.IsNullOrEmpty(fullName) ? "Unknown Villager" : fullName;
    }
}
