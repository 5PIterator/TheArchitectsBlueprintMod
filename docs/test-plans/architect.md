# Test Plan: Architect access and Hand of Creation effects

## Scope

- **Feature slug:** `architect` (Cases: `src/tests/client/architect/`)
- **In scope:** Hand and permanent unlock, repeated unlock, denial with neither, map cursor while mode is off, clear-twice, and the Hand of Creation flags those two sources grant.
- **Out of scope:** Crafting the Hand and shimmering it into the Blueprint. These cases set the unlock flags directly. Vanilla's numeric bonuses (the +50% speeds, the +3/+2 reach, and the chisel's mining change) stay in vanilla.

## Test Cases

| Tag | Category | Outcome |
|-----|----------|---------|
| `architect_P01[hand-equipped]` | positive | Hand allows access |
| `architect_P01[permanent-unlock]` | positive | Unlock allows access |
| `architect_B02` | boundary | Unlocking twice keeps access |
| `architect_N03` | negative | Neither path denies access |
| `architect_N04` | negative | Map cursor is off while mode is off |
| `architect_O05` | other | Clear twice stays denied |
| `architect_P06[hand-equipped]` | positive | Hand sets the Hand of Creation flags |
| `architect_P06[permanent-unlock]` | positive | Blueprint unlock sets the same flags with the Hand clear |
| `architect_B07` | boundary | Both sources together still only set the flags, and do not change `tileRange` |
| `architect_B08[reach]` | boundary | Reach toggle off leaves a reach flag that was already set |
| `architect_B08[magnet]` | boundary | Pickup toggle off leaves a magnet flag that was already set |
| `architect_N09` | negative | Neither source leaves the flags clear |
| `architect_N10[reach]` | negative | Reach toggle off skips reach and leaves the other flags on |
| `architect_N10[magnet]` | negative | Pickup toggle off skips pickup and leaves the other flags on |

The catalogue key for both `architect_P01` partitions is `test_access_allowed` without the bracket suffix. `architect_P06`, `architect_B08`, and `architect_N10` follow the same rule.

Trigger: `/tab.test run <tag>`.
