# Tests notes

Use personal skill **draft-test-plan** when requesting new tests for a feature.

- Cases live under `src/tests/{system}/` (subject file `test_<sut>.cs`, behavior class `Test<Behavior>` implementing `ITestCase`)
- **Case Tag** `{feature}_{T}{nn}` = id / Trigger (stable across refactors)
- **Test Scenario** = descriptive title only (`Description`)
- Shared runner: `harness/`; shared Fixture network: `fixtures/`; system-local fixtures sit beside their Cases (e.g. `layers/`)
- Runbook: [docs/TESTING.md](../../docs/TESTING.md)
