# Test Plans

One **feature** → one **Test Plan** → several **Test Cases** grouped under the production system folder.  
Plan: `docs/test-plans/{feature-slug}.md`  
Cases: `src/tests/{system}/test_<subject>.cs` (behavior class `Test<Behavior> : ITestCase`)  
Case Tag / Trigger: `{feature}_{T}{nn}`

Terminology and workflow: personal skill `draft-test-plan`.

| Feature slug | Plan | Cases folder | Example tags |
|--------------|------|--------------|--------------|
| `payload` | [payload.md](payload.md) | `src/tests/payload/` | `payload_P01` … `payload_R09` |
| `selection` | [selection.md](selection.md) | `src/tests/selection/` | `selection_P01` … `selection_P03` |
| `projection` | [projection.md](projection.md) | `src/tests/projection/` | `projection_P01` … `projection_P03` |
| `paste` | [paste.md](paste.md) | `src/tests/paste/world/`, `paste/planning/` | `paste_P01` … `paste_F05` |
| `paste-mp` | [paste-mp.md](paste-mp.md) | `src/tests/paste/multiplayer/` | `paste-mp_P01` … `paste-mp_B04` |
| `layer` | [layer.md](layer.md) | `src/tests/layers/`, `src/tests/mapping/` | `layer_R01` … `layer_R03` |

Type codes: `P` Positive, `N` Negative, `B` Boundary, `F` Performance, `R` Regression, `O` Other.

Shared harness/fixtures: `src/tests/harness/`, `src/tests/fixtures/`.  
How to run: [../TESTING.md](../TESTING.md).
