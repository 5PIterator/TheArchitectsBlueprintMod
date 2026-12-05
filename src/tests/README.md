# Testing

Cases are grouped by production system. One subject file covers one SUT; each behavior is a PascalCase `ITestCase` class with a stable Case Tag.

**Case Tag:** `{feature}_{T}{nn}` (id / Trigger).  
**Test Scenario:** descriptive title only.

```text
src/tests/
  harness/            # runner / registry / guards
  fixtures/           # cross-system Fixture network
  payloads/  maps/    # assets
  selection/          # test_selection.cs
  projection/         # test_projection.cs
  payload/            # document, import, sparse, compatibility, …
  paste/
    world/            # stone + modular paste
    planning/         # PastePlanningLookup budget
    multiplayer/      # paste-mp_* Cases
  layers/             # ownership + layer fixtures
  mapping/            # pinned .itr map Cases
```

| System | Cases | Plan |
|--------|-------|------|
| `selection` | `selection/` | [docs/test-plans/selection.md](../../docs/test-plans/selection.md) |
| `projection` | `projection/` | [docs/test-plans/projection.md](../../docs/test-plans/projection.md) |
| `payload` | `payload/` | [docs/test-plans/payload.md](../../docs/test-plans/payload.md) |
| `paste` | `paste/world/`, `paste/planning/` | [docs/test-plans/paste.md](../../docs/test-plans/paste.md) |
| `paste-mp` | `paste/multiplayer/` | [docs/test-plans/paste-mp.md](../../docs/test-plans/paste-mp.md) |
| `layers` | `layers/` | [docs/test-plans/layer.md](../../docs/test-plans/layer.md) |
| `mapping` | `mapping/` | [docs/test-plans/layer.md](../../docs/test-plans/layer.md) (`layer_R02` / `layer_R03`) |

Type codes: `P` Positive, `N` Negative, `B` Boundary, `F` Performance, `R` Regression, `O` Other.

Runbook: [docs/TESTING.md](../../docs/TESTING.md).
