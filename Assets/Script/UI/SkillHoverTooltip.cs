using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SkillHoverTooltip : HoverTooltip
{
    private const float HorizontalPadding = 12f;
    private const float VerticalPadding = 10f;
    private const float TitleContentGap = 6f;
    private const float ManaRowGap = 8f;
    private const float MinimumTitleHeight = 24f;
    private const float MinimumDescriptionHeight = 20f;

    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private RectTransform manaCostRow;
    [SerializeField] private Image manaIcon;
    [SerializeField] private TMP_Text manaCostText;

    private RectTransform rootRectTransform;

    protected override void Awake()
    {
        base.Awake();
        rootRectTransform = transform as RectTransform;
        if (rootRectTransform == null
            || titleText == null
            || descriptionText == null
            || manaCostRow == null
            || manaIcon == null
            || manaCostText == null)
        {
            Debug.LogError(
                "Skill tooltip requires a RectTransform, title, description, and mana-cost row.",
                this);
        }
    }

    public bool SetSkill(SkillDefinition skill, Sprite manaSprite, int manaCost)
    {
        if (skill == null)
        {
            Debug.LogError("Cannot display a tooltip for a null skill.", this);
            return false;
        }

        if (rootRectTransform == null
            || titleText == null
            || descriptionText == null
            || manaCostRow == null
            || manaIcon == null
            || manaCostText == null)
        {
            return false;
        }

        if (skill.showManaCost && (manaSprite == null || manaCost < 0))
        {
            Debug.LogError(
                "Skill '" + skill.id + "' requires a valid mana icon and non-negative cost.",
                this);
            return false;
        }

        titleText.text = skill.name;
        descriptionText.text = skill.description;
        manaCostRow.gameObject.SetActive(skill.showManaCost);
        if (skill.showManaCost)
        {
            manaIcon.sprite = manaSprite;
            manaCostText.text = manaCost.ToString();
        }

        Layout(skill.showManaCost);
        return true;
    }

    private void Layout(bool showManaCost)
    {
        float contentWidth = rootRectTransform.sizeDelta.x - HorizontalPadding * 2f;
        RectTransform titleRect = titleText.rectTransform;
        RectTransform descriptionRect = descriptionText.rectTransform;

        float titleHeight = Mathf.Max(
            MinimumTitleHeight,
            titleText.GetPreferredValues(titleText.text, contentWidth, 0f).y);
        float descriptionHeight = Mathf.Max(
            MinimumDescriptionHeight,
            descriptionText.GetPreferredValues(
                descriptionText.text,
                contentWidth,
                0f).y);

        SetTopAnchoredText(titleRect, contentWidth, titleHeight, -VerticalPadding);
        float descriptionTop = VerticalPadding + titleHeight + TitleContentGap;
        SetTopAnchoredText(
            descriptionRect,
            contentWidth,
            descriptionHeight,
            -descriptionTop);

        float contentHeight = titleHeight + TitleContentGap + descriptionHeight;
        if (showManaCost)
        {
            RectTransform rowRect = manaCostRow;
            rowRect.anchorMin = new Vector2(0.5f, 1f);
            rowRect.anchorMax = new Vector2(0.5f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.anchoredPosition = new Vector2(
                0f,
                -(descriptionTop + descriptionHeight + ManaRowGap));
            contentHeight += ManaRowGap + rowRect.sizeDelta.y;
        }

        rootRectTransform.sizeDelta = new Vector2(
            rootRectTransform.sizeDelta.x,
            VerticalPadding * 2f + contentHeight);
    }

    private static void SetTopAnchoredText(
        RectTransform textRect,
        float width,
        float height,
        float topOffset)
    {
        textRect.anchorMin = new Vector2(0.5f, 1f);
        textRect.anchorMax = new Vector2(0.5f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.anchoredPosition = new Vector2(0f, topOffset);
        textRect.sizeDelta = new Vector2(width, height);
    }
}
