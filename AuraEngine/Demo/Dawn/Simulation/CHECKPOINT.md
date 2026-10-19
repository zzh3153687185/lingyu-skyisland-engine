# Dawn simulation checkpoint — 2026-10-20

Owner: dawn_engine_map. Worktree: `C:\AuraEngineDawn`, branch `codex/demo-dawn-island`.

## Current verified scope

The deterministic domain and validation modules implement atomic 24-slot inventory transactions, stable equipment identity/tuning/wear, recipes, actual production, covered shared energy, fair allocation, battery charging, directional single-item buffered logistics, backpressure, technology, XP and quest progression. `API.md` is the integration contract. The actual WorldScene runtime owns input, movement, map/collision, combat, visuals, sound and outer saves; there is one canonical inventory, without a mirrored legacy backpack.

`connected_chain` now checks the current continuous miner→furnace→press graph, with compatible selected recipes/items, same-area endpoints and correctly filtered chest relays. Historical flags or unrelated pairwise links cannot satisfy it. Six automatic plates additionally require actual link-transported miner/furnace/press lot provenance; hand carrying strips provenance. Genuine graph history is recorded by quest evaluation and snapshot capture, including linked developer fixtures.

## Latest verification

- `./scripts/verify-build.ps1 -Configuration Debug`: PASS, zero errors; 20 existing warnings are outside Simulation/State.
- `./scripts/verify-tests.ps1 -Configuration Debug`: PASS, **108/108 CI cases** at this stage.
- Four new graph/provenance regressions, two normal-flow/configuration parity tests and two direct-chest retrieval regressions pass. Existing instance-metadata retrieval coverage now exercises the direct chest API with a deliberately different output filter.
- A normal empty playthrough executes real gather/craft/place/feed/link/production/research/charge commands through six automatic plates and complete flight equipment. It does not grant resources, points or completed quests directly. Result: 194.8 simulation seconds, XP233, seven unspent points, hand gather45 wood/29 stone/22 ore/2 crystals, and actual43 ingots/21 plates. Automatic mining supplies the additional ore.
- All ten headless fixture tables match packaged candidate CSVs, including tuning.
- Logs: `%TEMP%\dawn-chain-final-build.log`, `%TEMP%\dawn-chain-final-tests.log`.
- All eight existing checkpoint cases also pass live graph/history and safe-spawn assertions against expanded building collision margins.

These headless results do not certify physical route accessibility, UI interactions, combat/flight execution, audio/art consistency or exhibit quality. Root is running real WorldScene QA. This agent did not operate the game window.

## Contracts retained

- 0.1-second deterministic steps; per-area energy buffer100; highest tower supply, no stacking; coverage union12 tiles. Waiting consumers keep their turn, preventing high-cost battery starvation.
- Chests/links preserve equipment metadata; dismantling atomically returns building, contents and attached buffers; full inventory refuses the entire operation. Rebuild does not repair equipment.
- First gather per material5 XP, repeated action1; first crafted type10; every five device batches1; hand crafting does not farm device rewards. Only ridge/Xuanhuang island discovery grants15 XP.
- `RecordGather` records a successful physical gather; inventory addition occurs first in runtime. Do not grant items and synthesize crafted or automated counters.
- Current power milestone reward is1. Source/runtime/fixture checkpoint point balances are `0,1,3,6,8,9,10,11`, enforced by XP/25 + completed rewards - learned costs.

No push or merge to the formal default branch was performed.
