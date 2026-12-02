
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player : MonoBehaviour
{
    private static Player instance;

    public static Player Instance
    {
        get { return instance; }
    }

    public bool HasClaimedSpacePrefab
    {
        get { return claimedSpacePrefab != null; }
    }

    public int SummonVillagerManaCost
    {
        get
        {
            PlayerSettings settings = GameData.Instance.playerSettings;
            if (currentSummonVillagerManaCost >= 0)
            {
                return currentSummonVillagerManaCost;
            }

            return settings != null ? settings.summonVillagerManaCost : -1;
        }
    }

    public bool CanSummonVillager
    {
        get
        {
            PlayerSettings settings = GameData.Instance.playerSettings;
            int manaCost = SummonVillagerManaCost;
            return settings != null
                && manaCost >= 0
                && (long)manaCost + settings.summonVillagerManaCostIncrement <= int.MaxValue
                && TryGetResourceAmount(ResourceType.Mana, out int manaAmount)
                && manaAmount >= manaCost;
        }
    }

    [NonSerialized] public ResourceRecord[] resources;
    public List<VillagerRecord> Villagers { get; private set; } = new List<VillagerRecord>();

    public int ActiveVillagerCount
    {
        get
        {
            int count = 0;
            foreach (VillagerRecord record in Villagers)
            {
                if (record != null
                    && record.Villager != null
                    && (record.Villager.isActiveAndEnabled
                        || record.Villager.IsPlayerCarried))
                {
                    count++;
                }
            }

            return count;
        }
    }

    [SerializeField] private GameObject baseBodyPrefab;
    [SerializeField] private GameObject claimedSpacePrefab;

    private int manaResourceIndex = -1;
    private int currentSummonVillagerManaCost = -1;
    private Body[] bodies;
    private CharacterSettings characterSettings;
    private VillagerSettings villagerSettings;
    private VillagerPersonalityValue[] villagerPersonalityValues;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogError("Only one Player can be active at a time.", this);
            enabled = false;
            return;
        }

        instance = this;
        GameData gameData = GameData.Instance;
        bodies = gameData.bodies;
        characterSettings = gameData.characterSettings;
        villagerSettings = gameData.villagerSettings;
        villagerPersonalityValues = gameData.villagerPersonalityValues;
        if (!InitializeResources(
                gameData.resourceDefinitions,
                gameData.playerSettings != null ? gameData.playerSettings.initialResourceAmounts : null))
        {
            return;
        }

        PlayerSettings settings = gameData.playerSettings;
        if (settings == null)
        {
            Debug.LogError("Player settings could not be loaded from GameData.", this);
            return;
        }

        if (settings.manaGainIntervalSeconds <= 0f || settings.manaGainAmount <= 0)
        {
            Debug.LogError("Mana gain interval and amount must both be greater than zero.", this);
            return;
        }

        currentSummonVillagerManaCost = settings.summonVillagerManaCost;

        if (manaResourceIndex < 0)
        {
            Debug.LogError("The ResourceType enum must include Mana for mana regeneration.", this);
            return;
        }

        StartCoroutine(RegenerateMana(settings));
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Z) )
        {
               resources[manaResourceIndex].amount += 50;
            return;
        }
    }

    private void Start()
    {
        InstantiateInitialVillagers();
    }

    public void RegisterVillager(Person person, Villager villager)
    {
        if (person == null || villager == null)
        {
            Debug.LogError("Cannot register a villager without both person data and a Villager component.", this);
            return;
        }

        Villagers.Add(new VillagerRecord(person, villager));
    }

    public void UnregisterVillager(Villager villager)
    {
        if (villager == null)
        {
            return;
        }

        Villagers.RemoveAll(record => record == null || record.Villager == villager);
    }

    private bool InitializeResources(
        ResourceDefinition[] resourceDefinitions,
        ResourceInitialAmount[] resourceInitialAmounts)
    {
        Array resourceTypes = Enum.GetValues(typeof(ResourceType));
        if (resourceDefinitions == null
            || resourceDefinitions.Length != resourceTypes.Length
            || resourceInitialAmounts == null
            || resourceInitialAmounts.Length != resourceTypes.Length)
        {
            Debug.LogError("Resource definitions or starting amounts could not be loaded from GameData.", this);
            return false;
        }

        resources = new ResourceRecord[resourceTypes.Length];
        int[] initialAmountsByType = new int[resourceTypes.Length];
        bool[] foundInitialAmount = new bool[resourceTypes.Length];
        foreach (ResourceInitialAmount initialAmount in resourceInitialAmounts)
        {
            if (initialAmount == null || !Enum.IsDefined(typeof(ResourceType), initialAmount.type))
            {
                Debug.LogError("GameData contains an invalid resource starting amount.", this);
                resources = null;
                return false;
            }

            int resourceIndex = Convert.ToInt32(initialAmount.type);
            if (resourceIndex < 0
                || resourceIndex >= initialAmountsByType.Length
                || foundInitialAmount[resourceIndex]
                || initialAmount.initialAmount < 0)
            {
                Debug.LogError("GameData contains a duplicate or invalid resource starting amount.", this);
                resources = null;
                return false;
            }

            foundInitialAmount[resourceIndex] = true;
            initialAmountsByType[resourceIndex] = initialAmount.initialAmount;
        }

        foreach (ResourceDefinition definition in resourceDefinitions)
        {
            if (definition == null || !Enum.IsDefined(typeof(ResourceType), definition.type))
            {
                Debug.LogError("GameData contains an invalid resource definition.", this);
                resources = null;
                return false;
            }

            int resourceIndex = Convert.ToInt32(definition.type);
            if (resourceIndex < 0
                || resourceIndex >= resources.Length
                || resources[resourceIndex] != null
                || !foundInitialAmount[resourceIndex])
            {
                Debug.LogError("GameData contains an invalid or duplicate resource definition.", this);
                resources = null;
                return false;
            }

            if (definition.isCommunityStorageResource
                && initialAmountsByType[resourceIndex] > 0)
            {
                Debug.LogError(
                    "Initial " + definition.type
                    + " cannot be held in the player balance because it is community-storage-backed.",
                    this);
                resources = null;
                return false;
            }

            resources[resourceIndex] = new ResourceRecord
            {
                type = definition.type,
                amount = initialAmountsByType[resourceIndex]
            };

            if (definition.type == ResourceType.Mana)
            {
                manaResourceIndex = resourceIndex;
            }
        }

        return true;
    }

    public static bool CanRestorePerson(GameSavePerson savedPerson)
    {
        return TryCreatePerson(savedPerson, out Person person)
            && TryFindBodyForPerson(person, GameData.Instance.bodies, out _);
    }

    public bool TryGetResourceAmount(ResourceType resourceType, out int amount)
    {
        if (resources != null)
        {
            MapManager mapManager = MapManager.Instance;
            int storedAmount = mapManager != null
                ? mapManager.GetTownStoredResourceAmount(resourceType)
                : 0;
            if (GameData.Instance.IsCommunityStorageResource(resourceType))
            {
                amount = storedAmount;
                return true;
            }

            foreach (ResourceRecord resource in resources)
            {
                if (resource != null && resource.type == resourceType)
                {
                    amount = resource.amount + storedAmount;
                    return true;
                }
            }
        }

        amount = 0;
        return false;
    }

    public bool TryAddResourceAmount(ResourceType resourceType, int amount)
    {
        if (amount <= 0 || resources == null)
        {
            return false;
        }

        if (GameData.Instance.IsCommunityStorageResource(resourceType))
        {
            Debug.LogError(
                "Cannot add " + resourceType
                + " directly to the player balance because it is community-storage-backed.",
                this);
            return false;
        }

        foreach (ResourceRecord resource in resources)
        {
            if (resource != null && resource.type == resourceType)
            {
                resource.amount += amount;
                return true;
            }
        }

        Debug.LogError("Cannot add resources because " + resourceType + " is not initialized.", this);
        return false;
    }

    public bool TrySetResourceAmount(ResourceType resourceType, int amount)
    {
        if (amount < 0
            || resources == null
            || GameData.Instance.IsCommunityStorageResource(resourceType))
        {
            return false;
        }

        foreach (ResourceRecord resource in resources)
        {
            if (resource != null && resource.type == resourceType)
            {
                resource.amount = amount;
                return true;
            }
        }

        return false;
    }

    public bool TrySummonVillager(Vector3 position)
    {
        if (!CanSummonVillager)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || !mapManager.IsPositionAvailableForMovement(position))
        {
            MessageSystem.SendSystemMessage(
                "A villager cannot be summoned onto water or another blocked map cell.",
                this);
            return false;
        }

        if (bodies == null || bodies.Length == 0
            || characterSettings == null
            || villagerPersonalityValues == null
            || villagerPersonalityValues.Length != Enum.GetValues(typeof(VillagerPersonalityType)).Length
            || baseBodyPrefab == null
            || baseBodyPrefab.GetComponent<Villager>() == null)
        {
            Debug.LogError("Player is missing configuration required to summon a villager.", this);
            return false;
        }

        Body body = SelectBodyForInitialVillager();
        if (body == null)
        {
            Debug.LogError("No body is available for summoning a villager.", this);
            return false;
        }

        VillagerRecord villagerRecord = CreateVillager(body);
        if (villagerRecord == null)
        {
            return false;
        }

        villagerRecord.Villager.transform.position = position;
        if (!TrySpendResourceCosts(new[]
        {
            new ResourceCost
            {
                resourceType = ResourceType.Mana,
                amount = SummonVillagerManaCost
            }
        }))
        {
            Destroy(villagerRecord.Villager.gameObject);
            return false;
        }

        RegisterVillager(villagerRecord.person, villagerRecord.Villager);
        currentSummonVillagerManaCost +=
            GameData.Instance.playerSettings.summonVillagerManaCostIncrement;
        return true;
    }

    public bool RestoreSavedGame(GameSaveSnapshot snapshot)
    {
        if (snapshot == null || snapshot.playerResources == null || snapshot.villagers == null)
        {
            Debug.LogError("Cannot restore a game with missing player or villager data.", this);
            return false;
        }

        PlayerSettings playerSettings = GameData.Instance.playerSettings;
        if (playerSettings == null)
        {
            Debug.LogError("Cannot restore a game without valid player settings.", this);
            return false;
        }

        int restoredSummonCost = snapshot.hasSavedSummonVillagerManaCost
            ? snapshot.summonVillagerManaCost
            : playerSettings.summonVillagerManaCost;
        if (restoredSummonCost < playerSettings.summonVillagerManaCost
            || (long)restoredSummonCost
                + playerSettings.summonVillagerManaCostIncrement > int.MaxValue)
        {
            Debug.LogError("The saved summon-villager mana cost is invalid.", this);
            return false;
        }

        Person[] savedPeople = new Person[snapshot.villagers.Length];
        Body[] savedBodies = new Body[snapshot.villagers.Length];
        for (int index = 0; index < snapshot.villagers.Length; index++)
        {
            GameSaveVillager savedVillager = snapshot.villagers[index];
            if (savedVillager == null
                || !TryCreatePerson(savedVillager.person, out Person person)
                || !TryFindBodyForPerson(person, bodies, out Body body))
            {
                Debug.LogError("A saved villager contains invalid identity or appearance data.", this);
                return false;
            }

            savedPeople[index] = person;
            savedBodies[index] = body;
        }

        foreach (VillagerRecord record in Villagers)
        {
            if (record != null && record.Villager != null)
            {
                Destroy(record.Villager.gameObject);
            }
        }
        Villagers.Clear();

        foreach (GameSaveResourceAmount savedResource in snapshot.playerResources)
        {
            if (savedResource == null
                || savedResource.amount < 0
                || !Enum.TryParse(savedResource.resourceType, out ResourceType resourceType)
                || !Enum.IsDefined(typeof(ResourceType), resourceType)
                || !TrySetResourceAmount(resourceType, savedResource.amount))
            {
                Debug.LogError("A saved player resource entry is invalid.", this);
                return false;
            }
        }

        for (int index = 0; index < snapshot.villagers.Length; index++)
        {
            VillagerRecord record = CreateVillager(savedBodies[index], savedPeople[index]);
            if (record == null)
            {
                Debug.LogError("Could not recreate saved villager '" + savedPeople[index].name + "'.", this);
                return false;
            }

            RegisterVillager(record.person, record.Villager);
            if (!record.Villager.RestoreSavedState(snapshot.villagers[index]))
            {
                return false;
            }
        }

        currentSummonVillagerManaCost = restoredSummonCost;
        return true;
    }

    public bool TrySpendResourceCosts(ResourceCost[] costs)
    {
        if (costs == null || costs.Length == 0)
        {
            Debug.LogError("Cannot spend an empty or missing resource cost list.", this);
            return false;
        }

        foreach (ResourceCost cost in costs)
        {
            if (cost == null || !TryGetResourceAmount(cost.resourceType, out int amount)
                || cost.amount < 0
                || amount < cost.amount)
            {
                return false;
            }
        }

        GameData gameData = GameData.Instance;
        MapManager mapManager = MapManager.Instance;
        foreach (ResourceCost cost in costs)
        {
            if (cost.amount == 0)
            {
                continue;
            }

            int personalAmount = GetPersonalResourceAmount(cost.resourceType);
            int amountToWithdrawFromStorage =
                gameData.IsCommunityStorageResource(cost.resourceType)
                    ? cost.amount
                    : Mathf.Max(0, cost.amount - personalAmount);
            if (amountToWithdrawFromStorage > 0)
            {
                if (mapManager == null
                    || !mapManager.TryWithdrawTownStoredResourceAmount(
                        cost.resourceType,
                        amountToWithdrawFromStorage))
                {
                    Debug.LogError(
                        "Could not withdraw " + amountToWithdrawFromStorage + " " + cost.resourceType
                        + " from town storage after validating resource costs.",
                        this);
                    return false;
                }
            }

            int amountToWithdrawFromPlayer =
                gameData.IsCommunityStorageResource(cost.resourceType)
                    ? 0
                    : Mathf.Min(cost.amount, personalAmount);
            foreach (ResourceRecord resource in resources)
            {
                if (resource != null
                    && resource.type == cost.resourceType
                    && amountToWithdrawFromPlayer > 0)
                {
                    resource.amount -= amountToWithdrawFromPlayer;
                    break;
                }
            }
        }

        return true;
    }

    private int GetPersonalResourceAmount(ResourceType resourceType)
    {
        if (resources == null)
        {
            return 0;
        }

        foreach (ResourceRecord resource in resources)
        {
            if (resource != null && resource.type == resourceType)
            {
                return resource.amount;
            }
        }

        return 0;
    }

    public GameObject PlaceClaimedSpace(HousePlotRecord housePlot)
    {
        if (claimedSpacePrefab == null)
        {
            Debug.LogError("A claimedSpacePrefab must be assigned on Player before villagers can claim house plots.", this);
            return null;
        }

        if (housePlot == null)
        {
            Debug.LogError("Cannot place a claimed-space prefab without a house plot.", this);
            return null;
        }

        GameObject claimedSpace = Instantiate(claimedSpacePrefab, housePlot.center, Quaternion.identity);
        LineRenderer outline = claimedSpace.GetComponent<LineRenderer>();
        if (outline != null)
        {
            float cellSize = GameData.Instance.mapSettings.gridCellSize;
            float halfWidth = housePlot.dimensions.x * cellSize * 0.5f;
            float halfHeight = housePlot.dimensions.y * cellSize * 0.5f;
            outline.useWorldSpace = false;
            outline.loop = false;
            outline.positionCount = 5;
            outline.SetPosition(0, new Vector3(-halfWidth, -halfHeight, 0f));
            outline.SetPosition(1, new Vector3(-halfWidth, halfHeight, 0f));
            outline.SetPosition(2, new Vector3(halfWidth, halfHeight, 0f));
            outline.SetPosition(3, new Vector3(halfWidth, -halfHeight, 0f));
            outline.SetPosition(4, new Vector3(-halfWidth, -halfHeight, 0f));
            outline.startColor = Color.green;
            outline.endColor = Color.green;
        }

        return claimedSpace;
    }

    private void InstantiateInitialVillagers()
    {
        PlayerSettings playerSettings = GameData.Instance.playerSettings;
        if (bodies == null || bodies.Length == 0)
        {
            Debug.LogError("GameData has no bodies available for initial villagers.", this);
            return;
        }

        if (characterSettings == null)
        {
            Debug.LogError("Character settings could not be loaded from GameData.", this);
            return;
        }

        if (villagerPersonalityValues == null
            || villagerPersonalityValues.Length != Enum.GetValues(typeof(VillagerPersonalityType)).Length)
        {
            Debug.LogError("Villager personality values could not be loaded from GameData.", this);
            return;
        }

        if (baseBodyPrefab == null || baseBodyPrefab.GetComponent<Villager>() == null)
        {
            Debug.LogError("Player requires a base body prefab with a Villager component.", this);
            return;
        }

        if (playerSettings == null)
        {
            Debug.LogError("Player settings could not be loaded from GameData.", this);
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            Debug.LogError("Initial villagers require an active MapManager.", this);
            return;
        }

        for (int index = 0; index < playerSettings.initialVillagerCount; index++)
        {
            if (!mapManager.TryGetNearestAvailableCellPosition(
                    transform.position,
                    false,
                    true,
                    out Vector3 spawnPosition))
            {
                Debug.LogError("No unoccupied map cell is available for an initial villager.", this);
                return;
            }

            Body body = SelectBodyForInitialVillager();
            if (body == null)
            {
                Debug.LogError("No body is available for creating an initial villager.", this);
                return;
            }

            VillagerRecord villagerRecord = CreateVillager(body);
            if (villagerRecord != null)
            {
                villagerRecord.Villager.transform.position = spawnPosition;
                RegisterVillager(villagerRecord.person, villagerRecord.Villager);
            }
        }
    }

    private Body SelectBodyForInitialVillager()
    {
        int maleCount = 0;
        int femaleCount = 0;
        foreach (VillagerRecord villager in Villagers)
        {
            if (villager == null || villager.person == null)
            {
                continue;
            }

            if (villager.person.isMale)
            {
                maleCount++;
            }
            else
            {
                femaleCount++;
            }
        }

        bool? preferredGender = maleCount > femaleCount
            ? (bool?)false
            : femaleCount > maleCount
                ? (bool?)true
                : null;
        List<Body> eligibleBodies = new List<Body>();
        foreach (Body body in bodies)
        {
            if (body != null && (!preferredGender.HasValue || body.isMale == preferredGender.Value))
            {
                eligibleBodies.Add(body);
            }
        }

        if (eligibleBodies.Count == 0 && preferredGender.HasValue)
        {
            Debug.LogWarning(
                "No body is available for the less numerous gender; selecting from all available bodies.",
                this);
            foreach (Body body in bodies)
            {
                if (body != null)
                {
                    eligibleBodies.Add(body);
                }
            }
        }

        return eligibleBodies.Count == 0
            ? null
            : eligibleBodies[UnityEngine.Random.Range(0, eligibleBodies.Count)];
    }

    private VillagerRecord CreateVillager(Body body, Person restoredPerson = null)
    {
        GameObject bodyObject = Instantiate(baseBodyPrefab, transform, false);
        Transform bodyTransform = bodyObject.transform;
        bool isRestoring = restoredPerson != null;
        string skinColorCode = isRestoring ? restoredPerson.skinColor : SelectRandomColorCode(characterSettings.skinColorCodes);
        string hairColorCode = isRestoring ? restoredPerson.hairColor : SelectRandomColorCode(characterSettings.hairColorCodes);
        string eyeColorCode = isRestoring ? restoredPerson.eyeColor : SelectRandomColorCode(characterSettings.eyeColorCodes);
        string clothingTopColorCode = isRestoring ? restoredPerson.clothingTopColor : SelectRandomColorCode(characterSettings.clothingTopColorCodes);
        string clothingBottomColorCode = isRestoring ? restoredPerson.clothingBottomColor : SelectRandomColorCode(characterSettings.clothingBottomColorCodes);
        string leggingColorCode = isRestoring ? restoredPerson.leggingColor : SelectRandomColorCode(characterSettings.leggingColorCodes);
        string bootColorCode = isRestoring ? restoredPerson.bootColor : SelectRandomColorCode(characterSettings.bootColorCodes);
        Sprite faceSprite = isRestoring
            ? FindSpriteByName(body.faceSprite, restoredPerson.faceAssetName)
            : SelectRandomSprite(body.faceSprite);
        Sprite earSprite = isRestoring
            ? FindSpriteByName(body.earSprite, restoredPerson.earAssetName)
            : SelectRandomSprite(body.earSprite);
        Sprite hairSprite = isRestoring
            ? FindSpriteByName(body.hairSprite, restoredPerson.hairAssetName)
            : SelectRandomSprite(body.hairSprite);
        Sprite clothingTopSprite = isRestoring
            ? FindSpriteByName(body.clothingTopSprite, restoredPerson.baseClothingTopAssetName)
            : SelectRandomSprite(body.clothingTopSprite);
        Sprite clothingBottomSprite = isRestoring
            ? FindSpriteByName(body.clothingBottomSprite, restoredPerson.baseClothingBottomAssetName)
            : SelectRandomSprite(body.clothingBottomSprite);
        Sprite leggingSprite = isRestoring
            ? FindSpriteByName(body.leggingSprite, restoredPerson.baseLeggingAssetName)
            : SelectRandomSprite(body.leggingSprite);
        Sprite bootSprite = isRestoring
            ? FindSpriteByName(body.bootSprite, restoredPerson.baseBootAssetName)
            : SelectRandomSprite(body.bootSprite);
        Sprite leftSleeveSprite;
        Sprite rightSleeveSprite;
        if (isRestoring)
        {
            leftSleeveSprite = FindSpriteByName(body.leftSleeveSprite, restoredPerson.baseSleeveAssetName);
            rightSleeveSprite = clothingTopSprite == null
                || clothingTopSprite.name.StartsWith("none", StringComparison.Ordinal)
                ? FindNoneSleeveSprite(body.rightSleeveSprite, body.name, "rightSleeveSprite")
                : SelectMatchingRightSleeveSprite(
                    leftSleeveSprite,
                    body.rightSleeveSprite,
                    body.name);
        }
        else if (clothingTopSprite == null || clothingTopSprite.name.StartsWith("none", StringComparison.Ordinal))
        {
            leftSleeveSprite = FindNoneSleeveSprite(body.leftSleeveSprite, body.name, "leftSleeveSprite");
            rightSleeveSprite = FindNoneSleeveSprite(body.rightSleeveSprite, body.name, "rightSleeveSprite");
        }
        else
        {
            leftSleeveSprite = SelectRandomSprite(body.leftSleeveSprite);
            rightSleeveSprite = SelectMatchingRightSleeveSprite(
                leftSleeveSprite,
                body.rightSleeveSprite,
                body.name);
        }

        GameObject torso = SetPartSprite(bodyTransform, "torso", body.torsoSprite, skinColorCode);
        SetPartSprite(bodyTransform, "leftArm", body.leftArmSprite, skinColorCode);
        GameObject rightArm = SetPartSprite(bodyTransform, "rightArm", body.rightArmSprite, skinColorCode);
        GameObject leftLeg = SetPartSprite(bodyTransform, "leftLeg", body.legSprite, skinColorCode);
        GameObject rightLeg = SetPartSprite(bodyTransform, "rightLeg", body.legSprite, skinColorCode);
        SetPartSprite(bodyTransform, "face", faceSprite, skinColorCode);
        SetPartSprite(bodyTransform, "ear", earSprite, skinColorCode);
        SetPartSprite(bodyTransform, "hair", hairSprite, hairColorCode);
        SetPartSprite(bodyTransform, "clothingTop", clothingTopSprite, clothingTopColorCode);
        SetPartSprite(bodyTransform, "clothingBottom", clothingBottomSprite, clothingBottomColorCode);
        SetPartSprite(bodyTransform, "leftLegging", leggingSprite, leggingColorCode);
        SetPartSprite(bodyTransform, "rightLegging", leggingSprite, leggingColorCode);
        SetPartSprite(bodyTransform, "leftBoot", bootSprite, bootColorCode);
        SetPartSprite(bodyTransform, "rightBoot", bootSprite, bootColorCode);
        SetPartSprite(bodyTransform, "leftSleeve", leftSleeveSprite, clothingTopColorCode);
        SetPartSprite(bodyTransform, "rightSleeve", rightSleeveSprite, clothingTopColorCode);

        GameObject npcContainer = GameObject.Find("NPC");
        bodyTransform.SetParent(npcContainer != null ? npcContainer.transform : transform, true);
        Vector2 generatedScale = ApplyGeneratedScale(bodyTransform, body.isMale);
        if (rightLeg != null)
        {
            rightLeg.transform.localPosition = new Vector3(body.rightLegXOffset, body.rightLegYOffset, 0f);
        }

        Villager villager = bodyObject.GetComponent<Villager>();
        villager.Configure(body, torso, new[]
        {
            CreateLegDefinition(leftLeg, body),
            CreateLegDefinition(rightLeg, body)
        }, generatedScale);
        if (rightArm != null)
        {
            villager.ConfigureGatheringAnimation(rightArm.transform);
        }
        villager.ConfigurePlayerCarryAnimation(
            GameData.Instance.villagerSettings.playerCarryAnimation);
        Person person = restoredPerson ?? new Person
        {
            isMale = body.isMale,
            reactionTime = UnityEngine.Random.Range(
                GameData.Instance.villagerSettings.reactionTimeRange.x,
                GameData.Instance.villagerSettings.reactionTimeRange.y),
            personalityTypes = SelectRandomPersonalityTypes(),
            skinColor = skinColorCode,
            hairColor = hairColorCode,
            eyeColor = eyeColorCode,
            clothingTopColor = clothingTopColorCode,
            clothingBottomColor = clothingBottomColorCode,
            leggingColor = leggingColorCode,
            bootColor = bootColorCode,
            hairAssetName = hairSprite != null ? hairSprite.name : null,
            faceAssetName = faceSprite != null ? faceSprite.name : null,
            earAssetName = earSprite != null ? earSprite.name : null,
            baseClothingTopAssetName = clothingTopSprite != null ? clothingTopSprite.name : null,
            baseClothingBottomAssetName = clothingBottomSprite != null ? clothingBottomSprite.name : null,
            baseLeggingAssetName = leggingSprite != null ? leggingSprite.name : null,
            baseBootAssetName = bootSprite != null ? bootSprite.name : null,
            baseSleeveAssetName = leftSleeveSprite != null ? leftSleeveSprite.name : null
        };

        Transform hoverAnchor = ConfigureVillagerHoverTarget(bodyObject.transform);
        villager.ConfigureIdentity(person, hoverAnchor);
        if (isRestoring)
        {
            if (string.IsNullOrWhiteSpace(person.name))
            {
                Debug.LogError("A saved villager is missing its name.", bodyObject);
                Destroy(bodyObject);
                return null;
            }
        }
        else
        {
            VillagerNameGenerator nameGenerator = bodyObject.AddComponent<VillagerNameGenerator>();
            if (!nameGenerator.TryGenerateName(person))
            {
                Destroy(bodyObject);
                return null;
            }
        }

        return new VillagerRecord(person, villager);
    }

    private static bool TryCreatePerson(GameSavePerson savedPerson, out Person person)
    {
        person = null;
        if (savedPerson == null
            || savedPerson.personalityTypes == null
            || string.IsNullOrWhiteSpace(savedPerson.name)
            || savedPerson.reactionTime < 0f
            || float.IsNaN(savedPerson.reactionTime)
            || float.IsInfinity(savedPerson.reactionTime))
        {
            return false;
        }

        VillagerPersonalityType[] personalityTypes =
            new VillagerPersonalityType[savedPerson.personalityTypes.Length];
        for (int index = 0; index < personalityTypes.Length; index++)
        {
            if (!Enum.TryParse(savedPerson.personalityTypes[index], out personalityTypes[index])
                || !Enum.IsDefined(typeof(VillagerPersonalityType), personalityTypes[index]))
            {
                return false;
            }
        }

        person = new Person
        {
            name = savedPerson.name,
            familyName = savedPerson.familyName,
            age = savedPerson.age,
            isMale = savedPerson.isMale,
            reactionTime = savedPerson.reactionTime,
            personalityTypes = personalityTypes,
            skinColor = savedPerson.skinColor,
            hairColor = savedPerson.hairColor,
            eyeColor = savedPerson.eyeColor,
            clothingTopColor = savedPerson.clothingTopColor,
            clothingBottomColor = savedPerson.clothingBottomColor,
            leggingColor = savedPerson.leggingColor,
            bootColor = savedPerson.bootColor,
            hairAssetName = savedPerson.hairAssetName,
            faceAssetName = savedPerson.faceAssetName,
            earAssetName = savedPerson.earAssetName,
            baseClothingTopAssetName = savedPerson.baseClothingTopAssetName,
            baseClothingBottomAssetName = savedPerson.baseClothingBottomAssetName,
            baseLeggingAssetName = savedPerson.baseLeggingAssetName,
            baseBootAssetName = savedPerson.baseBootAssetName,
            baseSleeveAssetName = savedPerson.baseSleeveAssetName
        };
        return true;
    }

    private static bool TryFindBodyForPerson(
        Person person,
        Body[] availableBodies,
        out Body matchedBody)
    {
        matchedBody = null;
        if (person == null || availableBodies == null)
        {
            return false;
        }

        foreach (Body body in availableBodies)
        {
            if (body == null
                || body.isMale != person.isMale
                || !ContainsSprite(body.faceSprite, person.faceAssetName)
                || !ContainsSprite(body.earSprite, person.earAssetName)
                || !ContainsSprite(body.hairSprite, person.hairAssetName)
                || !ContainsSprite(body.clothingTopSprite, person.baseClothingTopAssetName)
                || !ContainsSprite(body.clothingBottomSprite, person.baseClothingBottomAssetName)
                || !ContainsSprite(body.leggingSprite, person.baseLeggingAssetName)
                || !ContainsSprite(body.bootSprite, person.baseBootAssetName)
                || !ContainsSprite(body.leftSleeveSprite, person.baseSleeveAssetName))
            {
                continue;
            }

            matchedBody = body;
            return true;
        }

        return false;
    }

    private static bool ContainsSprite(Sprite[] sprites, string spriteName)
    {
        return string.IsNullOrEmpty(spriteName) || FindSpriteByName(sprites, spriteName) != null;
    }

    private static Sprite FindSpriteByName(Sprite[] sprites, string spriteName)
    {
        if (sprites == null || string.IsNullOrEmpty(spriteName))
        {
            return null;
        }

        foreach (Sprite sprite in sprites)
        {
            if (sprite != null && string.Equals(sprite.name, spriteName, StringComparison.Ordinal))
            {
                return sprite;
            }
        }

        return null;
    }

    private Vector2 ApplyGeneratedScale(Transform villagerTransform, bool isMale)
    {
        ScaleModifierRange scaleRange = isMale
            ? villagerSettings.villagerScaleSettings.male
            : villagerSettings.villagerScaleSettings.female;
        Vector2 generatedScale = new Vector2(
            UnityEngine.Random.Range(scaleRange.minimum.x, scaleRange.maximum.x),
            UnityEngine.Random.Range(scaleRange.minimum.y, scaleRange.maximum.y));
        Vector3 scale = villagerTransform.localScale;
        scale.x *= generatedScale.x;
        scale.y *= generatedScale.y;
        villagerTransform.localScale = scale;
        return generatedScale;
    }

    private static LegDefinitions CreateLegDefinition(GameObject leg, Body body)
    {
        return new LegDefinitions
        {
            leg = leg,
            legSwingAngle = body.legSwingAngle,
            legSwingSpeed = body.legSwingSpeed,
            legPivotOffset = new Vector2(body.legPivotOffsetX, body.legPivotOffsetY),
            legSwingRunningAngle = body.legSwingRunningAngle,
            legSwingRunningSpeed = body.legSwingRunningSpeed
        };
    }

    private VillagerPersonalityType[] SelectRandomPersonalityTypes()
    {
        List<VillagerPersonalityValue> candidates =
            new List<VillagerPersonalityValue>(villagerPersonalityValues);
        for (int index = candidates.Count - 1; index > 0; index--)
        {
            int swapIndex = UnityEngine.Random.Range(0, index + 1);
            VillagerPersonalityValue candidate = candidates[index];
            candidates[index] = candidates[swapIndex];
            candidates[swapIndex] = candidate;
        }

        List<VillagerPersonalityType> selectedTypes = new List<VillagerPersonalityType>();
        foreach (VillagerPersonalityValue candidate in candidates)
        {
            if (UnityEngine.Random.Range(0, 100) >= candidate.chance)
            {
                continue;
            }

            bool compatibleWithAll = true;
            foreach (VillagerPersonalityType selectedType in selectedTypes)
            {
                VillagerPersonalityValue selectedValue = FindPersonalityValue(selectedType);
                if (Array.IndexOf(candidate.incompatibleWith, selectedType) >= 0
                    || Array.IndexOf(selectedValue.incompatibleWith, candidate.type) >= 0)
                {
                    compatibleWithAll = false;
                    break;
                }
            }

            if (compatibleWithAll)
            {
                selectedTypes.Add(candidate.type);
            }
        }

        if (selectedTypes.Count == 0)
        {
            int fallbackIndex = UnityEngine.Random.Range(0, candidates.Count);
            selectedTypes.Add(candidates[fallbackIndex].type);
        }

        return selectedTypes.ToArray();
    }

    private VillagerPersonalityValue FindPersonalityValue(VillagerPersonalityType type)
    {
        foreach (VillagerPersonalityValue value in villagerPersonalityValues)
        {
            if (value.type == type)
            {
                return value;
            }
        }

        Debug.LogError("Villager personality value not found for type " + type + ".", this);
        return null;
    }

    private Transform ConfigureVillagerHoverTarget(Transform villagerTransform)
    {
        SpriteRenderer[] spriteRenderers = villagerTransform.GetComponentsInChildren<SpriteRenderer>();
        Bounds spriteBounds = default;
        bool hasSpriteBounds = false;
        foreach (SpriteRenderer spriteRenderer in spriteRenderers)
        {
            if (spriteRenderer == null || spriteRenderer.sprite == null || !spriteRenderer.enabled)
            {
                continue;
            }

            if (!hasSpriteBounds)
            {
                spriteBounds = spriteRenderer.bounds;
                hasSpriteBounds = true;
            }
            else
            {
                spriteBounds.Encapsulate(spriteRenderer.bounds);
            }
        }

        if (!hasSpriteBounds)
        {
            Debug.LogError("Cannot create villager hover bounds because the villager has no visible sprites.", villagerTransform);
            return null;
        }

        BoxCollider2D hoverCollider = villagerTransform.GetComponent<BoxCollider2D>();
        if (hoverCollider == null)
        {
            hoverCollider = villagerTransform.gameObject.AddComponent<BoxCollider2D>();
        }

        Vector3 localMinimum = villagerTransform.InverseTransformPoint(spriteBounds.min);
        Vector3 localMaximum = villagerTransform.InverseTransformPoint(spriteBounds.max);
        hoverCollider.offset = new Vector2(
            (localMinimum.x + localMaximum.x) * 0.5f,
            (localMinimum.y + localMaximum.y) * 0.5f);
        hoverCollider.size = new Vector2(
            Mathf.Abs(localMaximum.x - localMinimum.x),
            Mathf.Abs(localMaximum.y - localMinimum.y));

        Transform hoverAnchor = villagerTransform.Find("HeadAnchor");
        if (hoverAnchor == null)
        {
            GameObject anchorObject = new GameObject("HeadAnchor");
            hoverAnchor = anchorObject.transform;
            hoverAnchor.SetParent(villagerTransform, false);
        }

        Vector3 worldHeadPosition = new Vector3(
            spriteBounds.center.x,
            spriteBounds.max.y + 0.15f,
            spriteBounds.center.z);
        hoverAnchor.localPosition = villagerTransform.InverseTransformPoint(worldHeadPosition);
        return hoverAnchor;
    }

    private GameObject SetPartSprite(Transform bodyTransform, string partName, Sprite sprite, string colorCode)
    {
        Transform partTransform = FindChild(bodyTransform, partName);
        if (partTransform == null)
        {
            Debug.LogError("The base body prefab is missing the '" + partName + "' object.", bodyTransform);
            return null;
        }

        SpriteRenderer spriteRenderer = partTransform.GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
        {
            Debug.LogError("The '" + partName + "' object on the base body prefab must have a SpriteRenderer.", partTransform);
            return partTransform.gameObject;
        }

        spriteRenderer.sprite = sprite;
        if (!string.IsNullOrEmpty(colorCode))
        {
            if (ColorUtility.TryParseHtmlString(colorCode, out Color color))
            {
                spriteRenderer.color = color;
            }
            else
            {
                Debug.LogError("The color code '" + colorCode + "' for '" + partName + "' is invalid.", spriteRenderer);
            }
        }

        return partTransform.gameObject;
    }

    private string SelectRandomColorCode(string[] colorCodes)
    {
        return colorCodes == null || colorCodes.Length == 0
            ? null
            : colorCodes[UnityEngine.Random.Range(0, colorCodes.Length)];
    }

    private Sprite SelectRandomSprite(Sprite[] sprites)
    {
        return sprites == null || sprites.Length == 0
            ? null
            : sprites[UnityEngine.Random.Range(0, sprites.Length)];
    }

    private Sprite FindNoneSleeveSprite(Sprite[] sprites, string bodyName, string fieldName)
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

        Debug.LogError("No 'none' sleeve sprite is configured for body '" + bodyName + "' field '" + fieldName + "'.");
        return null;
    }

    private Sprite SelectMatchingRightSleeveSprite(
        Sprite leftSleeveSprite,
        Sprite[] rightSleeveSprites,
        string bodyName)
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

        Debug.LogError("No matching right sleeve is configured for body '" + bodyName + "'.");
        return null;
    }

    private Transform FindChild(Transform parent, string childName)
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

    private IEnumerator RegenerateMana(PlayerSettings settings)
    {
        WaitForSeconds interval = new WaitForSeconds(settings.manaGainIntervalSeconds);
        while (true)
        {
            yield return interval;
            resources[manaResourceIndex].amount += settings.manaGainAmount;
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }
}
