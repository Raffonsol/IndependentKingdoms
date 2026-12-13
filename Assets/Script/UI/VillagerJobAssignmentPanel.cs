using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class VillagerJobAssignmentPanel : MonoBehaviour
{
    private Villager villager;
    [SerializeField] private Text titleText;
    [SerializeField] private RectTransform jobOptionsViewport;
    [SerializeField] private RectTransform jobOptionsContainer;
    private ScrollRect jobOptionsScrollRect;
    private bool initialized;

    private void Awake()
    {
        Initialize();
    }

    private void Update()
    {
        if (villager == null || !villager.isActiveAndEnabled)
        {
            gameObject.SetActive(false);
        }
    }

    public void SetVillager(Villager selectedVillager)
    {
        if (selectedVillager == null)
        {
            Debug.LogError("Cannot assign a job to a null villager.", this);
            return;
        }

        if (!Initialize())
        {
            return;
        }

        villager = selectedVillager;
        Person person = villager.Person;
        string fullName = person != null
            ? ((person.name ?? string.Empty) + " " + (person.familyName ?? string.Empty)).Trim()
            : string.Empty;
        titleText.text = string.IsNullOrEmpty(fullName)
            ? "Assign Job"
            : "Assign Job: " + fullName;
        jobOptionsScrollRect.verticalNormalizedPosition = 1f;
    }

    private bool Initialize()
    {
        if (initialized)
        {
            return true;
        }

        if (titleText == null
            || jobOptionsViewport == null
            || jobOptionsContainer == null
            || jobOptionsContainer.parent != jobOptionsViewport)
        {
            Debug.LogError(
                "The job assignment panel requires scene-authored title, viewport, and job-options references.",
                this);
            return false;
        }

        RectTransform scrollView = jobOptionsViewport.parent as RectTransform;
        ScrollRect scrollRect = scrollView != null
            ? scrollView.GetComponent<ScrollRect>()
            : null;
        if (scrollRect == null
            || scrollRect.viewport != jobOptionsViewport
            || scrollRect.content != jobOptionsContainer
            || scrollRect.horizontal
            || !scrollRect.vertical
            || jobOptionsViewport.GetComponent<RectMask2D>() == null)
        {
            Debug.LogError(
                "The job assignment panel requires a scene-authored vertical ScrollRect and masked viewport.",
                this);
            return false;
        }

        jobOptionsScrollRect = scrollRect;
        initialized = true;

        Array jobTypes = Enum.GetValues(typeof(JobType));
        GameData gameData = GameData.Instance;
        int rowIndex = 0;
        foreach (JobType jobType in jobTypes)
        {
            if (jobType == JobType.None)
            {
                continue;
            }

            bool hasDefinition = gameData.CanAssignJob(jobType, out JobDefinition definition);
            bool isSupportedWorkType = hasDefinition
                && (definition.workType == JobWorkType.Exploration
                    || definition.workType == JobWorkType.FieldGathering
                    || definition.workType == JobWorkType.Production
                    || definition.workType == JobWorkType.Hauling
                    || definition.workType == JobWorkType.Combat);
            bool isAssignable = isSupportedWorkType;
            Button jobButton = CreateButton(
                jobOptionsContainer,
                jobType.ToString(),
                isAssignable,
                rowIndex++);

            TMPro.TMP_Text label = jobButton.GetComponentInChildren<TMPro.TMP_Text>();
            label.text = isAssignable ? jobType.ToString() : jobType + " (Coming Soon)";

            JobType selectedJob = jobType;
            jobButton.onClick.AddListener(() => SelectJob(selectedJob));
        }

        float contentHeight = Mathf.Max(jobOptionsViewport.rect.height, rowIndex * 36f);
        jobOptionsContainer.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Vertical,
            contentHeight);
        jobOptionsScrollRect.verticalNormalizedPosition = 1f;
        return true;
    }

    private void SelectJob(JobType jobType)
    {
        if (villager == null || !villager.isActiveAndEnabled)
        {
            Debug.LogError("Cannot assign a job because the selected villager is unavailable.", this);
            gameObject.SetActive(false);
            return;
        }

        if (!villager.AssignJob(jobType))
        {
            Debug.LogError("The selected job is not currently assignable: " + jobType + ".", this);
            return;
        }

        gameObject.SetActive(false);
    }

    private static Button CreateButton(
        Transform parent,
        string objectName,
        bool interactable,
        int rowIndex)
    {
        GameObject buttonObject = new GameObject(
            objectName + "Button",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        RectTransform buttonTransform = buttonObject.GetComponent<RectTransform>();
        buttonTransform.SetParent(parent, false);
        buttonTransform.anchorMin = new Vector2(0f, 1f);
        buttonTransform.anchorMax = new Vector2(1f, 1f);
        buttonTransform.pivot = new Vector2(0.5f, 1f);
        buttonTransform.anchoredPosition = new Vector2(0f, -rowIndex * 36f);
        buttonTransform.sizeDelta = new Vector2(0f, 30f);

        Image image = buttonObject.GetComponent<Image>();
        image.color = interactable
            ? new Color(0.22f, 0.39f, 0.58f, 1f)
            : new Color(0.24f, 0.25f, 0.28f, 1f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.interactable = interactable;

        TMPro.TMP_Text label = CreateText(
            "Label",
            buttonTransform,
            Vector2.zero,
            new Vector2(0f, 30f),
            16f,
            TextAlignmentOptions.Center);
        RectTransform labelTransform = label.transform as RectTransform;
        if (labelTransform != null)
        {
            labelTransform.anchorMin = Vector2.zero;
            labelTransform.anchorMax = Vector2.one;
            labelTransform.offsetMin = Vector2.zero;
            labelTransform.offsetMax = Vector2.zero;
        }

        label.text = objectName;
        label.color = interactable
            ? Color.white
            : new Color(0.68f, 0.68f, 0.68f, 1f);
        return button;
    }

    private static TMPro.TMP_Text CreateText(
        string objectName,
        Transform parent,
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

        TMPro.TextMeshProUGUI text = textObject.GetComponent<TMPro.TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }
}
