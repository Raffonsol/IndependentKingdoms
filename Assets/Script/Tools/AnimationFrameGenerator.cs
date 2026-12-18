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

[System.Serializable]
public sealed class AnimationFramePreviewBasePartState
{
    public string name;
    public Vector3 localPosition;
    public Quaternion localRotation;
    public Vector3 localScale;
    public bool flipX;
    public bool flipY;
}

public sealed class AnimationFrameGenerator : MonoBehaviour
{
    public GameObject moverPrefab;
    public Transform previewRoot;
    [TextArea(8, 24)] public string lastGeneratedJson;
    public AnimationFramePreviewBasePartState[] previewBaseParts =
        new AnimationFramePreviewBasePartState[0];
    public AnimationFramePartPoseState[] previousFrameParts =
        new AnimationFramePartPoseState[0];
    public string[] animatedPartNames = new string[0];
}
