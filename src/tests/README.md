# Testing

Cases are grouped by layer and subject. One subject file covers one area. Each behavior is a `Test<Behavior>` class. Each outcome is a `test_<outcome>` method with one category and a stable Case Tag.

**Case Tag:** `{feature}_{T}{nn}` (trigger). Older `F` and `R` tags stay.
**Node id:** `src/tests/<layer>/<group>/test_<subject>.cs::Test<Behavior>::test_<outcome>`
**Test Scenario:** `[Scenario]` title only.

```text
src/tests/
  harness/   support/   fixtures/
  payloads/  maps/
  core/payload/  core/layers/  core/mapping/  core/blueprint/  core/manifest/
  world/selection/  world/projection/  world/paste/  world/tools/
  client/architect/  client/browser/
  multiplayer/paste/
```

Categories: `[Positive]`, `[Boundary]`, `[Negative]`, `[Other]`.

Runbook: [docs/TESTING.md](../../docs/TESTING.md).
Catalogue: [support/case_catalogue.json](support/case_catalogue.json).
Failure dumps: `{SavePath}/TheArchitectsBlueprintMod/tests/testResult.log` and `testResult.bugs/`.
