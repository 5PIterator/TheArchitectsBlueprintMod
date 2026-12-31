# Test Plan: Payload browser

Cases live in `src/tests/client/browser/test_browser.cs`. `PayloadBrowser.Open` lists every payload from catalog stamps and file headers. It does not parse payload bodies.

## Scope

- **Feature slug:** `browser` (Cases: `src/tests/client/browser/`)
- **In scope:** `PayloadBrowser` list, unmatched search, missing-path select, close, and export.
- **Environment:** Copies `TABModularTest.tab` into the mod payload directory for the run and deletes it afterward.

## Test Cases

| Tag | Category | Outcome |
|-----|----------|---------|
| `browser_P01` | positive | The copied file is listed |
| `browser_B02` | boundary | A search that matches nothing shows no rows |
| `browser_N03` | negative | A missing path fails select |
| `browser_O04` | other | Close after a failed select leaves the browser inactive |
| `browser_P05` | positive | Export writes a document that reloads to the same width and height |

Trigger: `/tab.test run <tag>`.
