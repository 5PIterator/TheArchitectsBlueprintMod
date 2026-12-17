# Test Plan: Projection

## Scope

- **Feature slug:** `projection` (Cases: `src/tests/world/projection/`)
- **In scope:** Copy selection into projection, cut flag, MoveTo target.
- **Out of scope:** Paste world writes (see paste plans).
- **Environment:** In-world, CHM origin. Each case pushes one chamber the size of its projection rectangle, with support off. Synthetic payloads use `PayloadCellFixture`.

## Harness mapping

| Skill term | Project equivalent |
|------------|--------------------|
| Test Case | `test_<outcome>` on `Test<Behavior>` |
| Test Scenario | `[Scenario]` |
| Test Report | `ITestCaseReporter` + log dump |
| Test Fixture | Projection rectangle as a chamber via `SubjectOrigin`, `PayloadCellFixture` |
| Test Trigger | `/tab.test run <id>` |

## Fixture network

```text
ChamberOrigin → ProjectionOriginReady ┬→ copy (copy world)
                                      └→ SyntheticStonePayload → cut / move
```

| Fixture | Purpose | Prerequisites | Side effects / teardown |
|---------|---------|---------------|-------------------------|
| `ProjectionOriginReady` | Projection rectangle is a chamber, support off | ChamberOrigin | Cases remove projection / clear selection |
| `SyntheticStonePayload` | In-memory stone via `PayloadCellFixture` | none | none |

## Test Cases

### projection_P01 — NewProjection copies a selection into a matching payload size

- **Type:** Positive
- **Trigger:** `/tab.test run projection_P01`
- **Fixture join:** `ProjectionOriginReady`
- **Steps:** Define selection → NewProjection(copy) → assert payload size.
- **Expected Report:** Pass when payload size matches selection.

### projection_P02 — SetCut toggles CutSource; empty payload forces it off

- **Type:** Positive
- **Trigger:** `/tab.test run projection_P02`
- **Fixture join:** `ProjectionOriginReady` + `SyntheticStonePayload`
- **Steps:** SetPayload → SetCut on/off → empty payload → assert CutSource forced off.
- **Expected Report:** Pass when toggle and empty-payload force-off work.

### projection_P03 — MoveTo changes target origin; relative payload cells stay

- **Type:** Positive
- **Trigger:** `/tab.test run projection_P03`
- **Fixture join:** `ProjectionOriginReady` + `SyntheticStonePayload`
- **Steps:** SetPayload → MoveTo → assert target origin and relative cells.
- **Expected Report:** Pass when target moves and cells stay relative.

### projection_B04 — MoveTo the current origin

- **Category:** boundary
- **Trigger:** `/tab.test run projection_B04`

### projection_N05 — Copy with no selection refuses

- **Category:** negative
- **Trigger:** `/tab.test run projection_N05`

### projection_O06 — Cut toggled twice returns to the start

- **Category:** other
- **Trigger:** `/tab.test run projection_O06`

### projection_O07 — Remove twice stays absent

- **Category:** other
- **Trigger:** `/tab.test run projection_O07`

### projection_B08 — NewProjection copies a 1x1 selection

- **Category:** boundary
- **Trigger:** `/tab.test run projection_B08`

### projection_N09 — ToggleCut with no projection refuses

- **Category:** negative
- **Trigger:** `/tab.test run projection_N09`

### projection_N10 — MoveTo with no projection refuses

- **Category:** negative
- **Trigger:** `/tab.test run projection_N10`

## Coverage matrix

| Behavior | Positive | Boundary | Negative | Other |
|----------|----------|----------|----------|-------|
| Copy | projection_P01 | projection_B08 | projection_N05 | — |
| Cut flag | projection_P02 | — | projection_N09 | projection_O06 |
| MoveTo | projection_P03 | projection_B04 | projection_N10 | — |
| Remove | — | — | — | projection_O07 |

## Runbook

1. Prerequisites: world + CHM origin.
2. Trigger: `/tab.test run projection_{T}{nn}`.
3. Report: chat, `testResult.log`, and `testResult.bugs/` on Fail or Error.
