using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MessageSystem : MonoBehaviour
{
    private const float MessageRowHeight = 80f;
    private const float MessageRowSpacing = 8f;

    private sealed class QuickMessage
    {
        public string text;
        public float expiresAt;
    }

    private static MessageSystem instance;
    private static Sprite uiSprite;

    [SerializeField] private GameObject messagePanel;
    [SerializeField] private RectTransform messageViewport;
    [SerializeField] private RectTransform messageContent;
    [SerializeField] private RectTransform quickMessageViewport;
    [SerializeField] private RectTransform quickMessageContent;

    private readonly List<string> messages = new List<string>();
    private readonly List<TMP_Text> renderedRows = new List<TMP_Text>();
    private readonly List<QuickMessage> quickMessages = new List<QuickMessage>();
    private readonly List<TMP_Text> quickRenderedRows = new List<TMP_Text>();
    private ScrollRect scrollRect;
    private int historyLimit;
    private int visibleMessageCount;
    private float quickMessageDurationSeconds;
    private bool settingsReady;
    private bool quickPreviewReady;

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
            || uiSettings.messageVisibleCount > uiSettings.messageHistoryLimit
            || uiSettings.quickMessageDurationSeconds <= 0f
            || float.IsNaN(uiSettings.quickMessageDurationSeconds)
            || float.IsInfinity(uiSettings.quickMessageDurationSeconds))
        {
            Debug.LogError(
                "The MessageSystem requires valid message limits and quick-message duration in GameSettings.json.",
                this);
            return;
        }

        historyLimit = uiSettings.messageHistoryLimit;
        visibleMessageCount = uiSettings.messageVisibleCount;
        quickMessageDurationSeconds = uiSettings.quickMessageDurationSeconds;
        settingsReady = true;
    }

    private void Update()
    {
        if (!quickPreviewReady)
        {
            return;
        }

        float currentTime = Time.unscaledTime;
        bool removedExpiredMessage = false;
        for (int index = quickMessages.Count - 1; index >= 0; index--)
        {
            if (quickMessages[index].expiresAt <= currentTime)
            {
                quickMessages.RemoveAt(index);
                removedExpiredMessage = true;
            }
        }

        if (removedExpiredMessage)
        {
            RefreshQuickMessageList();
        }
        else
        {
            UpdateQuickMessageVisibility();
        }
    }

    private void Start()
    {
        if (!settingsReady)
        {
            return;
        }

        if (messagePanel == null
            || messageViewport == null
            || messageContent == null
            || messageContent.parent != messageViewport
            || quickMessageViewport == null
            || quickMessageContent == null
            || quickMessageContent.parent != quickMessageViewport)
        {
            Debug.LogError(
                "The MessageSystem requires scene-authored history and quick-message viewport/content references.",
                this);
            return;
        }

        RectTransform scrollView = messageViewport.parent as RectTransform;
        if (scrollView == null)
        {
            Debug.LogError("The message viewport must be inside a scene-authored scroll view.", this);
            return;
        }

        RectTransform quickMessageAnchor = quickMessageViewport.parent as RectTransform;
        RectTransform quickMessagePanel = quickMessageAnchor != null
            ? quickMessageAnchor.parent as RectTransform
            : null;
        RectTransform messagePanelParent = messagePanel.transform.parent as RectTransform;
        if (quickMessageAnchor == null
            || quickMessagePanel == null
            || quickMessagePanel == messagePanel.transform
            || messagePanelParent == null
            || quickMessagePanel.parent != messagePanelParent)
        {
            Debug.LogError(
                "The quick-message viewport must mirror the scene-authored Messages panel hierarchy.",
                this);
            return;
        }

        if (quickMessageViewport.GetComponent<RectMask2D>() == null
            || quickMessageContent.GetComponent<VerticalLayoutGroup>() == null
            || quickMessageContent.GetComponent<ContentSizeFitter>() == null)
        {
            Debug.LogError(
                "The quick-message viewport requires a scene-authored RectMask2D, layout, and content-size components.",
                this);
            return;
        }

        scrollRect = scrollView.GetComponent<ScrollRect>();
        if (scrollRect == null
            || scrollRect.viewport != messageViewport
            || scrollRect.content != messageContent
            || scrollRect.horizontal
            || !scrollRect.vertical
            || messageViewport.GetComponent<RectMask2D>() == null
            || messageContent.GetComponent<VerticalLayoutGroup>() == null
            || messageContent.GetComponent<ContentSizeFitter>() == null)
        {
            Debug.LogError(
                "The message scroll view requires scene-authored ScrollRect, RectMask2D, layout, and content-size components.",
                this);
            return;
        }

        UIManager uiManager = UIManager.Instance;
        if (uiManager == null
            || !uiManager.TryGetPanelIndex(messagePanel, out _))
        {
            Debug.LogError("The message panel must be registered in UIManager.panels.", this);
            return;
        }

        Image panelImage = messagePanel.GetComponent<Image>();
        if (panelImage == null)
        {
            Debug.LogError("The message panel requires a scene-authored Image component.", messagePanel);
            return;
        }

        if (panelImage.sprite == null)
        {
            panelImage.sprite = GetUiSprite();
            panelImage.type = Image.Type.Sliced;
        }

        float viewportHeight = visibleMessageCount * MessageRowHeight
            + (visibleMessageCount - 1) * MessageRowSpacing
            + 12f;
        messageViewport.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Vertical,
            viewportHeight);
        quickMessageViewport.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Vertical,
            viewportHeight);

        messagePanel.SetActive(false);
        quickPreviewReady = true;
        RefreshMessageList();
        RefreshQuickMessageList();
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

        string normalizedMessage = message.Trim();
        messages.Add(normalizedMessage);
        quickMessages.Add(new QuickMessage
        {
            text = normalizedMessage,
            expiresAt = Time.unscaledTime + quickMessageDurationSeconds
        });
        TrimHistory();
        RefreshMessageList();
        RefreshQuickMessageList();
    }

    private void TrimHistory()
    {
        while (messages.Count > historyLimit)
        {
            messages.RemoveAt(0);
        }
    }

    private void RefreshMessageList()
    {
        if (messageContent == null)
        {
            return;
        }

        while (renderedRows.Count < messages.Count)
        {
            renderedRows.Add(CreateMessageRow(messageContent));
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

    private TMP_Text CreateMessageRow(RectTransform parent)
    {
        GameObject rowObject = new GameObject(
            "MessageRow",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI),
            typeof(LayoutElement));
        RectTransform rowRect = rowObject.GetComponent<RectTransform>();
        rowRect.SetParent(parent, false);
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
        return rowText;
    }

    private void RefreshQuickMessageList()
    {
        if (!quickPreviewReady)
        {
            return;
        }

        while (quickRenderedRows.Count < quickMessages.Count)
        {
            quickRenderedRows.Add(CreateMessageRow(quickMessageContent));
        }

        while (quickRenderedRows.Count > quickMessages.Count)
        {
            int lastIndex = quickRenderedRows.Count - 1;
            TMP_Text row = quickRenderedRows[lastIndex];
            quickRenderedRows.RemoveAt(lastIndex);
            row.gameObject.SetActive(false);
            Destroy(row.gameObject);
        }

        for (int index = 0; index < quickRenderedRows.Count; index++)
        {
            quickRenderedRows[index].text = quickMessages[index].text;
        }

        bool wasVisible = quickMessageViewport.gameObject.activeSelf;
        UpdateQuickMessageVisibility();
        if (wasVisible && quickMessageViewport.gameObject.activeSelf)
        {
            RefreshQuickMessageLayout();
        }
    }

    private void UpdateQuickMessageVisibility()
    {
        bool shouldBeVisible = quickMessages.Count > 0 && !messagePanel.activeSelf;
        if (quickMessageViewport.gameObject.activeSelf == shouldBeVisible)
        {
            return;
        }

        quickMessageViewport.gameObject.SetActive(shouldBeVisible);
        if (shouldBeVisible)
        {
            RefreshQuickMessageLayout();
        }
    }

    private void RefreshQuickMessageLayout()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(quickMessageContent);
        Canvas.ForceUpdateCanvases();

        Vector2 contentPosition = quickMessageContent.anchoredPosition;
        contentPosition.y = quickMessageContent.rect.height - quickMessageViewport.rect.height;
        quickMessageContent.anchoredPosition = contentPosition;
    }

    private static Sprite GetUiSprite()
    {
        if (uiSprite != null)
        {
            return uiSprite;
        }

        const int textureSize = 32;
        const float cornerRadius = 7f;
        Texture2D texture = new Texture2D(
            textureSize,
            textureSize,
            TextureFormat.RGBA32,
            false);
        texture.name = "MessageSystemUiSpriteTexture";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        Color32[] pixels = new Color32[textureSize * textureSize];
        Color32 opaque = new Color32(255, 255, 255, 255);
        Color32 transparent = new Color32(255, 255, 255, 0);
        float radiusSquared = cornerRadius * cornerRadius;
        for (int y = 0; y < textureSize; y++)
        {
            for (int x = 0; x < textureSize; x++)
            {
                float nearestX = Mathf.Clamp(x + 0.5f, cornerRadius, textureSize - cornerRadius);
                float nearestY = Mathf.Clamp(y + 0.5f, cornerRadius, textureSize - cornerRadius);
                float deltaX = x + 0.5f - nearestX;
                float deltaY = y + 0.5f - nearestY;
                pixels[y * textureSize + x] =
                    deltaX * deltaX + deltaY * deltaY <= radiusSquared
                        ? opaque
                        : transparent;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        uiSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, textureSize, textureSize),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(cornerRadius, cornerRadius, cornerRadius, cornerRadius));
        uiSprite.name = "MessageSystemUiSprite";
        return uiSprite;
    }
}
