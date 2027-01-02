# Test Plan: Architect access, Hand of Creation, and session

## Scope

- **Feature slug:** `architect` (Cases: `src/tests/client/architect/`)
- **In scope:** Hand and carried Blueprint, repeated possession notify, denial with neither, map cursor while mode is off, clear-twice, Hand of Creation flags, open session, ActionBar hotkeys, and fullscreen-map edit while the session owns the map.
- **Out of scope:** Crafting the Hand and shimmering it into the Blueprint. These cases set the unlock flags directly. Vanilla's numeric bonuses (the +50% speeds, the +3/+2 reach, and the chisel's mining change) stay in vanilla. Entry-tab click, Settings UI, world toolbox hover, action wheel, and overlay draw stay out of this plan.

## Fixture network

```text
ArchitectSessionFixture
  ├─ OpenMode.Ready (+ optional map) → ActionBar / map edit bodies
  ├─ OpenMode.JustActivated → open-edge and hotkey-ignore bodies
  └─ OpenMode.Denied → closed-session bodies
```

| Fixture | Purpose | Prerequisites | Side effects / teardown |
|---------|---------|---------------|-------------------------|
| `ArchitectSessionFixture` | Unlock/deny, `Toggle`, clear `JustActivated`, optional map arming | Chamber origin for map PIN/cursor cases | Restores unlock, map, mouse, Capture; clears selection/projections |

## Test Cases

| Tag | Category | Outcome |
|-----|----------|---------|
| `architect_P01[hand-equipped]` | positive | Hand allows access |
| `architect_P01[blueprint-possessed]` | positive | Carried Blueprint allows access |
| `architect_B02` | boundary | Notifying possession twice keeps access |
| `architect_N03` | negative | Neither path denies access |
| `architect_N04` | negative | Map cursor is off while mode is off |
| `architect_O05` | other | Clear twice stays denied |
| `architect_P06[hand-equipped]` | positive | Hand sets the Hand of Creation flags |
| `architect_P06[blueprint-possessed]` | positive | Carried Blueprint sets the same flags with the Hand clear |
| `architect_B07` | boundary | Both sources together still only set the flags, and do not change `tileRange` |
| `architect_B08[reach]` | boundary | Reach toggle off leaves a reach flag that was already set |
| `architect_B08[magnet]` | boundary | Pickup toggle off leaves a magnet flag that was already set |
| `architect_N09` | negative | Neither source leaves the flags clear |
| `architect_N10[reach]` | negative | Reach toggle off skips reach and leaves the other flags on |
| `architect_N10[magnet]` | negative | Pickup toggle off skips pickup and leaves the other flags on |
| `architect_P11` | positive | Unlock and Toggle open Architect Mode with JustActivated |
| `architect_B12` | boundary | Second Toggle(true) stays open |
| `architect_N13` | negative | Toggle without access stays closed |
| `architect_O14` | other | Toggle(false) clears edges and keeps SelectedAction |
| `architect_P15` | positive | ActionBar hotkey selects COPY |
| `architect_B16` | boundary | ActionBar PIN/SET flips PIN to SET |
| `architect_N17` | negative | Hotkeys ignore JustActivated and a disabled map |
| `architect_O18` | other | ActionBar EXIT closes the session |
| `architect_P19` | positive | Map PIN gesture defines a selection |
| `architect_B20` | boundary | Map cursor rejects the frame margin and accepts one tile inside |
| `architect_N21` | negative | Map edit without a session does not define a selection |
| `architect_O22` | other | ActionBar map hotkey toggles UsingMap |
| `architect_O23` | other | Second UpdateEquips with Blueprint possession keeps Hand of Creation flags |

The catalogue key for both `architect_P01` partitions is `test_access_allowed` without the bracket suffix. `architect_P06`, `architect_B08`, and `architect_N10` follow the same rule.

Trigger: `/tab.test run <tag>`.
