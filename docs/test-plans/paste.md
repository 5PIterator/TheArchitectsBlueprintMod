# Test Plan: Paste (single-player)

## Scope

- **Feature slug:** `paste` (Cases: `src/tests/world/paste/`)
- **In scope:** Copy → stock materials → paste → world cell match; cut paste; refuse place without materials; refuse place out of inventory reach; modular layer `.tab` paste; plan/Identify timing tripwire.
- **Out of scope:** Multiplayer authority (see [paste-mp.md](paste-mp.md)); classifier ownership (see [layer.md](layer.md)).
- **Environment:** SP or multiplayer client (listen host / remote joiner), CHM origin. Stone cases stack source and target chambers with a bottom platform and seat the player on it. `paste_N04` seats further down than the reach inflate. The modular case stacks a payload chamber with a bottom platform. Journey materials recommended for `paste_P04`.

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
       └→ (planperf stone Build sample)
  → Payload chamber (Bottom platform) → ProjectionCopied → MaterialsGiven → PasteExecuted → Teardown
       ← TabPasteFixture.Run (paste_P04)
  → Payload chamber → ProjectionCopied → (Build + Identify timing only)  (planperf)
```

| Fixture | Purpose | Prerequisites | Side effects / teardown |
|---------|---------|---------------|-------------------------|
| `DefaultPaste` | Pins all ClientPasteConfig + PastingConfig (reach/map safeguards off; no place retries) | ChamberOrigin | restores prior ModConfigs |
| `ChamberStack` in range | Source and target 1×1 chambers, bottom platform, player on that platform | ChamberOrigin | teleport restore + tile restore |
| `ChamberStack` out of range | Same chambers; player more than the reach inflate below the platform | ChamberOrigin | teleport restore + tile restore |
| `Payload chamber` | Subject the size of the `.tab`, bottom platform, player on that platform | ChamberOrigin + payload area | teleport restore + tile restore |
| `ProjectionMoved` | 1×1 stone source chamber moved onto the target chamber (authority setup) | ChamberOrigin | `ClearWorldCells`; Cleanup projection |
| `MaterialsGiven` | `GiveRequiredItems` from manifest | ProjectionMoved | inventory dirty |
| `MaterialsAbsent` | strip required items | ProjectionMoved | inventory dirty |
| `FixtureLoaded` | `.tab` loaded into a payload chamber | ChamberOrigin + file | TeardownPasteArea |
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
- **Fixture join:** `DefaultPaste` → `OutOfRange` → `ProjectionMoved` → `MaterialsGiven`
- **Steps:** Give items while out of reach → paste → assert target air and stone stacks unchanged.
- **Expected Report:** Pass when player inventory is omitted from paste sources.

### paste_P04 — Pastes TABModularTest.tab (3×4 of 7×7 layer modules) and diffs the target

- **Type:** Positive
- **Trigger:** `/tab.test run paste_P04`
- **Fixture join:** `DefaultPaste` → payload chamber (`TABModularTest.tab`)
- **Steps:** TabPasteFixture.Run → paste → world diff.
- **Expected Report:** Pass when world matches payload.
- **Notes:** See `src/tests/payloads/README.md` for module map; Journey materials help.

### paste_F05 — Times PastePlanningLookup.Build and Identify on TABModularTest.tab

- **Category:** other (tag `paste_F05` kept)
- **Trigger:** `/tab.test run paste_F05`
- **Fixture join:** `DefaultPaste` → optional `ProjectionMoved` (stone sample) + `FixtureLoaded` for modular timing
- **Steps:** Time Build on stone; load modular fixture; time Build + Identify; teardown.
- **Expected Report:** Pass when Build stays under tripwire (2000 ms); metrics logged.
- **Metrics:** stone Build ms, modular Build ms, Identify ms.
- **Notes:** The stone sample uses the same source and target chambers. The modular sample uses a payload chamber and does not seat the player.

### paste_B06 — Place at the exact reach edge

- **Category:** boundary
- **Trigger:** `/tab.test run paste_B06`

### paste_N07 — Place one tile beyond reach is refused

- **Category:** negative
- **Trigger:** `/tab.test run paste_N07`

### paste_O08 — A second identical paste does not duplicate the cell

- **Category:** other
- **Trigger:** `/tab.test run paste_O08`

## Coverage matrix

| Behavior | Positive | Boundary | Negative | Other |
|----------|----------|----------|----------|-------|
| Paste with materials | paste_P01, paste_P02, paste_P04 | paste_B06 | — | paste_O08 |
| Paste without materials | — | — | paste_N03 | — |
| Paste out of reach | — | — | paste_N04, paste_N07 | — |
| Plan/Identify cost | — | — | — | paste_F05 |

## Runbook

1. Prerequisites: world (SP or MP client), CHM origin.
2. Trigger: `/tab.test run paste_P01` (or other `paste_*` Case Tag) or `/tab.test all`.
3. Report: chat, `testResult.log`, and `testResult.bugs/` on Fail or Error. Interrupted pastes fail the Case (`Paste interrupted.`).
