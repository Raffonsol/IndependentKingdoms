using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class VillagerInfoJobDropTarget : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler
{
    private static readonly Color DefaultColor = new Color(1f, 1f, 1f, 0.025f);
    private static readonly Color HighlightColor = new Color(0.35f, 0.72f, 0.95f, 0.25f);

    private VillagerInfoPanel panel;
    private Image background;
    private JobType job;
    private bool canAcceptDrops;

    public void Initialize(VillagerInfoPanel owner, JobType targetJob, bool acceptsDrops)
    {
        panel = owner;
        job = targetJob;
        canAcceptDrops = acceptsDrops;
        background = GetComponent<Image>();
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (!canAcceptDrops || panel == null || eventData.pointerDrag == null)
        {
            return;
        }

        VillagerInfoVillagerDragSource dragSource =
            eventData.pointerDrag.GetComponent<VillagerInfoVillagerDragSource>();
        if (dragSource != null)
        {
            panel.TryAssignVillagerToJob(dragSource.DraggedVillager, job);
        }

        ResetHighlight();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (canAcceptDrops
            && background != null
            && eventData.pointerDrag != null
            && eventData.pointerDrag.GetComponent<VillagerInfoVillagerDragSource>() != null)
        {
            background.color = HighlightColor;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ResetHighlight();
    }

    private void ResetHighlight()
    {
        if (background != null)
        {
            background.color = DefaultColor;
        }
    }
}
