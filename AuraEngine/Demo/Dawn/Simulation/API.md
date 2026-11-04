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

`IDawnInventory` is the adapter seam for the real AuraEngine player container: `Count`, `Capture`, `TryExchange` and `Restore`. `DawnInventory.TryPlanExchange` validates materials and output space together, returning a new snapshot without touching the original. An engine adapter must validate then atomically commit a complete `Restore` snapshot to its actual slots; it must not partially write slots and then throw. The engine's mouse-held slot must be accounted for separately; key items have their own page. The domain does not create a second player when an adapter is supplied.

Equipment, tools and buildings have `stack_limit=1`, stable `DawnItemStack.InstanceId`, and `DawnInstanceMetadata` (`TuningId`, current/max durability). Preserve this metadata in the engine adapter; recreating an item ID alone would lose tuning and enable free repairs. `NextInstanceSequence` must remain monotonic. Metadata also travels in chest/link lots. State inventory is refreshed on `CaptureState`; a live inventory UI should call `Inventory.Capture`, not read the persisted `State.Inventory` field.

Actions return `DawnActionResult` (`Success`, `Code`, `Message`). Failed transactions leave all affected state untouched. Catalog IDs, not display names, are used in commands and snapshots.

## Machines and links

`TryPlaceDevice(typeId, instanceId, x, y, regionId, areaId, onCopperDeposit)` checks the inventory, technology and existing device footprints. The scene must first check world terrain, walls, character reach and non-device entities. `x/y` are footprint top-left grid coordinates, with integer sizes from devices.csv.

Select a recipe using `TrySetRecipe`. Put materials in ports with `TryFeedDevice`. Read each device's `Inputs`, `Output`, `ProgressSeconds`, `Status`, `Durability`, `RemainingBatches`, `TotalBatches` and `Last60Seconds*` values from `State.Devices`. Output collection uses `TryTakeOutput`. Recipe changes refund port contents atomically, refuse incompatible uncleared output and reset progress only after success. `TrySetProductionMode` controls continuous/limited batches. `TryRepairDevice` validates its cost first. `TryDismantleDevice` atomically returns the building, all port/storage items and every attached link buffer before removing the machine and links. Full inventory leaves the entire layout unchanged. Returned buildings retain identity, tuning and wear.

The assembler's tuning service calls `TryTunePackedDeviceWithEarth(instanceId)` or `TryTuneGliderWithFire(instanceId)`. The scene checks assembler proximity first. Tuning applies only to packed instances; placed devices must be dismantled. Earth preserves current durability percentage and multiplies max durability by 1.25, with a 0.9 work-rate penalty. Fire belongs to one wing instance; `IsGliderFireTuned` and `TryReserveFlightEnergy` currently use the first glider in the inventory. If the UI equips a different wing, it must reorder/select the corresponding canonical inventory instance consistently.

`TryCreateLink(linkId, sourceId, targetId, itemId)` creates a directional link. The scene validates the actual routed path and reach before calling it. Domain validation checks endpoints, item compatibility and distinct devices. Each link holds at most 64 units of one item. Source outputs rotate between valid receivers; downstream pulls by actual free input capacity. Link lot provenance survives save/load, so manually made plates and empty connections cannot satisfy the six automated plates objective. `TryTakeLinkBuffer` permits partial recovery; `TryDismantleLink` requires enough backpack space for its whole buffer.

`TryTakeChestItem(deviceId, itemId, amount = long.MaxValue)` retrieves a chosen stored item independently of the chest's logistics output filter. It transfers as much as requested/free backpack space permits and returns the actual `DawnActionResult.Amount`; full-bag failure leaves the chest and inventory unchanged. Equipment identity/tuning/wear survive retrieval. Hand carrying removes production provenance. Missing/non-chest devices, unknown/critical items, absent stock and invalid amounts are rejected. `TryTakeOutput` retains its filtered-output behavior for logistics-port interactions.

`HasConnectedChain("dawn.device.miner>dawn.device.furnace>dawn.device.press")` queries the **current** directed, recipe/item-compatible graph in one area. A chest may relay a stage's item only while its output filter matches. Disconnected pairs, reversed links, incompatible filters and historical event flags cannot satisfy this query. Quest conditions use this live result; `CaptureState` and quest evaluation record genuine observed chain history for diagnostics/developer fixtures. The six-plate requirement remains separate and requires the real transported lot provenance, so idle links or hand-fed ingots do not count as automatic production.

The simulation uses a 0.1-second deterministic step. Each area has a separate shared energy buffer, capacity 100. Tower supply is the highest tower supply in the area, not a sum. Only machines within any tower's 12-tile radius may consume it. Working machines compete in a stable round-robin order and consume actual energy. The first waiting consumer retains its turn and accumulated energy until its whole tick can run; cheaper consumers cannot continuously bypass a battery/high-power machine. Region efficiency changes work performed, not nominal power.

## Progress and persistence

Use `TryResearch`, `RecordGather`, `RecordDiscovery`, `RecordGameplayEvent`, `GrantKeyItem` and `TryConsumeKeyItem` after the corresponding real actions. Do not synthesize a crafted event when granting an inventory item. Quest evaluation uses event counts plus current key possession and awards each quest once. Research visibility is separate from prerequisite technology.

`CaptureState` returns a detached serializable snapshot containing version, inventory, key items, XP/points, unlocked technology, events, quest completion, devices, per-port lots, links, energy and counters. `RestoreState` validates versions and IDs before applying it. The runtime adds location, enemies, world-area resource changes, grave state and story data to its outer save document. It then writes an atomic temp/backup save as specified by the runtime layer.

Minimal outer-save integration:

```csharp
// Add these fields to the runtime's outer DTO, rather than separately serializing
// a second bag. Capture is detached; mutating it cannot change the running game.
outerSave.Simulation = simulation.CaptureState();
// outerSave.WorldArea / PlayerLocation / Enemies / Grave / Story stay runtime-owned.
// The loader validates the outer version and collision/map IDs first, then:
simulation.RestoreState(outerSave.Simulation);
```

All externally fabricated developer checkpoint states must pass `RestoreState` before gameplay. Production completion/provenance counters are created internally; merely granting items does not count as crafting or automation. Ordinary movement/flight/combat/quest interactions notify `RecordGameplayEvent` only after the actual action succeeds.

No graphics device, singleton world state, wall-clock sleeps, file writes or network calls are used by the simulation.
