using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class GameData
{
    private const string BodyDataResourcePath = "Data/Bodies";
    private const string CharacterSettingsDataResourcePath = "Data/CharacterSettings";
    private const string GameSettingsResourcePath = "Data/GameSettings";
    private const string SkillDefinitionsResourcePath = "Data/Skills";
    private const string MonsterDataResourcePath = "Data/Monsters";
    private const string ResourceDefinitionsResourcePath = "Data/ResourceDefinitions";
    private const string ItemDefinitionsResourcePath = "Data/ItemDefinitions";
    private const string ResourceObjectDataResourcePath = "Data/ResourceObjects";
    private const string EnvironmentObjectDataResourcePath = "Data/EnvironmentObjects";
    private const string OutcropDataResourcePath = "Data/Outcrops";
    private const string NamingPartsResourcePath = "Data/NamingParts";
    private const string HouseDefinitionsResourcePath = "Data/HouseDefinitions";
    private const string JobDefinitionsResourcePath = "Data/JobDefinitions";
    private const string RenovationDefinitionsResourcePath = "Data/RenovationDefinitions";
    private const string VillagerPersonalityValuesResourcePath = "Data/VillagerPersonalityValues";
    private const string ResourceObjectSpriteResourcePath = "ResourceParts";
    private const string EnvironmentObjectSpriteResourcePath = "Environment";

    private static GameData instance;

    public static GameData Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Load();
            }

            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance()
    {
        instance = null;
    }

    public Body[] bodies;
    public CharacterSettings characterSettings;
    public UISettings uiSettings;
    public CalendarSettings calendarSettings;
    public MapSettings mapSettings;
    public PlayerSettings playerSettings;
    public HouseSettings houseSettings;
    public CommunityStorageSettings communityStorageSettings;
    public DroppedLootSettings droppedLootSettings;
    public VillagerSettings villagerSettings;
    public ResourceSettings resourceSettings;
    public CombatSettings combatSettings;
    public SmiteSettings smiteSettings;
    public HaulerSettings haulerSettings;
    public StoneCraftingByproductSettings stoneCraftingByproductSettings;
    public MonsterSpawnSettings monsterSpawnSettings;
    public MonsterDefinition[] monsterDefinitions;
    public MonsterAttackDefinition[] monsterAttackDefinitions;
    public ResourceDefinition[] resourceDefinitions;
    public ItemDefinition[] itemDefinitions;
    public ResourceObjectDefinition[] resourceObjectDefinitions;
    public EnvironmentObjectDefinition[] environmentObjectDefinitions;
    public OutcropDefinition[] outcropDefinitions;
    public NamePart[] nameParts;
    public NameReplacement[] nameReplacements;
    public VillagerPersonalityValue[] villagerPersonalityValues;
    public JobDefinition[] jobDefinitions;
    public SkillDefinition[] skillDefinitions;
    public ResourceCost[] annexRenovationCosts;
    public HouseDefinition[] houseDefinitions;
    public Sprite[] houseBuildStageOneSprites;
    public Sprite[] houseBuildStageTwoSprites;
    public Color[] houseBuildStageOneColors;
    public Color[] houseBuildStageTwoColors;

    public bool TryGetResourceDefinition(ResourceType resourceType, out ResourceDefinition definition)
    {
        if (resourceDefinitions != null)
        {
            foreach (ResourceDefinition candidate in resourceDefinitions)
            {
                if (candidate != null && candidate.type == resourceType)
                {
                    definition = candidate;
                    return true;
                }
            }
        }

        definition = null;
        return false;
    }

    public bool TryGetOutcropDefinition(string id, out OutcropDefinition definition)
    {
        if (outcropDefinitions != null)
        {
            foreach (OutcropDefinition candidate in outcropDefinitions)
            {
                if (candidate != null
                    && string.Equals(candidate.id, id, StringComparison.OrdinalIgnoreCase))
                {
                    definition = candidate;
                    return true;
                }
            }
        }

        definition = null;
        return false;
    }

    public bool IsCommunityStorageResource(ResourceType resourceType)
    {
        return TryGetResourceDefinition(resourceType, out ResourceDefinition definition)
            && definition.isCommunityStorageResource;
    }

    public bool TryGetItemDefinition(VillagerItemType itemType, out ItemDefinition definition)
    {
        if (itemDefinitions != null)
        {
            foreach (ItemDefinition candidate in itemDefinitions)
            {
                if (candidate != null && candidate.type == itemType)
                {
                    definition = candidate;
                    return true;
                }
            }
        }

        definition = null;
        return false;
    }

    public bool TryGetItemHarvestResourceType(VillagerItemType itemType, out ResourceType resourceType)
    {
        resourceType = default(ResourceType);
        if (!TryGetItemDefinition(itemType, out ItemDefinition definition))
        {
            return false;
        }

        if (!definition.hasHarvestResourceType)
        {
            return false;
        }

        resourceType = definition.harvestResourceType;
        return true;
    }

    public bool TryGetHeldItemSprite(VillagerItemType itemType, bool isMale, out Sprite sprite)
    {
        sprite = null;
        if (!TryGetItemDefinition(itemType, out ItemDefinition definition)
            || string.IsNullOrWhiteSpace(definition.heldSpriteKey))
        {
            return false;
        }

        string resourcePath = "BodyParts/handHelds/"
            + (isMale ? "m_" : "f_")
            + definition.heldSpriteKey.Trim();
        Sprite[] sprites = Resources.LoadAll<Sprite>(resourcePath);
        if (sprites == null || sprites.Length != 1 || sprites[0] == null)
        {
            Debug.LogError(
                "Expected exactly one held-item sprite for " + itemType + " at Resources/"
                + resourcePath + ".png, but found "
                + (sprites != null ? sprites.Length : 0) + ".");
            return false;
        }

        sprite = sprites[0];
        return true;
    }

    public bool TryGetJobDefinition(JobType jobType, out JobDefinition definition)
    {
        if (jobDefinitions != null)
        {
            foreach (JobDefinition candidate in jobDefinitions)
            {
                if (candidate != null && candidate.jobType == jobType)
                {
                    definition = candidate;
                    return true;
                }
            }
        }

        definition = null;
        return false;
    }

    public bool TryGetSkillDefinition(string skillId, out SkillDefinition definition)
    {
        if (skillDefinitions != null)
        {
            foreach (SkillDefinition candidate in skillDefinitions)
            {
                if (candidate != null
                    && string.Equals(candidate.id, skillId, StringComparison.OrdinalIgnoreCase))
                {
                    definition = candidate;
                    return true;
                }
            }
        }

        definition = null;
        return false;
    }

    public bool TryGetProductionRecipe(
        JobType jobType,
        VillagerItemType itemType,
        out ProductionRecipeDefinition recipe)
    {
        recipe = null;
        if (!TryGetJobDefinition(jobType, out JobDefinition definition)
            || definition.workType != JobWorkType.Production
            || definition.productionRecipes == null)
        {
            return false;
        }

        foreach (ProductionRecipeDefinition candidate in definition.productionRecipes)
        {
            if (candidate != null && candidate.itemType == itemType)
            {
                recipe = candidate;
                return true;
            }
        }

        return false;
    }

    public bool CanAssignJob(JobType jobType, out JobDefinition definition)
    {
        if (!TryGetJobDefinition(jobType, out definition))
        {
            return false;
        }

        return !definition.needsAnnex
            || (annexRenovationCosts != null
                && annexRenovationCosts.Length > 0
                && houseDefinitions != null
                && houseDefinitions.Length > 0);
    }

    private static OutcropDefinition[] LoadOutcropDefinitions(
        ResourceObjectDefinition[] resourceObjectDefinitions)
    {
        TextAsset dataJson = Resources.Load<TextAsset>(OutcropDataResourcePath);
        if (dataJson == null)
        {
            Debug.LogError(
                "Could not load outcrop data at Resources/" + OutcropDataResourcePath + ".json.");
            return new OutcropDefinition[0];
        }

        try
        {
            OutcropDataCollection collection =
                JsonUtility.FromJson<OutcropDataCollection>(dataJson.text);
            if (collection == null || collection.outcrops == null)
            {
                Debug.LogError("Outcrop data must define an outcrops array.");
                return new OutcropDefinition[0];
            }

            OutcropDefinition[] definitions =
                new OutcropDefinition[collection.outcrops.Length];
            for (int index = 0; index < collection.outcrops.Length; index++)
            {
                OutcropDefinitionRecord record = collection.outcrops[index];
                if (record == null
                    || string.IsNullOrWhiteSpace(record.id)
                    || string.IsNullOrWhiteSpace(record.prefabResourcePath)
                    || record.prefabResourcePath.Contains("..")
                    || record.spawnSettings == null
                    || !IsValidOutcropSpawnSettings(record.spawnSettings)
                    || record.resourceObjects == null
                    || record.resourceObjects.Length == 0)
                {
                    Debug.LogError("Outcrop data contains an invalid definition at index " + index + ".");
                    return new OutcropDefinition[0];
                }

                for (int previousIndex = 0; previousIndex < index; previousIndex++)
                {
                    if (string.Equals(
                            collection.outcrops[previousIndex].id,
                            record.id,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogError("Outcrop IDs must be unique.");
                        return new OutcropDefinition[0];
                    }
                }

                GameObject prefab = Resources.Load<GameObject>(record.prefabResourcePath);
                if (prefab == null
                    || prefab.GetComponent<OutcropInstance>() == null
                    || prefab.GetComponent<UnityEngine.Rendering.SortingGroup>() != null)
                {
                    Debug.LogError(
                        "Outcrop '" + record.id + "' references a missing prefab or one without "
                        + "a valid OutcropInstance root at Resources/"
                        + record.prefabResourcePath + ".");
                    return new OutcropDefinition[0];
                }

                ResourceObject[] prefabResources =
                    prefab.GetComponentsInChildren<ResourceObject>(true);
                if (prefabResources.Length != record.resourceObjects.Length)
                {
                    Debug.LogError(
                        "Outcrop '" + record.id
                        + "' must define every ResourceObject in its prefab exactly once.");
                    return new OutcropDefinition[0];
                }

                OutcropResourceObjectDefinition[] resourceObjects =
                    new OutcropResourceObjectDefinition[record.resourceObjects.Length];
                HashSet<string> hierarchyPaths =
                    new HashSet<string>(StringComparer.Ordinal);
                HashSet<ResourceObject> configuredObjects = new HashSet<ResourceObject>();
                for (int resourceIndex = 0;
                    resourceIndex < record.resourceObjects.Length;
                    resourceIndex++)
                {
                    OutcropResourceObjectRecord resourceRecord =
                        record.resourceObjects[resourceIndex];
                    if (resourceRecord == null
                        || string.IsNullOrWhiteSpace(resourceRecord.hierarchyPath)
                        || !hierarchyPaths.Add(resourceRecord.hierarchyPath)
                        || string.IsNullOrWhiteSpace(resourceRecord.resourceObjectDefinitionId))
                    {
                        Debug.LogError(
                            "Outcrop '" + record.id + "' contains an invalid or duplicate child path.");
                        return new OutcropDefinition[0];
                    }

                    Transform child = prefab.transform.Find(resourceRecord.hierarchyPath);
                    ResourceObject resourceObject =
                        child != null ? child.GetComponent<ResourceObject>() : null;
                    ResourceObjectDefinition resourceDefinition =
                        FindResourceObjectDefinition(
                            resourceObjectDefinitions,
                            resourceRecord.resourceObjectDefinitionId);
                    if (resourceObject == null
                        || resourceObject.GetComponentInChildren<
                            UnityEngine.Rendering.SortingGroup>(true) == null
                        || resourceDefinition == null
                        || !configuredObjects.Add(resourceObject))
                    {
                        Debug.LogError(
                            "Outcrop '" + record.id + "' could not resolve child '"
                            + resourceRecord.hierarchyPath + "' or resource definition '"
                            + resourceRecord.resourceObjectDefinitionId + "'.");
                        return new OutcropDefinition[0];
                    }

                    Sprite visualSprite = null;
                    if (!string.IsNullOrWhiteSpace(resourceRecord.visualSpriteName))
                    {
                        visualSprite = LoadResourceObjectSprite(resourceRecord.visualSpriteName);
                        if (visualSprite == null)
                        {
                            Debug.LogError(
                                "Outcrop '" + record.id + "' references missing sprite '"
                                + resourceRecord.visualSpriteName + "'.");
                            return new OutcropDefinition[0];
                        }
                    }

                    resourceObjects[resourceIndex] = new OutcropResourceObjectDefinition
                    {
                        hierarchyPath = resourceRecord.hierarchyPath,
                        resourceObjectDefinition = resourceDefinition,
                        visualSprite = visualSprite
                    };
                }

                definitions[index] = new OutcropDefinition
                {
                    id = record.id,
                    prefab = prefab,
                    spawnSettings = record.spawnSettings,
                    resourceObjects = resourceObjects
                };
            }

            return definitions;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse outcrop data at Resources/" + OutcropDataResourcePath
                + ".json: " + exception.Message);
            return new OutcropDefinition[0];
        }
    }

    private static ResourceObjectDefinition FindResourceObjectDefinition(
        ResourceObjectDefinition[] definitions,
        string id)
    {
        if (definitions != null)
        {
            foreach (ResourceObjectDefinition definition in definitions)
            {
                if (definition != null
                    && string.Equals(definition.id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return definition;
                }
            }
        }

        return null;
    }

    private static bool IsValidOutcropSpawnSettings(OutcropSpawnSettings settings)
    {
        return settings.count >= 0
            && IsFiniteNonNegative(settings.edgePadding)
            && IsFiniteNonNegative(settings.minimumSpacing)
            && settings.placementAttemptsPerOutcrop > 0
            && IsFinitePositive(settings.baseResourceScale.x)
            && IsFinitePositive(settings.baseResourceScale.y)
            && IsFinitePositive(settings.scaleRange.x)
            && IsFinitePositive(settings.scaleRange.y)
            && settings.scaleRange.y >= settings.scaleRange.x;
    }

    private static GameData Load()
    {
        GameSettingsCollection gameSettings = LoadGameSettings();
        MonsterDataCollection monsterData = LoadMonsterData();
        ResourceObjectData resourceObjectData = LoadResourceObjectData();
        EnvironmentObjectData environmentObjectData = LoadEnvironmentObjectData();
        OutcropDefinition[] outcropDefinitions =
            LoadOutcropDefinitions(resourceObjectData.resourceObjects);
        NamePart[] nameParts = LoadNameParts(out NameReplacement[] nameReplacements);
        HouseDefinitionCollection houseDefinitionCollection = LoadHouseDefinitionCollection();
        return new GameData
        {
            bodies = LoadBodies(),
            characterSettings = LoadCharacterSettings(),
            uiSettings = gameSettings.uiSettings,
            calendarSettings = gameSettings.calendarSettings,
            mapSettings = gameSettings.mapSettings,
            playerSettings = gameSettings.playerSettings,
            houseSettings = gameSettings.houseSettings,
            communityStorageSettings = gameSettings.communityStorageSettings,
            droppedLootSettings = gameSettings.droppedLootSettings,
            villagerSettings = gameSettings.villagerSettings,
            resourceSettings = gameSettings.resourceSettings,
            combatSettings = gameSettings.combatSettings,
            smiteSettings = gameSettings.smiteSettings,
            haulerSettings = gameSettings.haulerSettings,
            stoneCraftingByproductSettings = gameSettings.stoneCraftingByproductSettings,
            monsterSpawnSettings = monsterData.spawnSettings,
            monsterDefinitions = monsterData.monsters,
            monsterAttackDefinitions = monsterData.attacks,
            resourceDefinitions = LoadResourceDefinitions(),
            itemDefinitions = LoadItemDefinitions(),
            resourceObjectDefinitions = resourceObjectData.resourceObjects,
            environmentObjectDefinitions = environmentObjectData.environmentObjects,
            outcropDefinitions = outcropDefinitions,
            nameParts = nameParts,
            nameReplacements = nameReplacements,
            villagerPersonalityValues = LoadVillagerPersonalityValues(),
            jobDefinitions = LoadJobDefinitions(),
            skillDefinitions = LoadSkillDefinitions(),
            annexRenovationCosts = LoadAnnexRenovationCosts(),
            houseDefinitions = LoadHouseDefinitions(houseDefinitionCollection),
            houseBuildStageOneSprites = LoadHouseBuildStageSprites(
                houseDefinitionCollection.buildStage1SpriteSheet),
            houseBuildStageTwoSprites = LoadHouseBuildStageSprites(
                houseDefinitionCollection.buildStage2SpriteSheet),
            houseBuildStageOneColors = LoadHouseColors(
                houseDefinitionCollection.buildStage1ColorCodes,
                "construction",
                "buildStage1ColorCodes"),
            houseBuildStageTwoColors = LoadHouseColors(
                houseDefinitionCollection.buildStage2ColorCodes,
                "construction",
                "buildStage2ColorCodes")
        };
    }

    private static SkillDefinition[] LoadSkillDefinitions()
    {
        TextAsset definitionsJson = Resources.Load<TextAsset>(SkillDefinitionsResourcePath);
        if (definitionsJson == null)
        {
            Debug.LogError(
                "Could not load skill definitions at Resources/"
                + SkillDefinitionsResourcePath + ".json.");
            return new SkillDefinition[0];
        }

        try
        {
            SkillDefinitionCollection collection =
                JsonUtility.FromJson<SkillDefinitionCollection>(definitionsJson.text);
            if (collection == null || collection.skills == null || collection.skills.Length == 0)
            {
                Debug.LogError(
                    "Skill definitions at Resources/" + SkillDefinitionsResourcePath
                    + ".json must contain at least one skill.");
                return new SkillDefinition[0];
            }

            SkillDefinition[] definitions = new SkillDefinition[collection.skills.Length];
            HashSet<string> skillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < collection.skills.Length; index++)
            {
                SkillDefinition skill = collection.skills[index];
                if (skill == null
                    || string.IsNullOrWhiteSpace(skill.id)
                    || string.IsNullOrWhiteSpace(skill.name)
                    || string.IsNullOrWhiteSpace(skill.description)
                    || string.IsNullOrWhiteSpace(skill.actionId)
                    || skill.iconIndex < 0
                    || !skillIds.Add(skill.id.Trim()))
                {
                    Debug.LogError(
                        "Skill definitions contain an invalid or duplicate skill at index "
                        + index + ".");
                    return new SkillDefinition[0];
                }

                skill.id = skill.id.Trim();
                skill.name = skill.name.Trim();
                skill.description = skill.description.Trim();
                skill.actionId = skill.actionId.Trim();
                definitions[index] = skill;
            }

            return definitions;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse skill definitions at Resources/"
                + SkillDefinitionsResourcePath + ".json: " + exception.Message);
            return new SkillDefinition[0];
        }
    }

    private static JobDefinition[] LoadJobDefinitions()
    {
        TextAsset definitionsJson = Resources.Load<TextAsset>(JobDefinitionsResourcePath);
        if (definitionsJson == null)
        {
            Debug.LogError(
                "Could not load job definitions at Resources/" + JobDefinitionsResourcePath + ".json.");
            return new JobDefinition[0];
        }

        try
        {
            JobDefinitionJsonCollection collection =
                JsonUtility.FromJson<JobDefinitionJsonCollection>(definitionsJson.text);
            if (collection == null || collection.jobs == null || collection.jobs.Length == 0)
            {
                Debug.LogError(
                    "Job definitions at Resources/" + JobDefinitionsResourcePath
                    + ".json must contain at least one job.");
                return new JobDefinition[0];
            }

            JobDefinition[] definitions = new JobDefinition[collection.jobs.Length];
            bool[] foundJobTypes = new bool[Enum.GetValues(typeof(JobType)).Length];
            for (int index = 0; index < collection.jobs.Length; index++)
            {
                JobDefinitionJson record = collection.jobs[index];
                if (record == null
                    || !TryParseEnumName(record.jobType, out JobType jobType)
                    || jobType == JobType.None
                    || !TryParseEnumName(record.workType, out JobWorkType workType))
                {
                    Debug.LogError("Job definitions contain an invalid job or work type at index " + index + ".");
                    return new JobDefinition[0];
                }

                int jobIndex = Convert.ToInt32(jobType);
                if (jobIndex < 0 || jobIndex >= foundJobTypes.Length || foundJobTypes[jobIndex])
                {
                    Debug.LogError("Job definitions must define each JobType at most once.");
                    return new JobDefinition[0];
                }

                foundJobTypes[jobIndex] = true;
                JobDefinition definition = new JobDefinition
                {
                    jobType = jobType,
                    workType = workType,
                    needsAnnex = record.needsAnnex
                };
                if ((jobType == JobType.Hauler && workType != JobWorkType.Hauling)
                    || (workType == JobWorkType.Hauling
                        && (jobType != JobType.Hauler || record.needsAnnex)))
                {
                    Debug.LogError(
                        "Hauler must use the Hauling work type and cannot require an annex.");
                    return new JobDefinition[0];
                }

                if ((jobType == JobType.Explorer) != (workType == JobWorkType.Exploration)
                    || (workType == JobWorkType.Exploration && record.needsAnnex))
                {
                    Debug.LogError(
                        "Explorer must use the Exploration work type and cannot require an annex.");
                    return new JobDefinition[0];
                }

                if (workType != JobWorkType.Combat
                    && record.combatTargetFilters != null
                    && record.combatTargetFilters.Length > 0)
                {
                    Debug.LogError(
                        "Job '" + jobType
                        + "' defines combat target filters but does not use the Combat work type.");
                    return new JobDefinition[0];
                }

                if (workType == JobWorkType.FieldGathering)
                {
                    if (record.harvestAmount <= 0
                        || !IsFinitePositive(record.gatheringDistance)
                        || !IsFiniteNonNegative(record.gatheringPauseDurationSeconds)
                        || !IsFinitePositive(record.resourceSearchRetrySeconds)
                        || !IsFinitePositive(record.handMotionDurationSeconds)
                        || !AreValidOptionalJobAnimationFrames(record.workAnimationFrames)
                        || record.resourceTypes == null)
                    {
                        Debug.LogError(
                            "Field-gathering job '" + jobType
                            + "' has invalid settings or work-animation frames.");
                        return new JobDefinition[0];
                    }

                    bool hasRequiredEquippedItem = !string.IsNullOrWhiteSpace(record.requiredEquippedItemType);
                    VillagerItemType? requiredEquippedItemType = null;
                    if (hasRequiredEquippedItem)
                    {
                        if (!TryParseEnumName(
                                record.requiredEquippedItemType,
                                out VillagerItemType parsedRequiredEquippedItemType))
                        {
                            Debug.LogError(
                                "Field-gathering job '" + jobType
                                + "' contains an invalid requiredEquippedItemType.");
                            return new JobDefinition[0];
                        }

                        requiredEquippedItemType = parsedRequiredEquippedItemType;
                    }

                    if (hasRequiredEquippedItem && record.resourceTypes.Length != 1)
                    {
                        Debug.LogError(
                            "Field-gathering job '" + jobType
                            + "' currently requires exactly one target resource when a requiredEquippedItemType is defined.");
                        return new JobDefinition[0];
                    }

                    ResourceType[] resourceTypes = new ResourceType[record.resourceTypes.Length];
                    bool[] foundResourceTypes = new bool[Enum.GetValues(typeof(ResourceType)).Length];
                    for (int resourceIndex = 0; resourceIndex < record.resourceTypes.Length; resourceIndex++)
                    {
                        if (!TryParseEnumName(record.resourceTypes[resourceIndex], out ResourceType resourceType))
                        {
                            Debug.LogError(
                                "Field-gathering job '" + jobType
                                + "' contains an invalid ResourceType at index " + resourceIndex + ".");
                            return new JobDefinition[0];
                        }

                        int resourceTypeIndex = Convert.ToInt32(resourceType);
                        if (resourceTypeIndex < 0
                            || resourceTypeIndex >= foundResourceTypes.Length
                            || foundResourceTypes[resourceTypeIndex])
                        {
                            Debug.LogError(
                                "Field-gathering job '" + jobType + "' contains duplicate resource types.");
                            return new JobDefinition[0];
                        }

                        foundResourceTypes[resourceTypeIndex] = true;
                        resourceTypes[resourceIndex] = resourceType;
                    }

                    if (!record.gatherAnyAvailableResource && resourceTypes.Length == 0)
                    {
                        Debug.LogError(
                            "Field-gathering job '" + jobType
                            + "' must define target resource types or enable gatherAnyAvailableResource.");
                        return new JobDefinition[0];
                    }

                    definition.gatherAnyAvailableResource = record.gatherAnyAvailableResource;
                    definition.resourceTypes = resourceTypes;
                    definition.requiresEquippedItem = hasRequiredEquippedItem;
                    definition.requiredEquippedItemType = requiredEquippedItemType;
                    definition.harvestAmount = record.harvestAmount;
                    definition.gatheringDistance = record.gatheringDistance;
                    definition.gatheringPauseDurationSeconds = record.gatheringPauseDurationSeconds;
                    definition.resourceSearchRetrySeconds = record.resourceSearchRetrySeconds;
                    definition.handMotionDurationSeconds = record.handMotionDurationSeconds;
                    definition.workAnimationFrames = record.workAnimationFrames;
                }
                else if (workType == JobWorkType.Production)
                {
                    if (record.productionRecipes == null
                        || record.productionRecipes.Length == 0
                        || !IsFinitePositive(record.handMotionDurationSeconds)
                        || !IsFinitePositive(record.workMotionIntervalSeconds)
                        || record.workMotionIntervalSeconds < record.handMotionDurationSeconds
                        || !AreValidOptionalJobAnimationFrames(record.workAnimationFrames))
                    {
                        Debug.LogError(
                            "Production job '" + jobType
                            + "' has invalid input/output or work-animation frames.");
                        return new JobDefinition[0];
                    }

                    ProductionRecipeDefinition[] recipes =
                        new ProductionRecipeDefinition[record.productionRecipes.Length];
                    bool[] foundItemTypes = new bool[Enum.GetValues(typeof(VillagerItemType)).Length];
                    for (int recipeIndex = 0; recipeIndex < record.productionRecipes.Length; recipeIndex++)
                    {
                        ProductionRecipeJson recipe = record.productionRecipes[recipeIndex];
                        if (recipe == null
                            || !TryParseEnumName(recipe.itemType, out VillagerItemType itemType)
                            || recipe.inputCosts == null
                            || recipe.inputCosts.Length == 0
                            || recipe.outputAmount <= 0
                            || !IsFinitePositive(recipe.productionDurationSeconds))
                        {
                            Debug.LogError(
                                "Production job '" + jobType
                                + "' contains an invalid production recipe.");
                            return new JobDefinition[0];
                        }

                        int itemTypeIndex = Convert.ToInt32(itemType);
                        if (itemTypeIndex < 0
                            || itemTypeIndex >= foundItemTypes.Length
                            || foundItemTypes[itemTypeIndex])
                        {
                            Debug.LogError(
                                "Production job '" + jobType
                                + "' contains duplicate output item types.");
                            return new JobDefinition[0];
                        }

                        foundItemTypes[itemTypeIndex] = true;
                        ResourceCost[] inputCosts = new ResourceCost[recipe.inputCosts.Length];
                        bool[] foundResourceTypes =
                            new bool[Enum.GetValues(typeof(ResourceType)).Length];
                        for (int costIndex = 0; costIndex < recipe.inputCosts.Length; costIndex++)
                        {
                            ResourceCostJson cost = recipe.inputCosts[costIndex];
                            if (cost == null
                                || !TryParseEnumName(cost.resourceType, out ResourceType resourceType)
                                || cost.amount <= 0)
                            {
                                Debug.LogError(
                                    "Production job '" + jobType
                                    + "' contains an invalid input cost.");
                                return new JobDefinition[0];
                            }

                            int resourceTypeIndex = Convert.ToInt32(resourceType);
                            if (resourceTypeIndex < 0
                                || resourceTypeIndex >= foundResourceTypes.Length
                                || foundResourceTypes[resourceTypeIndex])
                            {
                                Debug.LogError(
                                    "Production job '" + jobType
                                    + "' contains duplicate input resource types.");
                                return new JobDefinition[0];
                            }

                            foundResourceTypes[resourceTypeIndex] = true;
                            inputCosts[costIndex] = new ResourceCost
                            {
                                resourceType = resourceType,
                                amount = cost.amount
                            };
                        }

                        recipes[recipeIndex] = new ProductionRecipeDefinition
                        {
                            itemType = itemType,
                            inputCosts = inputCosts,
                            outputAmount = recipe.outputAmount,
                            productionDurationSeconds = recipe.productionDurationSeconds
                        };
                    }

                    definition.productionRecipes = recipes;
                    definition.handMotionDurationSeconds = record.handMotionDurationSeconds;
                    definition.workAnimationFrames = record.workAnimationFrames;
                    definition.workMotionIntervalSeconds = record.workMotionIntervalSeconds;
                }
                else if (workType == JobWorkType.Combat)
                {
                    if (!IsFinitePositive(record.resourceSearchRetrySeconds))
                    {
                        Debug.LogError(
                            "Combat job '" + jobType
                            + "' must define a positive target-search retry interval.");
                        return new JobDefinition[0];
                    }

                    bool requiresEquippedItem =
                        !string.IsNullOrWhiteSpace(record.requiredEquippedItemType);
                    VillagerItemType? requiredEquippedItemType = null;
                    if (requiresEquippedItem)
                    {
                        if (!TryParseEnumName(
                                record.requiredEquippedItemType,
                                out VillagerItemType parsedRequiredEquippedItemType))
                        {
                            Debug.LogError(
                                "Combat job '" + jobType
                                + "' contains an invalid requiredEquippedItemType.");
                            return new JobDefinition[0];
                        }

                        requiredEquippedItemType = parsedRequiredEquippedItemType;
                    }

                    CombatTargetFilterJson[] filterRecords =
                        record.combatTargetFilters ?? new CombatTargetFilterJson[0];
                    CombatTargetFilter[] combatTargetFilters =
                        new CombatTargetFilter[filterRecords.Length];
                    bool[] foundFilterTypes =
                        new bool[Enum.GetValues(typeof(CombatTargetFilterType)).Length];
                    for (int filterIndex = 0; filterIndex < filterRecords.Length; filterIndex++)
                    {
                        CombatTargetFilterJson filterRecord = filterRecords[filterIndex];
                        if (filterRecord == null
                            || !TryParseEnumName(
                                filterRecord.filterType,
                                out CombatTargetFilterType filterType))
                        {
                            Debug.LogError(
                                "Combat job '" + jobType
                                + "' contains an invalid target filter at index " + filterIndex + ".");
                            return new JobDefinition[0];
                        }

                        int filterTypeIndex = Convert.ToInt32(filterType);
                        if (filterTypeIndex < 0
                            || filterTypeIndex >= foundFilterTypes.Length
                            || foundFilterTypes[filterTypeIndex]
                            || (filterType == CombatTargetFilterType.MaximumDistance
                                && !IsFinitePositive(filterRecord.maximumDistanceCells)))
                        {
                            Debug.LogError(
                                "Combat job '" + jobType
                                + "' contains a duplicate target filter or invalid filter settings.");
                            return new JobDefinition[0];
                        }

                        foundFilterTypes[filterTypeIndex] = true;
                        combatTargetFilters[filterIndex] = new CombatTargetFilter
                        {
                            filterType = filterType,
                            maximumDistanceCells = filterRecord.maximumDistanceCells
                        };
                    }

                    definition.requiresEquippedItem = requiresEquippedItem;
                    definition.requiredEquippedItemType = requiredEquippedItemType;
                    definition.combatTargetFilters = combatTargetFilters;
                    definition.resourceSearchRetrySeconds = record.resourceSearchRetrySeconds;
                    definition.productionRecipes = new ProductionRecipeDefinition[0];
                }
                else if (workType == JobWorkType.Hauling)
                {
                    definition.productionRecipes = new ProductionRecipeDefinition[0];
                }

                definitions[index] = definition;
            }

            if (!foundJobTypes[Convert.ToInt32(JobType.Explorer)])
            {
                Debug.LogError("Job definitions must include the Explorer job.");
                return new JobDefinition[0];
            }

            return definitions;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse job definitions at Resources/" + JobDefinitionsResourcePath
                + ".json: " + exception.Message);
            return new JobDefinition[0];
        }
    }

    private static ResourceCost[] LoadAnnexRenovationCosts()
    {
        TextAsset definitionsJson = Resources.Load<TextAsset>(RenovationDefinitionsResourcePath);
        if (definitionsJson == null)
        {
            Debug.LogError(
                "Could not load renovation definitions at Resources/"
                + RenovationDefinitionsResourcePath + ".json.");
            return new ResourceCost[0];
        }

        try
        {
            RenovationDefinitionJsonCollection collection =
                JsonUtility.FromJson<RenovationDefinitionJsonCollection>(definitionsJson.text);
            if (collection == null
                || collection.annexRenovationCosts == null
                || collection.annexRenovationCosts.Length == 0)
            {
                Debug.LogError(
                    "Renovation definitions must define at least one annexRenovationCost.");
                return new ResourceCost[0];
            }

            ResourceCost[] costs = new ResourceCost[collection.annexRenovationCosts.Length];
            bool[] foundResourceTypes = new bool[Enum.GetValues(typeof(ResourceType)).Length];
            for (int index = 0; index < collection.annexRenovationCosts.Length; index++)
            {
                ResourceCostJson record = collection.annexRenovationCosts[index];
                if (record == null
                    || !TryParseEnumName(record.resourceType, out ResourceType resourceType)
                    || record.amount <= 0)
                {
                    Debug.LogError("Annex renovation costs contain an invalid resource entry.");
                    return new ResourceCost[0];
                }

                int resourceIndex = Convert.ToInt32(resourceType);
                if (foundResourceTypes[resourceIndex])
                {
                    Debug.LogError("Annex renovation costs cannot repeat a resource type.");
                    return new ResourceCost[0];
                }

                foundResourceTypes[resourceIndex] = true;
                costs[index] = new ResourceCost
                {
                    resourceType = resourceType,
                    amount = record.amount
                };
            }

            return costs;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse renovation definitions at Resources/"
                + RenovationDefinitionsResourcePath + ".json: " + exception.Message);
            return new ResourceCost[0];
        }
    }

    private static VillagerPersonalityValue[] LoadVillagerPersonalityValues()
    {
        TextAsset valuesJson = Resources.Load<TextAsset>(VillagerPersonalityValuesResourcePath);
        if (valuesJson == null)
        {
            Debug.LogError(
                "Could not load villager personality values at Resources/"
                + VillagerPersonalityValuesResourcePath + ".json.");
            return new VillagerPersonalityValue[0];
        }

        try
        {
            VillagerPersonalityValueJsonCollection jsonCollection =
                JsonUtility.FromJson<VillagerPersonalityValueJsonCollection>(valuesJson.text);
            Array personalityTypes = Enum.GetValues(typeof(VillagerPersonalityType));
            if (jsonCollection == null
                || jsonCollection.villagerPersonalityValues == null
                || jsonCollection.villagerPersonalityValues.Length != personalityTypes.Length)
            {
                Debug.LogError(
                    "Villager personality values at Resources/" + VillagerPersonalityValuesResourcePath
                    + ".json must contain exactly one entry per VillagerPersonalityType.");
                return new VillagerPersonalityValue[0];
            }

            bool[] foundTypes = new bool[personalityTypes.Length];
            VillagerPersonalityValue[] values =
                new VillagerPersonalityValue[jsonCollection.villagerPersonalityValues.Length];
            for (int index = 0; index < jsonCollection.villagerPersonalityValues.Length; index++)
            {
                VillagerPersonalityValueJson jsonValue =
                    jsonCollection.villagerPersonalityValues[index];
                if (jsonValue == null
                    || !TryParseEnumName(jsonValue.type, out VillagerPersonalityType type)
                    || jsonValue.incompatibleWith == null)
                {
                    Debug.LogError("Villager personality values contain an invalid or null type.");
                    return new VillagerPersonalityValue[0];
                }

                VillagerPersonalityType[] incompatibleTypes =
                    new VillagerPersonalityType[jsonValue.incompatibleWith.Length];
                for (int incompatibleIndex = 0;
                    incompatibleIndex < jsonValue.incompatibleWith.Length;
                    incompatibleIndex++)
                {
                    if (!TryParseEnumName(
                            jsonValue.incompatibleWith[incompatibleIndex],
                            out incompatibleTypes[incompatibleIndex]))
                    {
                        Debug.LogError(
                            "Villager personality values contain an invalid incompatible personality name.");
                        return new VillagerPersonalityValue[0];
                    }
                }

                VillagerPersonalityValue value = new VillagerPersonalityValue
                {
                    type = type,
                    chance = jsonValue.chance,
                    incompatibleWith = incompatibleTypes,
                    description = jsonValue.description
                };
                values[index] = value;
                int typeIndex = Convert.ToInt32(value.type);
                if (typeIndex < 0 || typeIndex >= foundTypes.Length || foundTypes[typeIndex])
                {
                    Debug.LogError(
                        "Villager personality values must contain exactly one entry per personality type.");
                    return new VillagerPersonalityValue[0];
                }

                if (value.chance < 0 || value.chance > 100
                    || string.IsNullOrEmpty(value.description)
                    || value.incompatibleWith == null)
                {
                    Debug.LogError(
                        "Each villager personality value must define a description, a chance from 0 to 100, "
                        + "and an incompatibility list.");
                    return new VillagerPersonalityValue[0];
                }

                bool[] foundIncompatibleTypes = new bool[personalityTypes.Length];
                foreach (VillagerPersonalityType incompatibleType in value.incompatibleWith)
                {
                    if (!Enum.IsDefined(typeof(VillagerPersonalityType), incompatibleType))
                    {
                        Debug.LogError(
                            "Villager personality values contain an invalid incompatible personality type.");
                        return new VillagerPersonalityValue[0];
                    }

                    int incompatibleIndex = Convert.ToInt32(incompatibleType);
                    if (incompatibleIndex == typeIndex || foundIncompatibleTypes[incompatibleIndex])
                    {
                        Debug.LogError(
                            "Villager personality incompatibilities cannot contain self or duplicate types.");
                        return new VillagerPersonalityValue[0];
                    }

                    foundIncompatibleTypes[incompatibleIndex] = true;
                }

                foundTypes[typeIndex] = true;
            }

            return values;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse villager personality values at Resources/"
                + VillagerPersonalityValuesResourcePath + ".json: " + exception.Message);
            return new VillagerPersonalityValue[0];
        }
    }

    private static HouseDefinitionCollection LoadHouseDefinitionCollection()
    {
        TextAsset definitionsJson = Resources.Load<TextAsset>(HouseDefinitionsResourcePath);
        if (definitionsJson == null)
        {
            Debug.LogError(
                "Could not load house definitions at Resources/" + HouseDefinitionsResourcePath + ".json.");
            return new HouseDefinitionCollection();
        }

        try
        {
            HouseDefinitionCollection collection =
                JsonUtility.FromJson<HouseDefinitionCollection>(definitionsJson.text);
            if (collection == null
                || collection.houseDefinitions == null
                || collection.houseDefinitions.Length == 0
                || string.IsNullOrEmpty(collection.buildStage1SpriteSheet)
                || string.IsNullOrEmpty(collection.buildStage2SpriteSheet)
                || collection.buildStage1ColorCodes == null
                || collection.buildStage1ColorCodes.Length == 0
                || collection.buildStage2ColorCodes == null
                || collection.buildStage2ColorCodes.Length == 0)
            {
                Debug.LogError(
                    "House definitions at Resources/" + HouseDefinitionsResourcePath
                    + ".json must define construction sprite sheets and at least one house.");
                return new HouseDefinitionCollection();
            }

            return collection;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse house definitions at Resources/" + HouseDefinitionsResourcePath
                + ".json: " + exception.Message);
            return new HouseDefinitionCollection();
        }
    }

    private static HouseDefinition[] LoadHouseDefinitions(HouseDefinitionCollection collection)
    {
        if (collection == null || collection.houseDefinitions == null)
        {
            return new HouseDefinition[0];
        }

        HouseDefinition[] definitions = new HouseDefinition[collection.houseDefinitions.Length];
        for (int index = 0; index < collection.houseDefinitions.Length; index++)
        {
            HouseDefinitionRecord record = collection.houseDefinitions[index];
            if (record == null || string.IsNullOrEmpty(record.id))
            {
                Debug.LogError("House definitions must have a non-empty id at index " + index + ".");
                return new HouseDefinition[0];
            }

            for (int earlierIndex = 0; earlierIndex < index; earlierIndex++)
            {
                if (collection.houseDefinitions[earlierIndex] != null
                    && collection.houseDefinitions[earlierIndex].id == record.id)
                {
                    Debug.LogError("House definitions contain a duplicate id '" + record.id + "'.");
                    return new HouseDefinition[0];
                }
            }

            HouseDefinition definition = new HouseDefinition
            {
                id = record.id,
                visualScale = record.visualScale,
                visualOffset = record.visualOffset,
                sortingAnchorOffset = record.sortingAnchorOffset,
                annexWorkPositionOffset = record.annexWorkPositionOffset,
                yardSprites = LoadHouseSprites(record.yardSprites, record.id, "yardSprites", true),
                yardColors = LoadHouseColors(record.yardColorCodes, record.id, "yardColorCodes"),
                baseSprites = LoadHouseSprites(record.baseSprites, record.id, "baseSprites", true),
                lowRoofSprites = LoadHouseSprites(record.lowRoofSprites, record.id, "lowRoofSprites", true),
                highRoofSprites = LoadHouseSprites(record.highRoofSprites, record.id, "highRoofSprites", false),
                secondLevelSprites = LoadHouseSprites(record.secondLevelSprites, record.id, "secondLevelSprites", false),
                secondLevelExtensionSprites = LoadHouseSprites(
                    record.secondLevelExtensionSprites, record.id, "secondLevelExtensionSprites", false),
                extensionRoofSprites = LoadHouseSprites(
                    record.extensionRoofSprites, record.id, "extensionRoofSprites", false),
                annexSprites = LoadHouseSprites(record.annexSprites, record.id, "annexSprites", true),
                annexRoofSprites = LoadHouseSprites(record.annexRoofSprites, record.id, "annexRoofSprites", true),
                wallColors = LoadHouseColors(record.wallColorCodes, record.id, "wallColorCodes"),
                roofColors = LoadHouseColors(record.roofColorCodes, record.id, "roofColorCodes")
            };
            if (definition.visualScale <= 0f
                || !IsFinite(definition.sortingAnchorOffset.x)
                || !IsFinite(definition.sortingAnchorOffset.y)
                || !IsFinite(definition.annexWorkPositionOffset.x)
                || !IsFinite(definition.annexWorkPositionOffset.y))
            {
                Debug.LogError(
                    "House '" + record.id
                    + "' must define a positive visualScale and finite sortingAnchorOffset "
                    + "and annexWorkPositionOffset.");
                return new HouseDefinition[0];
            }

            if (definition.baseSprites == null
                || definition.yardSprites == null
                || definition.yardColors == null
                || definition.lowRoofSprites == null
                || definition.highRoofSprites == null
                || definition.secondLevelSprites == null
                || definition.secondLevelExtensionSprites == null
                || definition.extensionRoofSprites == null
                || definition.annexSprites == null
                || definition.annexRoofSprites == null
                || definition.wallColors == null
                || definition.roofColors == null)
            {
                return new HouseDefinition[0];
            }

            definitions[index] = definition;
        }

        return definitions;
    }

    private static Sprite[] LoadHouseSprites(
        string[] spriteNames,
        string houseId,
        string fieldName,
        bool required)
    {
        if (spriteNames == null || spriteNames.Length == 0)
        {
            if (required)
            {
                Debug.LogError(
                    "House '" + houseId + "' must define at least one sprite in '" + fieldName + "'.");
                return null;
            }

            return new Sprite[0];
        }

        Sprite[] sprites = new Sprite[spriteNames.Length];
        for (int index = 0; index < spriteNames.Length; index++)
        {
            if (string.IsNullOrEmpty(spriteNames[index]))
            {
                Debug.LogError(
                    "House '" + houseId + "' contains an empty sprite name in '" + fieldName + "'.");
                return null;
            }

            sprites[index] = LoadSprite(
                "BuildingParts/" + spriteNames[index],
                houseId,
                fieldName);
            if (sprites[index] == null)
            {
                return null;
            }
        }

        return sprites;
    }

    private static Color[] LoadHouseColors(string[] colorCodes, string houseId, string fieldName)
    {
        if (colorCodes == null || colorCodes.Length == 0)
        {
            Debug.LogError(
                "House configuration '" + houseId + "' must define at least one color in '" + fieldName + "'.");
            return null;
        }

        Color[] colors = new Color[colorCodes.Length];
        for (int index = 0; index < colorCodes.Length; index++)
        {
            if (string.IsNullOrEmpty(colorCodes[index])
                || !ColorUtility.TryParseHtmlString(colorCodes[index], out colors[index]))
            {
                Debug.LogError(
                    "House configuration '" + houseId + "' has an invalid color code in '" + fieldName
                    + "' at index " + index + ".");
                return null;
            }
        }

        return colors;
    }

    private static Sprite[] LoadHouseBuildStageSprites(string spriteSheetName)
    {
        if (string.IsNullOrEmpty(spriteSheetName))
        {
            Debug.LogError("House construction sprite-sheet names must not be empty.");
            return new Sprite[0];
        }

        string resourcePath = "BuildingParts/" + spriteSheetName;
        Sprite[] sprites = Resources.LoadAll<Sprite>(resourcePath);
        if (sprites == null || sprites.Length == 0)
        {
            Debug.LogError(
                "Could not load any house construction sprites at Resources/" + resourcePath + ".png.");
            return new Sprite[0];
        }

        return sprites;
    }

    private static Body[] LoadBodies()
    {
        TextAsset bodyJson = Resources.Load<TextAsset>(BodyDataResourcePath);
        if (bodyJson == null)
        {
            Debug.LogError("Could not load body data at Resources/" + BodyDataResourcePath + ".json.");
            return new Body[0];
        }

        BodyCollection bodyCollection;
        try
        {
            bodyCollection = JsonUtility.FromJson<BodyCollection>(
                "{\"bodies\":" + bodyJson.text + "}");
        }
        catch (ArgumentException exception)
        {
            Debug.LogError("Could not parse body data at Resources/" + BodyDataResourcePath + ".json: " + exception.Message);
            return new Body[0];
        }

        if (bodyCollection == null || bodyCollection.bodies == null)
        {
            Debug.LogError("Body data at Resources/" + BodyDataResourcePath + ".json must contain a JSON array.");
            return new Body[0];
        }

        Body[] bodies = new Body[bodyCollection.bodies.Length];
        bool hasMaleBody = false;
        bool hasFemaleBody = false;
        for (int index = 0; index < bodyCollection.bodies.Length; index++)
        {
            BodyRecord record = bodyCollection.bodies[index];
            if (record == null)
            {
                Debug.LogError("Body data contains a null entry at index " + index + ".");
                continue;
            }

            hasMaleBody |= record.isMale;
            hasFemaleBody |= !record.isMale;

            if (!IsFinite(record.sortingAnchorOffset.x)
                || !IsFinite(record.sortingAnchorOffset.y)
                || !IsFinitePositive(record.shadowSize.x)
                || !IsFinitePositive(record.shadowSize.y)
                || !IsFinite(record.shadowOffset.x)
                || !IsFinite(record.shadowOffset.y)
                || !IsValidBodyAnimationSettings(record))
            {
                Debug.LogError(
                    "Body '" + record.name
                    + "' must define finite offsets, a positive shadowSize, and valid movement animations.");
                return new Body[0];
            }

            bodies[index] = new Body
            {
                name = record.name,
                isMale = record.isMale,
                torsoSprite = LoadSprite("BodyParts/" + record.torsoSprite, record.name, "torsoSprite"),
                leftArmSprite = LoadSprite("BodyParts/" + record.leftArmSprite, record.name, "leftArmSprite"),
                rightArmSprite = LoadSprite("BodyParts/" + record.rightArmSprite, record.name, "rightArmSprite"),
                legSprite = LoadSprite("BodyParts/" + record.legSprite, record.name, "legSprite"),
                faceSprite = LoadSprites(record.faceSprite, record.name, "faceSprite"),
                earSprite = LoadSprites(record.earSprite, record.name, "earSprite"),
                hairSprite = LoadSprites(record.hairSprite, record.name, "hairSprite"),
                clothingTopSprite = LoadSprites(record.clothingTopSprite, record.name, "clothingTopSprite"),
                clothingBottomSprite = LoadSprites(record.clothingBottomSprite, record.name, "clothingBottomSprite"),
                leggingSprite = LoadSprites(record.leggingSprite, record.name, "leggingSprite"),
                bootSprite = LoadSprites(record.bootSprite, record.name, "bootSprite"),
                leftSleeveSprite = LoadSprites(record.leftSleeveSprite, record.name, "leftSleeveSprite"),
                rightSleeveSprite = LoadSprites(record.rightSleeveSprite, record.name, "rightSleeveSprite"),
                rightLegXOffset = record.rightLegXOffset,
                rightLegYOffset = record.rightLegYOffset,
                sortingAnchorOffset = record.sortingAnchorOffset,
                shadowSize = record.shadowSize,
                shadowOffset = record.shadowOffset,
                movementSpeed = record.movementSpeed,
                movementDurationRangeX = record.movementDurationRangeX,
                movementDurationRangeY = record.movementDurationRangeY,
                idleDurationRangeX = record.idleDurationRangeX,
                idleDurationRangeY = record.idleDurationRangeY,
                legSwingAngle = record.legSwingAngle,
                legSwingSpeed = record.legSwingSpeed,
                legPivotOffsetX = record.legPivotOffsetX,
                legPivotOffsetY = record.legPivotOffsetY,
                legSwingRunningAngle = record.legSwingRunningAngle,
                legSwingRunningSpeed = record.legSwingRunningSpeed,
                idleHeaveHeight = record.idleHeaveHeight,
                idleHeaveSpeed = record.idleHeaveSpeed
            };
        }

        if (!hasMaleBody || !hasFemaleBody)
        {
            Debug.LogError(
                "Body data must define at least one male and one female body, including their movement animations.");
            return new Body[0];
        }

        return bodies;
    }

    private static bool IsValidBodyAnimationSettings(BodyRecord record)
    {
        return record != null
            && IsFinitePositive(record.movementSpeed)
            && IsFiniteNonNegative(record.movementDurationRangeX)
            && IsFiniteNonNegative(record.movementDurationRangeY)
            && record.movementDurationRangeY >= record.movementDurationRangeX
            && IsFiniteNonNegative(record.idleDurationRangeX)
            && IsFiniteNonNegative(record.idleDurationRangeY)
            && record.idleDurationRangeY >= record.idleDurationRangeX
            && IsFiniteNonNegative(record.legSwingAngle)
            && IsFinitePositive(record.legSwingSpeed)
            && IsFinite(record.legPivotOffsetX)
            && IsFinite(record.legPivotOffsetY)
            && IsFiniteNonNegative(record.legSwingRunningAngle)
            && IsFinitePositive(record.legSwingRunningSpeed)
            && IsFiniteNonNegative(record.idleHeaveHeight)
            && IsFinitePositive(record.idleHeaveSpeed);
    }

    private static MonsterDataCollection LoadMonsterData()
    {
        TextAsset monsterDataJson = Resources.Load<TextAsset>(MonsterDataResourcePath);
        if (monsterDataJson == null)
        {
            Debug.LogError(
                "Could not load monster data at Resources/" + MonsterDataResourcePath + ".json.");
            return new MonsterDataCollection();
        }

        try
        {
            MonsterDataRecordCollection collection =
                JsonUtility.FromJson<MonsterDataRecordCollection>(monsterDataJson.text);
            if (collection == null
                || collection.spawnSettings == null
                || collection.monsters == null
                || collection.monsters.Length == 0
                || collection.attacks == null)
            {
                Debug.LogError(
                    "Monster data at Resources/" + MonsterDataResourcePath
                    + ".json must define spawnSettings, at least one monster, and an attacks array.");
                return new MonsterDataCollection();
            }

            MonsterSpawnSettings spawnSettings = collection.spawnSettings;
            if (!IsFinitePositive(spawnSettings.spawnIntervalSeconds)
                || spawnSettings.maximumTotalAmount < 0
                || !IsFiniteNonNegative(spawnSettings.minimumVillagerDistance)
                || spawnSettings.spawnPositionAttemptsPerInterval <= 0)
            {
                Debug.LogError(
                    "Monster spawn settings must define a positive interval and attempt count, "
                    + "a non-negative population cap, and a non-negative villager distance.");
                return new MonsterDataCollection();
            }

            MonsterDefinition[] definitions = new MonsterDefinition[collection.monsters.Length];
            for (int index = 0; index < collection.monsters.Length; index++)
            {
                MonsterDefinitionRecord record = collection.monsters[index];
                if (record == null
                    || string.IsNullOrWhiteSpace(record.id)
                    || record.id.IndexOfAny(new[] { '/', '\\' }) >= 0
                    || record.spawnWeight < 0f
                    || !IsFiniteNonNegative(record.spawnWeight)
                    || record.maximumAmount < 0
                    || !IsFinitePositive(record.movementSpeed)
                    || !IsFinitePositive(record.shadowSize.x)
                    || !IsFinitePositive(record.shadowSize.y)
                    || !IsFinite(record.shadowOffset.x)
                    || !IsFinite(record.shadowOffset.y)
                    || !IsValidDurationRange(record.movementDurationRange)
                    || !IsValidDurationRange(record.idleDurationRange)
                    || !IsValidMonsterLegDefinitions(record.legDefinitions)
                    || !IsValidMonsterCombatSettings(record.combatSettings)
                    || !IsFinite(record.rightFrontLegOffset.x)
                    || !IsFinite(record.rightFrontLegOffset.y)
                    || !IsFinite(record.rightBackLegOffset.x)
                    || !IsFinite(record.rightBackLegOffset.y))
                {
                    Debug.LogError(
                        "Monster data contains an invalid definition, combat setting, or attackHitPositions frame at index "
                        + index + ".");
                    return new MonsterDataCollection();
                }

                for (int previousIndex = 0; previousIndex < index; previousIndex++)
                {
                    if (string.Equals(
                            collection.monsters[previousIndex].id,
                            record.id,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogError("Monster definition IDs must be unique.");
                        return new MonsterDataCollection();
                    }
                }

                if (!TryParseMonsterPartColors(record.colors, out MonsterPartColors monsterColors))
                {
                    Debug.LogError(
                        "Monster '" + record.id
                        + "' must define valid HTML colors for every monster part.");
                    return new MonsterDataCollection();
                }

                MonsterDefinition definition = new MonsterDefinition
                {
                    id = record.id,
                    canBeHunted = record.canBeHunted,
                    spawnWeight = record.spawnWeight,
                    maximumAmount = record.maximumAmount,
                    movementSpeed = record.movementSpeed,
                    movementDurationRange = record.movementDurationRange,
                    idleDurationRange = record.idleDurationRange,
                    colors = monsterColors,
                    faceSprites = LoadOptionalMonsterSprites(
                        record.faceSprites,
                        record.id,
                        "faceSprites"),
                    torsoSprites = LoadMonsterSprites(record.torsoSprites, record.id, "torsoSprites"),
                    frontLegSprites = LoadMonsterSprites(
                        record.frontLegSprites,
                        record.id,
                        "frontLegSprites"),
                    backLegSprites = LoadMonsterSprites(
                        record.backLegSprites,
                        record.id,
                        "backLegSprites"),
                    rightArmSprites = LoadOptionalMonsterSprites(
                        record.rightArmSprites,
                        record.id,
                        "rightArmSprites"),
                    leftArmSprites = LoadOptionalMonsterSprites(
                        record.leftArmSprites,
                        record.id,
                        "leftArmSprites"),
                    weaponSprites = LoadOptionalMonsterSprites(
                        record.weaponSprites,
                        record.id,
                        "weaponSprites"),
                    shieldSprites = LoadOptionalMonsterSprites(
                        record.shieldSprites,
                        record.id,
                        "shieldSprites"),
                    tailSprites = LoadOptionalMonsterSprites(
                        record.tailSprites,
                        record.id,
                        "tailSprites"),
                    legDefinitions = record.legDefinitions,
                    rightFrontLegOffset = record.rightFrontLegOffset,
                    rightBackLegOffset = record.rightBackLegOffset,
                    shadowSize = record.shadowSize,
                    shadowOffset = record.shadowOffset,
                    combatSettings = CreateMonsterCombatSettings(record.combatSettings),
                    attackAnimationFrames = ConvertMonsterAttackFrames(
                        record.combatSettings.attackHitPositions)
                };
                if (!TryConvertMonsterLootDrops(
                        record.deathDrops,
                        out MonsterLootDropDefinition[] deathDrops))
                {
                    Debug.LogError(
                        "Monster '" + record.id
                        + "' has an invalid death drop definition; each entry must name exactly one "
                        + "valid resource or item type and define a non-negative amount range.");
                    return new MonsterDataCollection();
                }

                definition.deathDrops = deathDrops;
                if (definition.canBeHunted
                    && !HasResourceDrop(deathDrops, ResourceType.Food))
                {
                    Debug.LogError(
                        "Huntable monster '" + record.id + "' must drop Food.");
                    return new MonsterDataCollection();
                }

                if (!AreOptionalLoadedSpritesValid(definition.faceSprites)
                    || !AreLoadedSpritesValid(definition.torsoSprites)
                    || !AreLoadedSpritesValid(definition.frontLegSprites)
                    || !AreLoadedSpritesValid(definition.backLegSprites)
                    || !AreOptionalLoadedSpritesValid(definition.rightArmSprites)
                    || !AreOptionalLoadedSpritesValid(definition.leftArmSprites)
                    || !AreOptionalLoadedSpritesValid(definition.weaponSprites)
                    || !AreOptionalLoadedSpritesValid(definition.shieldSprites)
                    || !AreOptionalLoadedSpritesValid(definition.tailSprites))
                {
                    Debug.LogError("Monster definition '" + record.id + "' has missing part sprites.");
                    return new MonsterDataCollection();
                }

                if ((definition.weaponSprites.Length > 0
                        && definition.rightArmSprites.Length == 0)
                    || (definition.shieldSprites.Length > 0
                        && definition.leftArmSprites.Length == 0))
                {
                    Debug.LogError(
                        "Monster '" + record.id
                        + "' must define the matching arm sprite when configuring equipment.");
                    return new MonsterDataCollection();
                }

                definitions[index] = definition;
            }

            bool hasSpawnableDefinition = false;
            foreach (MonsterDefinition definition in definitions)
            {
                if (definition.spawnWeight > 0f && definition.maximumAmount > 0)
                {
                    hasSpawnableDefinition = true;
                    break;
                }
            }

            if (!hasSpawnableDefinition)
            {
                Debug.LogError("Monster data must include at least one definition with a positive weight and cap.");
                return new MonsterDataCollection();
            }

            float totalSpawnWeight = 0f;
            foreach (MonsterDefinition definition in definitions)
            {
                totalSpawnWeight += definition.spawnWeight;
            }

            if (!IsFinitePositive(totalSpawnWeight))
            {
                Debug.LogError("Monster definition spawn weights must have a finite, positive total.");
                return new MonsterDataCollection();
            }

            MonsterAttackDefinition[] attacks =
                new MonsterAttackDefinition[collection.attacks.Length];
            for (int attackIndex = 0; attackIndex < collection.attacks.Length; attackIndex++)
            {
                MonsterAttackRecord attack = collection.attacks[attackIndex];
                if (attack == null
                    || string.IsNullOrWhiteSpace(attack.id)
                    || attack.id.IndexOfAny(new[] { '/', '\\' }) >= 0
                    || !IsFinitePositive(attack.gameTimeBeforeFirstAttackSeconds)
                    || attack.gameTimeBeforeFirstAttackSeconds < 10f
                    || !IsFinitePositive(attack.minimumIntervalSeconds)
                    || attack.minimumIntervalSeconds < 10f
                    || !IsFinitePositive(attack.maximumIntervalSeconds)
                    || attack.maximumIntervalSeconds < attack.minimumIntervalSeconds
                    || attack.monsters == null
                    || attack.monsters.Length == 0)
                {
                    Debug.LogError(
                        "Monster attack data contains an invalid definition at index "
                        + attackIndex + ".");
                    return new MonsterDataCollection();
                }

                for (int previousIndex = 0; previousIndex < attackIndex; previousIndex++)
                {
                    if (string.Equals(
                            collection.attacks[previousIndex].id,
                            attack.id,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogError("Monster attack IDs must be unique.");
                        return new MonsterDataCollection();
                    }
                }

                MonsterAttackMonsterAmountDefinition[] monsterAmounts =
                    new MonsterAttackMonsterAmountDefinition[attack.monsters.Length];
                for (int amountIndex = 0; amountIndex < attack.monsters.Length; amountIndex++)
                {
                    MonsterAttackMonsterAmountRecord amount = attack.monsters[amountIndex];
                    MonsterDefinition monsterDefinition = null;
                    if (amount != null)
                    {
                        foreach (MonsterDefinition definition in definitions)
                        {
                            if (string.Equals(
                                    definition.id,
                                    amount.monsterId,
                                    StringComparison.OrdinalIgnoreCase))
                            {
                                monsterDefinition = definition;
                                break;
                            }
                        }
                    }

                    if (amount == null
                        || monsterDefinition == null
                        || amount.minimumAmount <= 0
                        || amount.maximumAmount < amount.minimumAmount
                        || amount.maximumAmount == int.MaxValue)
                    {
                        Debug.LogError(
                            "Monster attack '" + attack.id
                            + "' contains an invalid monster ID or amount range.");
                        return new MonsterDataCollection();
                    }

                    for (int previousAmountIndex = 0;
                        previousAmountIndex < amountIndex;
                        previousAmountIndex++)
                    {
                        if (string.Equals(
                                attack.monsters[previousAmountIndex].monsterId,
                                amount.monsterId,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            Debug.LogError(
                                "Monster attack '" + attack.id
                                + "' must not list the same monster more than once.");
                            return new MonsterDataCollection();
                        }
                    }

                    monsterAmounts[amountIndex] = new MonsterAttackMonsterAmountDefinition
                    {
                        monsterId = monsterDefinition.id,
                        minimumAmount = amount.minimumAmount,
                        maximumAmount = amount.maximumAmount
                    };
                }

                attacks[attackIndex] = new MonsterAttackDefinition
                {
                    id = attack.id,
                    activeOnStart = attack.activeOnStart,
                    gameTimeBeforeFirstAttackSeconds = attack.gameTimeBeforeFirstAttackSeconds,
                    minimumIntervalSeconds = attack.minimumIntervalSeconds,
                    maximumIntervalSeconds = attack.maximumIntervalSeconds,
                    monsters = monsterAmounts
                };
            }

            return new MonsterDataCollection
            {
                spawnSettings = spawnSettings,
                monsters = definitions,
                attacks = attacks
            };
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse monster data at Resources/" + MonsterDataResourcePath
                + ".json: " + exception.Message);
            return new MonsterDataCollection();
        }
    }

    private static bool TryParseMonsterPartColors(
        MonsterPartColorsRecord record,
        out MonsterPartColors colors)
    {
        colors = null;
        if (record == null)
        {
            return false;
        }

        Color face;
        Color torso;
        Color frontLeg;
        Color backLeg;
        Color frontLegRight;
        Color backLegRight;
        Color rightArm;
        Color leftArm;
        Color weapon;
        Color shield;
        Color tail;
        if (!TryParseMonsterColor(record.face, out face))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.torso, out torso))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.frontLeg, out frontLeg))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.backLeg, out backLeg))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.frontLegRight, out frontLegRight))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.backLegRight, out backLegRight))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.rightArm, out rightArm))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.leftArm, out leftArm))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.weapon, out weapon))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.shield, out shield))
        {
            return false;
        }
        if (!TryParseMonsterColor(record.tail, out tail))
        {
            return false;
        }

        colors = new MonsterPartColors
        {
            face = face,
            torso = torso,
            frontLeg = frontLeg,
            backLeg = backLeg,
            frontLegRight = frontLegRight,
            backLegRight = backLegRight,
            rightArm = rightArm,
            leftArm = leftArm,
            weapon = weapon,
            shield = shield,
            tail = tail
        };
        return true;
    }

    private static bool TryParseMonsterColor(string colorCode, out Color color)
    {
        color = Color.white;
        return !string.IsNullOrWhiteSpace(colorCode)
            && ColorUtility.TryParseHtmlString(colorCode.Trim(), out color);
    }

    private static Sprite[] LoadMonsterSprites(string[] spriteNames, string monsterId, string fieldName)
    {
        if (spriteNames == null || spriteNames.Length == 0)
        {
            Debug.LogError(
                "Monster '" + monsterId + "' must define at least one sprite in '" + fieldName + "'.");
            return new Sprite[0];
        }

        Sprite[] sprites = new Sprite[spriteNames.Length];
        for (int index = 0; index < spriteNames.Length; index++)
        {
            string spriteName = spriteNames[index];
            sprites[index] = string.IsNullOrWhiteSpace(spriteName)
                ? null
                : LoadSprite(
                    "Monsters/" + monsterId + "/" + spriteName,
                    monsterId,
                    fieldName);
        }

        return sprites;
    }

    private static Sprite[] LoadOptionalMonsterSprites(
        string[] spriteNames,
        string monsterId,
        string fieldName)
    {
        return spriteNames == null || spriteNames.Length == 0
            ? new Sprite[0]
            : LoadMonsterSprites(spriteNames, monsterId, fieldName);
    }

    private static bool HasResourceDrop(
        MonsterLootDropDefinition[] drops,
        ResourceType resourceType)
    {
        if (drops == null)
        {
            return false;
        }

        foreach (MonsterLootDropDefinition drop in drops)
        {
            if (drop != null
                && drop.isResource
                && drop.resourceType == resourceType
                && drop.maximumAmount > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryConvertMonsterLootDrops(
        MonsterLootDropRecord[] records,
        out MonsterLootDropDefinition[] definitions)
    {
        if (records == null)
        {
            definitions = new MonsterLootDropDefinition[0];
            return true;
        }

        definitions = new MonsterLootDropDefinition[records.Length];
        for (int index = 0; index < records.Length; index++)
        {
            MonsterLootDropRecord record = records[index];
            bool hasResourceType = record != null
                && !string.IsNullOrWhiteSpace(record.resourceType);
            bool hasItemType = record != null
                && !string.IsNullOrWhiteSpace(record.itemType);
            if (record == null
                || hasResourceType == hasItemType
                || record.minimumAmount < 0
                || record.maximumAmount < record.minimumAmount
                || record.maximumAmount <= 0
                || record.maximumAmount == int.MaxValue)
            {
                return false;
            }

            if (hasResourceType)
            {
                if (!TryParseEnumName(record.resourceType, out ResourceType resourceType))
                {
                    return false;
                }

                definitions[index] = new MonsterLootDropDefinition
                {
                    isResource = true,
                    resourceType = resourceType,
                    minimumAmount = record.minimumAmount,
                    maximumAmount = record.maximumAmount
                };
            }
            else
            {
                if (!TryParseEnumName(record.itemType, out VillagerItemType itemType))
                {
                    return false;
                }

                definitions[index] = new MonsterLootDropDefinition
                {
                    isResource = false,
                    itemType = itemType,
                    minimumAmount = record.minimumAmount,
                    maximumAmount = record.maximumAmount
                };
            }
        }

        return true;
    }

    private static bool AreLoadedSpritesValid(Sprite[] sprites)
    {
        if (sprites == null || sprites.Length == 0)
        {
            return false;
        }

        foreach (Sprite sprite in sprites)
        {
            if (sprite == null)
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreOptionalLoadedSpritesValid(Sprite[] sprites)
    {
        return sprites != null
            && (sprites.Length == 0 || AreLoadedSpritesValid(sprites));
    }

    private static bool IsValidDurationRange(Vector2 range)
    {
        return IsFiniteNonNegative(range.x)
            && IsFiniteNonNegative(range.y)
            && range.y >= range.x;
    }

    private static bool IsValidMonsterLegDefinitions(MonsterLegDefinition[] definitions)
    {
        if (definitions == null || definitions.Length == 0)
        {
            return false;
        }

        for (int index = 0; index < definitions.Length; index++)
        {
            MonsterLegDefinition definition = definitions[index];
            if (definition == null
                || string.IsNullOrWhiteSpace(definition.partName)
                || !IsFinite(definition.legSwingAngle)
                || !IsFiniteNonNegative(definition.legSwingSpeed)
                || !IsFinite(definition.legPivotOffset.x)
                || !IsFinite(definition.legPivotOffset.y)
                || !IsFinite(definition.localPositionOffset.x)
                || !IsFinite(definition.localPositionOffset.y)
                || !IsFinite(definition.legSwingRunningAngle)
                || !IsFiniteNonNegative(definition.legSwingRunningSpeed))
            {
                return false;
            }

            for (int previousIndex = 0; previousIndex < index; previousIndex++)
            {
                if (string.Equals(
                        definitions[previousIndex].partName,
                        definition.partName,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static CombatSettings CreateMonsterCombatSettings(
        MonsterCombatSettingsRecord settings)
    {
        return new CombatSettings
        {
            maximumHealth = settings.maximumHealth,
            attackDamage = settings.attackDamage,
            attackRange = settings.attackRange,
            attackWindupSeconds = settings.attackWindupSeconds,
            attackRecoverySeconds = settings.attackRecoverySeconds,
            attackCooldownSeconds = settings.attackCooldownSeconds,
            runningSpeed = settings.runningSpeed,
            monsterReactionTimeSeconds = settings.monsterReactionTimeSeconds,
            detectionIntervalReactionTimeMultiplier =
                settings.detectionIntervalReactionTimeMultiplier,
            detectionRangeCells = settings.detectionRangeCells,
            circularDetectionRangeCells = settings.circularDetectionRangeCells,
            knockbackCells = settings.knockbackCells
        };
    }

    private static MonsterAttackFrame[] ConvertMonsterAttackFrames(
        MonsterAttackFrameRecord[] records)
    {
        MonsterAttackFrame[] frames = new MonsterAttackFrame[records.Length];
        for (int frameIndex = 0; frameIndex < records.Length; frameIndex++)
        {
            MonsterAttackFrameRecord record = records[frameIndex];
            MonsterAttackFrame frame = new MonsterAttackFrame
            {
                bodyParts = new MonsterAttackPart[record.bodyParts.Length]
            };

            for (int partIndex = 0; partIndex < record.bodyParts.Length; partIndex++)
            {
                MonsterAttackPartRecord part = record.bodyParts[partIndex];
                frame.bodyParts[partIndex] = new MonsterAttackPart
                {
                    name = part.name,
                    position = part.position != null
                        ? new Vector3(part.position.x, part.position.y, part.position.z)
                        : Vector3.zero,
                    hasPosition = part.position != null,
                    flipOnAxis = string.IsNullOrEmpty(part.flipOnAxis)
                        ? MonsterAttackFlipAxis.None
                        : part.flipOnAxis == "x"
                            ? MonsterAttackFlipAxis.X
                            : MonsterAttackFlipAxis.Y
                };
            }

            frames[frameIndex] = frame;
        }

        return frames;
    }

    private static bool IsValidMonsterCombatSettings(MonsterCombatSettingsRecord settings)
    {
        return settings != null
            && IsFinitePositive(settings.maximumHealth)
            && IsFinitePositive(settings.attackDamage)
            && IsFinitePositive(settings.attackRange)
            && IsFinitePositive(settings.attackWindupSeconds)
            && IsFiniteNonNegative(settings.attackRecoverySeconds)
            && IsFiniteNonNegative(settings.attackCooldownSeconds)
            && IsFinitePositive(settings.runningSpeed)
            && IsFiniteNonNegative(settings.monsterReactionTimeSeconds)
            && IsFinitePositive(settings.detectionIntervalReactionTimeMultiplier)
            && settings.detectionRangeCells > 0
            && settings.circularDetectionRangeCells > 0
            && settings.circularDetectionRangeCells < settings.detectionRangeCells
            && settings.knockbackCells >= 0
            && AreValidMonsterAttackFrames(settings.attackHitPositions);
    }

    private static bool AreValidMonsterAttackFrames(MonsterAttackFrameRecord[] frames)
    {
        if (frames == null || frames.Length == 0)
        {
            return false;
        }

        foreach (MonsterAttackFrameRecord frame in frames)
        {
            if (frame == null || frame.bodyParts == null)
            {
                return false;
            }

            for (int index = 0; index < frame.bodyParts.Length; index++)
            {
                MonsterAttackPartRecord part = frame.bodyParts[index];
                if (part == null
                    || string.IsNullOrWhiteSpace(part.name)
                    || (part.name != "all" && !IsValidMonsterPartName(part.name))
                    || (part.position != null
                        && (!IsFinite(part.position.x)
                            || !IsFinite(part.position.y)
                            || !IsFinite(part.position.z)))
                    || (part.position == null && string.IsNullOrEmpty(part.flipOnAxis))
                    || (!string.IsNullOrEmpty(part.flipOnAxis)
                        && part.flipOnAxis != "x"
                        && part.flipOnAxis != "y"))
                {
                    return false;
                }

                for (int previousIndex = 0; previousIndex < index; previousIndex++)
                {
                    if (string.Equals(
                            frame.bodyParts[previousIndex].name,
                            part.name,
                            StringComparison.Ordinal))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private static bool IsValidVillagerCarryAnimationSettings(
        VillagerCarryAnimationSettings settings)
    {
        return settings != null
            && IsFinitePositive(settings.frameDurationSeconds)
            && settings.frames != null
            && settings.frames.Length == 3
            && AreValidMonsterAttackFrames(settings.frames);
    }

    private static bool IsValidMonsterPartName(string partName)
    {
        return partName.IndexOfAny(new[] { '/', '\\' }) < 0;
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static bool IsFiniteNonNegative(float value)
    {
        return value >= 0f && IsFinite(value);
    }

    private static CharacterSettings LoadCharacterSettings()
    {
        TextAsset characterSettingsJson = Resources.Load<TextAsset>(CharacterSettingsDataResourcePath);
        if (characterSettingsJson == null)
        {
            Debug.LogError("Could not load character settings data at Resources/" + CharacterSettingsDataResourcePath + ".json.");
            return null;
        }

        try
        {
            CharacterSettings characterSettings =
                JsonUtility.FromJson<CharacterSettings>(characterSettingsJson.text);
            if (characterSettings == null)
            {
                Debug.LogError("Character settings data at Resources/" + CharacterSettingsDataResourcePath + ".json is invalid.");
            }

            return characterSettings;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError("Could not parse character settings data at Resources/" + CharacterSettingsDataResourcePath + ".json: " + exception.Message);
            return null;
        }
    }

    private static NamePart[] LoadNameParts(out NameReplacement[] nameReplacements)
    {
        nameReplacements = new NameReplacement[0];
        TextAsset namingPartsJson = Resources.Load<TextAsset>(NamingPartsResourcePath);
        if (namingPartsJson == null)
        {
            Debug.LogError("Could not load naming parts at Resources/" + NamingPartsResourcePath + ".json.");
            return new NamePart[0];
        }

        try
        {
            NamePartJsonCollection jsonCollection =
                JsonUtility.FromJson<NamePartJsonCollection>(namingPartsJson.text);
            if (jsonCollection == null
                || jsonCollection.nameParts == null
                || jsonCollection.nameReplacements == null)
            {
                Debug.LogError(
                    "Naming data at Resources/" + NamingPartsResourcePath
                    + ".json must contain nameParts and nameReplacements arrays.");
                return new NamePart[0];
            }

            NamePart[] nameParts = new NamePart[jsonCollection.nameParts.Length];
            for (int index = 0; index < jsonCollection.nameParts.Length; index++)
            {
                NamePartJson jsonNamePart = jsonCollection.nameParts[index];
                if (jsonNamePart == null
                    || !TryParseEnumName(jsonNamePart.type, out NamePartType type))
                {
                    Debug.LogError("Naming parts contain an invalid or null NamePartType name.");
                    return new NamePart[0];
                }

                nameParts[index] = new NamePart
                {
                    type = type,
                    value = jsonNamePart.value,
                    worksForMen = jsonNamePart.worksForMen,
                    worksForWomen = jsonNamePart.worksForWomen
                };
            }

            nameReplacements = new NameReplacement[jsonCollection.nameReplacements.Length];
            for (int index = 0; index < jsonCollection.nameReplacements.Length; index++)
            {
                NameReplacementRecord record = jsonCollection.nameReplacements[index];
                if (record == null
                    || string.IsNullOrWhiteSpace(record.searchText)
                    || record.replacementText == null)
                {
                    Debug.LogError("Naming data contains an invalid name replacement.");
                    nameReplacements = new NameReplacement[0];
                    return new NamePart[0];
                }

                nameReplacements[index] = new NameReplacement
                {
                    searchText = record.searchText,
                    replacementText = record.replacementText
                };
            }

            return nameParts;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse naming parts at Resources/" + NamingPartsResourcePath
                + ".json: " + exception.Message);
            nameReplacements = new NameReplacement[0];
            return new NamePart[0];
        }
    }

    private static ResourceDefinition[] LoadResourceDefinitions()
    {
        TextAsset definitionsJson = Resources.Load<TextAsset>(ResourceDefinitionsResourcePath);
        if (definitionsJson == null)
        {
            Debug.LogError("Could not load resource definitions at Resources/" + ResourceDefinitionsResourcePath + ".json.");
            return new ResourceDefinition[0];
        }

        try
        {
            ResourceDefinitionJsonCollection jsonCollection =
                JsonUtility.FromJson<ResourceDefinitionJsonCollection>(definitionsJson.text);
            Array resourceTypes = Enum.GetValues(typeof(ResourceType));
            if (jsonCollection == null
                || jsonCollection.resourceDefinitions == null
                || jsonCollection.resourceDefinitions.Length != resourceTypes.Length)
            {
                Debug.LogError(
                    "Resource definitions at Resources/" + ResourceDefinitionsResourcePath
                    + ".json must contain exactly one entry per ResourceType.");
                return new ResourceDefinition[0];
            }

            bool[] foundTypes = new bool[resourceTypes.Length];
            ResourceDefinition[] definitions =
                new ResourceDefinition[jsonCollection.resourceDefinitions.Length];
            for (int index = 0; index < jsonCollection.resourceDefinitions.Length; index++)
            {
                ResourceDefinitionJson jsonDefinition = jsonCollection.resourceDefinitions[index];
                if (jsonDefinition == null
                    || !TryParseEnumName(jsonDefinition.type, out ResourceType type))
                {
                    Debug.LogError("Resource definitions contain an invalid or null ResourceType entry.");
                    return new ResourceDefinition[0];
                }

                ResourceDefinition definition = new ResourceDefinition
                {
                    type = type,
                    iconIndex = jsonDefinition.iconIndex,
                    isCommunityStorageResource = jsonDefinition.isCommunityStorageResource
                };
                definitions[index] = definition;
                int enumIndex = Convert.ToInt32(definition.type);
                if (enumIndex < 0 || enumIndex >= foundTypes.Length || foundTypes[enumIndex])
                {
                    Debug.LogError("Resource definitions must contain exactly one entry for each ResourceType.");
                    return new ResourceDefinition[0];
                }

                if (definition.iconIndex < 0)
                {
                    Debug.LogError("Resource icon indices cannot be negative.");
                    return new ResourceDefinition[0];
                }

                foundTypes[enumIndex] = true;
            }

            return definitions;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse resource definitions at Resources/" + ResourceDefinitionsResourcePath
                + ".json: " + exception.Message);
            return new ResourceDefinition[0];
        }
    }

    private static ItemDefinition[] LoadItemDefinitions()
    {
        TextAsset definitionsJson = Resources.Load<TextAsset>(ItemDefinitionsResourcePath);
        if (definitionsJson == null)
        {
            Debug.LogError(
                "Could not load item definitions at Resources/"
                + ItemDefinitionsResourcePath + ".json.");
            return new ItemDefinition[0];
        }

        try
        {
            ItemDefinitionJsonCollection jsonCollection =
                JsonUtility.FromJson<ItemDefinitionJsonCollection>(definitionsJson.text);
            Array itemTypes = Enum.GetValues(typeof(VillagerItemType));
            if (jsonCollection == null
                || jsonCollection.itemDefinitions == null
                || jsonCollection.itemDefinitions.Length != itemTypes.Length)
            {
                Debug.LogError(
                    "Item definitions at Resources/" + ItemDefinitionsResourcePath
                    + ".json must contain exactly one entry per VillagerItemType.");
                return new ItemDefinition[0];
            }

            bool[] foundTypes = new bool[itemTypes.Length];
            ItemDefinition[] definitions =
                new ItemDefinition[jsonCollection.itemDefinitions.Length];
            for (int index = 0; index < jsonCollection.itemDefinitions.Length; index++)
            {
                ItemDefinitionJson jsonDefinition = jsonCollection.itemDefinitions[index];
                if (jsonDefinition == null
                    || !TryParseEnumName(jsonDefinition.type, out VillagerItemType itemType))
                {
                    Debug.LogError("Item definitions contain an invalid or null VillagerItemType entry.");
                    return new ItemDefinition[0];
                }

                int enumIndex = Convert.ToInt32(itemType);
                if (enumIndex < 0 || enumIndex >= foundTypes.Length || foundTypes[enumIndex])
                {
                    Debug.LogError("Item definitions must contain exactly one entry for each VillagerItemType.");
                    return new ItemDefinition[0];
                }

                if (jsonDefinition.iconIndex < 0)
                {
                    Debug.LogError("Item icon indices cannot be negative.");
                    return new ItemDefinition[0];
                }

                if (!IsFinitePositive(jsonDefinition.attackDamage)
                    || !IsFinitePositive(jsonDefinition.attackRange))
                {
                    Debug.LogError(
                        "Item definition for " + itemType
                        + " must define positive finite attack damage and range.");
                    return new ItemDefinition[0];
                }

                string heldSpriteKey = jsonDefinition.heldSpriteKey == null
                    ? null
                    : jsonDefinition.heldSpriteKey.Trim();
                if (string.IsNullOrWhiteSpace(heldSpriteKey))
                {
                    Debug.LogError(
                        "Item definition for " + itemType
                        + " must include a non-empty heldSpriteKey for the gendered hand-held sprite.");
                    return new ItemDefinition[0];
                }

                ResourceType harvestResourceType = default(ResourceType);
                bool hasHarvestResourceType = !string.IsNullOrWhiteSpace(jsonDefinition.harvestResourceType);
                if (hasHarvestResourceType
                    && !TryParseEnumName(jsonDefinition.harvestResourceType, out harvestResourceType))
                {
                    Debug.LogError(
                        "Item definition for " + itemType
                        + " contains an invalid harvestResourceType value.");
                    return new ItemDefinition[0];
                }

                ItemAnimationDefinitionJson animationRecord =
                    jsonDefinition.defaultAnimation;
                if (animationRecord != null
                    && animationRecord.durationSeconds == 0f
                    && (animationRecord.frames == null
                        || animationRecord.frames.Length == 0))
                {
                    animationRecord = null;
                }

                ItemAnimationDefinition defaultAnimation = null;
                if (animationRecord != null)
                {
                    if (!IsFinitePositive(animationRecord.durationSeconds)
                        || !AreValidJobAnimationFrames(animationRecord.frames))
                    {
                        Debug.LogError(
                            "Item definition for " + itemType
                            + " contains an invalid defaultAnimation; it must define positive durationSeconds "
                            + "and valid non-empty frames.");
                        return new ItemDefinition[0];
                    }

                    defaultAnimation = new ItemAnimationDefinition
                    {
                        durationSeconds = animationRecord.durationSeconds,
                        frames = animationRecord.frames
                    };
                }

                foundTypes[enumIndex] = true;
                definitions[index] = new ItemDefinition
                {
                    type = itemType,
                    iconIndex = jsonDefinition.iconIndex,
                    heldSpriteKey = heldSpriteKey,
                    attackDamage = jsonDefinition.attackDamage,
                    attackRange = jsonDefinition.attackRange,
                    hasHarvestResourceType = hasHarvestResourceType,
                    harvestResourceType = harvestResourceType,
                    defaultAnimation = defaultAnimation
                };
            }

            return definitions;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse item definitions at Resources/" + ItemDefinitionsResourcePath
                + ".json: " + exception.Message);
            return new ItemDefinition[0];
        }
    }

    private static ResourceObjectData LoadResourceObjectData()
    {
        TextAsset dataJson = Resources.Load<TextAsset>(ResourceObjectDataResourcePath);
        if (dataJson == null)
        {
            Debug.LogError(
                "Could not load resource object data at Resources/"
                + ResourceObjectDataResourcePath + ".json.");
            return new ResourceObjectData();
        }

        try
        {
            ResourceObjectDataCollection collection =
                JsonUtility.FromJson<ResourceObjectDataCollection>(dataJson.text);
            Array resourceTypes = Enum.GetValues(typeof(ResourceType));
            if (collection == null
                || collection.resourceObjects == null
                || collection.resourceObjects.Length == 0)
            {
                Debug.LogError(
                    "Resource object data must define at least one resource object.");
                return new ResourceObjectData();
            }

            ResourceObjectDefinition[] definitions =
                new ResourceObjectDefinition[collection.resourceObjects.Length];
            for (int index = 0; index < collection.resourceObjects.Length; index++)
            {
                ResourceObjectDefinitionRecord record = collection.resourceObjects[index];
                MapObjectSpawnSettings spawnSettings =
                    record != null ? record.spawnSettings : null;
                if (IsEmptyMapObjectSpawnSettings(spawnSettings))
                {
                    spawnSettings = null;
                }

                if (record == null
                    || string.IsNullOrWhiteSpace(record.id)
                    || record.stages == null
                    || record.initialStage < 1
                    || record.finalStage < record.initialStage
                    || record.finalStage > record.stages.Length
                    || string.IsNullOrWhiteSpace(record.sortingLayerName)
                    || !SortingLayer.IsValid(SortingLayer.NameToID(record.sortingLayerName))
                    || !IsFinite(record.sortingAnchorOffset.x)
                    || !IsFinite(record.sortingAnchorOffset.y)
                    || !IsFinite(record.shadowOffset.x)
                    || !IsFinite(record.shadowOffset.y)
                    || (spawnSettings != null
                        && !IsValidMapObjectSpawnSettings(spawnSettings)))
                {
                    Debug.LogError(
                        "Resource object data contains an invalid definition at index "
                        + index + " ('" + (record != null ? record.id : "<null>") + "').");
                    return new ResourceObjectData();
                }

                if (!TryParseEnumName(
                        record.occupancyMode,
                        out MapObjectOccupancyMode occupancyMode)
                    || occupancyMode == MapObjectOccupancyMode.ConfiguredCells)
                {
                    Debug.LogError(
                        "Resource object '" + record.id
                        + "' has an invalid occupancyMode.");
                    return new ResourceObjectData();
                }

                for (int previousIndex = 0; previousIndex < index; previousIndex++)
                {
                    if (string.Equals(
                            collection.resourceObjects[previousIndex].id,
                            record.id,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogError("Resource object IDs must be unique.");
                        return new ResourceObjectData();
                    }
                }

                bool hasPrimaryResourceType = false;
                ResourceType primaryResourceType = default(ResourceType);
                if (!string.IsNullOrWhiteSpace(record.primaryResourceType)
                    && !TryParseEnumName(record.primaryResourceType, out primaryResourceType))
                {
                    Debug.LogError(
                        "Resource object '" + record.id
                        + "' contains an invalid primaryResourceType.");
                    return new ResourceObjectData();
                }
                else if (!string.IsNullOrWhiteSpace(record.primaryResourceType))
                {
                    hasPrimaryResourceType = true;
                }

                ResourceObjectStageDefinition[] stages =
                    new ResourceObjectStageDefinition[record.stages.Length];
                for (int stageIndex = record.initialStage - 1;
                    stageIndex < record.finalStage;
                    stageIndex++)
                {
                    ResourceObjectStageRecord stageRecord = record.stages[stageIndex];
                    bool isFinalStage = stageIndex == record.finalStage - 1;
                    if (stageRecord == null
                        || stageRecord.visuals == null
                        || stageRecord.visuals.Length == 0
                        || stageRecord.outputs == null
                        || !IsFinitePositive(stageRecord.shadowSize.x)
                        || !IsFinitePositive(stageRecord.shadowSize.y)
                        || !IsFiniteNonNegative(stageRecord.secondsToNextStage)
                        || (!isFinalStage && stageRecord.secondsToNextStage <= 0f))
                    {
                        Debug.LogError(
                            "Resource object '" + record.id
                            + "' contains an invalid stage " + (stageIndex + 1) + ".");
                        return new ResourceObjectData();
                    }

                    ResourceObjectVisualDefinition[] visuals =
                        new ResourceObjectVisualDefinition[stageRecord.visuals.Length];
                    for (int visualIndex = 0; visualIndex < stageRecord.visuals.Length; visualIndex++)
                    {
                        ResourceObjectVisualRecord visualRecord = stageRecord.visuals[visualIndex];
                        Color visualColor = Color.white;
                        if (visualRecord == null
                            || string.IsNullOrWhiteSpace(visualRecord.spriteName)
                            || !ColorUtility.TryParseHtmlString(visualRecord.color, out visualColor))
                        {
                            Debug.LogError(
                                "Resource object '" + record.id
                                + "' has an invalid visual in stage " + (stageIndex + 1) + ".");
                            return new ResourceObjectData();
                        }

                        Sprite visualSprite = LoadResourceObjectSprite(visualRecord.spriteName);
                        if (visualSprite == null)
                        {
                            Debug.LogError(
                                "Resource object '" + record.id
                                + "' references missing sprite '" + visualRecord.spriteName + "'.");
                            return new ResourceObjectData();
                        }

                        visuals[visualIndex] = new ResourceObjectVisualDefinition
                        {
                            sprite = visualSprite,
                            color = visualColor,
                            sortingOrder = visualRecord.sortingOrder
                        };
                    }

                    ResourceOutputDefinition[] outputs =
                        new ResourceOutputDefinition[stageRecord.outputs.Length];
                    bool[] foundOutputTypes = new bool[resourceTypes.Length];
                    for (int outputIndex = 0; outputIndex < stageRecord.outputs.Length; outputIndex++)
                    {
                        ResourceOutputRecord outputRecord = stageRecord.outputs[outputIndex];
                        if (outputRecord == null
                            || !TryParseEnumName(outputRecord.type, out ResourceType type)
                            || outputRecord.fullCutAmount < 0
                            || outputRecord.bareHandAmount < 0
                            || outputRecord.bareHandAmount > outputRecord.fullCutAmount
                            || !IsFinite(outputRecord.bareHandShakeMagnitudeMultiplier)
                            || outputRecord.bareHandShakeMagnitudeMultiplier < 0f
                            || !IsFinite(outputRecord.toolShakeMagnitudeMultiplier)
                            || outputRecord.toolShakeMagnitudeMultiplier < 0f
                            || outputRecord.resourceRegenerationPerSecond < 0f
                            || !IsFinite(outputRecord.resourceRegenerationPerSecond)
                            || outputRecord.resourceRegenerationLimit < 0
                            || (outputRecord.resourceRegenerationPerSecond > 0f
                                && outputRecord.resourceRegenerationLimit <= 0))
                        {
                            Debug.LogError(
                                "Resource object '" + record.id
                                + "' contains an invalid output in stage " + (stageIndex + 1) + ".");
                            return new ResourceObjectData();
                        }

                        int typeIndex = Convert.ToInt32(type);
                        if (typeIndex < 0
                            || typeIndex >= foundOutputTypes.Length
                            || foundOutputTypes[typeIndex])
                        {
                            Debug.LogError(
                                "Resource object '" + record.id
                                + "' cannot define the same ResourceType more than once in a stage.");
                            return new ResourceObjectData();
                        }

                        bool hasOutputPrimaryResourceType = false;
                        ResourceType outputPrimaryResourceType = default(ResourceType);
                        if (!string.IsNullOrWhiteSpace(outputRecord.primaryResourceType)
                            && !TryParseEnumName(
                                outputRecord.primaryResourceType,
                                out outputPrimaryResourceType))
                        {
                            Debug.LogError(
                                "Resource object '" + record.id
                                + "' contains an invalid output.primaryResourceType.");
                            return new ResourceObjectData();
                        }
                        else if (!string.IsNullOrWhiteSpace(outputRecord.primaryResourceType))
                        {
                            hasOutputPrimaryResourceType = true;
                        }

                        Sprite outputSprite = null;
                        Color outputColor = Color.white;
                        if (!string.IsNullOrWhiteSpace(outputRecord.visualSpriteName))
                        {
                            if (!ColorUtility.TryParseHtmlString(
                                    outputRecord.visualColor,
                                    out outputColor))
                            {
                                Debug.LogError(
                                    "Resource object '" + record.id
                                    + "' has an invalid output visual color.");
                                return new ResourceObjectData();
                            }

                            outputSprite = LoadResourceObjectSprite(outputRecord.visualSpriteName);
                            if (outputSprite == null)
                            {
                                Debug.LogError(
                                    "Resource object '" + record.id
                                    + "' references missing sprite '"
                                    + outputRecord.visualSpriteName + "'.");
                                return new ResourceObjectData();
                            }
                        }

                        if (!hasPrimaryResourceType && hasOutputPrimaryResourceType)
                        {
                            primaryResourceType = outputPrimaryResourceType;
                            hasPrimaryResourceType = true;
                        }

                        if (!hasPrimaryResourceType)
                        {
                            primaryResourceType = type;
                            hasPrimaryResourceType = true;
                        }

                        foundOutputTypes[typeIndex] = true;
                        outputs[outputIndex] = new ResourceOutputDefinition
                        {
                            type = type,
                            primaryResourceType = outputPrimaryResourceType,
                            primaryResourceTypeWasExplicitlySet = hasOutputPrimaryResourceType,
                            visualSprite = outputSprite,
                            visualColor = outputColor,
                            visualSortingOrder = outputRecord.visualSortingOrder,
                            fullCutAmount = outputRecord.fullCutAmount,
                            bareHandAmount = outputRecord.bareHandAmount,
                            bareHandShakeMagnitudeMultiplier = outputRecord.bareHandShakeMagnitudeMultiplier,
                            toolShakeMagnitudeMultiplier = outputRecord.toolShakeMagnitudeMultiplier,
                            interactionOffset = outputRecord.interactionOffset,
                            resourceRegenerationPerSecond = outputRecord.resourceRegenerationPerSecond,
                            resourceRegenerationLimit = outputRecord.resourceRegenerationLimit
                        };
                    }

                    stages[stageIndex] = new ResourceObjectStageDefinition
                    {
                        visuals = visuals,
                        outputs = outputs,
                        hasShadow = stageRecord.hasShadow,
                        shadowSize = stageRecord.shadowSize,
                        secondsToNextStage = stageRecord.secondsToNextStage
                    };
                }

                if (!hasPrimaryResourceType)
                {
                    Debug.LogError(
                        "Resource object '" + record.id
                        + "' must define a primaryResourceType or at least one stage output.");
                    return new ResourceObjectData();
                }

                definitions[index] = new ResourceObjectDefinition
                {
                    id = record.id,
                    primaryResourceType = primaryResourceType,
                    primaryResourceTypeWasExplicitlySet = hasPrimaryResourceType,
                    spawnSettings = spawnSettings,
                    occupancyMode = occupancyMode,
                    sortingAnchorOffset = record.sortingAnchorOffset,
                    sortingLayerName = record.sortingLayerName,
                    shadowOffset = record.shadowOffset,
                    initialStage = record.initialStage,
                    finalStage = record.finalStage,
                    stages = stages
                };
            }

            return new ResourceObjectData
            {
                resourceObjects = definitions
            };
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse resource object data at Resources/"
                + ResourceObjectDataResourcePath + ".json: " + exception.Message);
            return new ResourceObjectData();
        }
    }

    private static EnvironmentObjectData LoadEnvironmentObjectData()
    {
        TextAsset dataJson = Resources.Load<TextAsset>(EnvironmentObjectDataResourcePath);
        if (dataJson == null)
        {
            Debug.LogError(
                "Could not load environment object data at Resources/"
                + EnvironmentObjectDataResourcePath + ".json.");
            return new EnvironmentObjectData();
        }

        try
        {
            EnvironmentObjectDataCollection collection =
                JsonUtility.FromJson<EnvironmentObjectDataCollection>(dataJson.text);
            if (collection == null
                || collection.environmentObjects == null
                || collection.environmentObjects.Length == 0)
            {
                Debug.LogError(
                    "Environment object data must define at least one environment object.");
                return new EnvironmentObjectData();
            }

            EnvironmentObjectDefinition[] definitions =
                new EnvironmentObjectDefinition[collection.environmentObjects.Length];
            for (int index = 0; index < collection.environmentObjects.Length; index++)
            {
                EnvironmentObjectDefinitionRecord record =
                    collection.environmentObjects[index];
                MapObjectSpawnSettings spawnSettings =
                    record != null ? record.spawnSettings : null;
                if (IsEmptyMapObjectSpawnSettings(spawnSettings))
                {
                    spawnSettings = null;
                }

                if (record == null
                    || string.IsNullOrWhiteSpace(record.id)
                    || record.stages == null
                    || record.initialStage < 1
                    || record.finalStage < record.initialStage
                    || record.finalStage > record.stages.Length
                    || string.IsNullOrWhiteSpace(record.sortingLayerName)
                    || !SortingLayer.IsValid(SortingLayer.NameToID(record.sortingLayerName))
                    || !IsFinite(record.sortingAnchorOffset.x)
                    || !IsFinite(record.sortingAnchorOffset.y)
                    || (spawnSettings != null
                        && !IsValidMapObjectSpawnSettings(spawnSettings)))
                {
                    Debug.LogError(
                        "Environment object data contains an invalid definition at index "
                        + index + " ('" + (record != null ? record.id : "<null>") + "').");
                    return new EnvironmentObjectData();
                }

                if (!TryParseEnumName(
                        record.placementMode,
                        out EnvironmentObjectPlacementMode placementMode)
                    || !TryParseEnumName(
                        record.occupancyMode,
                        out MapObjectOccupancyMode occupancyMode))
                {
                    Debug.LogError(
                        "Environment object '" + record.id
                        + "' has an invalid placementMode or occupancyMode.");
                    return new EnvironmentObjectData();
                }

                if (placementMode == EnvironmentObjectPlacementMode.RiverCrossing
                    && spawnSettings != null
                    && spawnSettings.runtimeSpawning != null
                    && spawnSettings.runtimeSpawning.maximumTotalAmount > 0)
                {
                    Debug.LogError(
                        "River-crossing environment objects cannot use runtime spawning "
                        + "because saved worlds do not retain generated river centerlines.");
                    return new EnvironmentObjectData();
                }

                if ((placementMode == EnvironmentObjectPlacementMode.RiverCrossing
                        && record.riverCrossingSpanCells <= 0)
                    || (placementMode != EnvironmentObjectPlacementMode.RiverCrossing
                        && record.riverCrossingSpanCells != 0))
                {
                    Debug.LogError(
                        "Environment object '" + record.id
                        + "' has an invalid riverCrossingSpanCells setting.");
                    return new EnvironmentObjectData();
                }

                for (int previousIndex = 0; previousIndex < index; previousIndex++)
                {
                    if (string.Equals(
                            collection.environmentObjects[previousIndex].id,
                            record.id,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogError("Environment object IDs must be unique.");
                        return new EnvironmentObjectData();
                    }
                }

                EnvironmentObjectStageDefinition[] stages =
                    new EnvironmentObjectStageDefinition[record.stages.Length];
                for (int stageIndex = record.initialStage - 1;
                    stageIndex < record.finalStage;
                    stageIndex++)
                {
                    EnvironmentObjectStageRecord stageRecord = record.stages[stageIndex];
                    bool isFinalStage = stageIndex == record.finalStage - 1;
                    if (stageRecord == null
                        || stageRecord.visuals == null
                        || stageRecord.visuals.Length == 0
                        || !IsFiniteNonNegative(stageRecord.secondsToNextStage)
                        || (!isFinalStage && stageRecord.secondsToNextStage <= 0f))
                    {
                        Debug.LogError(
                            "Environment object '" + record.id
                            + "' contains an invalid stage " + (stageIndex + 1) + ".");
                        return new EnvironmentObjectData();
                    }

                    string[] occupancyMaskRows = null;
                    if (occupancyMode == MapObjectOccupancyMode.ConfiguredCells)
                    {
                        if (!TryParseEnvironmentObjectOccupancyMask(
                                stageRecord.occupancyMask,
                                out occupancyMaskRows))
                        {
                            Debug.LogError(
                                "Environment object '" + record.id
                                + "' has an invalid occupancy mask in stage "
                                + (stageIndex + 1) + ".");
                            return new EnvironmentObjectData();
                        }
                    }
                    // JsonUtility may create an empty nested record when the JSON omits it.
                    else if (stageRecord.occupancyMask != null
                        && (stageRecord.occupancyMask.originOffset != Vector2Int.zero
                            || (stageRecord.occupancyMask.rows != null
                                && stageRecord.occupancyMask.rows.Length > 0)))
                    {
                        Debug.LogError(
                            "Environment object '" + record.id
                            + "' contains occupancy-mask data but does not use ConfiguredCells.");
                        return new EnvironmentObjectData();
                    }

                    Sprite shadowSprite = null;
                    if (!string.IsNullOrWhiteSpace(stageRecord.shadowSpriteName))
                    {
                        shadowSprite =
                            LoadEnvironmentObjectSprite(stageRecord.shadowSpriteName);
                        if (shadowSprite == null)
                        {
                            Debug.LogError(
                                "Environment object '" + record.id
                                + "' references missing shadow sprite '"
                                + stageRecord.shadowSpriteName + "'.");
                            return new EnvironmentObjectData();
                        }
                    }

                    EnvironmentObjectVisualDefinition[] visuals =
                        new EnvironmentObjectVisualDefinition[stageRecord.visuals.Length];
                    for (int visualIndex = 0;
                        visualIndex < stageRecord.visuals.Length;
                        visualIndex++)
                    {
                        EnvironmentObjectVisualRecord visualRecord =
                            stageRecord.visuals[visualIndex];
                        Color visualColor = Color.white;
                        if (visualRecord == null
                            || string.IsNullOrWhiteSpace(visualRecord.spriteName)
                            || !ColorUtility.TryParseHtmlString(
                                visualRecord.color,
                                out visualColor))
                        {
                            Debug.LogError(
                                "Environment object '" + record.id
                                + "' has an invalid visual in stage "
                                + (stageIndex + 1) + ".");
                            return new EnvironmentObjectData();
                        }

                        Sprite visualSprite =
                            LoadEnvironmentObjectSprite(visualRecord.spriteName);
                        if (visualSprite == null)
                        {
                            Debug.LogError(
                                "Environment object '" + record.id
                                + "' references missing sprite '"
                                + visualRecord.spriteName + "'.");
                            return new EnvironmentObjectData();
                        }

                        visuals[visualIndex] = new EnvironmentObjectVisualDefinition
                        {
                            sprite = visualSprite,
                            color = visualColor,
                            sortingOrder = visualRecord.sortingOrder
                        };
                    }

                    stages[stageIndex] = new EnvironmentObjectStageDefinition
                    {
                        shadowSprite = shadowSprite,
                        visuals = visuals,
                        occupancyMaskRows = occupancyMaskRows,
                        occupancyMaskOffset = stageRecord.occupancyMask != null
                            ? stageRecord.occupancyMask.originOffset
                            : Vector2Int.zero,
                        secondsToNextStage = stageRecord.secondsToNextStage
                    };
                }

                definitions[index] = new EnvironmentObjectDefinition
                {
                    id = record.id,
                    spawnSettings = spawnSettings,
                    placementMode = placementMode,
                    riverCrossingSpanCells = record.riverCrossingSpanCells,
                    occupancyMode = occupancyMode,
                    sortingAnchorOffset = record.sortingAnchorOffset,
                    sortingLayerName = record.sortingLayerName,
                    initialStage = record.initialStage,
                    finalStage = record.finalStage,
                    stages = stages
                };
            }

            return new EnvironmentObjectData
            {
                environmentObjects = definitions
            };
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(
                "Could not parse environment object data at Resources/"
                + EnvironmentObjectDataResourcePath + ".json: "
                + exception.Message);
            return new EnvironmentObjectData();
        }
    }

    private static Sprite LoadEnvironmentObjectSprite(string spriteName)
    {
        if (string.IsNullOrWhiteSpace(spriteName))
        {
            return null;
        }

        string resourcePath = EnvironmentObjectSpriteResourcePath;
        string spriteAssetName = spriteName;
        int separatorIndex = spriteName.LastIndexOf('/');
        if (separatorIndex > 0 && separatorIndex < spriteName.Length - 1)
        {
            resourcePath += "/" + spriteName.Substring(0, separatorIndex);
            spriteAssetName = spriteName.Substring(separatorIndex + 1);
        }

        Sprite[] sprites = Resources.LoadAll<Sprite>(resourcePath);
        foreach (Sprite candidate in sprites)
        {
            if (candidate != null
                && string.Equals(
                    candidate.name,
                    spriteAssetName,
                    StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        return Resources.Load<Sprite>(resourcePath + "/" + spriteAssetName);
    }

    private static bool TryParseEnvironmentObjectOccupancyMask(
        EnvironmentObjectOccupancyMaskRecord mask,
        out string[] rows)
    {
        rows = null;
        if (mask == null || mask.rows == null || mask.rows.Length == 0)
        {
            return false;
        }

        int rowWidth = mask.rows[0] != null ? mask.rows[0].Length : 0;
        if (rowWidth == 0)
        {
            return false;
        }

        for (int rowIndex = 0; rowIndex < mask.rows.Length; rowIndex++)
        {
            string row = mask.rows[rowIndex];
            if (row == null || row.Length != rowWidth)
            {
                return false;
            }

            for (int columnIndex = 0; columnIndex < row.Length; columnIndex++)
            {
                char cellMarker = row[columnIndex];
                if (cellMarker != '.' && cellMarker != '#')
                {
                    return false;
                }

            }
        }

        bool hasOccupiedCell = false;
        foreach (string row in mask.rows)
        {
            if (row.IndexOf('#') >= 0)
            {
                hasOccupiedCell = true;
                break;
            }
        }

        rows = hasOccupiedCell ? (string[])mask.rows.Clone() : null;
        return hasOccupiedCell;
    }

    private static Sprite LoadResourceObjectSprite(string spriteName)
    {
        int separatorIndex = spriteName.LastIndexOf('/');
        if (separatorIndex > 0 && separatorIndex < spriteName.Length - 1)
        {
            string atlasPath = ResourceObjectSpriteResourcePath
                + "/"
                + spriteName.Substring(0, separatorIndex);
            string subSpriteName = spriteName.Substring(separatorIndex + 1);
            Sprite[] atlasSprites = Resources.LoadAll<Sprite>(atlasPath);
            foreach (Sprite candidate in atlasSprites)
            {
                if (candidate != null
                    && string.Equals(candidate.name, subSpriteName, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }

            return null;
        }

        Sprite sprite = Resources.Load<Sprite>(ResourceObjectSpriteResourcePath + "/" + spriteName);
        if (sprite != null)
        {
            return sprite;
        }

        return null;
    }

    private static bool IsValidMapObjectSpawnSettings(MapObjectSpawnSettings settings)
    {
        return settings.count >= 0
            && IsFiniteNonNegative(settings.edgePadding)
            && IsFiniteNonNegative(settings.minimumSpacing)
            && settings.placementAttemptsPerObject > 0
            && IsFinite(settings.visualOffset.x)
            && IsFinite(settings.visualOffset.y)
            && IsFinitePositive(settings.scaleRange.x)
            && IsFinitePositive(settings.scaleRange.y)
            && settings.scaleRange.y >= settings.scaleRange.x
            && (settings.runtimeSpawning == null
                || (settings.runtimeSpawning.maximumTotalAmount == 0
                    && IsFiniteNonNegative(settings.runtimeSpawning.spawnIntervalSeconds))
                || (IsFinitePositive(settings.runtimeSpawning.spawnIntervalSeconds)
                    && settings.runtimeSpawning.maximumTotalAmount >= settings.count));
    }

    private static bool IsEmptyMapObjectSpawnSettings(MapObjectSpawnSettings settings)
    {
        return settings != null
            && settings.count == 0
            && settings.edgePadding == 0f
            && settings.minimumSpacing == 0f
            && settings.placementAttemptsPerObject == 0
            && !settings.randomizeRotation
            && settings.visualOffset == Vector2.zero
            && (settings.scaleRange == Vector2.zero
                || settings.scaleRange == Vector2.one)
            && settings.randomSeed == 0
            && settings.runtimeSpawning == null;
    }

    private static GameSettingsCollection LoadGameSettings()
    {
        TextAsset settingsJson = Resources.Load<TextAsset>(GameSettingsResourcePath);
        if (settingsJson == null)
        {
            Debug.LogError("Could not load settings at Resources/" + GameSettingsResourcePath + ".json.");
            return new GameSettingsCollection();
        }

        try
        {
            GameSettingsJsonCollection jsonSettings =
                JsonUtility.FromJson<GameSettingsJsonCollection>(settingsJson.text);
            if (jsonSettings == null
                || jsonSettings.uiSettings == null
                || jsonSettings.calendarSettings == null
                || jsonSettings.mapSettings == null
                || jsonSettings.mapSettings.waterGenerationSettings == null
                || jsonSettings.mapSettings.waterVisualSettings == null
                || jsonSettings.playerSettings == null
                || jsonSettings.houseSettings == null
                || jsonSettings.communityStorageSettings == null
                || jsonSettings.droppedLootSettings == null
                || jsonSettings.villagerSettings == null
                || jsonSettings.resourceSettings == null
                || jsonSettings.combatSettings == null
                || jsonSettings.smiteSettings == null
                || jsonSettings.haulerSettings == null
                || jsonSettings.stoneCraftingByproductSettings == null)
            {
                Debug.LogError(
                    "Settings at Resources/" + GameSettingsResourcePath
                    + ".json must include uiSettings, calendarSettings, mapSettings with waterGenerationSettings "
                    + "and waterVisualSettings, playerSettings, houseSettings, "
                    + "communityStorageSettings, droppedLootSettings, villagerSettings, "
                    + "resourceSettings, combatSettings, smiteSettings, haulerSettings, and "
                    + "stoneCraftingByproductSettings.");
                return new GameSettingsCollection();
            }

            if (!IsFinitePositive(jsonSettings.calendarSettings.dayDurationSeconds)
                || !IsFinitePositive(jsonSettings.calendarSettings.nightDurationSeconds)
                || float.IsNaN(jsonSettings.calendarSettings.nightOverlayOpacity)
                || float.IsInfinity(jsonSettings.calendarSettings.nightOverlayOpacity)
                || jsonSettings.calendarSettings.nightOverlayOpacity < 0f
                || jsonSettings.calendarSettings.nightOverlayOpacity > 1f
                || jsonSettings.calendarSettings.daysPerSeason <= 0)
            {
                Debug.LogError(
                    "Calendar settings must have positive day and night durations, an overlay opacity from 0 to 1, and at least one day per season.");
                return new GameSettingsCollection();
            }

            if (jsonSettings.houseSettings.baseHouseCosts == null)
            {
                Debug.LogError("House settings must define baseHouseCosts with named resource types.");
                return new GameSettingsCollection();
            }

            Array resourceTypes = Enum.GetValues(typeof(ResourceType));
            ResourceInitialAmount[] initialResourceAmounts =
                new ResourceInitialAmount[resourceTypes.Length];
            bool[] foundInitialAmounts = new bool[resourceTypes.Length];
            for (int index = 0; index < resourceTypes.Length; index++)
            {
                ResourceType resourceType = (ResourceType)resourceTypes.GetValue(index);
                initialResourceAmounts[index] = new ResourceInitialAmount
                {
                    type = resourceType,
                    initialAmount = 0
                };
            }

            ResourceInitialAmountRecord[] configuredInitialAmounts =
                jsonSettings.playerSettings.initialResourceAmounts;
            for (int index = 0;
                configuredInitialAmounts != null && index < configuredInitialAmounts.Length;
                index++)
            {
                ResourceInitialAmountRecord record =
                    configuredInitialAmounts[index];
                if (record == null
                    || !TryParseEnumName(record.type, out ResourceType resourceType)
                    || record.initialAmount < 0)
                {
                    Debug.LogError("Player resource starting amounts contain an invalid entry.");
                    return new GameSettingsCollection();
                }

                int resourceIndex = Convert.ToInt32(resourceType);
                if (resourceIndex < 0
                    || resourceIndex >= foundInitialAmounts.Length
                    || foundInitialAmounts[resourceIndex])
                {
                    Debug.LogError(
                        "Player resource starting amounts must define each ResourceType exactly once.");
                    return new GameSettingsCollection();
                }

                foundInitialAmounts[resourceIndex] = true;
                initialResourceAmounts[resourceIndex] = new ResourceInitialAmount
                {
                    type = resourceType,
                    initialAmount = record.initialAmount
                };
            }

            ResourceCost[] houseCosts = new ResourceCost[jsonSettings.houseSettings.baseHouseCosts.Length];
            for (int index = 0; index < jsonSettings.houseSettings.baseHouseCosts.Length; index++)
            {
                ResourceCostJson jsonCost = jsonSettings.houseSettings.baseHouseCosts[index];
                if (jsonCost == null
                    || !TryParseEnumName(jsonCost.resourceType, out ResourceType resourceType))
                {
                    Debug.LogError("House resource costs must use valid named ResourceType values.");
                    return new GameSettingsCollection();
                }

                houseCosts[index] = new ResourceCost
                {
                    resourceType = resourceType,
                    amount = jsonCost.amount
                };
            }

            HouseSettingsJson jsonHouseSettings = jsonSettings.houseSettings;
            CommunityStorageSettingsJson jsonCommunityStorageSettings =
                jsonSettings.communityStorageSettings;
            if (jsonCommunityStorageSettings.dimensions.x <= 0
                || jsonCommunityStorageSettings.dimensions.y <= 0
                || jsonCommunityStorageSettings.maximumAmountPerStorage <= 0
                || jsonCommunityStorageSettings.unitsPerAdditionalIcon <= 0)
            {
                Debug.LogError(
                    "Community storage settings must define positive dimensions, a positive per-storage capacity, "
                    + "and a positive unitsPerAdditionalIcon.");
                return new GameSettingsCollection();
            }

            DroppedLootSettings jsonDroppedLootSettings = jsonSettings.droppedLootSettings;
            if (!IsFinitePositive(jsonDroppedLootSettings.lifetimeSeconds)
                || !IsFinitePositive(jsonDroppedLootSettings.pickupDistance)
                || !IsFiniteNonNegative(jsonDroppedLootSettings.manaCostPerGridCell))
            {
                Debug.LogError(
                    "Dropped loot settings must define a positive lifetime and pickup distance, "
                    + "and a finite, non-negative mana cost per grid cell.");
                return new GameSettingsCollection();
            }

            SmiteSettings jsonSmiteSettings = jsonSettings.smiteSettings;
            if (jsonSmiteSettings.manaCost < 0
                || !IsFiniteNonNegative(jsonSmiteSettings.minimumDamage)
                || !IsFinitePositive(jsonSmiteSettings.maximumDamage)
                || jsonSmiteSettings.maximumDamage < jsonSmiteSettings.minimumDamage
                || !IsFinitePositive(jsonSmiteSettings.areaRadiusCells)
                || jsonSmiteSettings.knockbackCells < 0
                || !IsFinitePositive(jsonSmiteSettings.animationFrameDurationSeconds)
                || !IsFinitePositive(jsonSmiteSettings.animationScale))
            {
                Debug.LogError(
                    "Smite settings must define a non-negative Mana cost and knockback distance, "
                    + "a finite damage range with a non-negative minimum and a maximum at least "
                    + "as large as the minimum, and positive area radius, animation frame duration, "
                    + "and animation scale.");
                return new GameSettingsCollection();
            }

            HaulerSettings jsonHaulerSettings = jsonSettings.haulerSettings;
            if (jsonHaulerSettings.foodUnitsPerBatchStep <= 0
                || !IsFinitePositive(jsonHaulerSettings.searchRetrySeconds))
            {
                Debug.LogError(
                    "Hauler settings must define a positive food batch scaling step "
                    + "and search retry interval.");
                return new GameSettingsCollection();
            }

            StoneCraftingByproductSettings jsonStoneCraftingByproductSettings =
                jsonSettings.stoneCraftingByproductSettings;
            if (!IsFiniteNonNegative(jsonStoneCraftingByproductSettings.copperChance)
                || jsonStoneCraftingByproductSettings.copperChance > 1f
                || !IsFiniteNonNegative(jsonStoneCraftingByproductSettings.tinChance)
                || jsonStoneCraftingByproductSettings.tinChance > 1f)
            {
                Debug.LogError(
                    "Stone crafting byproduct chances must be finite values between zero and one.");
                return new GameSettingsCollection();
            }

            GameSettingsCollection settings = new GameSettingsCollection
            {
                uiSettings = jsonSettings.uiSettings,
                calendarSettings = jsonSettings.calendarSettings,
                mapSettings = jsonSettings.mapSettings,
                playerSettings = new PlayerSettings
                {
                    initialVillagerCount = jsonSettings.playerSettings.initialVillagerCount,
                    summonVillagerManaCost = jsonSettings.playerSettings.summonVillagerManaCost,
                    summonVillagerManaCostIncrement =
                        jsonSettings.playerSettings.summonVillagerManaCostIncrement,
                    manaGainIntervalSeconds = jsonSettings.playerSettings.manaGainIntervalSeconds,
                    manaGainAmount = jsonSettings.playerSettings.manaGainAmount,
                    initialResourceAmounts = initialResourceAmounts
                },
                houseSettings = new HouseSettings
                {
                    storageCapacity = jsonHouseSettings.storageCapacity,
                    defaultHouseDimensions = jsonHouseSettings.defaultHouseDimensions,
                    baseHouseCosts = houseCosts,
                    firstConstructionDurationSeconds = jsonHouseSettings.firstConstructionDurationSeconds,
                    constructionBreakDurationSeconds = jsonHouseSettings.constructionBreakDurationSeconds,
                    secondConstructionDurationSeconds = jsonHouseSettings.secondConstructionDurationSeconds,
                    hammerMotionDurationSeconds = jsonHouseSettings.hammerMotionDurationSeconds,
                    hammerPauseDurationSeconds = jsonHouseSettings.hammerPauseDurationSeconds,
                    productionProgressBarOffsetFromTop =
                        jsonHouseSettings.productionProgressBarOffsetFromTop,
                    hammerHitPositions = jsonHouseSettings.hammerHitPositions
                },
                communityStorageSettings = new CommunityStorageSettings
                {
                    dimensions = jsonCommunityStorageSettings.dimensions,
                    maximumAmountPerStorage = jsonCommunityStorageSettings.maximumAmountPerStorage,
                    unitsPerAdditionalIcon = jsonCommunityStorageSettings.unitsPerAdditionalIcon
                },
                droppedLootSettings = new DroppedLootSettings
                {
                    lifetimeSeconds = jsonDroppedLootSettings.lifetimeSeconds,
                    pickupDistance = jsonDroppedLootSettings.pickupDistance,
                    manaCostPerGridCell = jsonDroppedLootSettings.manaCostPerGridCell
                },
                villagerSettings = jsonSettings.villagerSettings,
                resourceSettings = jsonSettings.resourceSettings,
                combatSettings = jsonSettings.combatSettings,
                smiteSettings = jsonSmiteSettings,
                haulerSettings = jsonHaulerSettings,
                stoneCraftingByproductSettings = jsonStoneCraftingByproductSettings
            };

            if (settings.villagerSettings.villagerScaleSettings == null
                || !IsValidScaleModifierRange(settings.villagerSettings.villagerScaleSettings.male)
                || !IsValidScaleModifierRange(settings.villagerSettings.villagerScaleSettings.female))
            {
                Debug.LogError(
                    "Villager scale settings must define positive minimum and maximum x/y modifiers "
                    + "for both genders, with each minimum no greater than its maximum.");
                return new GameSettingsCollection();
            }

            if (settings.uiSettings.villagerIndicatorSize.x <= 0f
                || settings.uiSettings.villagerIndicatorSize.y <= 0f
                || settings.uiSettings.villagerIndicatorEdgeInset < 0f
                || !IsFinite(settings.uiSettings.damagePopupWorldOffset.x)
                || !IsFinite(settings.uiSettings.damagePopupWorldOffset.y)
                || !IsFinitePositive(settings.uiSettings.damagePopupRiseSpeedPixelsPerSecond)
                || !IsFinitePositive(settings.uiSettings.damagePopupDurationSeconds)
                || !IsFinitePositive(settings.uiSettings.damagePopupFontSize)
                || settings.uiSettings.messageHistoryLimit <= 0
                || settings.uiSettings.messageVisibleCount <= 0
                || settings.uiSettings.messageVisibleCount
                    > settings.uiSettings.messageHistoryLimit
                || !IsFinitePositive(settings.uiSettings.quickMessageDurationSeconds)
                || !IsFinite(settings.uiSettings.damagePopupColor.r)
                || !IsFinite(settings.uiSettings.damagePopupColor.g)
                || !IsFinite(settings.uiSettings.damagePopupColor.b)
                || !IsFinite(settings.uiSettings.damagePopupColor.a)
                || !IsFinitePositive(settings.uiSettings.uiIconScaleOnWorld))
            {
                Debug.LogError(
                    "Settings at Resources/" + GameSettingsResourcePath
                    + ".json must define a positive villagerIndicatorSize and uiIconScaleOnWorld, "
                    + "positive damage-popup timing, rise speed, and font size, finite damage-popup "
                    + "color and offset, a non-negative villagerIndicatorEdgeInset, and positive "
                    + "messageHistoryLimit and messageVisibleCount no greater than the history limit, "
                    + "and a positive quickMessageDurationSeconds.");
                return new GameSettingsCollection();
            }

            WaterGenerationSettings waterSettings =
                settings.mapSettings.waterGenerationSettings;
            WaterVisualSettings waterVisualSettings =
                settings.mapSettings.waterVisualSettings;
            if (!IsFinitePositive(settings.mapSettings.mapSize.x)
                || !IsFinitePositive(settings.mapSettings.mapSize.y)
                || !IsFinitePositive(settings.mapSettings.gridCellSize)
                || waterSettings == null
                || waterSettings.edgeWaterWidthCells <= 0
                || waterSettings.edgeWaterWidthCells > 512
                || waterSettings.edgeCoveragePercentPerEdge < 0
                || waterSettings.edgeCoveragePercentPerEdge > 100
                || waterSettings.riverCount < 0
                || waterSettings.riverCount > 50
                || waterSettings.minimumRiverWidthCells <= 0
                || waterSettings.maximumRiverWidthCells > 128
                || waterSettings.maximumRiverWidthCells < waterSettings.minimumRiverWidthCells
                || waterSettings.riverMeanderAmplitudeCells < 0
                || waterSettings.riverMeanderAmplitudeCells > 512
                || waterSettings.riverControlPointCount < 1
                || waterSettings.riverControlPointCount > 32
                || waterVisualSettings == null
                || !IsFinitePositive(waterVisualSettings.patternWorldWidth)
                || !IsFiniteNonNegative(waterVisualSettings.verticalScrollSpeed)
                || !IsFiniteNonNegative(waterVisualSettings.mainLayerOpacity)
                || waterVisualSettings.mainLayerOpacity > 1f
                || !IsFiniteNonNegative(waterVisualSettings.spumeLayerOpacity)
                || waterVisualSettings.spumeLayerOpacity > 1f
                || settings.mapSettings.roadMovementSpeedMultiplier < 1f
                || settings.mapSettings.roadTileSpacing <= 0f
                || !IsFiniteNonNegative(settings.mapSettings.roadMovementBonusRange)
                || settings.mapSettings.manaCostPerKeyPoint < 0
                || !IsFinitePositive(settings.mapSettings.stuckMovementTimeoutSeconds)
                || !IsFinitePositive(
                    settings.mapSettings.movingDestinationReplanThresholdCells)
                || !IsFinitePositive(
                    settings.mapSettings.pathfindingRequestIntervalSeconds)
                || !IsFinitePositive(
                    settings.mapSettings.combatPathfindingRequestCooldownSeconds)
                || settings.mapSettings.targetPathSearchCandidateLimit <= 0
                || !IsFinitePositive(settings.mapSettings.targetPathDetourRatio)
                || settings.mapSettings.targetPathDetourRatio < 1f)
            {
                Debug.LogError(
                    "Settings at Resources/" + GameSettingsResourcePath
                    + ".json must define a positive mapSize, gridCellSize, and water pattern width; "
                    + "non-negative water animation speed and water layer opacity values from 0 to 1; valid water-generation "
                    + "settings, a roadMovementSpeedMultiplier of at least 1, a positive roadTileSpacing, "
                    + "a finite non-negative roadMovementBonusRange, a non-negative manaCostPerKeyPoint, "
                    + "a positive stuckMovementTimeoutSeconds, and a positive "
                    + "movingDestinationReplanThresholdCells, pathfindingRequestIntervalSeconds, "
                    + "and combatPathfindingRequestCooldownSeconds, "
                    + "a positive targetPathSearchCandidateLimit, and a targetPathDetourRatio of at least 1.");
                return new GameSettingsCollection();
            }

            if (settings.playerSettings.initialVillagerCount < 0)
            {
                Debug.LogError(
                    "Settings at Resources/" + GameSettingsResourcePath
                    + ".json cannot have a negative initialVillagerCount. Using the default value of 8.");
                settings.playerSettings.initialVillagerCount = 8;
            }

            if (settings.playerSettings.summonVillagerManaCost < 0)
            {
                Debug.LogError(
                    "Settings at Resources/" + GameSettingsResourcePath
                    + ".json must define a non-negative summonVillagerManaCost.");
                return new GameSettingsCollection();
            }

            if (settings.playerSettings.summonVillagerManaCostIncrement < 0)
            {
                Debug.LogError(
                    "Settings at Resources/" + GameSettingsResourcePath
                    + ".json must define a non-negative summonVillagerManaCostIncrement.");
                return new GameSettingsCollection();
            }

            if ((long)settings.playerSettings.summonVillagerManaCost
                + settings.playerSettings.summonVillagerManaCostIncrement > int.MaxValue)
            {
                Debug.LogError(
                    "The summon-villager base mana cost plus its increment must fit in an integer.");
                return new GameSettingsCollection();
            }

            if (settings.houseSettings.defaultHouseDimensions.x <= 0
                || settings.houseSettings.defaultHouseDimensions.y <= 0
                || settings.houseSettings.storageCapacity <= 0
                || settings.houseSettings.firstConstructionDurationSeconds <= 0f
                || settings.houseSettings.constructionBreakDurationSeconds <= 0f
                || settings.houseSettings.secondConstructionDurationSeconds <= 0f
                || settings.houseSettings.hammerMotionDurationSeconds <= 0f
                || settings.houseSettings.hammerPauseDurationSeconds < 0f
                || !IsFinite(settings.houseSettings.productionProgressBarOffsetFromTop.x)
                || !IsFinite(settings.houseSettings.productionProgressBarOffsetFromTop.y)
                || !IsFinite(settings.houseSettings.productionProgressBarOffsetFromTop.z)
                || !AreValidGenderedArmMotionPoints(settings.houseSettings.hammerHitPositions)
                || settings.houseSettings.baseHouseCosts == null
                || settings.houseSettings.baseHouseCosts.Length == 0)
            {
                Debug.LogError(
                    "House settings must define positive storage capacity, dimensions and construction times, "
                    + "non-negative break/hammer pauses, "
                    + "a finite productionProgressBarOffsetFromTop, male and female hammer positions, "
                    + "and at least one resource cost.");
                return new GameSettingsCollection();
            }

            bool[] configuredHouseCosts = new bool[Enum.GetValues(typeof(ResourceType)).Length];
            foreach (ResourceCost cost in settings.houseSettings.baseHouseCosts)
            {
                if (cost == null
                    || !Enum.IsDefined(typeof(ResourceType), cost.resourceType)
                    || cost.amount <= 0)
                {
                    Debug.LogError("House resource costs must use valid resource types and positive amounts.");
                    return new GameSettingsCollection();
                }

                int resourceIndex = Convert.ToInt32(cost.resourceType);
                if (resourceIndex < 0
                    || resourceIndex >= configuredHouseCosts.Length
                    || configuredHouseCosts[resourceIndex])
                {
                    Debug.LogError("House resource costs must contain at most one entry per ResourceType.");
                    return new GameSettingsCollection();
                }

                configuredHouseCosts[resourceIndex] = true;
            }

            VillagerSettings villagerSettings = settings.villagerSettings;
            if (villagerSettings.idleBehaviorDuration <= 0f
                || villagerSettings.explorationRadiusCells <= 0
                || villagerSettings.combatHelpCallRangeCells < 0
                || villagerSettings.roadDetectionDistance < 0f
                || villagerSettings.roadSearchDistance < villagerSettings.roadDetectionDistance
                || villagerSettings.runningSpeed <= 0f
                || villagerSettings.reactionTimeRange.x < 0f
                || villagerSettings.reactionTimeRange.y < villagerSettings.reactionTimeRange.x
                || villagerSettings.hungerIncreasePerSecond <= 0f
                || villagerSettings.fatigueIncreasePerSecond <= 0f
                || villagerSettings.fatigueRecoveryPerSecond <= 0f
                || !IsFinitePositive(villagerSettings.healthRecoveryPerSecond)
                || !IsFinitePositive(villagerSettings.lowHealthRestHealthThreshold)
                || villagerSettings.lowHealthRestHealthThreshold
                    > settings.combatSettings.maximumHealth
                || !IsFiniteNonNegative(villagerSettings.lowHealthRestOperationPriority)
                || villagerSettings.homelessIdleFatigueRecoveryPerSecond < 0f
                || villagerSettings.homeRestStartFatigueThreshold
                    <= villagerSettings.homeRestFatigueThreshold
                || villagerSettings.homeRestStartFatigueThreshold > 100f
                || villagerSettings.homeRestFatigueThreshold < 0f
                || villagerSettings.homeRestFatigueThreshold > 100f
                || villagerSettings.lazyHomeRestFatigueThreshold < 0f
                || villagerSettings.lazyHomeRestFatigueThreshold
                    > villagerSettings.homeRestFatigueThreshold
                || villagerSettings.productiveFatigueThreshold < 0f
                || villagerSettings.productiveFatigueThreshold > 100f
                // Work must restart below its fatigue trigger to prevent rest/work oscillation.
                || villagerSettings.productiveFatigueThreshold
                    <= villagerSettings.homeRestFatigueThreshold
                || villagerSettings.productiveFatigueThreshold
                    <= villagerSettings.lazyHomeRestFatigueThreshold
                || villagerSettings.idleHomeStayProbability < 0f
                || villagerSettings.idleHomeStayProbability > 1f
                || villagerSettings.lazyIdleHomeStayProbability
                    <= villagerSettings.idleHomeStayProbability
                || villagerSettings.lazyIdleHomeStayProbability > 1f
                || villagerSettings.emergencyFoodHungerThreshold <= 0f
                || villagerSettings.emergencyFoodHungerThreshold > 100f
                || villagerSettings.resumeTaskHungerThreshold < 0f
                || villagerSettings.resumeTaskHungerThreshold >= villagerSettings.emergencyFoodHungerThreshold
                || villagerSettings.boredFoodSeekingHungerThreshold < 0f
                || villagerSettings.boredFoodSeekingHungerThreshold > 100f
                || villagerSettings.hungerRestoredPerFoodUnit <= 0f
                || villagerSettings.communityStorageOperationPriority < 0f
                || villagerSettings.communityStoragePriorityPerItem <= 0f
                || !IsFinitePositive(villagerSettings.hunterLowHealthStoragePriorityMultiplier)
                || villagerSettings.hunterLowHealthStoragePriorityMultiplier < 1f
                || villagerSettings.communityStorageSearchRetrySeconds <= 0f
                || villagerSettings.housingOperationPriority < 0f
                || villagerSettings.lazyHousingPriorityPenalty < 0f
                || villagerSettings.foodOperationPriority < 0f
                || villagerSettings.hungerFoodPriorityMultiplier < 0f
                || villagerSettings.emergencyFoodPriorityBonus < 0f
                || villagerSettings.productiveOperationPriority < 0f
                || !IsFinitePositive(villagerSettings.nearbyCombatOperationPriority)
                || !IsFiniteNonNegative(villagerSettings.angryCombatOperationPriorityBonus)
                || !IsFiniteNonNegative(villagerSettings.cowardCombatOperationPriorityPenalty)
                || villagerSettings.nearbyCombatOperationPriority
                    + villagerSettings.angryCombatOperationPriorityBonus
                    >= villagerSettings.foodOperationPriority
                        + villagerSettings.boredFoodSeekingHungerThreshold
                            * villagerSettings.hungerFoodPriorityMultiplier
                || villagerSettings.helpfulConstructionOperationPriority <= 0f
                || !IsFiniteNonNegative(villagerSettings.lootPickupOperationPriority)
                || !IsFiniteNonNegative(villagerSettings.lootPickupProximityPriorityBonus)
                || !IsFinitePositive(villagerSettings.lootPickupProximityPriorityRangeCells)
                || !IsFinitePositive(villagerSettings.preferredLootPickupOperationPriority)
                || villagerSettings.preferredLootPickupOperationPriority
                    <= villagerSettings.lootPickupOperationPriority
                || villagerSettings.preferredLootPickupOperationPriority
                    >= villagerSettings.foodOperationPriority
                        + villagerSettings.emergencyFoodHungerThreshold
                            * villagerSettings.hungerFoodPriorityMultiplier
                        + villagerSettings.emergencyFoodPriorityBonus
                || villagerSettings.foodResourceSearchRetrySeconds <= 0f
                || !IsFinitePositive(villagerSettings.resourceSearchRetrySeconds)
                || villagerSettings.housingSearchAttemptsBeforePause <= 0
                || villagerSettings.housingSearchRetrySeconds <= 0f
                || !IsFinitePositive(villagerSettings.pathFailureStuckDurationSeconds)
                || !IsFiniteNonNegative(
                    villagerSettings.productiveOperationPriorityWhileMissingRequiredItem)
                || villagerSettings.requiredItemWaitInterruptibility == null
                || villagerSettings.gatheringDistance < 0f
                || villagerSettings.gatheringPauseDurationSeconds < 0f
                || villagerSettings.handMotionDurationSeconds <= 0f
                || villagerSettings.maleResourceHoldingArmPosition == null
                || !IsFinite(villagerSettings.maleResourceHoldingArmPosition.x)
                || !IsFinite(villagerSettings.maleResourceHoldingArmPosition.y)
                || !IsFinite(villagerSettings.maleResourceHoldingArmPosition.z)
                || !IsValidVillagerCarryAnimationSettings(
                    villagerSettings.playerCarryAnimation)
                || villagerSettings.femaleResourceHoldingArmPosition == null
                || !IsFinite(villagerSettings.femaleResourceHoldingArmPosition.x)
                || !IsFinite(villagerSettings.femaleResourceHoldingArmPosition.y)
                || !IsFinite(villagerSettings.femaleResourceHoldingArmPosition.z)
                || !IsFinite(villagerSettings.resourceHoldingIconLocalPosition.x)
                || !IsFinite(villagerSettings.resourceHoldingIconLocalPosition.y)
                || !IsFinite(villagerSettings.resourceHoldingIconLocalPosition.z)
                || !IsValidSortingLayerName(villagerSettings.resourceHoldingIconSortingLayer)
                || !AreValidGenderedArmMotionPoints(villagerSettings.handHitPositions))
            {
                Debug.LogError(
                    "Villager settings contain an invalid exploration radius, combat help-call range, movement, "
                    + "fatigue, housing-search, "
                    + "low-health rest and nearby-combat priority, "
                    + "resource-search retry, path-failure stuck duration, "
                    + "required-item wait priority/interruptibility, gender-specific gathering, "
                    + "resource-holding values, or player-carry animation frames.");
                return new GameSettingsCollection();
            }

            ResourceSettings resourceSettings = settings.resourceSettings;
            if (resourceSettings.shakeDurationSeconds <= 0f
                || resourceSettings.shakeMagnitude < 0f
                || resourceSettings.shakeFrequency <= 0f)
            {
                Debug.LogError("Resource shake settings must define positive duration and frequency, and a non-negative magnitude.");
                return new GameSettingsCollection();
            }

            CombatSettings combatSettings = settings.combatSettings;
            if (combatSettings.maximumHealth <= 0f
                || combatSettings.attackDamage <= 0f
                || combatSettings.attackRange <= 0f
                || combatSettings.attackWindupSeconds <= 0f
                || combatSettings.attackRecoverySeconds < 0f
                || !IsFiniteNonNegative(combatSettings.attackCooldownSeconds)
                || !IsFinitePositive(combatSettings.damageFlashDurationSeconds)
                || combatSettings.runningSpeed <= 0f
                || !IsFinitePositive(combatSettings.knockbackDurationPerCellSeconds)
                || combatSettings.monsterReactionTimeSeconds < 0f
                || combatSettings.detectionIntervalReactionTimeMultiplier <= 0f
                || combatSettings.detectionRangeCells <= 0
                || combatSettings.circularDetectionRangeCells <= 0
                || combatSettings.circularDetectionRangeCells >= combatSettings.detectionRangeCells
                || combatSettings.knockbackCells < 0
                || !AreValidGenderedArmMotionPoints(combatSettings.attackHitPositions))
            {
                Debug.LogError(
                    "Combat settings must define valid combat values, a circular detection range smaller "
                    + "than the cone range, and male/female attack positions.");
                return new GameSettingsCollection();
            }

            return settings;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError("Could not parse settings at Resources/" + GameSettingsResourcePath + ".json: " + exception.Message);
            return new GameSettingsCollection();
        }
    }

    private static bool IsValidScaleModifierRange(ScaleModifierRange range)
    {
        return range != null
            && IsFinitePositive(range.minimum.x)
            && IsFinitePositive(range.minimum.y)
            && IsFinitePositive(range.maximum.x)
            && IsFinitePositive(range.maximum.y)
            && range.minimum.x <= range.maximum.x
            && range.minimum.y <= range.maximum.y;
    }

    private static bool IsFinitePositive(float value)
    {
        return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static bool IsValidSortingLayerName(string sortingLayerName)
    {
        if (string.IsNullOrWhiteSpace(sortingLayerName))
        {
            return false;
        }

        foreach (SortingLayer sortingLayer in SortingLayer.layers)
        {
            if (sortingLayer.name == sortingLayerName)
            {
                return true;
            }
        }

        return false;
    }

    private static bool AreValidArmMotionPoints(ArmMotionPoint[] points)
    {
        if (points == null || points.Length == 0)
        {
            return false;
        }

        foreach (ArmMotionPoint point in points)
        {
            if (point == null
                || float.IsNaN(point.x) || float.IsInfinity(point.x)
                || float.IsNaN(point.y) || float.IsInfinity(point.y)
                || float.IsNaN(point.z) || float.IsInfinity(point.z))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreValidJobAnimationFrames(JobAnimationFrameRecord[] frames)
    {
        if (frames == null || frames.Length == 0)
        {
            return false;
        }

        foreach (JobAnimationFrameRecord frame in frames)
        {
            if (frame == null || frame.bodyParts == null || frame.bodyParts.Length == 0)
            {
                return false;
            }

            foreach (JobAnimationPartRecord part in frame.bodyParts)
            {
                if (part == null
                    || string.IsNullOrWhiteSpace(part.name)
                    || (part.position == null && string.IsNullOrEmpty(part.flipOnAxis))
                    || (part.position != null
                        && (!IsFinite(part.position.x)
                            || !IsFinite(part.position.y)
                            || !IsFinite(part.position.z)))
                    || (!string.IsNullOrEmpty(part.flipOnAxis)
                        && part.flipOnAxis != "x"
                        && part.flipOnAxis != "y"))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool AreValidOptionalJobAnimationFrames(JobAnimationFrameRecord[] frames)
    {
        return frames == null || frames.Length == 0 || AreValidJobAnimationFrames(frames);
    }

    private static bool AreValidGenderedArmMotionPoints(GenderedArmMotion motion)
    {
        return motion != null
            && AreValidArmMotionPoints(motion.male)
            && AreValidArmMotionPoints(motion.female);
    }

    private static bool TryParseEnumName<T>(string value, out T parsedValue)
        where T : struct
    {
        parsedValue = default(T);
        if (string.IsNullOrEmpty(value)
            || !Enum.TryParse(value, false, out parsedValue)
            || !Enum.IsDefined(typeof(T), parsedValue))
        {
            return false;
        }

        return string.Equals(
            Enum.GetName(typeof(T), parsedValue),
            value,
            StringComparison.Ordinal);
    }

    private static Sprite LoadSprite(string resourcePath, string bodyName, string fieldName)
    {
        if (string.IsNullOrEmpty(resourcePath))
        {
            return null;
        }

        Sprite sprite = Resources.Load<Sprite>(resourcePath);
        if (sprite == null)
        {
            Debug.LogError(
                "Could not load sprite '" + resourcePath + "' for body '" + bodyName +
                "' field '" + fieldName + "'. Sprite paths must be relative to a Resources folder.");
        }

        return sprite;
    }

    private static Sprite[] LoadSprites(string[] spriteNames, string bodyName, string fieldName)
    {
        if (spriteNames == null || spriteNames.Length == 0)
        {
            return new Sprite[0];
        }

        Sprite[] sprites = new Sprite[spriteNames.Length];
        for (int index = 0; index < spriteNames.Length; index++)
        {
            string spriteName = spriteNames[index];
            sprites[index] = string.IsNullOrEmpty(spriteName)
                ? null
                : LoadSprite("BodyParts/" + spriteName, bodyName, fieldName);
        }

        //Debug.Log("Loaded " + sprites.Length + " sprites for body '" + bodyName + "' field '" + fieldName + "'.");

        return sprites;
    }
}
