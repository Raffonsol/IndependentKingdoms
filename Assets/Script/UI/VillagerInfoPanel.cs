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

    [SerializeField] private Text titleText;
    [SerializeField] private Text summaryText;
    [SerializeField] private RectTransform jobListViewport;
    [SerializeField] private RectTransform jobList;
    [SerializeField] private RectTransform explorerJobContainer;
    private float nextRefreshTime;
    private string lastSummary;
    private string lastJobList;
    private bool initialized;
    private bool loggedMissingSceneContent;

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
        if (!Initialize())
        {
            return;
        }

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
        AppendJobSnapshot(nextJobList, JobType.Explorer, "Explorer");
        Array jobTypes = Enum.GetValues(typeof(JobType));
        foreach (JobType job in jobTypes)
        {
            if (job != JobType.None && job != JobType.Explorer)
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

    private bool Initialize()
    {
        if (initialized)
        {
            return true;
        }

        if (titleText == null
            || summaryText == null
            || jobListViewport == null
            || jobList == null
            || explorerJobContainer == null
            || jobList.parent != jobListViewport)
        {
            if (!loggedMissingSceneContent)
            {
                Debug.LogError(
                    "The villager information panel requires scene-authored title, summary, scroll view, content, and Explorer-column references.",
                    this);
                loggedMissingSceneContent = true;
            }

            return false;
        }

        RectTransform scrollView = jobListViewport.parent as RectTransform;
        if (scrollView == null || explorerJobContainer.parent != scrollView)
        {
            if (!loggedMissingSceneContent)
            {
                Debug.LogError(
                    "The villager list viewport and Explorer column must be inside the scene-authored scroll view.",
                    this);
                loggedMissingSceneContent = true;
            }

            return false;
        }

        ScrollRect scrollRect = scrollView.GetComponent<ScrollRect>();
        if (scrollRect == null
            || scrollRect.viewport != jobListViewport
            || scrollRect.content != jobList
            || scrollRect.horizontal
            || !scrollRect.vertical
            || jobListViewport.GetComponent<RectMask2D>() == null
            || explorerJobContainer.GetComponent<RectMask2D>() == null
            || jobList.GetComponent<VerticalLayoutGroup>() == null
            || jobList.GetComponent<ContentSizeFitter>() == null)
        {
            if (!loggedMissingSceneContent)
            {
                Debug.LogError(
                    "The villager list requires a scene-authored ScrollRect, masked viewports, layout, and content-size components.",
                    this);
                loggedMissingSceneContent = true;
            }

            return false;
        }

        initialized = true;
        return true;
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
        CreateJobSection(JobType.Explorer, "Explorer", explorerJobContainer);
        Array jobTypes = Enum.GetValues(typeof(JobType));
        foreach (JobType job in jobTypes)
        {
            if (job == JobType.None || job == JobType.Explorer)
            {
                continue;
            }

            bool hasVillagers = villagersByJob.TryGetValue(
                job,
                out List<Villager> villagers)
                && villagers.Count > 0;
            if (hasVillagers || IsJobAssignable(job))
            {
                CreateJobSection(job, job.ToString(), jobList);
            }
        }
    }

    private void CreateJobSection(JobType job, string title, RectTransform parent)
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
        sectionTransform.SetParent(parent, false);
        if (parent == explorerJobContainer)
        {
            sectionTransform.anchorMin = new Vector2(0f, 1f);
            sectionTransform.anchorMax = new Vector2(1f, 1f);
            sectionTransform.pivot = new Vector2(0.5f, 1f);
            sectionTransform.anchoredPosition = Vector2.zero;
            sectionTransform.sizeDelta = new Vector2(0f, 32f);
        }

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
        bool canAcceptDrops = IsJobAssignable(job);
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
            || job == JobType.None
            || !IsJobAssignable(job))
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
            && (definition.workType == JobWorkType.Exploration
                || definition.workType == JobWorkType.FieldGathering
                || definition.workType == JobWorkType.Production
                || definition.workType == JobWorkType.Hauling
                || definition.workType == JobWorkType.Hunting);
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
