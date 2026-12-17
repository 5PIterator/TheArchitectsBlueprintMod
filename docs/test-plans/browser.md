# Test Plan: Payload browser

**Dormant.** Cases live behind `#if false` in `src/tests/client/browser/test_browser.cs`. `PayloadBrowser.Open` scans the whole payload directory and stalls `/tab.test`. Keep the table below for revival; re-enable when that scan is bounded. Discovery does not register these tags while dormant.

## Scope

- **Feature slug:** `browser` (Cases: `src/tests/client/browser/`)
- **In scope:** `PayloadBrowser` list, unmatched search, missing-path select, and close.
- **Environment:** Copies `TABModularTest.tab` into the mod payload directory for the run and deletes it afterward.

## Test Cases

| Tag | Category | Outcome |
|-----|----------|---------|
| `browser_P01` | positive | The copied file is listed |
| `browser_B02` | boundary | A search that matches nothing shows no rows |
| `browser_N03` | negative | A missing path fails select |
| `browser_O04` | other | Close after a failed select leaves the browser inactive |

Trigger: `/tab.test run <tag>`.
