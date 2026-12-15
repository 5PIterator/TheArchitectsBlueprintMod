# Test Plan: Architect access

## Scope

- **Feature slug:** `architect` (Cases: `src/tests/client/architect/`)
- **In scope:** Hand and permanent unlock, repeated unlock, denial with neither, map cursor while mode is off, clear-twice.
- **Out of scope:** Crafting the Hand and shimmering it into the Blueprint. These cases set the unlock flags directly.

## Test Cases

| Tag | Category | Outcome |
|-----|----------|---------|
| `architect_P01[hand-equipped]` | positive | Hand allows access |
| `architect_P01[permanent-unlock]` | positive | Unlock allows access |
| `architect_B02` | boundary | Unlocking twice keeps access |
| `architect_N03` | negative | Neither path denies access |
| `architect_N04` | negative | Map cursor is off while mode is off |
| `architect_O05` | other | Clear twice stays denied |

The catalogue key for both `architect_P01` partitions is `test_access_allowed` without the bracket suffix.

Trigger: `/tab.test run <tag>`.
