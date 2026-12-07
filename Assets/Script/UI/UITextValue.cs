using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class UITextValue : MonoBehaviour
{
    [SerializeField] private UIValueDefinition valueDefinition = new UIValueDefinition();

    private TMP_Text valueText;
    private string lastDisplayValue;
    private bool hasLastValue;

    private void Awake()
    {
        valueText = GetComponent<TMP_Text>();
        if (valueText == null)
        {
            Debug.LogError("UITextValue requires a TMP_Text component.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (valueDefinition == null)
        {
            return;
        }

        if (valueDefinition.type == UIValueType.CommunityStorage)
        {
            MapManager mapManager = MapManager.Instance;
            if (mapManager == null)
            {
                return;
            }

            int maximumStorage = 0;
            foreach (CommunityStorage storage in mapManager.CommunityStorages)
            {
                if (storage != null && storage.IsInitialized)
                {
                    maximumStorage += storage.Capacity;
                }
            }

            SetDisplayValue(
                mapManager.GetCommunityStorageTotalAmount()
                + "/" + maximumStorage);
            return;
        }

        Player player = Player.Instance;
        if (player == null)
        {
            return;
        }

        int currentValue;
        if (valueDefinition.type == UIValueType.Resource)
        {
            if (!player.TryGetResourceAmount(valueDefinition.resourceType, out currentValue))
            {
                return;
            }
        }
        else if (valueDefinition.type == UIValueType.Population)
        {
            currentValue = player.ActiveVillagerCount;
        }
        else
        {
            return;
        }

        SetDisplayValue(currentValue.ToString());
    }

    private void SetDisplayValue(string value)
    {
        if (hasLastValue && value == lastDisplayValue)
        {
            return;
        }

        valueText.text = value;
        lastDisplayValue = value;
        hasLastValue = true;
    }

    public void SetValueDefinition(UIValueDefinition definition)
    {
        valueDefinition = definition;
        hasLastValue = false;
        lastDisplayValue = null;
    }
}
