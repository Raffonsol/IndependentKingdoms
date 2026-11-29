# Project Instructions

## Project direction

Independent Kingdoms is intended to be an unusual, mostly autonomous city builder inspired loosely by *Banished*. Villagers—not the player—should identify needs, choose work based on their personalities and the town's needs, gather resources, and build homes and other structures. The simulation is intended to include resource production and trade, aging, family formation and children, death, and monster attacks that encourage defense and equipment production.

The player is a town-level influence rather than a direct building manager: the player can inspect resources, spend mana to create roads, issue broad orders and warnings, and buy upgrades or skills that benefit the town. Villagers should generally navigate and establish structures around the player's roads. Treat these as design goals, not features that are already implemented.

## Current state at a glance

The active prototype is a Unity 2D project. `Assets/Scenes/MainGame.unity` is the primary scene; `Assets/Scenes/SampleScene.unity` is also present. The current gameplay foundation includes initial villager creation and visual customization, simple movement and road wandering, map resource placement, road drawing, mana regeneration, and some resource and villager UI. A read-only message inbox is available from the top bar; it stores up to the configured message limit, shows the newest entries first at the bottom, and persists its history in game saves.

Map water is generated before resources and environment objects. Water tiles overlay the grass on the `Ground` sorting layer, occupy one grid cell, block movement and placement, and are saved with the world. The replaceable `MapManager.DetermineWaterCells()` currently generates irregular edge water and configurable meandering rivers; water visuals select one of six canonical sprites from neighboring-cell masks and rotate it to fit. Notched-mask sprite slots currently alias the connected artwork. Map size and generation settings come from `GameSettings.json`.

The water tile shader clips a repeated moving pattern and stationary spume overlay to the blue pixels of each shoreline sprite, leaving shoreline pixels untouched. The main effect texture repeats; the spume texture uses mirrored repetition to avoid hard tile seams. Pattern width, scroll speed, and layer opacities are configured in `GameSettings.json` under `mapSettings.waterVisualSettings`.

Villagers have an initial housing loop: they seek a road, enter a FIFO plot-claim queue, claim an available grid footprint beside a road, gather configured resources from registered map resources into their personal resource inventory, carry the required materials back to the plot, and deposit them before construction starts. `buildStage1` and `buildStage2` show the two construction phases; villagers hammer at the plot, take a configured break between phases, then finish a randomly selected house using its base and low-roof sprites. Per-house visual scale and x/y offset, plus per-stage/per-part color palettes, are configurable in `HouseDefinitions.json`. Plots block pathfinding and reject roads from the start of construction through completion; claims that have not reached stage one can still be canceled by roads. House sprites are assembled at runtime from `BuildingParts`, so no house prefab is required. House visuals use the same `LowObjects` SortingGroup pattern as the mover body prefab, with internal sprite orders for layered parts. Each villager starts with an empty inventory and `VillagerWeaponType.None`. The item inventory/equipment API can add/remove item stacks and equip an axe when one is in inventory, but axe production and distribution are not implemented. A bare-handed villager can gather at most the configured `bareHandAmount` from a resource; an equipped axe permits gathering its remaining `fullCutAmount`. Gathering is a repeating hit-and-pause loop with a script-driven arm motion and resource shake. `ResourceDefinitions.json` configures harvest amounts and each resource's grid-cell `interactionOffset`; for example, Wood currently uses `(0, 1)` so villagers approach the cell above the tree. Gathering timing/hand positions, staged house construction timings/hammer motion, and resource shake tuning are in `GameSettings.json`. House part definitions, house scale, offsets, colors, and construction sprite-sheet names are in `HouseDefinitions.json`. Each initial villager's `Person.reactionTime` is randomly set from the configured 0.5–1.3 second range. Reaction delays should delay a decided routine transition, not freeze a villager that is already moving: preserve the current routine/action until the delay expires. A villager waiting to claim a plot after reaching a road is already at its decision point and should stand still during that claim delay. New roads only trigger a delayed reconsideration for villagers currently seeking a road; they should not interrupt other routines. If a routine ends while the next routine is being decided, switch immediately to idle while waiting.

Runtime resource-object placement considers a cell occupied if it contains a resource object, a road, a reserved or claimed house/workplace plot, a building or community storage, a villager, or a monster. This definition applies to runtime resource spawning; it does not change pathfinding blockers. Camera proximity does not make a cell occupied. Resource runtime spawn timers restart at the configured interval after loading a save.

`Mover` uses simple cardinal grid A* through `MapManager` for targeted movement and wandering. Water and registered resource-object cells (currently trees) block movement; house footprints become blockers only after materials are deposited and construction begins. Unstarted claimed plots, roads, villagers, and physics/collision queries do not block movement. Villager and monster spawn selection avoids occupied cells, and summoning rejects blocked cells. Mover recovery relocates actors found on blocked cells immediately and teleports actors who stop making progress to the nearest unoccupied cell after `stuckMovementTimeoutSeconds`. Keep this simple until a separate obstacle system is requested. Villager resource searches validate paths to resource interaction positions before reserving a target, skip targets whose paths fail, and retry when map/resource availability changes; the no-target retry interval is configured in `GameSettings.json`. Resource approaches use their configured interaction offset when nonzero. Road-seeking villagers choose and retain a road target while traveling, rather than switching to whichever road is momentarily closest; a new road may be considered after its reaction delay. Road rendering follows the original road keypoint path. The separately tracked road occupancy cells use orthogonal grid steps, and the optional `UIManager` debug grid highlights those occupied road cells. The scene assigns the road-line prefab as the temporary green outline for claimed plots; runtime visuals replace it with construction sprites and a finished house. There is still no job/personality decision system, food production or trade, household/relationship/reproduction/aging simulation, or combat. `Monster` remains an empty `Mover` subclass. `Buildings.json` is not loaded by `GameData`; it describes a road entry and does not provide a working building-definition system.

Environment-object occupancy is a hard blocker: every occupied body cell blocks pathfinding, construction (including roads and plots), and skill targeting. Shadows never occupy cells. `ConfiguredCells` masks are stage-specific JSON rows (`#` occupied, `.` empty), listed from top to bottom and interpreted left to right; each character maps to one fixed-size grid cell, anchored at the rendered visual's lower-left grid cell. `originOffset` is an optional grid-cell adjustment. Keep this meaning consistent in future map placement and targeting systems.

`MapManager` caches walkability connected components by `PathfindingRevision` to reject unreachable path requests before A*; A* uses a min-heap for its open set. When a villager receives a failed path request, it pauses path-dependent routines in the Stuck behavior for `villagerSettings.pathFailureStuckDurationSeconds`. Hunger continues during this pause, and normal operation priorities are recalculated when it ends so emergency food can take precedence.

Water cells are also hard blockers and count as occupied during initial/runtime resource and environment-object placement. Saved water-cell coordinates replace newly generated water before saved roads and map objects are restored. A `randomSeed` of zero selects a fresh generation; nonzero values make new-map generation repeatable.

## Code and asset layout

- `Assets/Script/Global/`
  - `GameData.cs`: static configuration/data loader.
  - `GameOverlord.cs`: scene-level singleton and road-tile prefab reference.
  - `Player.cs`: owns resource balances and villager registry, creates initial villagers, regenerates mana, and places the claimed-plot prefab.
  - `MapManager.cs`: water generation and tile placement, map resource placement, grid-based pathfinding, grid queries, interactive road creation, plot reservations, and FIFO plot claiming.
  - `Struct.cs`: shared serializable records, settings classes, and enums.
- `Assets/Script/2DObjectComponents/`
  - `Mover.cs`: cardinal-grid path following, facing, and simple leg/idle animation.
  - `Villager.cs`: road seeking followed by plot claiming, material gathering/delivery, and staged house construction; owns personal inventory and equipped weapon state.
  - `HouseVisual.cs`: assembles construction-stage sprites and finished house-part sprites on a claimed plot.
  - `ResourceObject.cs`: resource type, JSON-backed harvest amounts and interaction offset, remaining yields, and script-driven shake animation.
  - `VillagerHandMotion.cs`: script-driven gathering hit motion for a villager's right arm.
  - `VillagerNameGenerator.cs`: name selection from loaded name parts.
  - `Monster.cs`: currently an empty `Mover` subclass.
  - `Camera.cs`: camera pan and zoom input.
- `Assets/Script/UI/`: resource display, road/skill UI actions, off-screen villager indicators, and hover tooltips.
- `Assets/Script/UI/MessageSystem.cs`: scene singleton for system/villager messages, the inbox panel, and bounded message history.
- `Assets/Resources/Data/`: JSON consumed by the data loader, including `HouseDefinitions.json`; `Buildings.json` is not consumed yet.
- `Assets/Resources/Water/`: shoreline and water-fill sprites, tiled water-effect textures, and the water-surface shader.
- `Assets/Resources/Data/Skills.json`: skill IDs, display names, descriptions, and whether a skill tooltip displays mana cost.
- `Assets/Resources/BodyParts/`, `Assets/Resources/ResourceParts/`, and `Assets/Resources/BuildingParts/`: sprite assets used by the current JSON and prefabs/runtime visuals.
- `Assets/Prefabs/`: road tile, mover/body, tree resource, water tile, and UI tooltip/road-preview assets.

### UI panel and overlay conventions

`UIManager` owns the `GameObject[] panels` registry serialized on its `MainGame` scene object. The array index is part of the button contract: `UIButton` with `UIButtonAction.TogglePanel` uses its `id` as the index passed to `UIManager.TogglePanel`. Keep panel-index fields in `UIManager` aligned with the corresponding scene array entries.

Fixed-position UI panels belong directly in the `MainGame` scene under its Canvas, disabled by default, with their scene GameObject references assigned in `UIManager.panels`. Do not create prefabs or runtime-instantiated prefabs for these panels. Add new panels to the scene and register them at the intended array index; retain their existing panel component and `UIManager` show/refresh flow. Current entries are Skills (0), Villager Details (1), Villager Job Assignment (2), Game Menu (3), Villager Info (4), and Messages (5). The message panel host is a fixed, right-side scene object; `MessageSystem` builds its tall scrollable contents and top-bar speech-bubble placeholder at runtime.

Reserve prefabs and runtime placement for hover/tooltips and other UI whose position must follow a target in the game world outside the Canvas. Their position is derived at runtime, so they cannot use a fixed scene placement.

Panel close buttons must use `UIButton` with `UIButtonAction.TogglePanel` and the registered panel's array index. Do not close panels with a separate direct `SetActive(false)` button listener. Script-generated close buttons should get their index from `UIManager.TryGetPanelIndex` and be configured through `UIButton.ConfigurePanelToggle`.

The former Build panel is now the Skills bar (`SkillsPanel`). Its skill buttons keep their gameplay `UIButtonAction` and specify a `skillId` that matches an entry in `Skills.json`; load names and descriptions through `GameData`, not button-local text. Configure the shared `SkillHover` prefab through `UIManager` for these Canvas-button hovers. `showManaCost` controls the optional icon/cost row; read summon cost from `Player.SummonVillagerManaCost` and its icon from `UIManager.GetResourceIcon(ResourceType.Mana)`, rather than duplicating the cost in JSON or the tooltip.

`MessageSystem` is the singleton interface for user-facing messages: use `SendSystemMessage` for system notices and `SendVillagerMessage` for villager speech. It retains the newest `uiSettings.messageHistoryLimit` messages (currently 40), displays `uiSettings.messageVisibleCount` rows (currently 6), and scrolls to the bottom on new messages. The history is saved with each game; snapshots from before message history was added load with an empty inbox. Route actionable player-facing warnings through this inbox rather than leaving them only in the console; keep developer diagnostics and configuration/spawn warnings in logs.

The summon-immigrants skill starts at `playerSettings.summonVillagerManaCost` and increases by `playerSettings.summonVillagerManaCostIncrement` after each successful summon. The current cost is runtime player state and must be included in saves; older saves without it use the configured base cost.

Off-screen villager direction indicators are hidden during normal play. The existing `UIManager.showDebugGrid` toggle enables indicators for all off-screen villagers; when it is off, show one only for the selected villager while `VillagerDetailsPanel` is open.

## Data loading and configuration

`GameData` is a plain C# singleton (`GameData.Instance`), not a `MonoBehaviour`. Its static instance is created by `Load()` on first type access. It loads `TextAsset`s through Unity `Resources.Load` from `Assets/Resources/Data/`, parses them with `JsonUtility`, and resolves body/building sprite names from their corresponding `Resources` folders.

Currently loaded data:

- `Bodies.json`: a top-level JSON array; `GameData` wraps it in a `BodyCollection` shape before parsing. Body records hold sprite names, gender, movement/animation tuning, and offsets.
- `CharacterSettings.json`: color-code arrays used when creating villagers.
- `Skills.json`: skill IDs, display names, descriptions, and optional mana-cost-row visibility for the shared skill hover tooltip.
- `NamingParts.json`: a `nameParts` array; its `type` values use exact `NamePartType` member names (`FullName`, `FirstPart`, or `LastPart`).
- `ResourceDefinitions.json`: a `resourceDefinitions` array. The loader expects exactly one valid entry per `ResourceType`, identified by its exact enum member name. It also checks icon indices, initial amounts, and full-cut/bare-hand harvest yields. Each entry's integer `interactionOffset` is added to the resource's grid cell to choose its interaction cell; `(0, 0)` retains the regular approach behavior. Resource regeneration fields use resource-generic names, not tree-specific names.
- `ResourceObjects.json`: per-resource map placement, optional `spawnSettings.runtimeSpawning` interval and total object limit, and stage-based sprites, harvest outputs, shadows, and growth durations. Tree runtime spawns begin at `initialStage`; their limit counts the objects already placed by the initial map spawn. A runtime maximum of zero disables runtime spawning for that definition.
- `VillagerPersonalityValues.json` uses exact `VillagerPersonalityType` member names for both `type` and `incompatibleWith`; `GameSettings.json` house costs use exact `ResourceType` member names for `resourceType`. Parse these through string DTOs and validate enum names before converting them; `JsonUtility` enum fields remain runtime types, not JSON string bindings.
- `HouseDefinitions.json`: a `houseDefinitions` array with IDs, per-house visual scale and world-space x/y visual offset, sprite-name arrays, and HTML color-code palettes for each house-part category. The loader validates referenced sprites and colors in `Resources/BuildingParts/`; each definition must include a base and low roof. The two construction stages each have a separate color palette and are loaded as sliced sprite groups from the same folder.
- `GameSettings.json`: `uiSettings`, `mapSettings`, `playerSettings`, `houseSettings`, `villagerSettings`, and `resourceSettings`, parsed into the matching classes in `Struct.cs`. Map dimensions, water edge/river generation and water visual tuning, message-history and visible-row limits, house dimensions/material costs/construction timing, villager behavior and hit motion, resource search retry timing, and resource shake tuning are JSON-backed.

`Player`, `MapManager`, and `UIManager` read their relevant settings from `GameData`; each `Villager` reads its AI settings there as well. `Player` creates separate runtime resource balances from resource definitions; keep that mutable simulation state distinct from static configuration. Missing or invalid JSON is generally reported with `Debug.LogError` and empty arrays, `null`, or default settings, so preserve clear validation and error reporting when extending the loader.

### Configuration migration rule

The project goal is for gameplay rules and tunable values to be JSON-backed and loaded through `GameData`. Inspector fields should be limited to prefab references and debug-only controls. When adding or changing systems:

- Put gameplay and balance values (for example map size and tree generation, resource type/amount, camera controls, villager behavior timings/speeds, button action/ID, and UI behavior settings) in a suitable JSON data model and expose loaded values through `GameData`.
- Keep runtime state (resource balances, current jobs, needs, households, road network state) in the owning simulation component/service; do not store live state in the static configuration singleton.
- Keep prefab references in Unity serialization where instantiation requires them. Use the existing JSON sprite-name-to-`Resources`-asset pattern where appropriate, and validate every referenced asset.
- Do not add a second settings source or leave an inspector fallback that silently overrides JSON. Validate ranges and required entries at load/initialization time.
- If adding JSON-backed definitions, add their record/collection types, loader, validation, and `GameData` property together. Update consumers to use the loaded definition rather than embedding values in a component.

Examples of settings still serialized as gameplay configuration include `GameCamera` movement and zoom values, `ResourceObject` type, and `UIButton` action/ID. Map size and water generation, resource harvest yields and interaction offsets, villager reaction-time range and behavior/animation settings, and house dimensions/cost/stage timings/hammer motion are JSON-backed. House art is defined in `HouseDefinitions.json`. `Player` holds the base villager and claimed-space prefab references. Body movement and animation settings are already supplied from `Bodies.json`, although `Mover` retains serialized defaults. `UIManager` mixes prefab/asset references and debug controls with configuration; its debug grid options are appropriate inspector controls, while other tunable behavior should follow the JSON rule.

## Singleton and communication patterns

There are two distinct patterns:

- `GameData` is a process-wide, lazily initialized static data object.
- `GameOverlord`, `Player`, `MapManager`, and `UIManager` are scene `MonoBehaviour`s with static `Instance` accessors and duplicate-instance checks in `Awake`. They are scene objects, not persistent `DontDestroyOnLoad` services.

The current dependency flow includes `Player` reading `GameData`, creating and registering initial villagers, and exposing runtime resources; `MapManager` reading map settings and coordinating map resources, road cells, and plot reservations; `Villager` reading housing configuration and querying `MapManager`/`Player`; and UI components querying `Player`, `MapManager`, and `UIManager`. `Player.Start()` creates villagers after scene `Awake()` calls, so it relies on its own configuration/resources being initialized in `Awake()`.

For new systems, prefer explicit initialization/dependencies and narrow interfaces over adding more global `Instance` lookups. A small scene bootstrap/composition root can validate required services and initialize them in a known order. Keep ownership clear (for example, a resource service owns balances; villagers own individual state; the map owns roads and spatial queries). Use events/signals for state changes such as resource balance updates instead of making every UI element poll global state each frame. Retain the current singleton pattern only when there is a clear project-wide need, and make scene unload, duplicate instances, and static-reference cleanup predictable.

## Working conventions

- Follow the existing Unity C# style and keep scripts in the existing `Assets/Script` feature folders.
- Qualify random-number APIs explicitly (`UnityEngine.Random` or `System.Random`) so `Random` references are never ambiguous.
- Preserve personality-specific behavior and configuration. Ask the user before removing, merging, or changing a personality-specific rule or threshold; do not make that change unilaterally.
- Preserve prefab references and the hierarchy/component contracts relied on by code (for example, the villager body-part child names and the immediate `Canvas` child expected by UI code).
- Update JSON and C# data types together. `JsonUtility` expects serializable fields and does not provide general-purpose dictionary or polymorphic serialization; use wrapper records/arrays as the current data files do.
- Store enum references in JSON as exact enum member-name strings, not numeric ordinals. If a member is renamed or removed, migrate the corresponding JSON and loader deliberately.
- **Do not run Unity compilation or builds.** Do not launch Unity in batch mode, invoke a Unity compile/build command, or otherwise try to compile the project. Leave Unity compilation and runtime verification to the user. Report what source/JSON checks were performed and clearly state when Unity validation remains for the user.
- For performance investigations, prefer a Windows Development Build with **Development Build** and **Autoconnect Profiler** enabled, then inspect a selected CPU Usage spike in Timeline. Recent testing found the observed choppiness in Editor Play Mode was gone in a Development Build; EditorLoop-heavy Play Mode captures did not indicate significant villager script time. Do not treat Editor-only timing as proof of a gameplay bottleneck.
- Keep changes focused. No dedicated automated test suite was found in the current `Assets/Script` tree. Validate JSON/source consistency without invoking Unity, and leave script compilation, scene loading, and gameplay checks to the user.
