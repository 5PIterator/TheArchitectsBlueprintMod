# Test Plan: Manifest

## Scope

- **Feature slug:** `manifest` (Cases: `src/tests/core/manifest/`)
- **In scope:** `ManifestBuilder.Build` on a stone projection and on an empty payload.
- **Environment:** World + CHM origin. The stone projection is a 1×1 chamber, support off.

## Test Cases

| Tag | Category | Outcome |
|-----|----------|---------|
| `manifest_P01` | positive | Stone projection lists stone |
| `manifest_B02` | boundary | One-cell manifest has one demand line |
| `manifest_N03` | negative | Empty payload builds an empty manifest |
| `manifest_O04` | other | Building twice matches |

Trigger: `/tab.test run <tag>`.
