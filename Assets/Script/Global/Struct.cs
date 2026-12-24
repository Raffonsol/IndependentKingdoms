using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;


// UI

public enum UIButtonAction
{
    Build,
    BuildRoad,
    TogglePanel,
    Pause,
    SummonVillager,
    CastSkill
}

[Serializable]
public class SkillDefinitionCollection
{
    public SkillDefinition[] skills;
}

[Serializable]
public class SkillDefinition
{
    public string id;
    public string name;
    public string description;
    public string actionId;
    public int iconIndex = -1;
    public bool showManaCost;
}

public enum UIValueType
{
    Resource,
    Population,
    AdultPopulation,
    ChildPopulation,
    Happiness,
    CommunityStorage,
}

[Serializable]
public class UIValueDefinition
{
    public UIValueType type = UIValueType.Resource;
    public ResourceType resourceType;
}


// Game Data

[Serializable]
public class BuildingPrefab
{
    public string name;
    public int[] prefabIds;
}

// character creation

[Serializable]
public class Body
{
    public string name;
    public bool isMale;
    public Sprite torsoSprite;
    public Sprite leftArmSprite;
    public Sprite rightArmSprite;
    public Sprite legSprite;
    public Sprite[] faceSprite;
    public Sprite[] earSprite;
    public Sprite[] hairSprite;
    public Sprite[] clothingTopSprite;
    public Sprite[] clothingBottomSprite;
    public Sprite[] leggingSprite;
    public Sprite[] bootSprite;
    public Sprite[] leftSleeveSprite;
    public Sprite[] rightSleeveSprite;

    public float rightLegXOffset;
    public float rightLegYOffset;
    public Vector2 sortingAnchorOffset;
    public Vector2 shadowSize = new Vector2(1f, 0.35f);
    public Vector2 shadowOffset;

   public float movementSpeed = 2f;
   public float movementDurationRangeX = 1f;
   public float movementDurationRangeY = 3f;
   public float idleDurationRangeX = 1f;
   public float idleDurationRangeY = 3f;
   
   public float legSwingAngle = 30f;
   public float legSwingSpeed = 6f;
   public float legPivotOffsetX = 0.45f;
   public float legPivotOffsetY = 0.45f;
   public float legSwingRunningAngle = 30f;
   public float legSwingRunningSpeed = 6f;
   public float idleHeaveHeight = 0.05f;
   public float idleHeaveSpeed = 1.5f;
}

[Serializable]
public class LegDefinitions
{
    public GameObject leg;
    public float legSwingAngle = 30f;
    public float legSwingSpeed = 6f;
    public Vector2 legPivotOffset = new Vector2(0.45f, 0.45f);
    public float legSwingRunningAngle = 30f;
    public float legSwingRunningSpeed = 6f;
}

[Serializable]
public class BodyCollection
{
    public BodyRecord[] bodies;
}

[Serializable]
public class BodyRecord
{
    public string name;
    public string torsoSprite;
    public string leftArmSprite;
    public string rightArmSprite;
    public string legSprite;
    public string[] faceSprite;
    public string[] earSprite;
    public string[] hairSprite;
    public string[] clothingTopSprite;
    public string[] clothingBottomSprite;
    public string[] leggingSprite;
    public string[] bootSprite;
    public string[] leftSleeveSprite;
    public string[] rightSleeveSprite;
    public bool isMale;
    public float rightLegXOffset;
    public float rightLegYOffset;
    public Vector2 sortingAnchorOffset;
    public Vector2 shadowSize = new Vector2(1f, 0.35f);
    public Vector2 shadowOffset;
    public float movementSpeed = 2f;
    public float movementDurationRangeX = 1f;
    public float movementDurationRangeY = 3f;
    public float idleDurationRangeX = 1f;
    public float idleDurationRangeY = 3f;
    public float legSwingAngle = 30f;
    public float legSwingSpeed = 6f;
    public float legPivotOffsetX = 0.45f;
    public float legPivotOffsetY = 0.45f;
    public float legSwingRunningAngle = 30f;
    public float legSwingRunningSpeed = 6f;
    public float idleHeaveHeight = 0.05f;
    public float idleHeaveSpeed = 1.5f;
}

[Serializable]
public class MonsterSpawnSettings
{
    public float spawnIntervalSeconds = 30f;
    public int maximumTotalAmount = 18;
    public float minimumVillagerDistance = 30f;
    public int spawnPositionAttemptsPerInterval = 100;
}

[Serializable]
public class MonsterDataCollection
{
    public MonsterSpawnSettings spawnSettings;
    public MonsterDefinition[] monsters;
    public MonsterAttackDefinition[] attacks;
}

[Serializable]
public class MonsterDataRecordCollection
{
    public MonsterSpawnSettings spawnSettings;
    public MonsterDefinitionRecord[] monsters;
    public MonsterAttackRecord[] attacks;
}

[Serializable]
public class MonsterAttackRecord
{
    public string id;
    public bool activeOnStart;
    public float gameTimeBeforeFirstAttackSeconds;
    public float minimumIntervalSeconds;
    public float maximumIntervalSeconds;
    public MonsterAttackMonsterAmountRecord[] monsters;
}

[Serializable]
public class MonsterAttackMonsterAmountRecord
{
    public string monsterId;
    public int minimumAmount;
    public int maximumAmount;
}

[Serializable]
public class MonsterAttackDefinition
{
    public string id;
    public bool activeOnStart;
    public float gameTimeBeforeFirstAttackSeconds;
    public float minimumIntervalSeconds;
    public float maximumIntervalSeconds;
    public MonsterAttackMonsterAmountDefinition[] monsters;
}

[Serializable]
public class MonsterAttackMonsterAmountDefinition
{
    public string monsterId;
    public int minimumAmount;
    public int maximumAmount;
}

[Serializable]
public class MonsterDefinitionRecord
{
    public string id;
    public bool canBeHunted;
    public float spawnWeight;
    public int maximumAmount;
    public float movementSpeed = 2f;
    public Vector2 movementDurationRange = new Vector2(1f, 3f);
    public Vector2 idleDurationRange = new Vector2(1f, 3f);
    public MonsterPartColorsRecord colors = new MonsterPartColorsRecord();
    public string[] faceSprites;
    public string[] torsoSprites;
    public string[] frontLegSprites;
    public string[] backLegSprites;
    public string[] rightArmSprites;
    public string[] leftArmSprites;
    public string[] weaponSprites;
    public string[] shieldSprites;
    public string[] tailSprites;
    public MonsterLegDefinition[] legDefinitions;
    public Vector2 rightFrontLegOffset;
    public Vector2 rightBackLegOffset;
    public Vector2 shadowSize = new Vector2(1.4f, 0.6f);
    public Vector2 shadowOffset;
    public MonsterCombatSettingsRecord combatSettings = new MonsterCombatSettingsRecord();
    public MonsterLootDropRecord[] deathDrops;
}

[Serializable]
public class MonsterDefinition
{
    public string id;
    public bool canBeHunted;
    public float spawnWeight;
    public int maximumAmount;
    public float movementSpeed;
    public Vector2 movementDurationRange;
    public Vector2 idleDurationRange;
    public MonsterPartColors colors;
    public Sprite[] faceSprites;
    public Sprite[] torsoSprites;
    public Sprite[] frontLegSprites;
    public Sprite[] backLegSprites;
    public Sprite[] rightArmSprites;
    public Sprite[] leftArmSprites;
    public Sprite[] weaponSprites;
    public Sprite[] shieldSprites;
    public Sprite[] tailSprites;
    public MonsterLegDefinition[] legDefinitions;
    public Vector2 rightFrontLegOffset;
    public Vector2 rightBackLegOffset;
    public Vector2 shadowSize = new Vector2(1.4f, 0.6f);
    public Vector2 shadowOffset;
    public CombatSettings combatSettings;
    public MonsterAttackFrame[] attackAnimationFrames;
    public MonsterLootDropDefinition[] deathDrops;
}

[Serializable]
public class MonsterPartColorsRecord
{
    public string face;
    public string torso;
    public string frontLeg;
    public string backLeg;
    public string frontLegRight;
    public string backLegRight;
    public string rightArm;
    public string leftArm;
    public string weapon;
    public string shield;
    public string tail;
}

[Serializable]
public class MonsterPartColors
{
    public Color face;
    public Color torso;
    public Color frontLeg;
    public Color backLeg;
    public Color frontLegRight;
    public Color backLegRight;
    public Color rightArm;
    public Color leftArm;
    public Color weapon;
    public Color shield;
    public Color tail;
}

[Serializable]
public class MonsterLootDropRecord
{
    public string resourceType;
    public string itemType;
    public int minimumAmount;
    public int maximumAmount;
}

[Serializable]
public class MonsterLootDropDefinition
{
    public bool isResource;
    public ResourceType resourceType;
    public VillagerItemType itemType;
    public int minimumAmount;
    public int maximumAmount;
}

public enum DroppedLootType
{
    Resource,
    Item
}

[Serializable]
public class MonsterCombatSettingsRecord
{
    public float maximumHealth = 100f;
    public float attackDamage = 10f;
    public float attackRange = 1.5f;
    public float attackWindupSeconds = 0.35f;
    public float attackRecoverySeconds = 0.65f;
    public float attackCooldownSeconds = 0.5f;
    public float runningSpeed = 4f;
    public float monsterReactionTimeSeconds = 0.8f;
    public float detectionIntervalReactionTimeMultiplier = 1f;
    public int detectionRangeCells = 6;
    public int circularDetectionRangeCells = 3;
    public int knockbackCells;
    // Despite the legacy name, these are ordered animation frames.
    public MonsterAttackFrameRecord[] attackHitPositions;
}

[Serializable]
public class MonsterAttackFrameRecord
{
    public MonsterAttackPartRecord[] bodyParts;
}

[Serializable]
public class MonsterAttackPartRecord
{
    public string name;
    public ArmMotionPoint position;
    public string flipOnAxis;
}

[Serializable]
public class MonsterAttackFrame
{
    public MonsterAttackPart[] bodyParts;
}

[Serializable]
public class MonsterAttackPart
{
    public string name;
    public Vector3 position;
    public bool hasPosition;
    public MonsterAttackFlipAxis flipOnAxis;
}

public enum MonsterAttackFlipAxis
{
    None,
    X,
    Y
}

[Serializable]
public class MonsterLegDefinition
{
    public string partName;
    public float legSwingAngle = 30f;
    public float legSwingSpeed = 6f;
    public Vector2 legPivotOffset = new Vector2(0.45f, 0.45f);
    public Vector2 localPositionOffset;
    public float legSwingRunningAngle = 30f;
    public float legSwingRunningSpeed = 6f;
}

[Serializable]
public class CharacterSettings
{
    public string[] eyeColorCodes;
    public string[] hairColorCodes;
    public string[] skinColorCodes;
    public string[] clothingTopColorCodes;
    public string[] clothingBottomColorCodes;
    public string[] leggingColorCodes;
    public string[] bootColorCodes;
}

[Serializable]
public class UISettings
{
    public Vector2 defaultCursorHotspot;
    public float uiIconScaleOnWorld = 1f;
    public bool trackVillagers = true;
    public Vector2 villagerIndicatorSize = new Vector2(24f, 24f);
    public float villagerIndicatorEdgeInset = 48f;
    public Vector2 hoverTooltipWorldOffset = new Vector2(0f, -2f);
    public Vector2 damagePopupWorldOffset = new Vector2(0f, 0.8f);
    public float damagePopupRiseSpeedPixelsPerSecond = 36f;
    public float damagePopupDurationSeconds = 0.9f;
    public float damagePopupFontSize = 24f;
    public Color damagePopupColor = Color.red;
    public int messageHistoryLimit = 40;
    public int messageVisibleCount = 6;
    public float quickMessageDurationSeconds = 5f;
}

[Serializable]
public class CalendarSettings
{
    public float dayDurationSeconds = 120f;
    public float nightDurationSeconds = 60f;
    public int daysPerSeason = 3;
    public float nightOverlayOpacity = 0.35f;
}

[Serializable]
public class MapSettings
{
    public Vector2 mapSize = new Vector2(1000f, 1000f);
    public float gridCellSize = 2f;
    public WaterGenerationSettings waterGenerationSettings = new WaterGenerationSettings();
    public WaterVisualSettings waterVisualSettings = new WaterVisualSettings();
    public float roadMovementSpeedMultiplier = 1.2f;
    public float roadMovementBonusRange = 1f;
    public float keyPointSelectionRadius = 9f;
    public float roadEndpointKeyPointTolerance = 2.5f;
    public float clickDragThresholdPixels = 5f;
    public Color validRoadPreviewColor = Color.green;
    public Color invalidRoadPreviewColor = Color.red;
    public float roadTileSpacing = 1f;
    public float maxRoadKeyPointDistance = 10f;
    public float roadEndpointKeyPointClearance = 9f;
    public int manaCostPerKeyPoint = 1;
    public float stuckMovementTimeoutSeconds = 2f;
    public float movingDestinationReplanThresholdCells = 0.5f;
    public float pathfindingRequestIntervalSeconds = 2f;
    public float combatPathfindingRequestCooldownSeconds = 1f;
    public int targetPathSearchCandidateLimit = 4;
    public float targetPathDetourRatio = 1.6f;
}

[Serializable]
public class WaterGenerationSettings
{
    public int edgeWaterWidthCells = 3;
    public int edgeCoveragePercentPerEdge = 35;
    public int riverCount = 2;
    public int minimumRiverWidthCells = 3;
    public int maximumRiverWidthCells = 5;
    public int riverMeanderAmplitudeCells = 10;
    public int riverControlPointCount = 5;
    public int randomSeed;
}

[Serializable]
public class WaterVisualSettings
{
    public float patternWorldWidth = 32f;
    public float verticalScrollSpeed = 0.2f;
    public float mainLayerOpacity = 1f;
    public float spumeLayerOpacity = 1f;
}

[Serializable]
public class PlayerSettings
{
    public int initialVillagerCount = 8;
    public int summonVillagerManaCost = 50;
    public int summonVillagerManaCostIncrement = 5;
    public float manaGainIntervalSeconds = 5f;
    public int manaGainAmount = 1;
    public ResourceInitialAmount[] initialResourceAmounts;
}

[Serializable]
public class ResourceCost
{
    public ResourceType resourceType;
    public int amount;
}

[Serializable]
public class ArmMotionPoint
{
    public float x;
    public float y;
    public float z; // Local rotation offset in degrees.
}

[Serializable]
public class GenderedArmMotion
{
    public ArmMotionPoint[] male;
    public ArmMotionPoint[] female;

    public ArmMotionPoint[] GetPositions(bool isMale)
    {
        return isMale ? male : female;
    }
}

[Serializable]
public class HouseSettings
{
    public int storageCapacity = 50;
    public Vector2Int defaultHouseDimensions = new Vector2Int(3, 3);
    public ResourceCost[] baseHouseCosts =
    {
        new ResourceCost { resourceType = ResourceType.Wood, amount = 10 }
    };
    public float firstConstructionDurationSeconds = 15f;
    public float constructionBreakDurationSeconds = 4f;
    public float secondConstructionDurationSeconds = 15f;
    public float hammerMotionDurationSeconds = 0.35f;
    public float hammerPauseDurationSeconds = 1.65f;
    public Vector3 productionProgressBarOffsetFromTop = new Vector3(0f, 0.1f, 0f);
    public GenderedArmMotion hammerHitPositions = new GenderedArmMotion
    {
        male = new[]
        {
            new ArmMotionPoint { x = 0.15f, y = 0.2f, z = 0f },
            new ArmMotionPoint { x = 0.3f, y = 0.05f, z = 0f }
        },
        female = new[]
        {
            new ArmMotionPoint { x = 0.15f, y = 0.2f, z = 0f },
            new ArmMotionPoint { x = 0.3f, y = 0.05f, z = 0f }
        }
    };
}

[Serializable]
public class HouseSettingsJson
{
    public int storageCapacity;
    public Vector2Int defaultHouseDimensions;
    public ResourceCostJson[] baseHouseCosts;
    public float firstConstructionDurationSeconds;
    public float constructionBreakDurationSeconds;
    public float secondConstructionDurationSeconds;
    public float hammerMotionDurationSeconds;
    public float hammerPauseDurationSeconds;
    public Vector3 productionProgressBarOffsetFromTop;
    public GenderedArmMotion hammerHitPositions;
}

[Serializable]
public class ResourceCostJson
{
    public string resourceType;
    public int amount;
}

[Serializable]
public class GameSettingsJsonCollection
{
    public UISettings uiSettings;
    public CalendarSettings calendarSettings;
    public MapSettings mapSettings;
    public PlayerSettingsJson playerSettings;
    public HouseSettingsJson houseSettings;
    public CommunityStorageSettingsJson communityStorageSettings;
    public DroppedLootSettings droppedLootSettings;
    public VillagerSettings villagerSettings;
    public ResourceSettings resourceSettings;
    public CombatSettings combatSettings;
    public SmiteSettings smiteSettings;
    public HaulerSettings haulerSettings;
    public StoneCraftingByproductSettings stoneCraftingByproductSettings;
}

[Serializable]
public class CommunityStorageSettingsJson
{
    public Vector2Int dimensions = new Vector2Int(7, 7);
    public int maximumAmountPerStorage = 100;
    public int unitsPerAdditionalIcon = 10;
}

[Serializable]
public class CommunityStorageSettings
{
    public Vector2Int dimensions = new Vector2Int(7, 7);
    public int maximumAmountPerStorage = 100;
    public int unitsPerAdditionalIcon = 10;
}

[Serializable]
public class PlayerSettingsJson
{
    public int initialVillagerCount = 8;
    public int summonVillagerManaCost = 50;
    public int summonVillagerManaCostIncrement = 5;
    public float manaGainIntervalSeconds = 5f;
    public int manaGainAmount = 1;
    public ResourceInitialAmountRecord[] initialResourceAmounts;
}

[Serializable]
public class ScaleModifierRange
{
    public Vector2 minimum = new Vector2(0.9f, 0.9f);
    public Vector2 maximum = new Vector2(1.1f, 1.1f);
}

[Serializable]
public class VillagerScaleSettings
{
    public ScaleModifierRange male = new ScaleModifierRange();
    public ScaleModifierRange female = new ScaleModifierRange();
}

[Serializable]
public class VillagerSettings
{
    public VillagerScaleSettings villagerScaleSettings = new VillagerScaleSettings();
    public VillagerCarryAnimationSettings playerCarryAnimation =
        new VillagerCarryAnimationSettings();
    public RequiredItemWaitInterruptibilitySettings requiredItemWaitInterruptibility =
        new RequiredItemWaitInterruptibilitySettings();
    public int combatHelpCallRangeCells = 8;
    public float communityStorageOperationPriority = 20f;
    public float communityStoragePriorityPerItem = 1f;
    public float hunterLowHealthStoragePriorityMultiplier = 5f;
    public float communityStorageSearchRetrySeconds = 5f;
    public float idleBehaviorDuration = 30f;
    public int explorationRadiusCells = 8;
    public float roadDetectionDistance = 2f;
    public float roadSearchDistance = 35f;
    public float runningSpeed = 4f;
    public Vector2 reactionTimeRange = new Vector2(0.5f, 1.3f);
    public float hungerIncreasePerSecond = 1f;
    public float fatigueIncreasePerSecond = 1f;
    public float fatigueRecoveryPerSecond = 2f;
    public float healthRecoveryPerSecond = 2f;
    public float lowHealthRestHealthThreshold = 50f;
    public float lowHealthRestOperationPriority = 1000f;
    public float homelessIdleFatigueRecoveryPerSecond = 0.25f;
    public float homeRestStartFatigueThreshold = 70f;
    public float homeRestFatigueThreshold = 40f;
    public float lazyHomeRestFatigueThreshold = 10f;
    public float productiveFatigueThreshold = 75f;
    public float idleHomeStayProbability = 0.5f;
    public float lazyIdleHomeStayProbability = 0.8f;
    public float emergencyFoodHungerThreshold = 70f;
    public float resumeTaskHungerThreshold = 50f;
    public float boredFoodSeekingHungerThreshold = 40f;
    public float hungerRestoredPerFoodUnit = 60f;
    public float housingOperationPriority = 100f;
    public float lazyHousingPriorityPenalty = 40f;
    public float foodOperationPriority = 0f;
    public float hungerFoodPriorityMultiplier = 2f;
    public float emergencyFoodPriorityBonus = 1000f;
    public float productiveOperationPriority = 80f;
    public float productiveOperationPriorityWhileMissingRequiredItem;
    public float nearbyCombatOperationPriority = 60f;
    public float angryCombatOperationPriorityBonus = 15f;
    public float cowardCombatOperationPriorityPenalty = 45f;
    public float helpfulConstructionOperationPriority = 150f;
    public float lootPickupOperationPriority = 20f;
    public float lootPickupProximityPriorityBonus = 40f;
    public float lootPickupProximityPriorityRangeCells = 8f;
    public float preferredLootPickupOperationPriority = 500f;
    public float foodResourceSearchRetrySeconds = 1f;
    public float resourceSearchRetrySeconds = 1f;
    public int housingSearchAttemptsBeforePause = 3;
    public float housingSearchRetrySeconds = 3f;
    public float pathFailureStuckDurationSeconds = 5f;
    public float gatheringDistance = 1.2f;
    public float gatheringPauseDurationSeconds = 1.65f;
    public float handMotionDurationSeconds = 0.35f;
    public ArmMotionPoint maleResourceHoldingArmPosition =
        new ArmMotionPoint { x = 1f, y = 0.6f, z = -200f };
    public ArmMotionPoint femaleResourceHoldingArmPosition =
        new ArmMotionPoint { x = 1f, y = 0.6f, z = -200f };
    public Vector3 resourceHoldingIconLocalPosition = new Vector3(0.35f, 0.45f, 0f);
    public string resourceHoldingIconSortingLayer = "Everything";
    public int resourceHoldingIconSortingOrder = 65;
    public GenderedArmMotion handHitPositions = new GenderedArmMotion
    {
        male = new[]
        {
            new ArmMotionPoint { x = 0.15f, y = 0.2f, z = 0f },
            new ArmMotionPoint { x = 0.3f, y = 0.05f, z = 0f }
        },
        female = new[]
        {
            new ArmMotionPoint { x = 0.15f, y = 0.2f, z = 0f },
            new ArmMotionPoint { x = 0.3f, y = 0.05f, z = 0f }
        }
    };
}

[Serializable]
public class VillagerCarryAnimationSettings
{
    public float frameDurationSeconds = 0.14f;
    public MonsterAttackFrameRecord[] frames;
}

[Serializable]
public class RequiredItemWaitInterruptibilitySettings
{
    public bool idleRestWander = true;
    public bool helpfulConstruction = true;
}

[Serializable]
public class ResourceSettings
{
    public float shakeDurationSeconds = 0.3f;
    public float shakeMagnitude = 0.08f;
    public float shakeFrequency = 24f;
}

[Serializable]
public class CombatSettings
{
    public float maximumHealth = 100f;
    public float attackDamage = 10f;
    public float attackRange = 1.5f;
    public float attackWindupSeconds = 0.35f;
    public float attackRecoverySeconds = 0.65f;
    public float attackCooldownSeconds = 0.5f;
    public float damageFlashDurationSeconds = 0.2f;
    public float runningSpeed = 4f;
    public float knockbackDurationPerCellSeconds = 0.3f;
    public float monsterReactionTimeSeconds = 0.8f;
    public float detectionIntervalReactionTimeMultiplier = 1f;
    public int detectionRangeCells = 6;
    public int circularDetectionRangeCells = 3;
    public int knockbackCells;
    public GenderedArmMotion attackHitPositions = new GenderedArmMotion
    {
        male = new[]
        {
            new ArmMotionPoint { x = 0.25f, y = 0.15f, z = 0f },
            new ArmMotionPoint { x = 0.45f, y = 0f, z = 0f }
        },
        female = new[]
        {
            new ArmMotionPoint { x = 0.25f, y = 0.15f, z = 0f },
            new ArmMotionPoint { x = 0.45f, y = 0f, z = 0f }
        }
    };
}

[Serializable]
public class SmiteSettings
{
    public int manaCost = 20;
    public float minimumDamage = 40f;
    public float maximumDamage = 50f;
    public float areaRadiusCells = 2f;
    public int knockbackCells = 2;
    public float animationFrameDurationSeconds = 0.1f;
    public float animationScale = 2f;
    public int animationSortingOrder = 200;
}

[Serializable]
public class HaulerSettings
{
    public int foodUnitsPerBatchStep = 10;
    public float searchRetrySeconds = 1f;
}

[Serializable]
public class StoneCraftingByproductSettings
{
    public float copperChance = 0.1f;
    public float tinChance = 0.1f;
}

[Serializable]
public class GameSettingsCollection
{
    public UISettings uiSettings = new UISettings();
    public CalendarSettings calendarSettings = new CalendarSettings();
    public MapSettings mapSettings = new MapSettings();
    public PlayerSettings playerSettings = new PlayerSettings();
    public HouseSettings houseSettings = new HouseSettings();
    public CommunityStorageSettings communityStorageSettings = new CommunityStorageSettings();
    public DroppedLootSettings droppedLootSettings = new DroppedLootSettings();
    public VillagerSettings villagerSettings = new VillagerSettings();
    public ResourceSettings resourceSettings = new ResourceSettings();
    public CombatSettings combatSettings = new CombatSettings();
    public SmiteSettings smiteSettings = new SmiteSettings();
    public HaulerSettings haulerSettings = new HaulerSettings();
    public StoneCraftingByproductSettings stoneCraftingByproductSettings =
        new StoneCraftingByproductSettings();
}

[Serializable]
public class DroppedLootSettings
{
    public float lifetimeSeconds = 1200f;
    public float pickupDistance = 0.35f;
    public float manaCostPerGridCell = 1f;
}

public enum VillagerItemType
{
    Axe,
    Pickaxe,
    Sword,
    SwordAndShield,
    Spear,
    SpearAndShield,
    Bow,
    Staff,
}

[Serializable]
public class ItemDefinition
{
    public VillagerItemType type;
    public int iconIndex;
    public string heldSpriteKey;
    public float attackDamage;
    public float attackRange;
    public bool hasHarvestResourceType;
    public ResourceType harvestResourceType;
    public ItemAnimationDefinition defaultAnimation;
}

[Serializable]
public class ItemDefinitionJson
{
    public string type;
    public int iconIndex;
    public string heldSpriteKey;
    public float attackDamage;
    public float attackRange;
    public string harvestResourceType;
    public ItemAnimationDefinitionJson defaultAnimation;
}

[Serializable]
public class ItemAnimationDefinition
{
    public float durationSeconds;
    public JobAnimationFrameRecord[] frames;
}

[Serializable]
public class ItemAnimationDefinitionJson
{
    public float durationSeconds;
    public JobAnimationFrameRecord[] frames;
}

[Serializable]
public class ItemDefinitionJsonCollection
{
    public ItemDefinitionJson[] itemDefinitions;
}

[Serializable]
public class VillagerInventoryEntry
{
    public VillagerItemType itemType;
    public int amount;
}

[Serializable]
public class VillagerResourceEntry
{
    public ResourceType resourceType;
    public int amount;
}

public enum VillagerHousingState
{
    FindingRoad,
    ClaimingHousePlot,
    GatheringHouseResources,
    DeliveringHouseResources,
    BuildingHouseStageOne,
    HouseConstructionBreak,
    BuildingHouseStageTwo,
    Housed
}

[Serializable]
public class HousePlotRecord
{
    public Vector2Int originCell;
    public Vector2Int dimensions;
    public Vector2Int entranceCell;
    public Vector3 center;
    public ResourceCost[] storedMaterials;
}

[Serializable]
public class CommunityStorageRecord
{
    public Vector2Int originCell;
    public Vector2Int dimensions;
    public Vector2Int entranceCell;
}

[Serializable]
public class HouseDefinitionRecord
{
    public string id;
    public float visualScale = 1f;
    public Vector2 visualOffset;
    public Vector2 sortingAnchorOffset;
    public Vector2 annexWorkPositionOffset;
    public string[] yardSprites;
    public string[] yardColorCodes;
    public string[] baseSprites;
    public string[] lowRoofSprites;
    public string[] highRoofSprites;
    public string[] secondLevelSprites;
    public string[] secondLevelExtensionSprites;
    public string[] extensionRoofSprites;
    public string[] annexSprites;
    public string[] annexRoofSprites;
    public string[] wallColorCodes;
    public string[] roofColorCodes;
}

[Serializable]
public class HouseDefinitionCollection
{
    public string buildStage1SpriteSheet;
    public string[] buildStage1ColorCodes;
    public string buildStage2SpriteSheet;
    public string[] buildStage2ColorCodes;
    public HouseDefinitionRecord[] houseDefinitions;
}

[Serializable]
public class HouseDefinition
{
    public string id;
    public float visualScale;
    public Vector2 visualOffset;
    public Vector2 sortingAnchorOffset;
    public Vector2 annexWorkPositionOffset;
    public Sprite[] yardSprites;
    public Color[] yardColors;
    public Sprite[] baseSprites;
    public Sprite[] lowRoofSprites;
    public Sprite[] highRoofSprites;
    public Sprite[] secondLevelSprites;
    public Sprite[] secondLevelExtensionSprites;
    public Sprite[] extensionRoofSprites;
    public Sprite[] annexSprites;
    public Sprite[] annexRoofSprites;
    public Color[] wallColors;
    public Color[] roofColors;
}

// AI

public enum NamePartType
{
    FullName,
    FirstPart,
    LastPart,
}
[Serializable]
public class NamePart
{
    public NamePartType type;
    public string value;
    public bool worksForMen;
    public bool worksForWomen;
}

[Serializable]
public class NamePartJson
{
    public string type;
    public string value;
    public bool worksForMen;
    public bool worksForWomen;
}

[Serializable]
public class NamePartJsonCollection
{
    public NamePartJson[] nameParts;
    public NameReplacementRecord[] nameReplacements;
}

[Serializable]
public class NameReplacementRecord
{
    public string searchText;
    public string replacementText;
}

[Serializable]
public class NameReplacement
{
    public string searchText;
    public string replacementText;
}

public enum JobType
{
    Explorer,
    Forager,
    Farmer,
    Miner,
    Lumberjack,
    Hunter,
    Woodwright,
    Tailor,
    Alchemist,
    Soldier,
    Mage,
    Hauler,
    Blacksmith,
    Tinker,
    Merchant,
    None
}

public enum JobWorkType
{
    Exploration,
    FieldGathering,
    Production,
    Combat,
    Hauling
}

public enum CombatTargetFilterType
{
    CanBeHunted,
    MaximumDistance
}

public enum HaulerTaskType
{
    None,
    Food,
    Items
}

[Serializable]
public class JobDefinitionJsonCollection
{
    public JobDefinitionJson[] jobs;
}

[Serializable]
public class JobDefinitionJson
{
    public string jobType;
    public string workType;
    public bool needsAnnex;
    public bool gatherAnyAvailableResource;
    public string[] resourceTypes;
    public string requiredEquippedItemType;
    public CombatTargetFilterJson[] combatTargetFilters;
    public int harvestAmount;
    public float gatheringDistance;
    public float gatheringPauseDurationSeconds;
    public float resourceSearchRetrySeconds;
    public float handMotionDurationSeconds;
    public JobAnimationFrameRecord[] workAnimationFrames;
    public float workMotionIntervalSeconds;
    public ProductionRecipeJson[] productionRecipes;
}

[Serializable]
public class JobDefinition
{
    public JobType jobType;
    public JobWorkType workType;
    public bool needsAnnex;
    public bool gatherAnyAvailableResource;
    public ResourceType[] resourceTypes;
    public bool requiresEquippedItem;
    public VillagerItemType? requiredEquippedItemType;
    public CombatTargetFilter[] combatTargetFilters;
    public int harvestAmount;
    public float gatheringDistance;
    public float gatheringPauseDurationSeconds;
    public float resourceSearchRetrySeconds;
    public float handMotionDurationSeconds;
    public JobAnimationFrameRecord[] workAnimationFrames;
    public float workMotionIntervalSeconds;
    public ProductionRecipeDefinition[] productionRecipes;
}

[Serializable]
public class CombatTargetFilterJson
{
    public string filterType;
    public float maximumDistanceCells;
}

[Serializable]
public class CombatTargetFilter
{
    public CombatTargetFilterType filterType;
    public float maximumDistanceCells;
}

[Serializable]
public class JobAnimationFrameRecord
{
    public JobAnimationPartRecord[] bodyParts;
}

[Serializable]
public class JobAnimationPartRecord
{
    public string name;
    public ArmMotionPoint position;
    public string flipOnAxis;
}

[Serializable]
public class ProductionRecipeJson
{
    public string itemType;
    public ResourceCostJson[] inputCosts;
    public int outputAmount;
    public float productionDurationSeconds;
}

[Serializable]
public class ProductionRecipeDefinition
{
    public VillagerItemType itemType;
    public ResourceCost[] inputCosts;
    public int outputAmount;
    public float productionDurationSeconds;
}

[Serializable]
public class RenovationDefinitionJsonCollection
{
    public ResourceCostJson[] annexRenovationCosts;
}


public enum VillagerBehaviorMode
{
    Idle,
    Wander,
    Work,
    Eat,
    Sleeps,
    EndingTask,
    Alert,
    Fighting,
    Fleeing,
    Dying,
    Building,
    LookingForFood,
    Foraging,
    LoadingToStorage,
    WorkingOnHome,
    Stuck
}

[Serializable]
public class VillagerBehaviorStage
{
    public float duration;
    public VillagerBehaviorMode mode;
    public bool isPrimary;
}

public enum VillagerPersonalityType
{
    Angry, //Stops whatever they are doing when there is a chance to go for a fight
    Coward, //Avoids starting fights but defends themselves when attacked
    Adventurer, //More likely to go hunting/foraging
    Lazy, //Takes longer to start new actions/routines
    Helpful, //helps other villagers build their homes and upgrades
    Impatient, //Gathers resource faster, and moves slightly faster, but has less health in combat
    Perfectionist, //Building and crafting takes longer, but produces more output
    Polyamorous, //Does not need to marry another villager in order to reproduce with them
    Loner, //Less likely to get married
}

[Serializable]
public class VillagerPersonalityValue
{
    public VillagerPersonalityType type;
    public int chance; //percentage
    public VillagerPersonalityType[] incompatibleWith;
    public string description;
}

[Serializable]
public class VillagerPersonalityValueJson
{
    public string type;
    public int chance;
    public string[] incompatibleWith;
    public string description;
}

[Serializable]
public class VillagerPersonalityValueJsonCollection
{
    public VillagerPersonalityValueJson[] villagerPersonalityValues;
}

[Serializable]
public class Person
{
    public string name;
    public string familyName;
    public int age;
    public bool isMale;
    public float reactionTime;
    public VillagerPersonalityType[] personalityTypes;

    public string skinColor;
    public string hairColor;
    public string eyeColor;
    public string clothingTopColor;
    public string clothingBottomColor;
    public string leggingColor;
    public string bootColor;

    public string hairAssetName;
    public string faceAssetName;
    public string earAssetName;
    public string baseClothingTopAssetName;
    public string baseClothingBottomAssetName;
    public string baseLeggingAssetName;
    public string baseBootAssetName;
    public string baseSleeveAssetName;
}

[Serializable]
public class VillagerRecord
{
    public Person person;

    public Villager Villager { get; private set; }

    public VillagerRecord(Person person, Villager villager)
    {
        this.person = person;
        Villager = villager;
    }
}




/////////

public enum ResourceType
{
    Gold,
    Food,
    Mana,
    Wood,
    Stone,
    Iron,
    Leather,
    Cloth,
    Gems,
    Herbs,
    Copper,
    Tin,
    Bronze,
    
    // Add more resources as needed

}

[Serializable]
public class ResourceRecord
{
    public ResourceType type;
    public int amount;
}

[Serializable]
public class ResourceDefinition
{
    public ResourceType type;
    public int iconIndex;
    public bool isCommunityStorageResource;
}

[Serializable]
public class ResourceDefinitionJson
{
    public string type;
    public int iconIndex;
    public bool isCommunityStorageResource;
}

[Serializable]
public class ResourceDefinitionJsonCollection
{
    public ResourceDefinitionJson[] resourceDefinitions;
}

[Serializable]
public class ResourceObjectDataCollection
{
    public ResourceObjectDefinitionRecord[] resourceObjects;
}

[Serializable]
public class ResourceInitialAmountRecord
{
    public string type;
    public int initialAmount;
}

[Serializable]
public class ResourceObjectData
{
    public ResourceObjectDefinition[] resourceObjects;
}

[Serializable]
public class OutcropDataCollection
{
    public OutcropDefinitionRecord[] outcrops;
}

[Serializable]
public class OutcropDefinitionRecord
{
    public string id;
    public string prefabResourcePath;
    public OutcropSpawnSettings spawnSettings;
    public OutcropResourceObjectRecord[] resourceObjects;
}

[Serializable]
public class OutcropDefinition
{
    public string id;
    public GameObject prefab;
    public OutcropSpawnSettings spawnSettings;
    public OutcropResourceObjectDefinition[] resourceObjects;
}

[Serializable]
public class OutcropSpawnSettings
{
    public int count;
    public float edgePadding;
    public float minimumSpacing;
    public int placementAttemptsPerOutcrop;
    public bool randomizeRotation;
    public Vector2 baseResourceScale = Vector2.one;
    public Vector2 scaleRange = Vector2.one;
    public int randomSeed;
}

[Serializable]
public class OutcropResourceObjectRecord
{
    public string hierarchyPath;
    public string resourceObjectDefinitionId;
    public string visualSpriteName;
}

[Serializable]
public class OutcropResourceObjectDefinition
{
    public string hierarchyPath;
    public ResourceObjectDefinition resourceObjectDefinition;
    public Sprite visualSprite;
}

[Serializable]
public class ResourceInitialAmount
{
    public ResourceType type;
    public int initialAmount;
}

[Serializable]
public class ResourceOutputRecord
{
    public string type;
    public string primaryResourceType;
    public string visualSpriteName;
    public string visualColor;
    public int visualSortingOrder;
    public int fullCutAmount;
    public int bareHandAmount;
    public float bareHandShakeMagnitudeMultiplier = 1f;
    public float toolShakeMagnitudeMultiplier = 1f;
    public Vector2Int interactionOffset;
    public float resourceRegenerationPerSecond;
    public int resourceRegenerationLimit;
}

[Serializable]
public class ResourceOutputDefinition
{
    public ResourceType type;
    public ResourceType primaryResourceType;
    public bool primaryResourceTypeWasExplicitlySet;
    public Sprite visualSprite;
    public Color visualColor;
    public int visualSortingOrder;
    public int fullCutAmount;
    public int bareHandAmount;
    public float bareHandShakeMagnitudeMultiplier;
    public float toolShakeMagnitudeMultiplier;
    public Vector2Int interactionOffset;
    public float resourceRegenerationPerSecond;
    public int resourceRegenerationLimit;
}

[Serializable]
public class MapObjectSpawnSettings
{
    public int count;
    public float edgePadding;
    public float minimumSpacing;
    public int placementAttemptsPerObject;
    public bool randomizeRotation;
    public Vector2 visualOffset;
    public Vector2 scaleRange = Vector2.one;
    public int randomSeed;
    public MapObjectRuntimeSpawningSettings runtimeSpawning;
}

[Serializable]
public class MapObjectRuntimeSpawningSettings
{
    public float spawnIntervalSeconds;
    public int maximumTotalAmount;
}

public enum MapObjectOccupancyMode
{
    SingleCell,
    SpriteBounds,
    ConfiguredCells
}

public enum EnvironmentObjectPlacementMode
{
    Land,
    RiverCrossing
}

[Serializable]
public class ResourceObjectDefinitionRecord
{
    public string id;
    public string primaryResourceType;
    public MapObjectSpawnSettings spawnSettings;
    public string occupancyMode;
    public Vector2 sortingAnchorOffset;
    public string sortingLayerName;
    public Vector2 shadowOffset;
    public int initialStage;
    public int finalStage;
    public ResourceObjectStageRecord[] stages;
}

[Serializable]
public class ResourceObjectDefinition
{
    public string id;
    public ResourceType primaryResourceType;
    public bool primaryResourceTypeWasExplicitlySet;
    public MapObjectSpawnSettings spawnSettings;
    public MapObjectOccupancyMode occupancyMode;
    public Vector2 sortingAnchorOffset;
    public string sortingLayerName;
    public Vector2 shadowOffset;
    public int initialStage;
    public int finalStage;
    public ResourceObjectStageDefinition[] stages;
}

[Serializable]
public class ResourceObjectStageRecord
{
    public ResourceObjectVisualRecord[] visuals;
    public ResourceOutputRecord[] outputs;
    public bool hasShadow;
    public Vector2 shadowSize;
    public float secondsToNextStage;
}

[Serializable]
public class ResourceObjectStageDefinition
{
    public ResourceObjectVisualDefinition[] visuals;
    public ResourceOutputDefinition[] outputs;
    public bool hasShadow;
    public Vector2 shadowSize;
    public float secondsToNextStage;
}

[Serializable]
public class ResourceObjectVisualRecord
{
    public string spriteName;
    public string color;
    public int sortingOrder;
}

[Serializable]
public class ResourceObjectVisualDefinition
{
    public Sprite sprite;
    public Color color;
    public int sortingOrder;
}

[Serializable]
public class EnvironmentObjectDataCollection
{
    public EnvironmentObjectDefinitionRecord[] environmentObjects;
}

[Serializable]
public class EnvironmentObjectData
{
    public EnvironmentObjectDefinition[] environmentObjects;
}

[Serializable]
public class EnvironmentObjectDefinitionRecord
{
    public string id;
    public MapObjectSpawnSettings spawnSettings;
    public string placementMode;
    public int riverCrossingSpanCells;
    public string occupancyMode;
    public Vector2 sortingAnchorOffset;
    public string sortingLayerName;
    public int initialStage;
    public int finalStage;
    public EnvironmentObjectStageRecord[] stages;
}

[Serializable]
public class EnvironmentObjectDefinition
{
    public string id;
    public MapObjectSpawnSettings spawnSettings;
    public EnvironmentObjectPlacementMode placementMode;
    public int riverCrossingSpanCells;
    public MapObjectOccupancyMode occupancyMode;
    public Vector2 sortingAnchorOffset;
    public string sortingLayerName;
    public int initialStage;
    public int finalStage;
    public EnvironmentObjectStageDefinition[] stages;
}

[Serializable]
public class EnvironmentObjectStageRecord
{
    public string shadowSpriteName;
    public EnvironmentObjectVisualRecord[] visuals;
    public EnvironmentObjectOccupancyMaskRecord occupancyMask;
    public float secondsToNextStage;
}

[Serializable]
public class EnvironmentObjectOccupancyMaskRecord
{
    public Vector2Int originOffset;
    public string[] rows;
}

[Serializable]
public class EnvironmentObjectStageDefinition
{
    public Sprite shadowSprite;
    public EnvironmentObjectVisualDefinition[] visuals;
    public string[] occupancyMaskRows;
    public Vector2Int occupancyMaskOffset;
    public float secondsToNextStage;
}

[Serializable]
public class EnvironmentObjectVisualRecord
{
    public string spriteName;
    public string color;
    public int sortingOrder;
}

[Serializable]
public class EnvironmentObjectVisualDefinition
{
    public Sprite sprite;
    public Color color;
    public int sortingOrder;
}
