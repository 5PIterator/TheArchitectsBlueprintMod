# Testing

In-game, trigger-driven outcomes under `src/tests/<layer>/<group>/test_<subject>.cs`. They run in a loaded world via Test Triggers (`/tab.test`, Debug Stick **TST**, or launch `-tabtest`). Each subject file holds `Test<Behavior>` classes. Each outcome is a `test_<outcome>` method with one category and a stable Case Tag. Plans: [test-plans/](test-plans/).

Terms: **Test Plan** (outcome list for one feature), **Test Scenario** (`[Scenario]` title), **Case Tag** (`{feature}_{T}{nn}`), **Node id** (`path::Test<Behavior>::test_<outcome>`), **Test Report** (session log plus bug file), **Test Fixture** (four-phase workflow), **Test Trigger** (in-game run command).

## Test Report outcomes

| Outcome | Meaning |
|---------|---------|
| **Pass** | Assertions held |
| **Fail** | Case could run; setup under tester/product control failed, or an assertion failed |
| **Abandon** | Environment the Case cannot fix (wrong net mode, missing required mod, remote client cannot load InteractionMap files) |
| **Error** | Unexpected exception |

Summary line: `passed / failed / abandoned / errors`. Topology-only Cases such as `paste-mp_*` **Abandon** on single-player instead of Fail. Mod-gated Cases such as `layer_R03` **Abandon** when `CalamityMod` is not loaded.

## Test Triggers

**Prerequisite:** pin the universal test chamber origin. Equip the Debug Stick, select wheel action **CHM**, and left-click a flat open area. `/tab.test all|run`, Debug Stick **TST**, and launch `-tabtest` refuse to start until the origin is set (persisted in the world file; synced to peers in multiplayer).

Join a world (SP or multiplayer client for `paste_*`; multiplayer client for `paste-mp_*`), then:

- `/tab.test list` — feature, behavior, Case Tag, Test Type, Test Scenario
- `/tab.test list <feature>` — one feature branch, for example `projection`
- `/tab.test all` — every case for the mod
- `/tab.test run <CaseTag>` — one case, for example `projection_P03`
- `/tab.test run <feature>` — every case for that feature, for example `projection` or `payload`
- `/tab.test run <feature>/<Behavior>` — every case for that behavior, for example `projection/TestMoveOrigin` or `projection/MoveOrigin`
- `/tab.test run manifest` — every token listed in the test manifest, in one world session

Debug Stick **TST** runs `/tab.test all` (one enumerator step per frame).

The manifest is `src/tests/support/test_manifest.txt`. Each non-comment line is a Case Tag, feature, `feature/Behavior`, or `all`. A copy at `{SavePath}/TheArchitectsBlueprintMod/tests/test_manifest.txt` overrides the source file. Duplicate cases run once, in first-seen order. An unknown token fails the launch before any case starts.

Unattended DEBUG launch (same tokens as `/tab.test run`, plus `all` and `manifest`):

```text
start-tModLoader.bat -skipselect ":WorldName" -tabtest manifest
```

`-tabtest` waits until the world, local player, and CHM origin are ready, runs the selection, writes `testResult.summary.json`, and exits the client. A missing token, unknown token, missing or empty manifest, missing CHM origin, or world-ready timeout writes a failed summary and exits.

Test Report dumps, under `{SavePath}/TheArchitectsBlueprintMod/tests/`:

- `case-<label>-<timestamp>.log` — per-case chat mirror
- `testResult.log` — the run as `file → Test<Behavior> → test_<outcome>`
- `testResult.summary.json` — launch poll target: token, pass/fail/abandon/error counts, success, error, and the `testResult.log` path
- `testResult.bugs/<stem>.json` and `.txt` — one report per distinct Fail or Error

A run wipes `testResult.bugs/` when it starts. The same failure later in the run appends `also_failed` instead of a second file. Chat announces the case dump path when a run starts and when it finishes.

## Layout

```text
src/tests/
  harness/            # runner, registry, workflow, session report
  support/            # case_catalogue.json
  fixtures/           # cross-system Fixture network (+ fixtures/Mp/)
  payloads/  maps/    # .tab / .itr assets
  core/payload/  core/layers/  core/mapping/  core/blueprint/  core/manifest/
  world/selection/  world/projection/  world/paste/  world/tools/
  client/architect/  client/browser/
  multiplayer/paste/
```

The node id is `src/tests/<layer>/<group>/test_<subject>.cs::Test<Behavior>::test_<outcome>`. A partition appends `[id]` on the trigger and on the run id. The catalogue key drops that suffix.

Case Tags stay `{feature}_{T}{nn}` (stable ids), including older `F` and `R` letters. The category attribute is the contract: `[Positive]`, `[Boundary]`, `[Negative]`, or `[Other]`. New tags use only `P`, `N`, `B`, and `O`. When a tag letter is `P`/`N`/`B`/`O`, it must match that attribute. `TestCaseRegistry` discovers the methods and throws in a DEBUG build when the tree is invalid.

Authored title, steps, and expected text come from `src/tests/support/case_catalogue.json`. A missing entry leaves those fields empty.

## Test Plans

Index: [test-plans/README.md](test-plans/README.md). Browser cases list payloads from catalog stamps and file headers.

## Test chamber layout

All Case geometry is offset from the CHM origin (not the player). A test packs one or more chambers onto a stack from that origin, along `+X`. Each chamber is a subject rectangle. Support (`Left`, `Right`, `Top`, `Bottom`) is off unless that test sets it. Support cells may overlap other supports. They may not cover a subject. Chambers do not surround the area under test.

Paste cases that need the player seat them on a `Bottom` platform. In range uses that cell. Out of range (`paste_N04`) steps further down by more than the reach inflate. A multiplayer paste also pushes a 2×2 chest chamber that shares the top edge of the target chambers, so one chest stays in reach of both `paste-mp_B04` targets. Cases that only need a rectangle push a chamber and leave support off.

There is no fixed slot table. `StoneSource`, `MaterialChestOrigin`, `LayerSupport`, `SelectionOrigin`, `ProjectionOrigin`, and `FixtureOrigin` are gone.

A paste that stops before natural completion (`IsCompleted`) fails the Case (`Paste interrupted.`), including when `/tab.test` is cancelled mid-run. `paste-mp_B04` is the Case that expects a cancel as part of its assertions.

Discovery (`PlacementDiscovery` / `BiomeDiscovery`) uses the CHM origin when set; otherwise it falls back to `(playerTile.X, playerTile.Y - 5)`.

## Multiplayer paste topologies

Automated coverage for three topologies. Record build/mod list, world, and date at the top of each run. Run Triggers on the **client under test** (listen host or remote joiner). Case details: [test-plans/paste-mp.md](test-plans/paste-mp.md).

Expected `[PasteNet]` StartPaste routes:

| Topology | Who pastes | Expected route |
|----------|------------|----------------|
| Dedicated + remote client | Joiner | `RequestPaste` (`localHost=false`) |
| Host & Play | Listen host | `ExecutePaste` (`localHost=true`) |
| Host & Play | Remote joiner | `RequestPaste` (`localHost=false`) |

For each topology A/B/C, run:

```text
/tab.test run paste-mp_P01
/tab.test run paste-mp_P02
/tab.test run paste-mp_N03
/tab.test run paste-mp_B04
/tab.test run paste-mp_O05
```

| Topology | Client under test |
|----------|-------------------|
| A — Dedicated + remote | Remote client joined to dedicated server |
| B — Host & Play host | Listen host |
| C — Host & Play joiner | Remote joiner in the same H&P session |

### Manual extras (optional)

1. [ ] Overlay / Dig FX visible to peers where applicable
2. [ ] `[PasteNet]` log route matches the table above

**Pass:** all five `paste-mp_*` Cases green on A, B, and C.

## Naming conventions

- Feature folder slug matches `docs/test-plans/{feature-slug}.md`.
- **Case Tag** = trigger id: `{feature}_{T}{nn}`. Older `F` and `R` tags stay. The category attribute is authoritative.
- **Test Scenario** = `[Scenario]` title only (not the tag).
- Outcome method = `test_<outcome>` on `class Test<Behavior>`.
