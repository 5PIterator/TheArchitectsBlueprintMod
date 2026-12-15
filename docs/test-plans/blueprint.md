# Test Plan: Blueprint guard

## Scope

- **Feature slug:** `blueprint` (Cases: `src/tests/core/blueprint/`)
- **In scope:** Reach and out-of-world classification on a one-cell selection, and a second refresh that does not change flags.
- **Environment:** World + CHM origin. The player tile is the reach origin.

## Test Cases

| Tag | Category | Outcome |
|-----|----------|---------|
| `blueprint_P01` | positive | In-reach tile is not protected |
| `blueprint_B02` | boundary | Tile at the exact reach cap is not protected |
| `blueprint_N03` | negative | Out-of-world tile is refused |
| `blueprint_N04` | negative | Tile one past reach is refused |
| `blueprint_O05` | other | Refresh twice leaves the same flags |

Trigger: `/tab.test run <tag>`.
