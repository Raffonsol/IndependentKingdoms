using TMPro;
using UnityEngine;

public class VillagerHoverTooltip : HoverTooltip
{
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text activityText;

    protected override void Awake()
    {
        base.Awake();

        if (nameText == null || activityText == null)
        {
            Debug.LogError(
                "Villager tooltip requires both name and activity TextMeshPro references.",
                this);
        }
    }

    public void SetVillager(Villager villager)
    {
        if (villager == null)
        {
            Debug.LogError("Cannot display a tooltip for a null villager.", this);
            return;
        }

        Person person = villager.Person;
        if (nameText != null)
        {
            string villagerName = person != null && !string.IsNullOrWhiteSpace(person.name)
                ? person.name
                : "Unknown";
            if (nameText.text != villagerName)
            {
                nameText.text = villagerName;
            }
        }

        if (activityText != null)
        {
            string activity = villager.CurrentBehaviorDescription;
            if (activityText.text != activity)
            {
                activityText.text = activity;
            }
        }

        if (nameText != null && activityText != null)
        {
            ResizeToFit(nameText, activityText);
        }
    }
}
