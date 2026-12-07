using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(AnimationFrameGenerator))]
public sealed class AnimationFrameGeneratorEditor : Editor
{
    private const float PositionTolerance = 0.0001f;
    private const float RotationTolerance = 0.05f;
    private const float ScaleTolerance = 0.0001f;

    private string statusMessage;
    private MessageType statusType;

    private void OnEnable()
    {
        EnsurePreviewInstance((AnimationFrameGenerator)target);
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty moverPrefab = serializedObject.FindProperty("moverPrefab");
        SerializedProperty previewRoot = serializedObject.FindProperty("previewRoot");
        SerializedProperty generatedJson = serializedObject.FindProperty("lastGeneratedJson");
        EditorGUILayout.PropertyField(moverPrefab);
        EditorGUILayout.PropertyField(previewRoot);
        serializedObject.ApplyModifiedProperties();

        AnimationFrameGenerator generator = (AnimationFrameGenerator)target;
        EnsurePreviewInstance(generator);
        serializedObject.Update();
        previewRoot = serializedObject.FindProperty("previewRoot");
        generatedJson = serializedObject.FindProperty("lastGeneratedJson");

        EditorGUILayout.HelpBox(
            "Pose body parts in the Scene view, then Generate. The JSON contains pose offsets from the original prefab, only for parts used by this animation; those parts are included on each generated frame so poses can reset correctly. Position X/Y, Z rotation in position.z, and SpriteRenderer flips are supported; local Z movement and scale changes are not.",
            MessageType.Info);

        if (generator.previewRoot == null)
        {
            EditorGUILayout.HelpBox(
                generator.moverPrefab == null
                    ? "Assign the Mover prefab to create the pose preview."
                    : "The pose preview could not be created.",
                MessageType.Warning);
        }
        else
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Generate"))
            {
                GenerateFrame(generator);
            }

            if (GUILayout.Button("Start New Animation"))
            {
                ResetSequence(generator);
            }

            EditorGUILayout.EndHorizontal();
        }

        if (!string.IsNullOrEmpty(statusMessage))
        {
            EditorGUILayout.HelpBox(statusMessage, statusType);
        }

        EditorGUILayout.LabelField("Generated frame JSON");
        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.TextArea(
            generatedJson.stringValue ?? string.Empty,
            GUILayout.MinHeight(120f));
        EditorGUI.EndDisabledGroup();
    }

    private static void EnsurePreviewInstance(AnimationFrameGenerator generator)
    {
        if (generator == null || generator.previewRoot != null || generator.moverPrefab == null)
        {
            return;
        }

        GameObject preview = PrefabUtility.InstantiatePrefab(
            generator.moverPrefab,
            generator.gameObject.scene) as GameObject;
        if (preview == null)
        {
            return;
        }

        Undo.RegisterCreatedObjectUndo(preview, "Create animation pose preview");
        preview.name = "Animation Pose Preview";
        preview.transform.SetParent(generator.transform, false);
        Undo.RecordObject(generator, "Assign animation pose preview");
        generator.previewRoot = preview.transform;
        EditorUtility.SetDirty(generator);
        EditorSceneManager.MarkSceneDirty(generator.gameObject.scene);
    }

    private void GenerateFrame(AnimationFrameGenerator generator)
    {
        if (!TryBuildFrame(
                generator,
                out JobAnimationFrameRecord frame,
                out AnimationFramePartPoseState[] nextFrameParts,
                out string[] animatedPartNames,
                out int animatedPartCount,
                out string error))
        {
            statusMessage = error;
            statusType = MessageType.Warning;
            return;
        }

        string json = BuildFrameJson(frame);
        Undo.RecordObject(generator, "Generate animation frame JSON");
        generator.lastGeneratedJson = json;
        generator.previousFrameParts = nextFrameParts;
        generator.animatedPartNames = animatedPartNames;
        GUIUtility.systemCopyBuffer = json;
        EditorUtility.SetDirty(generator);
        EditorSceneManager.MarkSceneDirty(generator.gameObject.scene);
        serializedObject.Update();
        statusMessage = "Copied a frame with " + animatedPartCount
            + " animated body part(s) to the clipboard.";
        statusType = MessageType.Info;
    }

    private void ResetSequence(AnimationFrameGenerator generator)
    {
        if (!TryResetPreviewPose(generator, out string error))
        {
            statusMessage = error;
            statusType = MessageType.Warning;
            return;
        }

        Undo.RecordObject(generator, "Start a new animation sequence");
        generator.lastGeneratedJson = string.Empty;
        generator.previousFrameParts = new AnimationFramePartPoseState[0];
        generator.animatedPartNames = new string[0];
        EditorUtility.SetDirty(generator);
        EditorSceneManager.MarkSceneDirty(generator.gameObject.scene);
        serializedObject.Update();
        statusMessage = "Sequence state cleared and preview body parts reset to the Mover prefab pose.";
        statusType = MessageType.Info;
    }

    private static bool TryResetPreviewPose(
        AnimationFrameGenerator generator,
        out string error)
    {
        error = null;
        if (generator == null
            || generator.previewRoot == null
            || generator.moverPrefab == null
            || PrefabUtility.GetCorrespondingObjectFromSource(
                generator.previewRoot.gameObject) != generator.moverPrefab)
        {
            error = "Cannot reset the preview because it is not an instance of the selected Mover prefab.";
            return false;
        }

        SpriteRenderer[] renderers =
            generator.previewRoot.GetComponentsInChildren<SpriteRenderer>(true);
        List<SpriteRenderer> bodyRenderers = new List<SpriteRenderer>();
        foreach (SpriteRenderer renderer in renderers)
        {
            if (renderer.transform == generator.previewRoot
                || renderer.gameObject.name == "CarriedResourceIcon"
                || renderer.GetComponentInParent<GroundShadow>() != null)
            {
                continue;
            }

            Transform sourceTransform =
                PrefabUtility.GetCorrespondingObjectFromSource(renderer.transform) as Transform;
            SpriteRenderer sourceRenderer = sourceTransform != null
                ? sourceTransform.GetComponent<SpriteRenderer>()
                : null;
            Transform sourceParent =
                PrefabUtility.GetCorrespondingObjectFromSource(renderer.transform.parent) as Transform;
            if (sourceTransform == null
                || sourceRenderer == null
                || sourceParent != sourceTransform.parent)
            {
                error = "Cannot reset body part '" + renderer.gameObject.name
                    + "' because it is not in its original Mover prefab hierarchy.";
                return false;
            }

            bodyRenderers.Add(renderer);
        }

        foreach (SpriteRenderer renderer in bodyRenderers)
        {
            Transform sourceTransform =
                PrefabUtility.GetCorrespondingObjectFromSource(renderer.transform) as Transform;
            SpriteRenderer sourceRenderer = sourceTransform.GetComponent<SpriteRenderer>();
            Undo.RecordObject(renderer.transform, "Reset animation preview body pose");
            Undo.RecordObject(renderer, "Reset animation preview body pose");
            renderer.transform.localPosition = sourceTransform.localPosition;
            renderer.transform.localRotation = sourceTransform.localRotation;
            renderer.transform.localScale = sourceTransform.localScale;
            renderer.flipX = sourceRenderer.flipX;
            renderer.flipY = sourceRenderer.flipY;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        return true;
    }

    private static string BuildFrameJson(JobAnimationFrameRecord frame)
    {
        StringBuilder json = new StringBuilder();
        json.AppendLine("{");
        json.AppendLine("    \"bodyParts\": [");
        for (int index = 0; index < frame.bodyParts.Length; index++)
        {
            JobAnimationPartRecord part = frame.bodyParts[index];
            string partJson = JsonUtility.ToJson(new AnimationFrameGeneratedPartRecord
            {
                name = part.name,
                position = part.position
            });
            if (!string.IsNullOrEmpty(part.flipOnAxis))
            {
                partJson = partJson.Insert(
                    partJson.Length - 1,
                    ",\"flipOnAxis\":\"" + part.flipOnAxis + "\"");
            }

            json.Append("        ").Append(partJson);
            if (index < frame.bodyParts.Length - 1)
            {
                json.Append(',');
            }

            json.AppendLine();
        }

        json.AppendLine("    ]");
        json.Append('}');
        return json.ToString();
    }

    private static bool TryBuildFrame(
        AnimationFrameGenerator generator,
        out JobAnimationFrameRecord frame,
        out AnimationFramePartPoseState[] nextFrameParts,
        out string[] animatedPartNames,
        out int animatedPartCount,
        out string error)
    {
        frame = null;
        nextFrameParts = null;
        animatedPartNames = null;
        animatedPartCount = 0;
        error = null;
        Transform previewRoot = generator != null ? generator.previewRoot : null;
        if (previewRoot == null)
        {
            error = "Assign a pose preview before generating a frame.";
            return false;
        }

        GameObject sourceRoot =
            PrefabUtility.GetCorrespondingObjectFromSource(previewRoot.gameObject) as GameObject;
        if (generator.moverPrefab == null || sourceRoot != generator.moverPrefab)
        {
            error = "The pose preview must be an instance of the selected Mover prefab.";
            return false;
        }

        SpriteRenderer[] renderers = previewRoot.GetComponentsInChildren<SpriteRenderer>(true);
        Dictionary<string, AnimationFramePartPoseState> currentFrameParts =
            new Dictionary<string, AnimationFramePartPoseState>(StringComparer.Ordinal);
        List<AnimationFramePartPoseState> orderedCurrentFrameParts =
            new List<AnimationFramePartPoseState>();
        Dictionary<string, bool[]> sourceFlips =
            new Dictionary<string, bool[]>(StringComparer.Ordinal);
        HashSet<string> partNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (SpriteRenderer renderer in renderers)
        {
            if (renderer.transform == previewRoot
                || renderer.gameObject.name == "CarriedResourceIcon"
                || renderer.GetComponentInParent<GroundShadow>() != null)
            {
                continue;
            }

            Transform sourceTransform =
                PrefabUtility.GetCorrespondingObjectFromSource(renderer.transform) as Transform;
            if (sourceTransform == null)
            {
                error = "Body part '" + renderer.gameObject.name
                    + "' is not linked to the source Mover prefab.";
                return false;
            }

            Transform sourceParent =
                PrefabUtility.GetCorrespondingObjectFromSource(renderer.transform.parent) as Transform;
            if (sourceParent != sourceTransform.parent)
            {
                error = "Body part '" + sourceTransform.name
                    + "' must stay under its original prefab parent.";
                return false;
            }

            SpriteRenderer sourceRenderer = sourceTransform.GetComponent<SpriteRenderer>();
            if (sourceRenderer == null)
            {
                error = "Source body part '" + sourceTransform.name
                    + "' does not have a SpriteRenderer.";
                return false;
            }

            if (renderer.gameObject.name != sourceTransform.name)
            {
                error = "Body part names must match the source prefab. Rename '"
                    + renderer.gameObject.name + "' back to '" + sourceTransform.name + "'.";
                return false;
            }

            if (!partNames.Add(sourceTransform.name))
            {
                error = "Body-part names must be unique: '" + sourceTransform.name + "'.";
                return false;
            }

            Vector3 positionOffset = renderer.transform.localPosition - sourceTransform.localPosition;
            Quaternion rotationOffset =
                Quaternion.Inverse(sourceTransform.localRotation) * renderer.transform.localRotation;
            Vector3 rotationEuler = rotationOffset.eulerAngles;
            float rotationX = Mathf.DeltaAngle(0f, rotationEuler.x);
            float rotationY = Mathf.DeltaAngle(0f, rotationEuler.y);
            float rotationZ = Mathf.DeltaAngle(0f, rotationEuler.z);
            if (Mathf.Abs(positionOffset.z) > PositionTolerance)
            {
                error = "Body part '" + sourceTransform.name
                    + "' has a local Z position change; position.z stores its Z rotation offset.";
                return false;
            }

            if (Mathf.Abs(rotationX) > RotationTolerance
                || Mathf.Abs(rotationY) > RotationTolerance)
            {
                error = "Body part '" + sourceTransform.name
                    + "' has an X/Y rotation change; job frames support Z rotation only.";
                return false;
            }

            if ((renderer.transform.localScale - sourceTransform.localScale).sqrMagnitude
                > ScaleTolerance * ScaleTolerance)
            {
                error = "Body part '" + sourceTransform.name
                    + "' has a scale change; job frames do not support scale animation.";
                return false;
            }

            AnimationFramePartPoseState partState = new AnimationFramePartPoseState
            {
                name = sourceTransform.name,
                positionOffset = positionOffset,
                rotationOffset = rotationZ,
                flipX = renderer.flipX,
                flipY = renderer.flipY
            };
            currentFrameParts.Add(sourceTransform.name, partState);
            orderedCurrentFrameParts.Add(partState);
            sourceFlips.Add(sourceTransform.name, new[] { sourceRenderer.flipX, sourceRenderer.flipY });
        }

        HashSet<string> trackedPartNames = new HashSet<string>(
            generator.animatedPartNames ?? new string[0],
            StringComparer.Ordinal);
        foreach (AnimationFramePartPoseState part in orderedCurrentFrameParts)
        {
            bool positionChanged = part.positionOffset.sqrMagnitude
                > PositionTolerance * PositionTolerance;
            bool rotationChanged = Mathf.Abs(part.rotationOffset) > RotationTolerance;
            bool flipXChanged = part.flipX != sourceFlips[part.name][0];
            bool flipYChanged = part.flipY != sourceFlips[part.name][1];
            if (positionChanged || rotationChanged || flipXChanged || flipYChanged)
            {
                trackedPartNames.Add(part.name);
            }
        }

        foreach (string partName in trackedPartNames)
        {
            if (!currentFrameParts.ContainsKey(partName))
            {
                error = "Previously animated body part '" + partName
                    + "' is no longer present in the preview prefab.";
                return false;
            }
        }

        Dictionary<string, AnimationFramePartPoseState> previousFramePartLookup =
            new Dictionary<string, AnimationFramePartPoseState>(StringComparer.Ordinal);
        if (generator.previousFrameParts != null)
        {
            foreach (AnimationFramePartPoseState part in generator.previousFrameParts)
            {
                if (part != null && !string.IsNullOrEmpty(part.name))
                {
                    previousFramePartLookup[part.name] = part;
                }
            }
        }

        List<JobAnimationPartRecord> parts = new List<JobAnimationPartRecord>();
        List<AnimationFramePartPoseState> nextParts =
            new List<AnimationFramePartPoseState>();
        List<string> orderedAnimatedPartNames = new List<string>();
        foreach (AnimationFramePartPoseState part in orderedCurrentFrameParts)
        {
            if (!trackedPartNames.Contains(part.name))
            {
                continue;
            }

            previousFramePartLookup.TryGetValue(
                part.name,
                out AnimationFramePartPoseState previousPart);
            bool[] originalFlips = sourceFlips[part.name];
            bool previousFlipX = previousPart != null ? previousPart.flipX : originalFlips[0];
            bool previousFlipY = previousPart != null ? previousPart.flipY : originalFlips[1];
            bool flipXChanged = part.flipX != previousFlipX;
            bool flipYChanged = part.flipY != previousFlipY;

            if (flipXChanged && flipYChanged)
            {
                AddPart(parts, part, "x");
                AddPart(parts, part, "y");
            }
            else
            {
                AddPart(parts, part, flipXChanged ? "x" : flipYChanged ? "y" : string.Empty);
            }

            nextParts.Add(new AnimationFramePartPoseState
            {
                name = part.name,
                positionOffset = part.positionOffset,
                rotationOffset = part.rotationOffset,
                flipX = part.flipX,
                flipY = part.flipY
            });
            orderedAnimatedPartNames.Add(part.name);
        }

        if (parts.Count == 0)
        {
            error = "No body-part changes were found relative to the source Mover prefab.";
            return false;
        }

        frame = new JobAnimationFrameRecord { bodyParts = parts.ToArray() };
        nextFrameParts = nextParts.ToArray();
        animatedPartNames = orderedAnimatedPartNames.ToArray();
        animatedPartCount = orderedAnimatedPartNames.Count;
        return true;
    }

    private static void AddPart(
        ICollection<JobAnimationPartRecord> parts,
        AnimationFramePartPoseState part,
        string flipOnAxis)
    {
        parts.Add(new JobAnimationPartRecord
        {
            name = part.name,
            position = new ArmMotionPoint
            {
                x = part.positionOffset.x,
                y = part.positionOffset.y,
                z = part.rotationOffset
            },
            flipOnAxis = flipOnAxis
        });
    }
}

[Serializable]
internal sealed class AnimationFrameGeneratedPartRecord
{
    public string name;
    public ArmMotionPoint position;
}
