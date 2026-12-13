# Playthrough state, saves and developer checkpoints

Namespace: `AuraEngine.Demo.Dawn.Runtime.State`. These classes have no graphics dependency and are not a second game engine. Root's actual `WorldScene` runtime owns motion, collision, visuals, input and interaction.

```csharp
var catalog = DawnCatalog.LoadCsvDirectory(configDirectory);
DawnPlaythroughState world = developer
    ? DawnCheckpoints.Create("dawn.flight_ready", catalog)
    : DawnCheckpoints.CreateNormal(catalog);
var inventory = new DawnInventory(catalog);
var simulation = new DawnSimulation(catalog, inventory, world.Simulation);
// At a stable world state (e.g. after arriving/respawning), synchronize:
world.Simulation = simulation.CaptureState();
var store = new DawnSaveStore(savePath, catalog);
store.Save(world);
var loaded = store.Load();
```

Catalog `SourceDirectory` records the actual runtime CSV directory. It must contain the six simulation tables plus `checkpoints.csv`, `enemies.csv` and `resource_nodes.csv`. The original resource layout is in `Content/Demo/Dawn/Config/resource_nodes.csv`; tests use an exact fixture copy. `DawnTrees` and `DawnHerbs` supply the additional harvestable plants. Wood, stone, herbs and berries regenerate after 120 seconds; hand-mined copper and crystals are finite. Nodes are persistent records: keep an exhausted node with `Remaining=0`, rather than deleting it.

## Stable fields

- `DawnPlaythroughState`: `Simulation`, `SaveVersion`, `DemoVersion`, `RunKind` (`normal|developer`), `IsFixture`, `CheckpointId`, `SessionId`, `SaveId`, `Seed`; `RegionId`, `PlayerX/Y`, `PlayerHP`, `FacingX/Y`, `InvulnerabilitySeconds`, `GameSeconds`; `BookAcquired`, `SealOpen`, `GuardianKeyClaimed`, `TalismanClaimed`, `TalismanConsumed`, `RidgeArrived`, `ChapterComplete`, `EndingShown`; `ResourceNodes`, `EnemyStates`, nullable `Grave`.
- `ResourceNodes`: dictionary keyed by stable `DawnResourceNodeState.Id`. Each node contains `ItemId`, `RegionId`, `X/Y`, `MaxAmount`, `Remaining`, `YieldPerGather`, `RespawnDelaySeconds` and current elapsed `RespawnSeconds` timer while exhausted.
- Version 2 added scenery trees to `ResourceNodes`; version 3 adds the blue flowers as herbs. Loading an earlier version initializes the plants introduced since that version and keeps existing amounts and timers. The upgraded version is written on the next save.
- `EnemyStates`: dictionary keyed by stable `DawnEnemyState.Id`. Contains `TypeId`, `RegionId`, `X/Y`, `SpawnX/Y`, `HP`, `Defeated`, `DropClaimed`, `RespawnSeconds`. Guardian remains defeated after death and can never regenerate a key. Ordinary enemy respawn resets its drop-claimed flag.
- Single `DawnGraveState`: `RegionId`, `X/Y`, `Items` (positive material-only amounts). Death aggregation/collection is performed by the runtime; store no equipment or critical item in the grave.
- All coordinates/durations are doubles in world tiles/seconds; inventory amounts are integer longs. IDs and state versions must remain exact.

`DawnMapAnchors.All` and `Get(id)` expose reviewed fixed anchors. `RegionAt(x,y)` shares the runtime's subregion rules. `IsOnLand(region,x,y)` validates main/ridge/Xuanhuang ellipses; the runtime additionally checks its precise walls and device collision. An anchor's registered region may be an overlapping named location (e.g. workshop inside spring's concentration radius), so loading validates playable land, not exclusive subregion equality.

## Save behavior

`DawnSaveStore` exposes `MainPath`, `BackupPath` (`.bak`), `TempPath` (`.tmp`) and `LastRecoveryArchivePath`. Save validates the complete outer and simulation DTO, then writes/flushes a same-directory temporary file. First save uses rename; subsequent saves use atomic `File.Replace`, with the previous validated main file as backup. Interrupted temporary files are never loaded.

`Load()` rejects truncated JSON, missing version/required fields, unknown schema members/versions, bad IDs, nonfinite values, invalid island positions, inconsistent unique items, invalid resource/enemy state and incorrect technology-point balance. It never silently starts a new game or loads a backup. Invalid saves remain byte-for-byte untouched.

`LoadBackup()` is an explicit recovery choice. After a validated backup is selected, a subsequent `Save(recovered)` may archive a corrupt main file as `.corrupt-*` and atomically replace it while preserving the good backup. A normal `Save` refuses to overwrite an invalid existing main file. Failed validation creates no temporary file. IO errors are surfaced; the runtime should display a short explanation and log the exception.

The runtime saves stable landing/respawn positions; an in-flight void coordinate fails land validation. If mid-flight persistence is added later, extend the versioned outer DTO with a reviewed flight state rather than weakening position checks.

## Studio launch and snapshot intent

`DawnLaunchState` is the graphics-free launch policy used by `DawnModule`. `SavePathFor(profilesDirectory, developer)` selects separate player/developer journey files. `CreateNew` builds a normal empty run for player mode and an explicitly marked `dawn.new_game` developer empty run inside Studio; a developer title-screen new game never opens the ordinary player path.

`PrepareCheckpoint(id, profilesDirectory, catalog, allowSnapshotResume)` validates the exact eight IDs. Without resume intent it creates a fresh fixture with fresh SaveId/SessionId. On first startup with `dawn-resume.flag`, only the exact UTF-8 text `snapshot-resume-v1` is accepted. It loads and validates the complete developer save without replacing it with the selected fixture. Missing/corrupt saves, unknown marker versions and mismatched RunKind fail while preserving all files. The returned `DawnPreparedCheckpoint.Accept()` consumes the marker only after `OpenWorld` accepts the prepared state; a failed preparation/scene entry retains the intent for diagnosis/retry.

`Continue` validates RunKind/profile mode before a chosen backup can replace the main file. Valid backup recovery retains the same-store recovery transaction and corrupt-file archive. It does not silently fall back, start a new game or reinterpret a developer fixture as normal player progress. Studio snapshot restore copies the whole isolated runtime/Profiles tree, so an unchanged SaveId resumes the corresponding world inside the new session directory; a fresh checkpoint uses a new world identity.

## Checkpoint scope and point correction

Exactly eight IDs are accepted: `dawn.new_game`, `dawn.first_ingot`, `dawn.automation`, `dawn.flight_ready`, `dawn.guardian`, `dawn.talisman`, `dawn.crossing`, `dawn.ending`. A region ID is not a checkpoint ID. `CreateNormal` shares the new-game spawn while keeping a distinct normal run, no fixture history and fresh IDs.

Each fixture replaces the whole state: 24 backpack slots/key page, explicit history/first-reward flags, learned technology/points, complete home devices even when spawning on ridge, per-area energy, all mature resource nodes, all enemy spawn records, unique guardian/key/talisman state and an empty grave. Packed/placed equipment identities have deterministic `fixture:<checkpoint>:<kind>:<ordinal>` names. Fresh session/save IDs are excluded when comparing repeated fixture hashes.

2026-10-20 configuration synchronization: the latest reviewed quest table grants **one point for the power quest**. Under `floor(XP/25) + completed quest rewards - learned technology costs`, current unspent balances are **0, 1, 3, 6, 8, 9, 10, 11**. An earlier attempted correction used the older zero-point power row and was superseded after the latest quest table was discovered. Coordination source, runtime and fixture checkpoint tables now match the current quest rewards. Factories and loads enforce the formula; no milestone is paid twice.

The `connected_chain` condition now queries the actual directed, item/recipe-compatible device graph. Linked fixtures obtain their observed graph history through the same `CaptureState` logic as runtime saves; unlinked fixtures do not. History alone never satisfies the live condition, and six genuinely transported automatic plates remain a separate requirement.

2026-10-20 spawn correction: `home.production` is `(10,-2)`. The previous `(10,-3)` lay within the collector's 0.15-tile collision margin and trapped the automation checkpoint player. Checkpoint tests cover every spawn against the expanded building footprints.
