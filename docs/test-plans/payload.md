# Test Plan: Payload

## Scope

- **Feature slug:** `payload` (Cases: `src/tests/core/payload/`)
- **In scope:** Import/export document roundtrips, JSON import, sparse bounds, validate/skip incompatible tiles, missing-mod reporting, modded `.tab` load, export `modsLoaded` content awareness, `TilePool` scratch/cache/backup isolation.
- **Out of scope:** World paste diffs (see paste plans); layer-module document load (see [layer.md](layer.md)); private TagIO field layout.
- **Environment:** In-world with CHM origin set. No SP/MP paste required.

## Harness mapping

| Skill term | Project equivalent |
|------------|--------------------|
| Test Case | `test_<outcome>` on `Test<Behavior>` |
| Test Scenario | `[Scenario]` |
| Test Report | `ITestCaseReporter` + `case-*.log` |
| Test Fixture | `PayloadCellFixture`, `PayloadJsonFixture`, `PayloadFixturePaths` |
| Test Trigger | `/tab.test run <id>` |

## Fixture network

```text
PayloadCellStone ─────────────────────────┬→ payload_O18 / O19 / R09 / N08
                                          ├→ payload_P05 / P06 (+ UnresolvableCell)
PayloadJsonEmbedded ──────────────────────┴→ payload_P03 / O20
PayloadFixturePaths(.tab.json) ────→ payload_O07
```

| Fixture | Purpose | Prerequisites | Side effects / teardown |
|---------|---------|---------------|-------------------------|
| `PayloadCellStone` | Synthetic stone cell/payload | none | none |
| `UnresolvableCell` | Bad tile for validate/skip | none | none |
| `PayloadJsonEmbedded` | Mirror + legacy JSON strings | none | none |
| `TabFileResolved` | Resolve `src/tests/payloads/*.tab` | file on disk | none |

## Test Cases

### payload_O18 — TagIO BuildDocument / TryReadDocument roundtrip of a stone cell

- **Type:** Other
- **Trigger:** `/tab.test run payload_O18`
- **Fixture join:** `PayloadCellStone`
- **Steps:** Build stone payload → BuildDocument → TryReadDocument → compare cells.
- **Expected Report:** Pass when roundtrip cells match.

### payload_O19 — WriteDocument / TryReadDocument memory-stream roundtrip

- **Type:** Other
- **Trigger:** `/tab.test run payload_O19`
- **Fixture join:** `PayloadCellStone`
- **Steps:** Write compressed stream → read back → compare.
- **Expected Report:** Pass when stream roundtrip matches.

### payload_P03 — Mirror and legacy sparse JSON import with cell equality

- **Type:** Positive
- **Trigger:** `/tab.test run payload_P03`
- **Fixture join:** `PayloadCellStone` + `PayloadJsonEmbedded`
- **Steps:** Import mirror JSON and legacy sparse JSON → assert cells.
- **Expected Report:** Pass when both imports match expected stone cells.

### payload_B04 — FromSparse keeps in-bounds cells and drops out-of-bounds placements

- **Type:** Boundary
- **Trigger:** `/tab.test run payload_B04`
- **Fixture join:** `PayloadCellStone`
- **Steps:** FromSparse with in/out of bounds placements → assert filtering.
- **Expected Report:** Pass when OOB cells are dropped and in-bounds kept.

### payload_P05 — Validate-only reports clean stone and flags an unresolvable tile

- **Type:** Positive
- **Trigger:** `/tab.test run payload_P05`
- **Fixture join:** `PayloadCellStone` + `UnresolvableCell`
- **Steps:** ValidateOnly clean stone → ValidateOnly with bad tile → assert reports.
- **Expected Report:** Pass when clean is ok and unresolvable is flagged.

### payload_P06 — SkipIncompatible keeps stone and remaps an unresolvable tile

- **Type:** Positive
- **Trigger:** `/tab.test run payload_P06`
- **Fixture join:** `PayloadCellStone` + `UnresolvableCell`
- **Steps:** Prepare with SkipIncompatible → assert stone kept and bad remapped.
- **Expected Report:** Pass when remap behavior matches.

### payload_O07 — Loads SS_MassiveModded.tab.json metadata and cells

- **Type:** Other
- **Trigger:** `/tab.test run payload_O07`
- **Fixture join:** `TabFileResolved` (`SS_MassiveModded.tab.json`)
- **Steps:** Full-parse the style-complete JSON fixture and assert DocumentInfo and cells.
- **Expected Report:** Pass when the document loads, including cell `(2,2)` with `style` 0.

### payload_N08 — ComputeMissingMods flags unknown mods; ValidateOnly surfaces MissingModsFromMetadata

- **Type:** Negative
- **Trigger:** `/tab.test run payload_N08`
- **Fixture join:** `PayloadCellStone`
- **Steps:** Probe fake missing mod + this mod → ComputeMissingMods / Prepare ValidateOnly.
- **Expected Report:** Pass when fake mod is reported and this mod is not.

### payload_R09 — Vanilla-only stone export must not list unused session mods

- **Category:** positive (tag `payload_R09` kept)
- **Trigger:** `/tab.test run payload_R09`
- **Fixture join:** `PayloadCellStone`
- **Steps:** CreateExportMetadata for vanilla stone → assert ModsLoaded empty/content-aware.
- **Expected Report:** Pass when unused session mods are absent and vanilla stone lists no content mods.

### payload_N10 — Empty tag document is rejected

- **Category:** negative
- **Trigger:** `/tab.test run payload_N10`

### payload_N11 — Empty stream is rejected

- **Category:** negative
- **Trigger:** `/tab.test run payload_N11`

### payload_N12 — Malformed JSON is rejected

- **Category:** negative
- **Trigger:** `/tab.test run payload_N12`

### payload_P13 — In-bounds sparse cell is kept

- **Category:** positive
- **Trigger:** `/tab.test run payload_P13`

### payload_N14 — Out-of-range sparse cells are dropped

- **Category:** negative
- **Trigger:** `/tab.test run payload_N14`

### payload_P14 — A wall-only cell without style still loads

- **Category:** positive
- **Trigger:** `/tab.test run payload_P14`
- **Steps:** Read a 1x1 document whose only cell is a wall with no style key.
- **Expected Report:** Pass when the wall cell loads.

### payload_N15 — A tile cell without style names the cell and the outdated-export cause

- **Category:** negative
- **Trigger:** `/tab.test run payload_N15`
- **Steps:** Drop `style` from a stone cell and read the document.
- **Expected Report:** Pass when the error names the cell, the tile, and that the structure was exported before place style was stored.

### payload_N16 — A HasTile cell without a tile name or style still names its coordinates

- **Category:** negative
- **Trigger:** `/tab.test run payload_N16`
- **Steps:** Drop both the tile name and style from a stone cell and read the document.
- **Expected Report:** Pass when the error names the cell coordinates and the outdated-export cause.

### payload_O20 — Mirror JSON peek reads the metadata thumbnail without the payload cells

- **Category:** other
- **Trigger:** `/tab.test run payload_O20`

### payload_P22 — ToTile writes scratch without changing world (0,0)

- **Category:** positive
- **Trigger:** `/tab.test run payload_P22`
- **Steps:** Snapshot world `(0,0)`, materialize stone then air through `ToTile()`, and compare scratch plus origin.
- **Expected Report:** Pass when scratch shows the latest cell and world `(0,0)` is unchanged.

### payload_P23 — Cached payload tiles stay stable after a later ToTile

- **Category:** positive
- **Trigger:** `/tab.test run payload_P23`
- **Steps:** Materialize empty and stone caches, overwrite scratch, and reread the caches plus `PasteTile.PayloadTile`.
- **Expected Report:** Pass when empty cache stays air and stone cache stays stone.

### payload_P24 — Preview backup restores the live cell and leaves world (0,0) unchanged

- **Category:** positive
- **Trigger:** `/tab.test run payload_P24`
- **Steps:** Copy the live preview cell onto `TilePool.Backup`, write stone, restore, and compare the live cell plus world `(0,0)`.
- **Expected Report:** Pass when the live preview cell is restored and world `(0,0)` is unchanged.

### payload_B25 — Scratch, empty, and backup TileIds sit past the live world

- **Category:** boundary
- **Trigger:** `/tab.test run payload_B25`
- **Steps:** Read reserved `TilePool` handles and compare TileIds to `Width*Height` and the next two indexes.
- **Expected Report:** Pass when reserved TileIds sit past the live world and decode outside `WorldGen.InWorld`.

## Coverage matrix

| Behavior | Positive | Boundary | Negative | Other |
|----------|----------|----------|----------|-------|
| Tag/stream roundtrip | — | — | payload_N10, payload_N11 | payload_O18, payload_O19 |
| JSON import | payload_P03 | — | payload_N12 | payload_O20 |
| Sparse bounds | payload_P13 | payload_B04 | payload_N14 | — |
| Tile style | payload_P14 | — | payload_N15, payload_N16 | — |
| Compat / skip | payload_P05, payload_P06 | — | — | — |
| Missing mods | — | — | payload_N08 | — |
| Modded load | — | — | — | payload_O07 |
| Massive clone/export | — | payload_B21 | — | — |
| Massive planning timing | — | — | — | paste_O13 (see paste plan) |
| Export mods list | payload_R09 | — | — | — |
| TilePool scratch / cache / backup | payload_P22, payload_P23, payload_P24 | payload_B25 | — | — |

## Runbook

1. Prerequisites: join world, set CHM origin (Debug Stick **CHM**).
2. Trigger: `/tab.test run payload_{T}{nn}` or `/tab.test all`.
3. Report: chat, `testResult.log`, and `testResult.bugs/` on Fail or Error. Case dumps stay `case-*.log`.
