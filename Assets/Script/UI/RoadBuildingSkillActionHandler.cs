using UnityEngine;

public class RoadBuildingSkillActionHandler : SkillActionHandler
{
    public override string ActionId
    {
        get { return "build_roads"; }
    }

    public override void Activate(string skillId)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            Debug.LogError("Road building requires an active MapManager.", this);
            return;
        }

        mapManager.ToggleRoadBuilding(skillId);
    }
}
