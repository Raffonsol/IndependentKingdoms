using UnityEngine;

public class SummonVillagerSkillActionHandler : SkillActionHandler
{
    public override string ActionId
    {
        get { return "summon_immigrants"; }
    }

    public override bool IsWorldInteractionActive
    {
        get
        {
            MapManager mapManager = MapManager.Instance;
            return mapManager != null && mapManager.IsVillagerSummoning;
        }
    }

    public override bool CanActivate(string skillId)
    {
        Player player = Player.Instance;
        return player != null && player.CanSummonVillager;
    }

    public override void Activate(string skillId)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            Debug.LogError("Villager summoning requires an active MapManager.", this);
            return;
        }

        mapManager.ToggleVillagerSummoning(skillId);
    }

    public override void Cancel()
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager != null && IsWorldInteractionActive)
        {
            mapManager.CancelWorldInteraction();
        }
    }

    public override bool TryGetManaCost(string skillId, out int manaCost)
    {
        Player player = Player.Instance;
        manaCost = player != null ? player.SummonVillagerManaCost : -1;
        return manaCost >= 0;
    }
}
