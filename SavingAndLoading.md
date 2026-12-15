# Save and load maintenance guide

This guide records how the current Unity save/load flow works and how to extend it safely. Keep it updated whenever the snapshot schema, capture/restore order, or known persistence bugs change.

## Current flow

- The in-game **Save Game** action calls `GameSaveManager.TrySaveCurrentGame("default")`.
- Saves are JSON files at `Application.persistentDataPath/Saves/default.json`.
- The Main Menu enables **Load Game** only when `GameSaveManager.HasLoadableSave()` can read and validate the default slot. Selecting it stages the snapshot, then loads `MainGame`.
- `MapManager.Start()` creates its normal initial world, then waits one frame before asking `GameSaveManager` to restore a staged save. Restoration replaces the generated world in this order:
  1. `MapManager.RestoreSavedWorld`: roads, map resources and their remaining yields, and community storage.
  2. `Player.RestoreSavedGame`: player resource balances and recreated villagers.
  3. `GameSaveManager.RestoreHomes`: personal houses, then each villager's home-based or separate job workplace.
  4. `MonsterManager.RestoreSavedMonsters` and `RestoreAttackSchedule`: monsters, march targets, elapsed game time, and attack countdown state.
- A new game clears any staged load before entering `MainGame`.

### WebGL

The save code already uses `Application.persistentDataPath` and `System.IO`; Unity maps `persistentDataPath` to browser IndexedDB storage for Web builds. This means the default JSON slot can use the existing file-based flow without a separate save format or backend.

WebGL saves are local to the browser's site storage, not files automatically downloaded to the player's computer. Unity derives the storage path from the URL directory, so keep the game's deployed origin and URL path stable if users should see the same saves after updates. Browser storage can be cleared or unavailable in private/restricted browsing modes.

Validate a WebGL build from its deployed URL by saving, refreshing, confirming Load Game is enabled, and loading the save. Also close and reopen the page to check persistence across sessions. If the deployed build does not retain writes across refresh, investigate the Unity version/template's IndexedDB filesystem synchronization before changing the snapshot format.

Key implementation files:

| File | Responsibility |
| --- | --- |
| `Assets/Script/Global/GameSaveManager.cs` | Snapshot DTOs, file I/O, version migration, validation, capture and restoration orchestration |
| `Assets/Script/Global/Player.cs` | Player balances and villager recreation/restoration |
| `Assets/Script/Global/MapManager.cs` | World/map restoration, plot registration, workplace reservations and construction sites |
| `Assets/Script/2DObjectComponents/Villager.cs` | Villager state, home restoration, inventory/equipment and deferred initialization |
| `Assets/Script/2DObjectComponents/VillagerJobController.cs` | Job input, workplace stages/timers and production work |
| `Assets/Script/2DObjectComponents/HouseWorkplace.cs` | Workplace inventory and production progress |
| `Assets/Script/UI/GamePanelController.cs` | In-game Save Game button |
| `Assets/Script/UI/MainMenuController.cs` | Load availability and scene transition |

## State currently saved

- Player resource balances.
- Villager identity and appearance, position/scale, health, hunger/fatigue, job assignment, personal inventories, equipment, and job input stock.
- Personal home plot and house definition, construction state and elapsed/hammer timers, stored materials, annex state, and workplace inventory/production progress.
- A job workplace that is either the villager's home or a separate house. Separate workplace plots preserve their selected definition, stored materials/items, completion and annex status, workplace stage, construction elapsed/hammer timers, and production progress.
- Resource-object definition, grid cell/position, rotation/local scale, and each resource's remaining and bare-hand amounts.
- Community-storage location, capacity, and stored resources.
- Road keypoint paths.
- Monster definitions, positions, health, faction, active attack-wave membership, and march targets. Each attack wave targets one randomly selected road path; monsters that reach it clear their march and attack membership and are thereafter saved as regular monsters.
- Elapsed gameplay time and each active attack's next scheduled time and countdown progress.

House visuals and map registrations are rebuilt from saved IDs, grid data, current definitions, and prefab references. The save does not serialize Unity object references.

## Extending the save format

When adding a runtime feature, decide which component owns its live state first. Keep configuration in `GameData`/JSON and save only mutable runtime state.

1. Add serializable fields/records to the `GameSave*` DTOs in `GameSaveManager.cs`. `JsonUtility` requires serializable fields and works best here with arrays/wrapper records; store enum values as exact member-name strings.
2. Add capture logic that reads state from its owner. Keep derived/configuration data out of the snapshot where a stable ID is sufficient.
3. Add validation for missing records, enum names, numeric ranges, duplicate entries, and referenced definitions/assets. Invalid data should fail with a clear error rather than silently defaulting.
4. Restore through the owning component/service after its dependencies are initialized. Restore world/map registrations and reservations as well as visuals; restoring only the GameObject does not restore pathfinding blockers or ownership.
5. Preserve the correct initialization order. If a component may not have run `Start()`, defer restoration with an explicit pending state, as `Villager` does.
6. If the serialized shape or meaning changes, increment `CurrentSaveVersion`. Per project policy, do not add a save migration unless explicitly requested; unsupported prior versions must fail validation.
7. Update this guide's coverage list, version/migration notes, and bug/fix log.

Current schema: **version 11**. This schema adds attack scheduling state and monster march state. Saves from earlier versions are rejected; no migration is provided.

For ongoing work, test fresh save/load round trips and relevant runtime edge states. Test older saves only when a migration is intentionally supported.

## Bug and fix log

| Status / version | Bug or gap | Fix / notes |
| --- | --- | --- |
| Resolved, save/load flow | Load availability and world restoration were incomplete. | The menu validates the default save before enabling Load Game; the save is staged and restored after map startup. |
| Resolved, versions 2–3 | Construction and production could not resume from the exact in-progress point. | Homes, workplace construction stages/timers, job input stock, and production elapsed time/duration are captured and restored. Version 2's fractional production progress is migrated to seconds. |
| Resolved, version 4 | Separate job workplaces and annex renovations were not restored with their active stage or plot ownership. | Reused `GameSaveHome` for workplace building data; added workplace stage/timer state and map registration for unstarted/started workplace plots. |
| Resolved, version 4 | Unity JSON deserialization represented null nested home/workplace records as empty objects, making valid saves fail validation after returning to the menu. | Normalize empty placeholders after reading, and validate newly captured snapshots before writing. Regression case: save a world with villagers who have no separate workplace, then load it. |
| Resolved, house restoration | Finished houses retained the green claimed-plot outline after loading. | `HouseVisual.ShowFinishedHouse` now disables the plot `LineRenderer`, matching construction-stage rendering. Regression case: load a save containing completed homes and separate workplaces. |
| Resolved, versions 4–5 | On loaded games, a resource object's first hit could snap its artwork to a different position because load applied the visual offset after initialization, unlike new-game placement. Rotation and scale were also absent from saves. | Both paths now share resource instantiation ordering (transform, visual offset, then initialization); version 5 saves rotation and local scale. Regression case: load trees and rocks with different saved rotations/scales, then hit each once and confirm artwork and sorting remain stable. |
| Resolved, version 11 | Attack timers restarted after loading, and attack-spawned monsters could lose their road-bound movement. | Saves preserve elapsed gameplay time, attack timers/countdown progress, attack-wave membership, and march targets. Earlier saves are rejected because no migration was requested. |
| Resolved, runtime behavior | Attack-spawned monsters kept their incoming status after reaching town, and every wave targeted the first road. | Each wave now selects a random existing road path. On arrival, its monsters clear march/attack status, lose their off-screen incoming indicator, and resume ordinary wandering; saves capture them as regular monsters without a schema change. |
| **Open**, combat behavior | A villager was reproduced standing still outside attack range while engaged with an attack monster; its five-second status log showed `moving=False`, `pathSettled=True`, and no path failure/retry, even as the monster later reached and attacked it. | Combat encounter slots are now refreshed when their assigned positions no longer place participants within attack range of their current targets; the anchor follows a live target when rebuilding. Status logs also include the requested movement destination, path-request state, movement purpose/speed, and target distance. Keep this issue open until the fix is verified in Unity; capture `[Combat status]` entries if it recurs. |

When a new bug is found, append an entry with its affected version, reproducible state, expected/actual result, fix, and regression scenario. If it is still open, mark it **Open** and record a workaround only if one is known.

## Known gaps and validation

- Villager path/current routine, animation, and transient decision timers are not restored. Loading resumes persistent simulation state, not the exact visual frame or path.
- Resource-object rotation and scale, camera state, and UI selection state are not currently in the snapshot.
- Saved IDs and grid state are interpreted using the current game definitions/settings. Changing house definitions, job definitions, or balance settings can affect old saves; add explicit migrations when a data change requires one.
- There is no dedicated automated save/load test suite. Unity compilation, scene loading, and gameplay round-trip tests have not been performed in this environment.

Before calling a persistence change complete, check source/JSON consistency without invoking Unity, then test in the Unity Editor: save a world with the feature both idle and mid-progress, return to the menu, load, and verify state, ownership, visuals, blockers, and continued progress.
