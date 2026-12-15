# Tests notes

Cases live under `src/tests/<layer>/<group>/test_<subject>.cs`.
Behavior class: `Test<Behavior>`. Outcome: `test_<outcome>` with one of `[Positive]`, `[Boundary]`, `[Negative]`, `[Other]`.
Case Tag `{feature}_{T}{nn}` is the `/tab.test run` id.
Node id `path::TestBehavior::test_outcome` keys `support/case_catalogue.json`.
Runbook: [docs/TESTING.md](../../docs/TESTING.md).

Payload browser cases (`browser_P01` through `browser_O04`) are disabled. `PayloadBrowser.Open` scans the payload directory and stalls the suite. Re-enable `src/tests/client/browser/test_browser.cs` when that scan is bounded.
