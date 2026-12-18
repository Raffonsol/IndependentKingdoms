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
            EditorGUILayout.LabelField("Random villager appearance", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Generate a random villager appearance on the current animation preview. These buttons only work in Edit mode.",
                MessageType.Info);
            EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Generate Male Villager"))
            {
                GenerateVillagerAppearance(generator, true);
            }

            if (GUILayout.Button("Generate Female Villager"))
            {
                GenerateVillagerAppearance(generator, false);
            }

            EditorGUILayout.EndHorizontal();
            EditorGUI.EndDisabledGroup();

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

    private void GenerateVillagerAppearance(AnimationFrameGenerator generator, bool isMale)
    {
        if (generator == null
            || generator.previewRoot == null
            || generator.moverPrefab == null
            || PrefabUtility.GetCorrespondingObjectFromSource(
                generator.previewRoot.gameObject) != generator.moverPrefab)
        {
            statusMessage = "The villager preview must be an instance of the selected Mover prefab.";
            statusType = MessageType.Warning;
            return;
        }

        GameData gameData = GameData.Instance;
        if (gameData == null
            || gameData.bodies == null
            || gameData.characterSettings == null
            || gameData.villagerSettings == null
            || gameData.itemDefinitions == null)
        {
            statusMessage = "Villager appearance data could not be loaded from GameData.";
            statusType = MessageType.Error;
            return;
        }

        List<Body> eligibleBodies = new List<Body>();
        foreach (Body body in gameData.bodies)
        {
            if (body != null && body.isMale == isMale)
            {
                eligibleBodies.Add(body);
            }
        }

        if (eligibleBodies.Count == 0)
        {
            statusMessage = "No " + (isMale ? "male" : "female") + " villager bodies are configured.";
            statusType = MessageType.Error;
            return;
        }

        Body selectedBody = eligibleBodies[UnityEngine.Random.Range(0, eligibleBodies.Count)];
        CharacterSettings characterSettings = gameData.characterSettings;
        string skinColor = SelectRandomColorCode(characterSettings.skinColorCodes);
        string hairColor = SelectRandomColorCode(characterSettings.hairColorCodes);
        string clothingTopColor = SelectRandomColorCode(characterSettings.clothingTopColorCodes);
        string clothingBottomColor = SelectRandomColorCode(characterSettings.clothingBottomColorCodes);
        string leggingColor = SelectRandomColorCode(characterSettings.leggingColorCodes);
        string bootColor = SelectRandomColorCode(characterSettings.bootColorCodes);

        Sprite face = SelectRandomSprite(selectedBody.faceSprite);
        Sprite ear = SelectRandomSprite(selectedBody.earSprite);
        Sprite hair = SelectRandomSprite(selectedBody.hairSprite);
        Sprite clothingTop = SelectRandomSprite(selectedBody.clothingTopSprite);
        Sprite clothingBottom = SelectRandomSprite(selectedBody.clothingBottomSprite);
        Sprite legging = SelectRandomSprite(selectedBody.leggingSprite);
        Sprite boot = SelectRandomSprite(selectedBody.bootSprite);
        Sprite leftSleeve;
        Sprite rightSleeve;
        if (clothingTop == null
            || clothingTop.name.StartsWith("none", StringComparison.Ordinal))
        {
            leftSleeve = FindNoneSleeveSprite(selectedBody.leftSleeveSprite);
            rightSleeve = FindNoneSleeveSprite(selectedBody.rightSleeveSprite);
        }
        else
        {
            leftSleeve = SelectRandomSprite(selectedBody.leftSleeveSprite);
            rightSleeve = SelectMatchingRightSleeveSprite(
                leftSleeve,
                selectedBody.rightSleeveSprite);
        }

        List<KeyValuePair<ItemDefinition, Sprite>> eligibleItems =
            new List<KeyValuePair<ItemDefinition, Sprite>>();
        foreach (ItemDefinition item in gameData.itemDefinitions)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.heldSpriteKey))
            {
                continue;
            }

            string heldSpritePath = "BodyParts/handHelds/"
                + (isMale ? "m_" : "f_")
                + item.heldSpriteKey.Trim();
            Sprite[] candidateSprites = Resources.LoadAll<Sprite>(heldSpritePath);
            if (candidateSprites != null
                && candidateSprites.Length == 1
                && candidateSprites[0] != null)
            {
                eligibleItems.Add(
                    new KeyValuePair<ItemDefinition, Sprite>(item, candidateSprites[0]));
            }
        }

        if (eligibleItems.Count == 0)
        {
            statusMessage = "No handheld items are configured for villagers.";
            statusType = MessageType.Error;
            return;
        }

        KeyValuePair<ItemDefinition, Sprite> selectedItemEntry = eligibleItems[
            UnityEngine.Random.Range(0, eligibleItems.Count)];
        ItemDefinition selectedItem = selectedItemEntry.Key;
        Sprite heldItemSprite = selectedItemEntry.Value;

        string[] partNames =
        {
            "torso",
            "leftArm",
            "rightArm",
            "leftLeg",
            "rightLeg",
            "face",
            "ear",
            "hair",
            "clothingTop",
            "clothingBottom",
            "leftLegging",
            "rightLegging",
            "leftBoot",
            "rightBoot",
            "leftSleeve",
            "rightSleeve",
            "rightHandHeld"
        };
        Dictionary<string, SpriteRenderer> partRenderers =
            new Dictionary<string, SpriteRenderer>(StringComparer.Ordinal);
        foreach (string partName in partNames)
        {
            Transform part = FindChild(generator.previewRoot, partName);
            SpriteRenderer renderer = part != null
                ? part.GetComponent<SpriteRenderer>()
                : null;
            if (renderer == null)
            {
                statusMessage = "The Mover prefab is missing the '" + partName
                    + "' SpriteRenderer required for villager generation.";
                statusType = MessageType.Error;
                return;
            }

            partRenderers.Add(partName, renderer);
        }

        ScaleModifierRange scaleRange = isMale
            ? gameData.villagerSettings.villagerScaleSettings.male
            : gameData.villagerSettings.villagerScaleSettings.female;
        if (scaleRange == null)
        {
            statusMessage = "The villager scale range is missing for "
                + (isMale ? "male" : "female") + " villagers.";
            statusType = MessageType.Error;
            return;
        }

        if (!TryGenerateVillagerName(isMale, out string generatedName))
        {
            statusMessage = "Could not generate a name for the "
                + (isMale ? "male" : "female") + " villager.";
            statusType = MessageType.Error;
            return;
        }

        if (!TryCapturePreviewBasePose(
                generator.previewRoot,
                selectedBody,
                out AnimationFramePreviewBasePartState[] previewBaseParts,
                out string basePoseError))
        {
            statusMessage = basePoseError;
            statusType = MessageType.Error;
            return;
        }

        Vector2 scaleMultiplier = new Vector2(
            UnityEngine.Random.Range(scaleRange.minimum.x, scaleRange.maximum.x),
            UnityEngine.Random.Range(scaleRange.minimum.y, scaleRange.maximum.y));
        Vector3 prefabScale = generator.moverPrefab.transform.localScale;
        Transform previewRoot = generator.previewRoot;
        Transform rightLegTransform = partRenderers["rightLeg"].transform;
        Dictionary<string, AnimationFramePreviewBasePartState> existingBaseParts =
            GetPreviewBasePartLookup(generator);
        Transform rightLegSourceTransform =
            PrefabUtility.GetCorrespondingObjectFromSource(rightLegTransform) as Transform;
        if (rightLegSourceTransform == null)
        {
            statusMessage = "Could not locate the right-leg source in the Mover prefab.";
            statusType = MessageType.Error;
            return;
        }

        Vector3 previousRightLegBase = existingBaseParts.TryGetValue(
            "rightLeg",
            out AnimationFramePreviewBasePartState previousRightLegBasePart)
                ? previousRightLegBasePart.localPosition
                : rightLegSourceTransform.localPosition;
        Vector3 rightLegPoseOffset = rightLegTransform.localPosition - previousRightLegBase;
        AnimationFramePreviewBasePartState newRightLegBase = null;
        foreach (AnimationFramePreviewBasePartState part in previewBaseParts)
        {
            if (part.name == "rightLeg")
            {
                newRightLegBase = part;
                break;
            }
        }

        if (newRightLegBase == null)
        {
            statusMessage = "Could not establish the right-leg base pose for the villager preview.";
            statusType = MessageType.Error;
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate random villager appearance");
        Undo.RecordObject(generator, "Generate random villager appearance");
        Undo.RecordObject(previewRoot.gameObject, "Generate random villager appearance");
        Undo.RecordObject(previewRoot, "Generate random villager appearance");
        Undo.RecordObject(rightLegTransform, "Set villager right leg offset");
        foreach (SpriteRenderer renderer in partRenderers.Values)
        {
            Undo.RecordObject(renderer, "Generate random villager appearance");
        }

        SetPartAppearance(partRenderers["torso"], selectedBody.torsoSprite, skinColor);
        SetPartAppearance(partRenderers["leftArm"], selectedBody.leftArmSprite, skinColor);
        SetPartAppearance(partRenderers["rightArm"], selectedBody.rightArmSprite, skinColor);
        SetPartAppearance(partRenderers["leftLeg"], selectedBody.legSprite, skinColor);
        SetPartAppearance(partRenderers["rightLeg"], selectedBody.legSprite, skinColor);
        SetPartAppearance(partRenderers["face"], face, skinColor);
        SetPartAppearance(partRenderers["ear"], ear, skinColor);
        SetPartAppearance(partRenderers["hair"], hair, hairColor);
        SetPartAppearance(partRenderers["clothingTop"], clothingTop, clothingTopColor);
        SetPartAppearance(partRenderers["clothingBottom"], clothingBottom, clothingBottomColor);
        SetPartAppearance(partRenderers["leftLegging"], legging, leggingColor);
        SetPartAppearance(partRenderers["rightLegging"], legging, leggingColor);
        SetPartAppearance(partRenderers["leftBoot"], boot, bootColor);
        SetPartAppearance(partRenderers["rightBoot"], boot, bootColor);
        SetPartAppearance(partRenderers["leftSleeve"], leftSleeve, clothingTopColor);
        SetPartAppearance(partRenderers["rightSleeve"], rightSleeve, clothingTopColor);
        partRenderers["rightHandHeld"].sprite = heldItemSprite;
        partRenderers["rightHandHeld"].enabled = true;

        rightLegTransform.localPosition = newRightLegBase.localPosition + rightLegPoseOffset;
        previewRoot.localScale = new Vector3(
            prefabScale.x * scaleMultiplier.x,
            prefabScale.y * scaleMultiplier.y,
            prefabScale.z);
        generator.previewRoot.gameObject.name = generatedName;
        generator.previewBaseParts = previewBaseParts;
        generator.lastGeneratedJson = string.Empty;
        generator.previousFrameParts = new AnimationFramePartPoseState[0];
        generator.animatedPartNames = new string[0];

        foreach (SpriteRenderer renderer in partRenderers.Values)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorUtility.SetDirty(renderer);
        }

        PrefabUtility.RecordPrefabInstancePropertyModifications(rightLegTransform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(previewRoot);
        PrefabUtility.RecordPrefabInstancePropertyModifications(previewRoot.gameObject);
        EditorUtility.SetDirty(generator);
        EditorSceneManager.MarkSceneDirty(generator.gameObject.scene);
        Undo.CollapseUndoOperations(undoGroup);
        serializedObject.Update();

        statusMessage = "Generated " + generatedName
            + " carrying " + selectedItem.type + " in the animation preview.";
        statusType = MessageType.Info;
    }

    private static bool TryGenerateVillagerName(bool isMale, out string generatedName)
    {
        generatedName = null;
        GameObject temporaryObject = new GameObject("Temporary Villager Name Generator")
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        try
        {
            VillagerNameGenerator nameGenerator =
                temporaryObject.AddComponent<VillagerNameGenerator>();
            Person person = new Person { isMale = isMale };
            if (!nameGenerator.TryGenerateName(person))
            {
                return false;
            }

            generatedName = person.name;
            return true;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(temporaryObject);
        }
    }

    private static void SetPartAppearance(
        SpriteRenderer renderer,
        Sprite sprite,
        string colorCode)
    {
        renderer.sprite = sprite;
        if (!string.IsNullOrEmpty(colorCode))
        {
            if (ColorUtility.TryParseHtmlString(colorCode, out Color color))
            {
                renderer.color = color;
            }
            else
            {
                Debug.LogError("Invalid villager preview color code '" + colorCode + "'.", renderer);
            }
        }
    }

    private static string SelectRandomColorCode(string[] colorCodes)
    {
        return colorCodes == null || colorCodes.Length == 0
            ? null
            : colorCodes[UnityEngine.Random.Range(0, colorCodes.Length)];
    }

    private static Sprite SelectRandomSprite(Sprite[] sprites)
    {
        return sprites == null || sprites.Length == 0
            ? null
            : sprites[UnityEngine.Random.Range(0, sprites.Length)];
    }

    private static Sprite FindNoneSleeveSprite(Sprite[] sprites)
    {
        if (sprites != null)
        {
            foreach (Sprite sprite in sprites)
            {
                if (sprite != null && sprite.name.StartsWith("none", StringComparison.Ordinal))
                {
                    return sprite;
                }
            }
        }

        return null;
    }

    private static Sprite SelectMatchingRightSleeveSprite(
        Sprite leftSleeveSprite,
        Sprite[] rightSleeveSprites)
    {
        if (leftSleeveSprite == null)
        {
            return null;
        }

        string expectedName = leftSleeveSprite.name.StartsWith("none", StringComparison.Ordinal)
            ? "none"
            : leftSleeveSprite.name.Replace("leftSleeve", "rightSleeve");
        if (rightSleeveSprites != null)
        {
            foreach (Sprite sprite in rightSleeveSprites)
            {
                if (sprite != null && sprite.name == expectedName)
                {
                    return sprite;
                }
            }
        }

        return null;
    }

    private static Transform FindChild(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName)
            {
                return child;
            }

            Transform result = FindChild(child, childName);
            if (result != null)
            {
                return result;
            }
        }

        return null;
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
        statusMessage = "Sequence state cleared and preview body parts reset to their base pose.";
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
        Dictionary<string, AnimationFramePreviewBasePartState> previewBaseParts =
            GetPreviewBasePartLookup(generator);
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
            bool hasPreviewBasePart = previewBaseParts.TryGetValue(
                sourceTransform.name,
                out AnimationFramePreviewBasePartState previewBasePart);
            Undo.RecordObject(renderer.transform, "Reset animation preview body pose");
            Undo.RecordObject(renderer, "Reset animation preview body pose");
            renderer.transform.localPosition = hasPreviewBasePart
                ? previewBasePart.localPosition
                : sourceTransform.localPosition;
            renderer.transform.localRotation = hasPreviewBasePart
                ? previewBasePart.localRotation
                : sourceTransform.localRotation;
            renderer.transform.localScale = hasPreviewBasePart
                ? previewBasePart.localScale
                : sourceTransform.localScale;
            renderer.flipX = hasPreviewBasePart ? previewBasePart.flipX : sourceRenderer.flipX;
            renderer.flipY = hasPreviewBasePart ? previewBasePart.flipY : sourceRenderer.flipY;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        return true;
    }

    private static bool TryCapturePreviewBasePose(
        Transform previewRoot,
        Body body,
        out AnimationFramePreviewBasePartState[] previewBaseParts,
        out string error)
    {
        previewBaseParts = null;
        error = null;
        if (previewRoot == null || body == null)
        {
            error = "Cannot establish the villager preview base pose without a body.";
            return false;
        }

        SpriteRenderer[] renderers = previewRoot.GetComponentsInChildren<SpriteRenderer>(true);
        List<AnimationFramePreviewBasePartState> parts =
            new List<AnimationFramePreviewBasePartState>();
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
            SpriteRenderer sourceRenderer = sourceTransform != null
                ? sourceTransform.GetComponent<SpriteRenderer>()
                : null;
            Transform sourceParent =
                PrefabUtility.GetCorrespondingObjectFromSource(renderer.transform.parent) as Transform;
            if (sourceTransform == null
                || sourceRenderer == null
                || sourceParent != sourceTransform.parent)
            {
                error = "Cannot establish the base pose for body part '"
                    + renderer.gameObject.name + "' from the Mover prefab.";
                return false;
            }

            Vector3 localPosition = sourceTransform.localPosition;
            if (sourceTransform.name == "rightLeg")
            {
                localPosition = new Vector3(body.rightLegXOffset, body.rightLegYOffset, 0f);
            }

            parts.Add(new AnimationFramePreviewBasePartState
            {
                name = sourceTransform.name,
                localPosition = localPosition,
                localRotation = sourceTransform.localRotation,
                localScale = sourceTransform.localScale,
                flipX = sourceRenderer.flipX,
                flipY = sourceRenderer.flipY
            });
        }

        previewBaseParts = parts.ToArray();
        return true;
    }

    private static Dictionary<string, AnimationFramePreviewBasePartState>
        GetPreviewBasePartLookup(AnimationFrameGenerator generator)
    {
        Dictionary<string, AnimationFramePreviewBasePartState> previewBaseParts =
            new Dictionary<string, AnimationFramePreviewBasePartState>(StringComparer.Ordinal);
        if (generator == null || generator.previewBaseParts == null)
        {
            return previewBaseParts;
        }

        foreach (AnimationFramePreviewBasePartState part in generator.previewBaseParts)
        {
            if (part != null && !string.IsNullOrEmpty(part.name))
            {
                previewBaseParts[part.name] = part;
            }
        }

        return previewBaseParts;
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
        Dictionary<string, AnimationFramePreviewBasePartState> previewBaseParts =
            GetPreviewBasePartLookup(generator);
        Dictionary<string, bool[]> baseFlips =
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

            bool hasPreviewBasePart = previewBaseParts.TryGetValue(
                sourceTransform.name,
                out AnimationFramePreviewBasePartState previewBasePart);
            Vector3 baseLocalPosition = hasPreviewBasePart
                ? previewBasePart.localPosition
                : sourceTransform.localPosition;
            Quaternion baseLocalRotation = hasPreviewBasePart
                ? previewBasePart.localRotation
                : sourceTransform.localRotation;
            Vector3 baseLocalScale = hasPreviewBasePart
                ? previewBasePart.localScale
                : sourceTransform.localScale;
            bool baseFlipX = hasPreviewBasePart ? previewBasePart.flipX : sourceRenderer.flipX;
            bool baseFlipY = hasPreviewBasePart ? previewBasePart.flipY : sourceRenderer.flipY;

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

            Vector3 positionOffset = renderer.transform.localPosition - baseLocalPosition;
            Quaternion rotationOffset =
                Quaternion.Inverse(baseLocalRotation) * renderer.transform.localRotation;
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

            if ((renderer.transform.localScale - baseLocalScale).sqrMagnitude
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
            baseFlips.Add(sourceTransform.name, new[] { baseFlipX, baseFlipY });
        }

        HashSet<string> trackedPartNames = new HashSet<string>(
            generator.animatedPartNames ?? new string[0],
            StringComparer.Ordinal);
        foreach (AnimationFramePartPoseState part in orderedCurrentFrameParts)
        {
            bool positionChanged = part.positionOffset.sqrMagnitude
                > PositionTolerance * PositionTolerance;
            bool rotationChanged = Mathf.Abs(part.rotationOffset) > RotationTolerance;
            bool flipXChanged = part.flipX != baseFlips[part.name][0];
            bool flipYChanged = part.flipY != baseFlips[part.name][1];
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
            bool[] originalFlips = baseFlips[part.name];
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
