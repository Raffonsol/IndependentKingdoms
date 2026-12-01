using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class UIButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private string tooltipText;
    [SerializeField] private UIButtonAction buttonAction;
    [SerializeField] private int id; // To identify which building to build, or which action, etc.
    [SerializeField] private string skillId;

    private Button button;

    public bool IsSkillButton
    {
        get { return !string.IsNullOrWhiteSpace(skillId); }
    }

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void ConfigurePanelToggle(int panelIndex)
    {
        if (panelIndex < 0)
        {
            Debug.LogError("A panel toggle button requires a non-negative panel index.", this);
            return;
        }

        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (button == null)
        {
            Debug.LogError("A panel toggle button requires a Button component.", this);
            return;
        }

        buttonAction = UIButtonAction.TogglePanel;
        id = panelIndex;
    }

    public bool ConfigureSkill(string configuredSkillId, Sprite icon)
    {
        if (string.IsNullOrWhiteSpace(configuredSkillId) || icon == null)
        {
            Debug.LogError("A generated skill button requires a skill ID and icon.", this);
            return false;
        }

        if (button == null)
        {
            button = GetComponent<Button>();
        }

        Image image = GetComponent<Image>();
        if (button == null || image == null)
        {
            Debug.LogError("A generated skill button requires Button and Image components.", this);
            return false;
        }

        buttonAction = UIButtonAction.CastSkill;
        skillId = configuredSkillId;
        image.sprite = icon;
        image.preserveAspect = true;
        return true;
    }

    private void OnEnable()
    {
        button.onClick.AddListener(HandleClick);
    }

    private void OnDisable()
    {
        button.onClick.RemoveListener(HandleClick);
        if (!string.IsNullOrWhiteSpace(skillId) && UIManager.Instance != null)
        {
            UIManager.Instance.HideSkillTooltip(this);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (string.IsNullOrWhiteSpace(skillId))
        {
            return;
        }

        if (UIManager.Instance == null)
        {
            Debug.LogError("Skill tooltips require an active UIManager.", this);
            return;
        }

        UIManager.Instance.ShowSkillTooltip(skillId, this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!string.IsNullOrWhiteSpace(skillId) && UIManager.Instance != null)
        {
            UIManager.Instance.HideSkillTooltip(this);
        }
    }

    private void Update()
    {
        if (buttonAction == UIButtonAction.SummonVillager)
        {
            Player player = Player.Instance;
            button.interactable = player != null && player.CanSummonVillager;
        }
        else if (buttonAction == UIButtonAction.CastSkill)
        {
            button.interactable = UIManager.Instance != null
                && UIManager.Instance.CanActivateSkill(skillId);
        }
    }

    private void HandleClick()
    {
        if (UIManager.Instance == null)
        {
            Debug.LogError("Cannot process the button action because no UIManager is active.", this);
            return;
        }

        if (buttonAction == UIButtonAction.TogglePanel)
        {
            UIManager.Instance.TogglePanel(id);
        }
        else if (buttonAction == UIButtonAction.BuildRoad)
        {
            UIManager.Instance.ActivateSkill("build_roads");
        }
        else if (buttonAction == UIButtonAction.SummonVillager)
        {
            UIManager.Instance.ActivateSkill("summon_immigrants");
        }
        else if (buttonAction == UIButtonAction.CastSkill)
        {
            UIManager.Instance.ActivateSkill(skillId);
        }
    }
}
