using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MessageSystem : MonoBehaviour
{
    private const float MessageRowHeight = 80f;
    private const float MessageRowSpacing = 8f;

    private static MessageSystem instance;

    [SerializeField] private GameObject messagePanel;
    [SerializeField] private GameObject topBar;

    private readonly List<string> messages = new List<string>();
    private readonly List<TMP_Text> renderedRows = new List<TMP_Text>();
    private RectTransform messageContent;
    private ScrollRect scrollRect;
    private int historyLimit;
    private int visibleMessageCount;
    private bool settingsReady;

    public static MessageSystem Instance
    {
        get { return instance; }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogError("Only one MessageSystem may be active in a scene.", this);
            enabled = false;
            return;
        }

        instance = this;
        UISettings uiSettings = GameData.Instance.uiSettings;
        if (uiSettings == null
            || uiSettings.messageHistoryLimit <= 0
            || uiSettings.messageVisibleCount <= 0
            || uiSettings.messageVisibleCount > uiSettings.messageHistoryLimit)
        {
            Debug.LogError("The MessageSystem requires valid message limits in GameSettings.json.", this);
            return;
        }

        historyLimit = uiSettings.messageHistoryLimit;
        visibleMessageCount = uiSettings.messageVisibleCount;
        settingsReady = true;
    }

    private void Start()
    {
        if (!settingsReady)
        {
            return;
        }

        if (messagePanel == null || topBar == null)
        {
            Debug.LogError("The MessageSystem requires its panel and TopBar scene references.", this);
            return;
        }

        UIManager uiManager = UIManager.Instance;
        if (uiManager == null
            || !uiManager.TryGetPanelIndex(messagePanel, out int panelIndex))
        {
            Debug.LogError("The message panel must be registered in UIManager.panels.", this);
            return;
        }

        if (!CreatePanelContents(panelIndex))
        {
            return;
        }

        CreateOpenButton(panelIndex);
        messagePanel.SetActive(false);
        RefreshMessageList();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    public static void SendSystemMessage(string message, Object context = null)
    {
        if (instance == null || !instance.settingsReady)
        {
            Debug.LogError("Cannot deliver a system message because no MessageSystem is ready.", context);
            return;
        }

        instance.AddMessage(message);
    }

    public static void SendVillagerMessage(Villager villager, string message)
    {
        if (villager == null)
        {
            Debug.LogError("Cannot deliver a villager message without a villager.", instance);
            return;
        }

        Person person = villager.Person;
        string speaker = person == null || string.IsNullOrWhiteSpace(person.name)
            ? "A villager"
            : person.name;
        if (person != null && !string.IsNullOrWhiteSpace(person.familyName))
        {
            speaker += " " + person.familyName;
        }

        SendSystemMessage(speaker + " says: " + message, villager);
    }

    public string[] GetMessagesForSave()
    {
        if (!settingsReady)
        {
            Debug.LogError("Cannot save message history because its settings are invalid.", this);
            return null;
        }

        return messages.ToArray();
    }

    public bool RestoreMessages(string[] savedMessages)
    {
        if (!settingsReady)
        {
            Debug.LogError("Cannot restore message history because its settings are invalid.", this);
            return false;
        }

        messages.Clear();
        if (savedMessages != null)
        {
            foreach (string message in savedMessages)
            {
                if (!string.IsNullOrWhiteSpace(message))
                {
                    messages.Add(message);
                }
            }
        }

        TrimHistory();
        RefreshMessageList();
        return true;
    }

    private void AddMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            Debug.LogError("The MessageSystem cannot add an empty message.", this);
            return;
        }

        messages.Add(message.Trim());
        TrimHistory();
        RefreshMessageList();
    }

    private void TrimHistory()
    {
        while (messages.Count > historyLimit)
        {
            messages.RemoveAt(0);
        }
    }

    private bool CreatePanelContents(int panelIndex)
    {
        RectTransform panelRect = messagePanel.GetComponent<RectTransform>();
        Image panelImage = messagePanel.GetComponent<Image>();
        if (panelRect == null || panelImage == null)
        {
            Debug.LogError("The message panel needs a RectTransform and Image component.", messagePanel);
            return false;
        }

        panelRect.anchorMin = new Vector2(1f, 0.5f);
        panelRect.anchorMax = new Vector2(1f, 0.5f);
        panelRect.pivot = new Vector2(1f, 0.5f);
        panelRect.anchoredPosition = new Vector2(-24f, 0f);
        panelRect.sizeDelta = new Vector2(400f, 700f);
        panelImage.sprite = GetBuiltInUiSprite();
        panelImage.type = Image.Type.Sliced;
        panelImage.color = new Color(0.08f, 0.1f, 0.16f, 0.97f);
        panelImage.raycastTarget = true;

        CreateText(
            "MessagePanelTitle",
            messagePanel.transform,
            "Messages",
            26f,
            TextAlignmentOptions.Center,
            new Vector2(0f, 315f),
            new Vector2(330f, 42f),
            FontStyles.Bold,
            Color.white);

        CreateButton(
            "MessagePanelCloseButton",
            messagePanel.transform,
            new Vector2(171f, 321f),
            new Vector2(30f, 30f),
            "X",
            panelIndex,
            17f);

        GameObject viewportObject = new GameObject(
            "MessageScrollViewport",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Mask),
            typeof(ScrollRect));
        RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
        viewportRect.SetParent(messagePanel.transform, false);
        viewportRect.anchorMin = new Vector2(0.5f, 0.5f);
        viewportRect.anchorMax = new Vector2(0.5f, 0.5f);
        viewportRect.pivot = new Vector2(0.5f, 0.5f);
        viewportRect.anchoredPosition = new Vector2(0f, -18f);
        viewportRect.sizeDelta = new Vector2(
            360f,
            visibleMessageCount * MessageRowHeight
                + (visibleMessageCount - 1) * MessageRowSpacing
                + 12f);

        Image viewportImage = viewportObject.GetComponent<Image>();
        viewportImage.sprite = GetBuiltInUiSprite();
        viewportImage.type = Image.Type.Sliced;
        viewportImage.color = new Color(0.07f, 0.09f, 0.11f, 1f);
        viewportImage.raycastTarget = true;
        viewportObject.GetComponent<Mask>().showMaskGraphic = true;

        GameObject contentObject = new GameObject(
            "MessageScrollContent",
            typeof(RectTransform),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter));
        messageContent = contentObject.GetComponent<RectTransform>();
        messageContent.SetParent(viewportRect, false);
        messageContent.anchorMin = new Vector2(0f, 1f);
        messageContent.anchorMax = new Vector2(1f, 1f);
        messageContent.pivot = new Vector2(0.5f, 1f);
        messageContent.anchoredPosition = Vector2.zero;
        messageContent.sizeDelta = Vector2.zero;

        VerticalLayoutGroup layout = contentObject.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(8, 8, 6, 6);
        layout.spacing = MessageRowSpacing;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentObject.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect = viewportObject.GetComponent<ScrollRect>();
        scrollRect.viewport = viewportRect;
        scrollRect.content = messageContent;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 30f;
        scrollRect.inertia = true;
        return true;
    }

    private void CreateOpenButton(int panelIndex)
    {
        GameObject buttonObject = CreateButtonObject(
            "MessageInboxButton",
            topBar.transform,
            new Vector2(-106f, -42f),
            new Vector2(52f, 52f));
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = Vector2.one;
        buttonRect.anchorMax = Vector2.one;
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(-106f, -42f);
        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = new Color(1f, 1f, 1f, 0.01f);

        GameObject bubble = new GameObject(
            "SpeechBubble",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        RectTransform bubbleRect = bubble.GetComponent<RectTransform>();
        bubbleRect.SetParent(buttonObject.transform, false);
        bubbleRect.anchorMin = new Vector2(0.5f, 0.5f);
        bubbleRect.anchorMax = new Vector2(0.5f, 0.5f);
        bubbleRect.pivot = new Vector2(0.5f, 0.5f);
        bubbleRect.anchoredPosition = new Vector2(0f, 2f);
        bubbleRect.sizeDelta = new Vector2(36f, 27f);
        Image bubbleImage = bubble.GetComponent<Image>();
        bubbleImage.sprite = GetBuiltInUiSprite();
        bubbleImage.type = Image.Type.Sliced;
        bubbleImage.color = Color.white;
        bubbleImage.raycastTarget = false;

        GameObject tail = new GameObject(
            "SpeechBubbleTail",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        RectTransform tailRect = tail.GetComponent<RectTransform>();
        tailRect.SetParent(buttonObject.transform, false);
        tailRect.anchorMin = new Vector2(0.5f, 0.5f);
        tailRect.anchorMax = new Vector2(0.5f, 0.5f);
        tailRect.pivot = new Vector2(0.5f, 0.5f);
        tailRect.anchoredPosition = new Vector2(-10f, -11f);
        tailRect.sizeDelta = new Vector2(10f, 10f);
        tailRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image tailImage = tail.GetComponent<Image>();
        tailImage.sprite = GetBuiltInUiSprite();
        tailImage.color = Color.white;
        tailImage.raycastTarget = false;

        CreateText(
            "SpeechBubbleDots",
            buttonObject.transform,
            "...",
            17f,
            TextAlignmentOptions.Center,
            new Vector2(0f, 1f),
            new Vector2(32f, 22f),
            FontStyles.Bold,
            new Color(0.12f, 0.15f, 0.18f, 1f));

        UIButton uiButton = buttonObject.GetComponent<UIButton>();
        uiButton.ConfigurePanelToggle(panelIndex);
    }

    private void CreateButton(
        string objectName,
        Transform parent,
        Vector2 position,
        Vector2 size,
        string label,
        int panelIndex,
        float fontSize)
    {
        GameObject buttonObject = CreateButtonObject(objectName, parent, position, size);
        CreateText(
            objectName + "Label",
            buttonObject.transform,
            label,
            fontSize,
            TextAlignmentOptions.Center,
            Vector2.zero,
            size,
            FontStyles.Bold,
            Color.white);
        buttonObject.GetComponent<UIButton>().ConfigurePanelToggle(panelIndex);
    }

    private GameObject CreateButtonObject(
        string objectName,
        Transform parent,
        Vector2 position,
        Vector2 size)
    {
        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(UIButton));
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(parent, false);
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = position;
        buttonRect.sizeDelta = size;

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = GetBuiltInUiSprite();
        image.type = Image.Type.Sliced;
        image.color = new Color(0.2f, 0.29f, 0.35f, 1f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return buttonObject;
    }

    private static TMP_Text CreateText(
        string objectName,
        Transform parent,
        string value,
        float fontSize,
        TextAlignmentOptions alignment,
        Vector2 position,
        Vector2 size,
        FontStyles style,
        Color color)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.SetParent(parent, false);
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = position;
        textRect.sizeDelta = size;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        return text;
    }

    private void RefreshMessageList()
    {
        if (messageContent == null)
        {
            return;
        }

        while (renderedRows.Count < messages.Count)
        {
            GameObject rowObject = new GameObject(
                "MessageRow",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI),
                typeof(LayoutElement));
            RectTransform rowRect = rowObject.GetComponent<RectTransform>();
            rowRect.SetParent(messageContent, false);
            rowRect.sizeDelta = new Vector2(0f, MessageRowHeight);

            LayoutElement rowLayout = rowObject.GetComponent<LayoutElement>();
            rowLayout.minHeight = MessageRowHeight;
            rowLayout.preferredHeight = MessageRowHeight;
            rowLayout.flexibleWidth = 1f;

            TextMeshProUGUI rowText = rowObject.GetComponent<TextMeshProUGUI>();
            rowText.font = TMP_Settings.defaultFontAsset;
            rowText.fontSize = 17f;
            rowText.color = new Color(0.92f, 0.94f, 0.96f, 1f);
            rowText.alignment = TextAlignmentOptions.MidlineLeft;
            rowText.textWrappingMode = TextWrappingModes.Normal;
            rowText.overflowMode = TextOverflowModes.Ellipsis;
            rowText.raycastTarget = false;
            renderedRows.Add(rowText);
        }

        while (renderedRows.Count > messages.Count)
        {
            int lastIndex = renderedRows.Count - 1;
            TMP_Text row = renderedRows[lastIndex];
            renderedRows.RemoveAt(lastIndex);
            Destroy(row.gameObject);
        }

        for (int index = 0; index < renderedRows.Count; index++)
        {
            renderedRows[index].text = messages[index];
        }

        Canvas.ForceUpdateCanvases();
        if (scrollRect != null)
        {
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }

    private static Sprite GetBuiltInUiSprite()
    {
        return Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
    }
}
