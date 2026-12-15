# Test Plan: Tool actions

## Scope

- **Feature slug:** `tool` (Cases: `src/tests/world/tools/`)
- **In scope:** `ToolActionManager.Handle` for PIN, INCLUDE/EXCLUDE, COPY, PASTE, and RESET on a selection chamber, support off.
- **Out of scope:** One class per stick or wand. Those items call the same router.

## Test Cases

| Tag | Category | Outcome |
|-----|----------|---------|
| `tool_P01` | positive | PIN drag defines 4×3 |
| `tool_B02` | boundary | 1×1 PIN |
| `tool_N03` | negative | Right-click cancels PIN |
| `tool_O04` | other | PIN then RESET clears |
| `tool_P05` | positive | EXCLUDE clears the center cell |
| `tool_B06` | boundary | INCLUDE restores one cell |
| `tool_N07` | negative | Right-click cancels EXCLUDE |
| `tool_O08` | other | EXCLUDE then INCLUDE restores |
| `tool_P09` | positive | COPY creates one projection |
| `tool_B10` | boundary | 1×1 COPY |
| `tool_N11` | negative | PASTE on an empty cursor does nothing |
| `tool_O12` | other | COPY twice leaves one projection |

Trigger: `/tab.test run <tag>`.
