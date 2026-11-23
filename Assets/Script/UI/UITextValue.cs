using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class UITextValue : MonoBehaviour
{
    [SerializeField] private UIValueDefinition valueDefinition = new UIValueDefinition();

    private TMP_Text valueText;
    private int lastValue;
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

        if (hasLastValue && currentValue == lastValue)
        {
            return;
        }

        valueText.text = currentValue.ToString();
        lastValue = currentValue;
        hasLastValue = true;
    }

    public void SetValueDefinition(UIValueDefinition definition)
    {
        valueDefinition = definition;
        hasLastValue = false;
    }
}
