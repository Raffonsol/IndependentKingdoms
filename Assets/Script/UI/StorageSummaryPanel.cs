using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StorageSummaryPanel : MonoBehaviour
{
    private enum SummaryRowType
    {
        SectionHeader,
        HouseHeader,
        Content,
        Empty
    }

    private sealed class SummaryRow
    {
        public SummaryRowType type;
        public string text;
        public Sprite icon;
    }

    private const float RefreshIntervalSeconds = 0.5f;
    private const float IconSize = 26f;

    [SerializeField] private RectTransform content;

    private readonly List<HouseWorkplace> houseWorkplaces = new List<HouseWorkplace>();
    private readonly List<SummaryRow> summaryRows = new List<SummaryRow>();
    private string lastSummary;
    private ScrollRect scrollRect;
    private float nextRefreshTime;
    private bool loggedMissingMapManager;
    private bool loggedMissingUIManager;

    private void Start()
    {
        UIManager uiManager = UIManager.Instance;
        RectTransform viewport = content != null ? content.parent as RectTransform : null;
        scrollRect = content != null ? content.GetComponentInParent<ScrollRect>() : null;
        if (content == null
            || content.GetComponent<VerticalLayoutGroup>() == null
            || content.GetComponent<ContentSizeFitter>() == null
            || viewport == null
            || viewport.GetComponent<RectMask2D>() == null
            || scrollRect == null
            || scrollRect.content != content
            || scrollRect.viewport != viewport
            || scrollRect.horizontal
            || !scrollRect.vertical
            || uiManager == null
            || !uiManager.TryGetPanelIndex(gameObject, out _))
        {
            Debug.LogError(
                "The storage summary requires a registered panel and a vertically scrollable, masked content area.",
                this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        nextRefreshTime = 0f;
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
        if (content == null)
        {
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            if (!loggedMissingMapManager)
            {
                Debug.LogError("Cannot display storage contents without an active MapManager.", this);
                loggedMissingMapManager = true;
            }

            return;
        }

        BuildSummary(mapManager);
        string summary = CreateSummarySnapshot();
        if (summary == lastSummary)
        {
            return;
        }

        RenderSummaryRows();
        lastSummary = summary;
        Canvas.ForceUpdateCanvases();
        if (content != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }
    }

    private void BuildSummary(MapManager mapManager)
    {
        summaryRows.Clear();
        IReadOnlyList<CommunityStorage> communityStorages = mapManager.CommunityStorages;
        AddRow(SummaryRowType.SectionHeader, "Community Storage");

        bool hasCommunityContents = false;
        foreach (ResourceType resourceType in Enum.GetValues(typeof(ResourceType)))
        {
            int amount = 0;
            foreach (CommunityStorage storage in communityStorages)
            {
                if (storage != null)
                {
                    amount += storage.GetAmount(resourceType);
                }
            }

            if (amount > 0)
            {
                AddRow(
                    SummaryRowType.Content,
                    resourceType + ": " + amount,
                    GetResourceIcon(resourceType));
                hasCommunityContents = true;
            }
        }

        foreach (VillagerItemType itemType in Enum.GetValues(typeof(VillagerItemType)))
        {
            int amount = 0;
            foreach (CommunityStorage storage in communityStorages)
            {
                if (storage != null)
                {
                    amount += storage.GetItemAmount(itemType);
                }
            }

            if (amount > 0)
            {
                AddRow(
                    SummaryRowType.Content,
                    itemType + ": " + amount,
                    GetItemIcon(itemType));
                hasCommunityContents = true;
            }
        }

        if (!hasCommunityContents)
        {
            AddRow(SummaryRowType.Empty, "None");
        }

        AddRow(SummaryRowType.SectionHeader, "House Storage");
        mapManager.GetHouseWorkplaces(houseWorkplaces);
        houseWorkplaces.Sort(CompareHouseOwners);

        bool hasHouseContents = false;
        foreach (HouseWorkplace workplace in houseWorkplaces)
        {
            if (workplace == null || workplace.StoredAmount <= 0)
            {
                continue;
            }

            AddRow(SummaryRowType.HouseHeader, GetHouseTitle(workplace));
            foreach (ResourceType resourceType in Enum.GetValues(typeof(ResourceType)))
            {
                int amount = workplace.GetStoredResourceAmount(resourceType);
                if (amount > 0)
                {
                    AddRow(
                        SummaryRowType.Content,
                        resourceType + ": " + amount,
                        GetResourceIcon(resourceType));
                }
            }

            foreach (VillagerItemType itemType in Enum.GetValues(typeof(VillagerItemType)))
            {
                int amount = workplace.GetStoredItemAmount(itemType);
                if (amount > 0)
                {
                    AddRow(
                        SummaryRowType.Content,
                        itemType + ": " + amount,
                        GetItemIcon(itemType));
                }
            }

            hasHouseContents = true;
        }

        if (!hasHouseContents)
        {
            AddRow(SummaryRowType.Empty, "None");
        }
    }

    private void AddRow(SummaryRowType type, string text, Sprite icon = null)
    {
        summaryRows.Add(new SummaryRow
        {
            type = type,
            text = text,
            icon = icon
        });
    }

    private string CreateSummarySnapshot()
    {
        StringBuilder snapshot = new StringBuilder();
        foreach (SummaryRow row in summaryRows)
        {
            snapshot.Append((int)row.type)
                .Append(':')
                .Append(row.text.Length)
                .Append(':')
                .AppendLine(row.text);
        }

        return snapshot.ToString();
    }

    private static int CompareHouseOwners(HouseWorkplace left, HouseWorkplace right)
    {
        return string.Compare(
            GetOwnerName(left),
            GetOwnerName(right),
            StringComparison.OrdinalIgnoreCase);
    }

    private static string GetHouseTitle(HouseWorkplace workplace)
    {
        string ownerName = GetOwnerName(workplace);
        return ownerName == "Unoccupied House"
            ? ownerName
            : ownerName + "'s House";
    }

    private static string GetOwnerName(HouseWorkplace workplace)
    {
        Villager resident = workplace != null ? workplace.Resident : null;
        Person person = resident != null ? resident.Person : null;
        if (person == null || string.IsNullOrWhiteSpace(person.name))
        {
            return "Unoccupied House";
        }

        return string.IsNullOrWhiteSpace(person.familyName)
            ? person.name
            : person.name + " " + person.familyName;
    }

    private Sprite GetResourceIcon(ResourceType resourceType)
    {
        UIManager uiManager = UIManager.Instance;
        if (uiManager == null)
        {
            if (!loggedMissingUIManager)
            {
                Debug.LogError("Cannot display storage icons without an active UIManager.", this);
                loggedMissingUIManager = true;
            }

            return null;
        }

        return uiManager.GetResourceIcon(resourceType);
    }

    private Sprite GetItemIcon(VillagerItemType itemType)
    {
        UIManager uiManager = UIManager.Instance;
        if (uiManager == null)
        {
            if (!loggedMissingUIManager)
            {
                Debug.LogError("Cannot display storage icons without an active UIManager.", this);
                loggedMissingUIManager = true;
            }

            return null;
        }

        return uiManager.GetItemIcon(itemType);
    }

    private void RenderSummaryRows()
    {
        for (int index = content.childCount - 1; index >= 0; index--)
        {
            GameObject previousRow = content.GetChild(index).gameObject;
            previousRow.SetActive(false);
            Destroy(previousRow);
        }

        foreach (SummaryRow row in summaryRows)
        {
            if (row.type == SummaryRowType.Content)
            {
                CreateContentRow(row);
            }
            else
            {
                CreateTextRow(row);
            }
        }
    }

    private void CreateTextRow(SummaryRow row)
    {
        GameObject rowObject = new GameObject(
            row.type == SummaryRowType.SectionHeader ? "StorageSectionHeader" : "StorageEmptyRow",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI),
            typeof(LayoutElement));
        rowObject.transform.SetParent(content, false);

        TextMeshProUGUI text = rowObject.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = row.type == SummaryRowType.SectionHeader ? 20f : 17f;
        text.fontStyle = FontStyles.Bold;
        text.color = row.type == SummaryRowType.Empty
            ? new Color(0.72f, 0.76f, 0.8f, 1f)
            : new Color(0.96f, 0.97f, 0.98f, 1f);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        text.text = row.text;

        LayoutElement layout = rowObject.GetComponent<LayoutElement>();
        layout.minHeight = row.type == SummaryRowType.SectionHeader ? 34f : 28f;
        layout.preferredHeight = layout.minHeight;
        layout.flexibleWidth = 1f;
    }

    private void CreateContentRow(SummaryRow row)
    {
        GameObject rowObject = new GameObject(
            "StoredContentRow",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup),
            typeof(LayoutElement));
        rowObject.transform.SetParent(content, false);

        HorizontalLayoutGroup rowLayout = rowObject.GetComponent<HorizontalLayoutGroup>();
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.spacing = 8f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        LayoutElement rowElement = rowObject.GetComponent<LayoutElement>();
        rowElement.minHeight = IconSize + 4f;
        rowElement.preferredHeight = IconSize + 4f;
        rowElement.flexibleWidth = 1f;

        GameObject iconObject = new GameObject(
            "Icon",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(LayoutElement));
        iconObject.transform.SetParent(rowObject.transform, false);
        Image icon = iconObject.GetComponent<Image>();
        icon.sprite = row.icon;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        LayoutElement iconElement = iconObject.GetComponent<LayoutElement>();
        iconElement.minWidth = IconSize;
        iconElement.preferredWidth = IconSize;
        iconElement.minHeight = IconSize;
        iconElement.preferredHeight = IconSize;

        GameObject labelObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI),
            typeof(LayoutElement));
        labelObject.transform.SetParent(rowObject.transform, false);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = 17f;
        label.color = new Color(0.92f, 0.94f, 0.96f, 1f);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        label.text = row.text;

        LayoutElement labelElement = labelObject.GetComponent<LayoutElement>();
        labelElement.minWidth = 0f;
        labelElement.flexibleWidth = 1f;
    }
}
