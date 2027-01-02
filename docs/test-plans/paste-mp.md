# Test Plan: Paste (multiplayer)

## Scope

- **Feature slug:** `paste-mp` (Cases: `src/tests/multiplayer/paste/`)
- **In scope:** Topology-neutral MP paste on a multiplayer client (listen host or remote joiner): stone paste with chest consumption, cut, no materials, operation-limit lifecycle.
- **Out of scope:** Dedicated-server process as runner; overlay/Dig FX peer visibility (manual extras in TESTING.md).
- **Environment:** Multiplayer client in a loaded world; CHM origin. Each case stacks source and target chambers with a bottom platform, plus a 2×2 chest chamber that shares the top edge of the targets so it stays in the reach ring. `paste-mp_B04` adds a second target beside the first. The player stands on the platform. Missing MP topology **Abandons** the Case (not Fail) via `RequireMultiplayerClient`.

## Harness mapping

| Skill term | Project equivalent |
|------------|--------------------|
| Test Case | `test_<outcome>` on `Test<Behavior>` in `src/tests/multiplayer/paste/` |
| Test Scenario | `[Scenario]` |
| Test Report | `ITestCaseReporter` + log dump |
| Test Fixture | `PasteConfigFixture`, `ChamberStack`, `MpCoordinator`, `MpNetworking`, `StonePasteFixture.Cleanup` |
| Test Trigger | `/tab.test run paste-mp_*` on the client under test |

## Fixture network

```text
ChamberOrigin → RequireMultiplayerClient
  → DefaultPaste / RetryOnMissing (PasteConfigFixture)
  → ChamberStack (source, target, chest on the target's top edge, Bottom platforms)
  → AuthorityWorldPrepared (RequestWorldSetup) → ProjectionMoved (TryCreateMovedStoneProjection)
       ├→ ChestStocked → PasteExecuted → WorldMatched → ChestConsumed → Unlock → RequestCleanup
       ├→ ChestEmpty   → PasteExecuted → TargetStaysAir → Unlock → RequestCleanup
       └→ DualProjection + ChestEmpty + RetryOnMissing → LimitReject → Cancel → Unlock (lifecycle)
```

| Fixture | Purpose | Prerequisites | Side effects / teardown |
|---------|---------|---------------|-------------------------|
| `DefaultPaste` | Pins Preferences, Policy, and Limits (Paste Reach 0, Explored tiles only off; no place retries; PlayerOperationLimit=1) | MP client | restores prior ModConfigs |
| `RetryOnMissing` | Same as DefaultPaste + `RetryOnMissingItems=true` | MP client | restores prior ModConfigs |
| `ChamberStack` | Source, target, and chest chambers; player on the bottom platform | ChamberOrigin | teleport restore + tile restore |
| `AuthorityWorldPrepared` | Auth place/clear stone cells | MP client + chamber | RequestCleanup |
| `ProjectionMoved` | Local projection moved to target | world prepared | Cleanup projection |
| `ChestStocked` / `ChestEmpty` | Reach-ring wood chest materials | ValidateReachRingChest | chest cleared on cleanup |
| `PlayerOperationSlot` | First paste occupies slot (lifecycle) | RetryOnMissing | cancel |

## Test Cases

### paste-mp_P01 — Multiplayer 1x1 stone paste: authority setup, chest materials, paste, consumption, cell diff

- **Type:** Positive
- **Trigger:** `/tab.test run paste-mp_P01`
- **Fixture join:** `DefaultPaste` → `InRange` → `AuthorityWorldPrepared` → `ProjectionMoved` → `ChestStocked`
- **Steps:** Setup → paste → target match → chest stack decreases → unlock → cleanup.
- **Expected Report:** Pass when sync + consumption asserts hold.
- **Notes:** Run on topologies A/B/C (see TESTING.md).

### paste-mp_P02 — Multiplayer 1x1 cut paste: stocked chest, target matches, source clears

- **Type:** Positive
- **Trigger:** `/tab.test run paste-mp_P02`
- **Fixture join:** `DefaultPaste` → `InRange` → `AuthorityWorldPrepared` → `ProjectionMoved` + CutEnabled → `ChestStocked`
- **Steps:** Cut paste → destination matches → source cleared.
- **Expected Report:** Pass when cut semantics hold under MP.

### paste-mp_N03 — Multiplayer paste with empty material chest: no place, unlock

- **Type:** Negative
- **Trigger:** `/tab.test run paste-mp_N03`
- **Fixture join:** `DefaultPaste` → `InRange` → `AuthorityWorldPrepared` → `ProjectionMoved` → `ChestEmpty`
- **Steps:** Paste with empty chest → no place → unlock.
- **Expected Report:** Pass when target stays air and projection unlocks.

### paste-mp_B04 — Multiplayer paste lifecycle: operation-limit reject, cancel, unlock, no tile writes

- **Type:** Boundary
- **Trigger:** `/tab.test run paste-mp_B04`
- **Fixture join:** `RetryOnMissing` → `InRange` → Dual `AuthorityWorldPrepared` + `ChestEmpty`
- **Steps:** Start A → B hits PlayerOperationLimit → cancel A → both unlock → no writes.
- **Expected Report:** Pass when limit/cancel/unlock path holds.
- **Notes:** This Case asserts cancel on purpose; other Cases treat interrupt/cancel as failure.

### paste-mp_O05 — Multiplayer: a second paste of the same cell does not duplicate it

- **Type:** Other
- **Trigger:** `/tab.test run paste-mp_O05`
- **Fixture join:** `DefaultPaste` → `InRange` → `AuthorityWorldPrepared` → `ProjectionMoved` → `ChestStocked`
- **Steps:** Stock chest → paste → match → paste again → match → cleanup.
- **Expected Report:** Pass when the second paste leaves a single matching cell.

## Coverage matrix

| Behavior | Positive | Boundary | Negative | Other |
|----------|----------|----------|----------|-------|
| MP paste + chest | paste-mp_P01, paste-mp_P02 | — | — | paste-mp_O05 |
| MP no materials | — | — | paste-mp_N03 | — |
| Op limit / cancel | — | paste-mp_B04 | — | — |

## Runbook

1. Prerequisites: MP client (not dedicated process), CHM origin. On single-player, `/tab.test all` reports `[ABANDON]` for these Cases instead of Fail.
2. Per topology A/B/C, run all four `paste-mp_*` ids (see [TESTING.md](../TESTING.md)).
3. Report: chat, `testResult.log`, and `testResult.bugs/` on Fail or Error; optional `[PasteNet]` route check.
