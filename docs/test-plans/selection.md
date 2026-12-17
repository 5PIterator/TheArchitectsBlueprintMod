# Test Plan: Selection

## Scope

- **Feature slug:** `selection` (Cases: `src/tests/world/selection/`)
- **In scope:** Defining selection bounds, include/exclude mask, translating selection.
- **Out of scope:** Paste, projection copy internals.
- **Environment:** In-world, CHM origin. Each case pushes one chamber the size of its selection rectangle, with support off.

## Harness mapping

| Skill term | Project equivalent |
|------------|--------------------|
| Test Case | `test_<outcome>` on `Test<Behavior>` |
| Test Scenario | `[Scenario]` |
| Test Report | `ITestCaseReporter` + log dump |
| Test Fixture | Selection rectangle as a chamber via `TestChamberSystem.SubjectOrigin` |
| Test Trigger | `/tab.test run <id>` |

## Fixture network

```text
ChamberOrigin → SelectionOriginReady → (bounds | mask | move)
```

| Fixture | Purpose | Prerequisites | Side effects / teardown |
|---------|---------|---------------|-------------------------|
| `ChamberOrigin` | CHM pinned (runner guard) | Debug Stick CHM | persisted in world |
| `SelectionOriginReady` | Selection rectangle is a chamber, support off | ChamberOrigin | Cases clear selection |

## Test Cases

### selection_P01 — SetPoints defines width/height; ClearSelection clears bounds

- **Type:** Positive
- **Trigger:** `/tab.test run selection_P01`
- **Fixture join:** `SelectionOriginReady`
- **Steps:** NewSelection → SetPoints → assert size → ClearSelection → assert cleared.
- **Expected Report:** Pass when size matches and clear empties bounds.

### selection_P02 — IncludeTiles / ExcludeTiles update the selection mask

- **Type:** Positive
- **Trigger:** `/tab.test run selection_P02`
- **Fixture join:** `SelectionOriginReady`
- **Steps:** Define selection → IncludeTiles / ExcludeTiles → assert mask.
- **Expected Report:** Pass when mask updates match.

### selection_P03 — TranslateSelection shifts origin and keeps size

- **Type:** Positive
- **Trigger:** `/tab.test run selection_P03`
- **Fixture join:** `SelectionOriginReady`
- **Steps:** Define selection → TranslateSelection → assert origin/size.
- **Expected Report:** Pass when origin shifts and size is unchanged.

### selection_B04 — 1×1 bounds from one point

- **Category:** boundary
- **Trigger:** `/tab.test run selection_B04`

### selection_B05 — Include the only excluded cell

- **Category:** boundary
- **Trigger:** `/tab.test run selection_B05`

### selection_N06 — Empty bounds do not define a selection

- **Category:** negative
- **Trigger:** `/tab.test run selection_N06`

### selection_O07 — Include then exclude restores the mask

- **Category:** other
- **Trigger:** `/tab.test run selection_O07`

### selection_O08 — ClearSelection twice stays clear

- **Category:** other
- **Trigger:** `/tab.test run selection_O08`

### selection_B09 — TranslateSelection by (0,0) keeps origin and size

- **Category:** boundary
- **Trigger:** `/tab.test run selection_B09`

### selection_N10 — TranslateSelection while undefined refuses

- **Category:** negative
- **Trigger:** `/tab.test run selection_N10`

## Coverage matrix

| Behavior | Positive | Boundary | Negative | Other |
|----------|----------|----------|----------|-------|
| Bounds define/clear | selection_P01 | selection_B04 | selection_N06 | selection_O08 |
| Mask include/exclude | selection_P02 | selection_B05 | — | selection_O07 |
| Translate | selection_P03 | selection_B09 | selection_N10 | — |

## Runbook

1. Prerequisites: world + CHM origin.
2. Trigger: `/tab.test run selection_{T}{nn}`.
3. Report: chat, `testResult.log`, and `testResult.bugs/` on Fail or Error.
