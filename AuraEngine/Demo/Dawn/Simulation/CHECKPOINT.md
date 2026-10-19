# Dawn simulation handoff — 2026-10-20

**Current status supersedes the historical notes below:** the pure domain module is implemented and locally verified. `verify-build.ps1 -Configuration Debug` passed with zero errors and no new simulation warnings (18 existing engine/test warnings); `verify-tests.ps1 -Configuration Debug` passed 58/58 CI cases, including 32 Dawn cases across 24 methods. All six fixture CSV SHA256 hashes match the reviewed source. `git diff --check` passed. Logs are `%TEMP%\dawn-domain-build.log` and `%TEMP%\dawn-domain-tests.log`.

`ValidateState` and the complete regression suite now exist. Power fairness was corrected after the first run exposed a 13/6/6 allocation bias; a waiting consumer now keeps its turn, and batteries cannot be starved by cheaper devices. Chest/link lots preserve instance identity, tuning and damage, preventing free repairs. The final API contract is in `API.md`.

Root will integrate one canonical `DawnInventory` with the existing player entity/world renderer, without mirroring the legacy bag. Live UI reads `Inventory.Capture()`; `State.Inventory` is refreshed by `CaptureState`. Tower dismantling clears pooled energy and requires the runtime's confirmation. First-glider instance metadata determines flight tuning/cost, so a multi-wing UI must choose/order that instance consistently.

Real WorldScene integration, movement/collision, nodes/resources, enemies/combat/death/grave, story, art/audio, checkpoints, disk save/backup and packaged player-flow QA remain runtime work; the domain tests do not prove exhibit quality or completion of those tasks.

## Historical quota checkpoint (superseded)

2026-10-20 checkpoint-data synchronization: the latest quest table changed power reward from0 to1. That supersedes the first correction based on the older zero-point row; source/runtime/fixture balances are now `0,1,3,6,8,9,10,11`, verified against the documented XP + completed-reward - learned-cost formula. No milestone is counted twice. **Next-window blocker:** latest automation quest requires `connected_chain`, while the domain currently only emits `created_valid_link` and provenance counts; add a real graph check/history and regression before normal-flow QA can pass. See Runtime/State/API.md.

Owner: dawn_engine_map. Worktree: `C:\AuraEngineDawn`, branch `codex/demo-dawn-island`.

## Implemented files (not compiled or run)

- `DawnModels.cs`: candidate definitions, inventory adapter interface/snapshot, per-instance building/equipment metadata, material provenance lots, device/link/energy/progress DTOs.
- `DawnCatalog.cs`: CSV parser and reviewed items/recipes/devices/regions/technology/quests loading; referential/rate/cycle validation.
- `DawnInventory.cs`: headless 24-slot implementation and atomic `TryPlanExchange` planner, critical-item page, per-item stack limit, unique instance IDs and metadata.
- `DawnSimulation.cs`: hand crafting, placement, recipe switching/refunds, feed/take, repair, packed-device earth tuning, dismantling with connected-link refund, technology, unique keys, true event counters, XP/quest completion, snapshots.
- `DawnSimulation.Production.cs`: 0.1s fixed simulation, highest-tower shared pool per area, coverage union, stable rotating power allocation, real work/rate/output/wear, battery charging, flight energy, per-instance fire wing tuning.
- `DawnSimulation.Logistics.cs`: type/direction validation, one-item 64 buffers, output round robin, input capacity and pressure, chest storage/filter, lossless transfer and partial collection.
- `API.md`: integration contract (needs final metadata and dismantle corrections).

## Known incomplete / next actions

1. **Compilation currently incomplete:** `DawnSimulation.RestoreState` calls `ValidateState`, which has not been implemented. Add `DawnSimulation.Validation.cs` before building. Validation must reject unknown save/demo versions, bad IDs, invalid quantities/provenance/port capacity, nonfinite time/rates/energy/durability, invalid endpoints, overlapping device footprints, duplicate packed/placed equipment identities. Validate everything before applying inventory or state. Capture/Restore must be detached.
2. No new domain unit tests yet. Add `AuraEngine.Test/DawnSimulationTests.cs` with `TestCategory("CI")`: atomic crafting with full bag/missing inputs; full line→backpressure→recovery conservation; manual feed does not count automatic plates; trace and progress save roundtrip; no energy usage when blocked/missing materials/outside coverage; high/low region speed; multiple towers max not sum; scarce power fairness; finite mode interruption; repair and no free repair by dismantle/rebuild; all-or-nothing dismantle/link refund; chest and partial take; research visibility/real events/idempotent quest rewards; version rejection leaving original state intact; different frame partition gives same deterministic output.
3. Self-review and compile needed. Root explicitly requested **no build** during concurrent tool builds; coordinate unified build.
4. Newly added instance metadata patch is unreviewed. Specifically inspect null-flow lambdas in dismantle selection; validate `DawnInventory.TryPlanExchange` with zero amounts, instance sequence collisions after returning an older instance, and per-instance tuning/placement durability.
5. `DawnSimulationState.FireTunedGlider` is retained as compatibility/display state but authoritative flight cost reads the first actual inventory glider's metadata via `IsGliderFireTuned`. Consider an explicit equipped instance selection if runtime supports several wings. Runtime should not use global flag as all-wing tuning.
6. `TrySetRecipe` currently rejects incompatible old output but **not incompatible nonempty outgoing link buffers**; review spec intent with design. Changing chest filter already rejects incompatible nonempty outgoing buffers.
7. Runtime integration still required: real terrain/collision/reach/path validation before domain calls; adapter maps actual player slots plus key page and metadata; root persists outer world/player/enemy/grave state and writes atomic temp/backup files. Domain `RecordGather` records only an already successful physical gather, it does not grant inventory.
8. CSVs have not been copied to engine Content. Root should copy reviewed source tables, retain provenance/version, and pass directory to `DawnCatalog.LoadCsvDirectory`.
9. API.md says dismantle asks to disconnect links first; implementation was updated after design clarification to atomically return linked buffers and remove connected links. Update docs.
10. Need observe changing candidate spec only after coordination with dawn_design. Do not guess new gameplay rules.

## Reviewed contract decisions (dawn_design confirmed)

- Each scene/area has one shared energy pool capacity 100; highest tower supply in that scene (4/8/12) is used, no stacking; machines must be inside any tower's radius 12; no cross-scene supply.
- Automatic provenance: miner output carries Miner; only ore actually carried by links can yield AutomatedIngot in spirit furnace, then linked ingot yields AutomatedPlate. Taking any buffer into backpack loses provenance. Merely connecting empty machines cannot count six plates.
- Recipe switch refunds all input to player atomically; no space means original recipe/progress unchanged; different old output must be emptied first.
- Ancient technology requires real flight arrival at ridge plus key plus learned flight; technology.csv was updated by design agent.
- XP: first gather per material 5, repeat successful gather action 1 (not per unit); first crafted item type 10; every 5 **device** batches +1; manual repeated hand crafting cannot farm it. First island discovery +15 only `dawn.ridge` or Xuanhuang arrival, ordinary main-island regions only discovery flag.
- Chest independent 24 slots, no recipe, arbitrary linked input compatible with space, chosen one-item output filter. Refuse filter change if an incompatible outgoing link still has buffered goods.
- Building/equipment stack limit 1 with stable identity, tuning and current/max durability. Dismantling atomically refunds building and all contents plus attached link buffers; no space means no change. Replacing retains wear/tuning. Earth tuning is a service near assembler applied to **packed** device, preserves durability percent, max×1.25 and rate×0.90; root checks service reach. Fire applies to a glider instance, speed×1.10 / travel reserve36 rather than30.

Source:
`C:\Users\97216\.codex\worktrees\dawn-island-docs\修仙项目\正式版\01_策划\01_系统策划\Demo_晨岛\01_晨岛系统契约.md`
and `02_数值与配置表\Demo_晨岛\*.csv`.

Separate previous lifecycle patch remains in `C:\AuraEngineStudio`: TickRegistery.cs, World.cs and WorldTickLifecycleTests.cs. Root owns merging it into Dawn later.
