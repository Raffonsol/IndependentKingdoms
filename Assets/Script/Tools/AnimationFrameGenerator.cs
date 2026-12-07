using UnityEngine;

[System.Serializable]
public sealed class AnimationFramePartPoseState
{
    public string name;
    public Vector3 positionOffset;
    public float rotationOffset;
    public bool flipX;
    public bool flipY;
}

public sealed class AnimationFrameGenerator : MonoBehaviour
{
    public GameObject moverPrefab;
    public Transform previewRoot;
    [TextArea(8, 24)] public string lastGeneratedJson;
    public AnimationFramePartPoseState[] previousFrameParts =
        new AnimationFramePartPoseState[0];
    public string[] animatedPartNames = new string[0];
}
