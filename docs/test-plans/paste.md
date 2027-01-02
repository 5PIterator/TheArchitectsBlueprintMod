# Test Plan: Paste (single-player)

## Scope

- **Feature slug:** `paste` (Cases: `src/tests/world/paste/`)
- **In scope:** Copy → stock materials → paste → world cell match; cut paste; refuse place without materials; refuse place out of inventory reach; compact layer-sample paste placement; plan/Identify timing tripwire; refuse give when inventory is full; chamber in-range and out-of-range seats.
- **Out of scope:** Multiplayer authority (see [paste-mp.md](paste-mp.md)); classifier ownership and layer-module paste (see [layer.md](layer.md)).
- **Environment:** SP or multiplayer client (listen host / remote joiner), CHM origin. Stone cases stack source and target chambers with a bottom platform and seat the player on it. `paste_N04` seats further down than the reach inflate. The layer-sample case stacks a small payload chamber with a bottom platform.

## Harness mapping

| Skill term | Project equivalent |
|------------|--------------------|
| Test Case | `test_<outcome>` on `Test<Behavior>` |
| Test Scenario | `[Scenario]` |
| Test Report | `ITestCaseReporter` + log dump |
| Test Fixture | `PasteConfigFixture`, `ChamberStack`, `StonePasteFixture`, `TabPasteFixture`, `InventoryHelpers`, `MpCoordinator` |
| Test Trigger | `/tab.test run <id>` / Debug Stick **TST** (all) |

## Fixture network

```text
ChamberOrigin → DefaultPaste (PasteConfigFixture)
  → ChamberStack (source + target, Bottom platform; seat in range or past reach)
  → StoneWorldPrepared → ProjectionCopied → ProjectionMoved   ← StonePasteFixture.JoinProjectionMoved
       ├→ MaterialsGiven  → PasteExecuted → WorldMatched → Teardown   (stone, cut)
       ├→ MaterialsAbsent → PasteExecuted → TargetStaysAir → Teardown (paste_N03)
       ├→ MaterialsGiven + OutOfRange → PasteExecuted → TargetStaysAir → Teardown (paste_N04)
       ├→ InventoryFull → GiveRequiredItems fails unchanged → Teardown (paste_N09)
       └→ (planperf stone Build sample)
  → Layer-sample chamber (Bottom platform) → ProjectionCopied → MaterialsGiven → PasteExecuted → Teardown
       ← TabPasteFixture.RunWithPayload (paste_P04)
  → each layer-module projection → (Build + Identify + Manifest timing only)  (paste_F05)
  → SS_MassiveModded projection → (same stage timing, no world paste)  (paste_O13)
  → 2x2 chest chambers → stock / paste / slot assert  (paste_P13, paste_P14, paste_N14, paste_O15)
```

| Fixture | Purpose | Prerequisites | Side effects / teardown |
|---------|---------|---------------|-------------------------|
| `DefaultPaste` | Pins Preferences, Policy, and Limits (Paste Reach 0, Explored tiles only off; no place retries) | ChamberOrigin | restores prior ModConfigs |
| `ChamberStack` in range | Source and target 1×1 chambers, bottom platform, player on that platform; apply clears subject tiles, walls, and frames | ChamberOrigin | teleport restore + tile restore |
| `ChamberStack` out of range | Same chambers; player more than the reach inflate below the platform | ChamberOrigin | teleport restore + tile restore |
| `Payload chamber` | Subject the size of the payload, bottom platform, player on that platform | ChamberOrigin + payload area | teleport restore + tile restore |
| `ProjectionMoved` | 1×1 stone source chamber moved onto the target chamber (authority setup) | ChamberOrigin | `ClearWorldCells`; Cleanup projection |
| `MaterialsGiven` | `GiveRequiredItems` from manifest (main slots 0–49; fails before mutate when short on space) | ProjectionMoved | inventory snapshot restored |
| `MaterialsAbsent` | strip required items | ProjectionMoved | inventory snapshot restored |
| `FixtureLoaded` | layer-sample or `.tab` loaded into a payload chamber | ChamberOrigin + payload | TeardownPasteArea + inventory restore |
| `PasteExecuted` | `PasteHelpers.RunPasteAndAwait` (fails on interrupt) | materials branch | op completes |

## Test Cases

### paste_P01 — 1x1 stone copy, give required items, paste onto air, cell diff

- **Type:** Positive
- **Trigger:** `/tab.test run paste_P01`
- **Fixture join:** `DefaultPaste` → `InRange` → `ProjectionMoved` → `MaterialsGiven`
- **Steps:** Join projection moved → give items → paste → diff target → teardown.
- **Expected Report:** Pass when target matches copied cell.

### paste_P02 — 1x1 cut paste with required items: target matches and source clears

- **Type:** Positive
- **Trigger:** `/tab.test run paste_P02`
- **Fixture join:** `DefaultPaste` → `InRange` → `ProjectionMoved` → CutEnabled → `MaterialsGiven`
- **Steps:** Enable cut → give items → paste → assert target match + source cleared.
- **Expected Report:** Pass when target matches and source is air.

### paste_N03 — Removes required items then expects paste to leave the target empty

- **Type:** Negative
- **Trigger:** `/tab.test run paste_N03`
- **Fixture join:** `DefaultPaste` → `InRange` → `ProjectionMoved` → `MaterialsAbsent`
- **Steps:** Strip materials → paste → assert target stays air.
- **Expected Report:** Pass when no place occurs (op completes without writes).

### paste_N04 — Gives required items out of paste inventory reach; expects no place and unchanged player stacks

- **Type:** Negative
- **Trigger:** `/tab.test run paste_N04`
- **Fixture join:** `DefaultPaste` → `InRange` → `ProjectionMoved` → `MaterialsGiven` → `OutOfRange`
- **Steps:** Seat in range → give items from player demand → seat out of reach → paste → assert target air and stone stacks unchanged.
- **Expected Report:** Pass when player inventory is omitted from paste sources.

### paste_P04 — Pastes a compact layer-sample payload and requires placement success

- **Type:** Positive
- **Trigger:** `/tab.test run paste_P04`
- **Fixture join:** `DefaultPaste` → layer-sample chamber (`PayloadCellFixture.TryCreateLayerSamplePayload`)
- **Steps:** TabPasteFixture.RunWithPayload → give materials → paste.
- **Expected Report:** Pass when paste finishes without placement errors.
- **Notes:** Five cells (block, wall, paint, wire, one liquid). Water can flow off the 5×1 platform after place, so this Case judges placement success rather than settled liquid. Full layer-module pastes are `layer_P14`.

### paste_F05 — Times PastePlanningLookup.Build and Identify on each layer module

- **Category:** other (tag `paste_F05` kept)
- **Trigger:** `/tab.test run paste_F05`
- **Fixture join:** `DefaultPaste` → optional `ProjectionMoved` (stone sample) + `FixtureLoaded` for modular timing
- **Steps:** Time Build on stone; load each layer module; time Build, Identify Payload, Identify Target, and Manifest; teardown.
- **Expected Report:** Pass when every module Build stays under tripwire (2000 ms); stage ms and allocations logged.
- **Metrics:** stone Build ms, per-module Build / IdentifyPayload / IdentifyTarget / Manifest ms and allocated bytes.
- **Notes:** The stone sample uses the same source and target chambers. Each module sample creates a projection of the payload size and does not world-paste.

### paste_B06 — Place at the exact reach edge

- **Category:** boundary
- **Trigger:** `/tab.test run paste_B06`

### paste_N07 — Place one tile beyond reach is refused

- **Category:** negative
- **Trigger:** `/tab.test run paste_N07`

### paste_O08 — A second identical paste does not duplicate the cell

- **Category:** other
- **Trigger:** `/tab.test run paste_O08`

### paste_N09 — GiveRequiredItems fails when the main inventory has no free space

- **Type:** Negative
- **Trigger:** `/tab.test run paste_N09`
- **Fixture join:** `DefaultPaste` → `InRange` → `ProjectionMoved` → InventoryFull
- **Steps:** Snapshot → fill main slots → GiveRequiredItems → assert false and unchanged → restore.
- **Expected Report:** Pass when give fails without mutating inventory.

### paste_P11 — An empty payload clears the occupied paste target

- **Category:** positive
- **Trigger:** `/tab.test run paste_P11`
- **Fixture join:** `DefaultPaste` → in-range chamber → stone on the target
- **Steps:** Occupy the target, replace the payload with empty air, paste, assert the cell is clear.
- **Expected Report:** Pass when the empty payload clears the target.

### paste_N12 — Store clear with a full inventory finishes and leaves the stone

- **Category:** negative
- **Trigger:** `/tab.test run paste_N12`
- **Fixture join:** `DefaultPaste` → Store item drop → full main inventory
- **Steps:** Occupy the target, fill inventory, paste empty air with Store, require completion and leftover stone.
- **Expected Report:** Pass when the paste finishes and the stone remains.

### paste_B13 — A 2x1 empty payload clears mixed stone and air

- **Category:** boundary
- **Trigger:** `/tab.test run paste_B13`
- **Fixture join:** `DefaultPaste` → 2x1 source and target chambers
- **Steps:** Occupy the left target cell, paste a 2x1 empty payload, assert both cells are air.
- **Expected Report:** Pass when both cells clear.

### paste_O14 — An empty payload onto air completes and stays air

- **Category:** other
- **Trigger:** `/tab.test run paste_O14`
- **Fixture join:** `DefaultPaste` → in-range 1x1 chamber
- **Steps:** Clear the target, paste empty air, assert completion and air.
- **Expected Report:** Pass when the paste completes and the cell stays air.

### paste_N13 — Store clear of two cells with a full inventory finishes and leaves the stones

- **Category:** negative
- **Trigger:** `/tab.test run paste_N13`
- **Fixture join:** `DefaultPaste` → 2x1 chambers → Store → full inventory
- **Steps:** Occupy both target cells, paste empty air with Store, require completion and both stones.
- **Expected Report:** Pass when the paste finishes and both stones remain.

### paste_O13 — Times Build, Identify, and Manifest on SS_MassiveModded.tab.json

- **Category:** other
- **Trigger:** `/tab.test run paste_O13`
- **Fixture join:** `DefaultPaste` → load massive fixture → projection of that size, no world paste
- **Steps:** Time Build, Identify Payload, Identify Target, and Manifest. Abandon if the fixture cannot parse or the area is outside the world.
- **Expected Report:** Pass when stages are timed; Build tripwire 2000 ms.

### paste_P13 — A stocked chest paste fills the destination chest

- **Category:** positive
- **Trigger:** `/tab.test run paste_P13`
- **Fixture join:** `DefaultPaste` → 2x2 chest chambers
- **Steps:** Stock the source chest, paste onto an empty destination chest, assert slot 0 holds Dirt Block.
- **Expected Report:** Pass when the destination chest receives the item.

### paste_P14 — An empty chest paste clears destination chest items

- **Category:** positive
- **Trigger:** `/tab.test run paste_P14`
- **Fixture join:** `DefaultPaste` → Void + Clear EntityItems
- **Steps:** Stock the destination chest, paste an empty chest payload, assert destination slots are empty.
- **Expected Report:** Pass when destination chest items are cleared.

### paste_N14 — Chest fill does not invent items the player does not have

- **Category:** negative
- **Trigger:** `/tab.test run paste_N14`
- **Fixture join:** `DefaultPaste` → RequireItems → no Dirt Block in inventory
- **Steps:** Stock the source chest, strip Dirt Block, paste, assert destination slot 0 is not Dirt Block.
- **Expected Report:** Pass when fill does not invent the item.

### paste_B16 — Place with enough mana places the stone and spends mana

- **Category:** boundary
- **Trigger:** `/tab.test run paste_B16`
- **Fixture join:** `DefaultPaste` → Place `ManaPerTile` 1
- **Steps:** Give mana, paste one stone onto air, assert the stone and a one-mana spend.
- **Expected Report:** Pass when the stone is placed and mana drops by one.

### paste_N17 — Zero mana leaves the target air and the paste waiting

- **Category:** negative
- **Trigger:** `/tab.test run paste_N17`
- **Fixture join:** `DefaultPaste` → Place `ManaPerTile` 1 → mana held at 0
- **Steps:** Start the paste with zero mana, assert it stays active and the target stays air, restore mana, assert the stone.
- **Expected Report:** Pass when the wait holds and the restored mana places the stone.

### paste_N18 — Store clear with a full inventory records one skip

- **Category:** negative
- **Trigger:** `/tab.test run paste_N18`
- **Fixture join:** `DefaultPaste` → Store → full inventory
- **Steps:** Occupy the target, paste empty air with Store, require completion, leftover stone, and one recorded skip.
- **Expected Report:** Pass when the paste finishes, the stone remains, and the placement summary starts with one failure.

### paste_N19 — A paste wider than MaxPasteWidth is refused

- **Category:** negative
- **Trigger:** `/tab.test run paste_N19`
- **Fixture join:** `DefaultPaste` → 2x1 projection → `MaxPasteWidth` 1
- **Steps:** Start the paste and require `AreaLimit`, then assert the target is unchanged.
- **Expected Report:** Pass when the paste is refused and the target stays unchanged.

### paste_N20 — A paste whose volume exceeds VolumeLimit is refused

- **Category:** negative
- **Trigger:** `/tab.test run paste_N20`
- **Fixture join:** `DefaultPaste` → 2x1 projection → `VolumeLimit` 1
- **Steps:** Start the paste and require `VolumeLimit`, then assert the target is unchanged.
- **Expected Report:** Pass when the paste is refused and the target stays unchanged.

### paste_O15 — Place EntityItems off still writes chest contents

- **Category:** other
- **Trigger:** `/tab.test run paste_O15`
- **Fixture join:** `DefaultPaste` → Place EntityItems false
- **Steps:** Paste a stocked chest with fill arrows off, assert destination slot 0 holds Dirt Block.
- **Expected Report:** Pass when the override path writes chest contents.

### paste_O10 — Paste chamber seats the player in range and out of range

- **Type:** Other
- **Trigger:** `/tab.test run paste_O10`
- **Fixture join:** stone paste stack with a bottom platform, seated in range
- **Steps:** Assert the live tile is inside the target reach ring, the player hitbox stays out of the target subject, and the in-range seat sits beside the target subject on the bottom row → move to the out-of-range seat → assert the live tile matches that seat and sits outside the reach ring.
- **Expected Report:** Pass when both seat contracts hold.

## Coverage matrix

| Behavior | Positive | Boundary | Negative | Other |
|----------|----------|----------|----------|-------|
| Paste with materials | paste_P01, paste_P02, paste_P04 | paste_B06 | — | paste_O08 |
| Paste without materials | — | — | paste_N03 | — |
| Paste out of reach | — | — | paste_N04, paste_N07 | — |
| Inventory space | — | — | paste_N09 | — |
| Chamber seats | — | — | — | paste_O10 |
| Empty payload clear | paste_P11 | paste_B13 | — | paste_O14 |
| Store clear finish | — | — | paste_N12, paste_N13, paste_N18 | — |
| Place mana | — | paste_B16 | paste_N17 | — |
| Client paste limits | — | — | paste_N19, paste_N20 | — |
| Chest entity paste | paste_P13, paste_P14 | — | paste_N14 | paste_O15 |
| Plan/Identify cost | — | — | — | paste_F05, paste_O13 |

## Runbook

1. Prerequisites: world (SP or MP client), CHM origin.
2. Trigger: `/tab.test run paste_P01` (or other `paste_*` Case Tag) or `/tab.test all`.
3. Report: chat, `testResult.log`, and `testResult.bugs/` on Fail or Error. Interrupted pastes fail the Case (`Paste interrupted.`).
