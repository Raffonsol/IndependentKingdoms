using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(TextMeshProUGUI))]
public class VillagerInfoVillagerDragSource : MonoBehaviour,
    IPointerClickHandler,
    IBeginDragHandler,
    IDragHandler,
    IEndDragHandler
{
    private TMP_Text sourceText;
    private VillagerInfoPanel panel;
    private Villager villager;
    private Canvas rootCanvas;
    private CanvasGroup canvasGroup;
    private RectTransform dragPreviewRect;
    private bool loggedMissingCanvas;

    public Villager DraggedVillager
    {
        get { return villager; }
    }

    public void Initialize(VillagerInfoPanel owner, Villager target)
    {
        panel = owner;
        villager = target;
        sourceText = GetComponent<TMP_Text>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (panel == null || villager == null || !villager.isActiveAndEnabled)
        {
            return;
        }

        Canvas parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas == null)
        {
            if (!loggedMissingCanvas)
            {
                Debug.LogError("Villager dragging requires a parent Canvas.", this);
                loggedMissingCanvas = true;
            }

            return;
        }

        rootCanvas = parentCanvas.rootCanvas;
        if (sourceText == null)
        {
            sourceText = GetComponent<TMP_Text>();
        }

        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        canvasGroup.alpha = 0.45f;
        canvasGroup.blocksRaycasts = false;
        CreateDragPreview();
        UpdateDragPreviewPosition(eventData);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (villager == null || !villager.isActiveAndEnabled)
        {
            return;
        }

        if (UIManager.Instance == null)
        {
            Debug.LogError("Cannot show villager details because no UIManager is active.", this);
            return;
        }

        UIManager.Instance.ShowVillagerDetails(villager);
    }

    public void OnDrag(PointerEventData eventData)
    {
        UpdateDragPreviewPosition(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        ClearDragPreview();
    }

    private void CreateDragPreview()
    {
        GameObject previewObject = new GameObject(
            "VillagerDragPreview",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        dragPreviewRect = previewObject.GetComponent<RectTransform>();
        dragPreviewRect.SetParent(rootCanvas.transform, false);
        dragPreviewRect.anchorMin = new Vector2(0.5f, 0.5f);
        dragPreviewRect.anchorMax = new Vector2(0.5f, 0.5f);
        dragPreviewRect.sizeDelta = new Vector2(220f, 32f);
        dragPreviewRect.SetAsLastSibling();

        Image background = previewObject.GetComponent<Image>();
        background.color = new Color(0.08f, 0.1f, 0.16f, 0.92f);
        background.raycastTarget = false;

        GameObject labelObject = new GameObject(
            "VillagerName",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(dragPreviewRect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(8f, 0f);
        labelRect.offsetMax = new Vector2(-8f, 0f);

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = sourceText.font;
        label.fontSharedMaterial = sourceText.fontSharedMaterial;
        label.fontSize = sourceText.fontSize;
        label.fontStyle = sourceText.fontStyle;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.text = sourceText.text;
        label.raycastTarget = false;
    }

    private void UpdateDragPreviewPosition(PointerEventData eventData)
    {
        if (dragPreviewRect == null || rootCanvas == null)
        {
            return;
        }

        RectTransform canvasRect = rootCanvas.transform as RectTransform;
        if (canvasRect == null)
        {
            return;
        }

        Camera eventCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : rootCanvas.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                eventData.position,
                eventCamera,
                out Vector2 localPosition))
        {
            dragPreviewRect.anchoredPosition = localPosition;
        }
    }

    private void ClearDragPreview()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup = null;
        }

        if (dragPreviewRect != null)
        {
            Destroy(dragPreviewRect.gameObject);
            dragPreviewRect = null;
        }

        rootCanvas = null;
    }

    private void OnDisable()
    {
        ClearDragPreview();
    }
}
