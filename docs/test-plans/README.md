# Test Plans

One feature maps to a plan and to `src/tests/<layer>/<group>/test_<subject>.cs`.
Outcomes are `test_<outcome>` methods on `class Test<Behavior>`.
Case Tag / Trigger: `{feature}_{T}{nn}`. Node id: `path::Test<Behavior>::test_<outcome>`.

Categories: positive, boundary, negative, other.

| Feature slug | Plan | Cases folder | Example tags |
|--------------|------|--------------|--------------|
| `payload` | [payload.md](payload.md) | `src/tests/core/payload/` | `payload_P03` … `payload_O20` |
| `selection` | [selection.md](selection.md) | `src/tests/world/selection/` | `selection_P01` … `selection_N10` |
| `projection` | [projection.md](projection.md) | `src/tests/world/projection/` | `projection_P01` … `projection_N10` |
| `paste` | [paste.md](paste.md) | `src/tests/world/paste/` | `paste_P01` … `paste_O08` |
| `paste-mp` | [paste-mp.md](paste-mp.md) | `src/tests/multiplayer/paste/` | `paste-mp_P01` … `paste-mp_O05` |
| `layer` | [layer.md](layer.md) | `src/tests/core/layers/`, `src/tests/core/mapping/` | `layer_R01` … `layer_O06` |
| `blueprint` | [blueprint.md](blueprint.md) | `src/tests/core/blueprint/` | `blueprint_P01` … `blueprint_O05` |
| `manifest` | [manifest.md](manifest.md) | `src/tests/core/manifest/` | `manifest_P01` … `manifest_O04` |
| `tool` | [tools.md](tools.md) | `src/tests/world/tools/` | `tool_P01` … `tool_O12` |
| `architect` | [architect.md](architect.md) | `src/tests/client/architect/` | `architect_P01` … `architect_O23` |
| `browser` | [browser.md](browser.md) (dormant) | `src/tests/client/browser/` | `browser_P01` … `browser_O04` |

How to run: [../TESTING.md](../TESTING.md).
