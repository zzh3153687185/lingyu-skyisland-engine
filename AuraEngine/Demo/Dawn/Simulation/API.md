# Dawn simulation integration contract

Source: the `dawn-0.1` candidate CSV tables and `01_晨岛系统契约.md` in the coordination repository. This module owns deterministic mechanics; `WorldScene` continues to own drawing, movement, collision, enemies and sound.

## Entry points

```csharp
var catalog = DawnCatalog.LoadCsvDirectory(csvDirectory);
IDawnInventory inventory = new DawnInventory(catalog, slotCount: 24);
var simulation = new DawnSimulation(catalog, inventory);
simulation.TryCraftHand("dawn.recipe.crude_tool");
simulation.RecordGather("dawn.wood", 4); // Record only after a real, successful gather.
simulation.RecordDiscovery("dawn.homestead", isIsland: false);
simulation.Advance(elapsedSeconds);
var state = simulation.CaptureState();
```

`IDawnInventory` is the adapter seam for the real AuraEngine player container: `Count`, `Capture`, `TryExchange` and `Restore`. `DawnInventory.TryPlanExchange` validates materials and output space together, returning a new snapshot without touching the original. An engine adapter can commit the planned snapshot to its actual slots only after success. The engine's mouse-held slot must be accounted for separately; key items have their own page. The domain does not create a second player when an adapter is supplied.

Actions return `DawnActionResult` (`Success`, `Code`, `Message`). Failed transactions leave all affected state untouched. Catalog IDs, not display names, are used in commands and snapshots.

## Machines and links

`TryPlaceDevice(typeId, instanceId, x, y, regionId, areaId, onCopperDeposit)` checks the inventory, technology and existing device footprints. The scene must first check world terrain, walls, character reach and non-device entities. `x/y` are footprint top-left grid coordinates, with integer sizes from devices.csv.

Select a recipe using `TrySetRecipe`. Put materials in ports with `TryFeedDevice`. Read each device's `Inputs`, `Output`, `ProgressSeconds`, `Status`, `Durability`, `RemainingBatches`, `TotalBatches` and `Last60Seconds*` values from `State.Devices`. Output collection uses `TryTakeOutput`. Recipe changes refund port contents atomically, refuse incompatible uncleared output and reset progress only after success. `TrySetProductionMode` controls continuous/limited batches. `TryRepairDevice` and `TryDismantleDevice` validate their entire inventory transaction first.

`TryCreateLink(linkId, sourceId, targetId, itemId)` creates a directional link. The scene validates the actual routed path and reach before calling it. Domain validation checks endpoints, item compatibility and distinct devices. Each link holds at most 64 units of one item. Source outputs rotate between valid receivers; downstream pulls by actual free input capacity. Link lot provenance survives save/load, so manually made plates and empty connections cannot satisfy the six automated plates objective. `TryTakeLinkBuffer` permits partial recovery; `TryDismantleLink` requires enough backpack space for its whole buffer.

The simulation uses a 0.1-second deterministic step. Each area has a separate shared energy buffer, capacity 100. Tower supply is the highest tower supply in the area, not a sum. Only machines within any tower's 12-tile radius may consume it. Working machines compete in a rotating stable order and consume actual energy. Region efficiency changes work performed, not nominal power.

## Progress and persistence

Use `TryResearch`, `RecordGather`, `RecordDiscovery`, `RecordGameplayEvent`, `GrantKeyItem` and `TryConsumeKeyItem` after the corresponding real actions. Do not synthesize a crafted event when granting an inventory item. Quest evaluation uses event counts plus current key possession and awards each quest once. Research visibility is separate from prerequisite technology.

`CaptureState` returns a detached serializable snapshot containing version, inventory, key items, XP/points, unlocked technology, events, quest completion, devices, per-port lots, links, energy and counters. `RestoreState` validates versions and IDs before applying it. The runtime adds location, enemies, world-area resource changes, grave state and story data to its outer save document. It then writes an atomic temp/backup save as specified by the runtime layer.

No graphics device, singleton world state, wall-clock sleeps, file writes or network calls are used by the simulation.
