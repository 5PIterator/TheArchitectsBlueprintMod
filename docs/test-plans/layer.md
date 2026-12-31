# Test Plan: Layer classify

## Scope

- **Feature slug:** `layer` (Cases: `src/tests/core/layers/` for ownership; `src/tests/core/mapping/` for pinned `.itr` maps)
- **In scope:** User-visible layer routing for plants/frames vs blocks (normal mushrooms, water candles, small pebbles vs stone), ambient rubble Echo decode, and strict `.itr` zero-count item channels against pinned VanillaMap / ModdedMap fixtures.
- **Out of scope:** Full modular layer paste coverage (`paste_P04`); paste planning perf (`paste_F05`).
- **Environment:** In-world, CHM origin. `layer_R01` stacks one chamber per column (mushroom on grass, candle on stone, pebble on stone, stone with no support). `layer_O06` stacks the mushroom chamber. Map Cases need a role that can load InteractionMap files (SP / listen host / dedicated).

## Harness mapping

| Skill term | Project equivalent |
|------------|--------------------|
| Test Case | `test_<outcome>` on `Test<Behavior>` |
| Test Scenario | `[Scenario]` |
| Test Report | `ITestCaseReporter` + log dump |
| Test Fixture | `LayerColumnFixture`, `LayerIdentifyFixture`, `MapFixturePaths`, `InteractionMapPathFixture` |
| Test Trigger | `/tab.test run layer_R01` / `layer_R02` / `layer_R03` |

## Fixture network

```text
ChamberOrigin
  → LayerColumnsPlaced   ← LayerColumnFixture.RunColumns / RunMushroom
  → IdentifyReady        ← LayerIdentifyFixture.TryJoinLookup → IdentifyPayload
  → OwnershipObserve     ← TryObserveAnchoredOrPlantOwnership / TryObserveFrameOwnership / TryObserveBlockOwnership
  → ItrChannelObserve    ← TryObserveZeroCountPlantChannel / TryObserveUnresolvedWhenUnmapped
  → Teardown             ← ChamberStack restores stamped cells

RequireInteractionMapLoadable → MapFixturePaths → InteractionMapPathFixture
  → ItrChannelObserve (VanillaMap / ModdedMap)
```

| Fixture | Purpose | Prerequisites | Side effects / teardown |
|---------|---------|---------------|-------------------------|
| `LayerColumnsPlaced` | One chamber per column. Bottom support is the anchor tile. The stone control has no support. | ChamberOrigin | stack restores stamped cells |
| `IdentifyReady` | 1×1 lookup + Identify pipeline | LayerColumnsPlaced | none |
| `OwnershipObserve` | Classifier + Identify ownership checks for the Case Report | IdentifyReady | none |
| `ItrChannelObserve` | Zero-count `.itr` availability / UnresolvedInteraction | Compiled InteractionMap or pinned fixture | `ItrStorage.Release` |
| `InteractionMapPathFixture` | Pins `CompiledInteractionMapPath` to a `src/tests/maps` fixture | Map loadable on this role | restores prior path |

## Test Cases

### layer_R01 — Normal mushrooms, water candles, and small pebbles classify as Plant/Frame; stone stays Block; `.itr` zero-count resolves mushrooms

- **Category:** positive (tag kept)
- **Trigger:** `/tab.test run layer_R01`
- **Fixture join:** `LayerColumnsPlaced` → `OwnershipObserve` → `ItrChannelObserve`
- **Steps:**
  1. Join grass+`Plants` style 8 (normal mushroom), stone+`WaterCandle`, stone+`SmallPiles` (1×1 pebble style 3), and stone control.
  2. Observe Plant/Frame ownership (never Block) for mushroom/candle/pebble; Block for stone.
  3. Assert `TryResolveAmbientRubbleEcho` maps the pebble frames to `SmallPiles1x1Echo` style 3.
  4. Assert zero-count `.itr` availability for `Plants` style 8 resolves visual `ItemID.Mushroom`.
  5. Assert missing `.itr` Current yields `UnresolvedInteraction`.
  6. Teardown columns.
- **Expected Report:** Pass when classifiers and `.itr` channels match the assertions above.
- **Notes:** Uses the currently configured / default InteractionMap (not a pinned fixture). Re-run plant discovery + compile if the zero-count channel fails.

### layer_R02 — VanillaMap.itr: Plants style 8 zero-count resolves Mushroom; SmallPiles Echo maps style 3

- **Category:** positive (tag kept)
- **Trigger:** `/tab.test run layer_R02`
- **Fixture join:** `RequireInteractionMapLoadable` → `MapFixturePaths(VanillaMap.itr)` → `InteractionMapPathFixture` → `ItrChannelObserve`
- **Steps:**
  1. Abandon if this role cannot load InteractionMap files.
  2. Fail if `src/tests/maps/VanillaMap.itr` is missing.
  3. Pin the fixture path, assert Plants style 8 → `ItemID.Mushroom` under zero-count.
  4. Assert `TryResolveAmbientRubbleEcho` for SmallPiles style 3 → `SmallPiles1x1Echo`.
- **Expected Report:** Pass naming the pinned path; Abandon on remote MP clients.

### layer_R03 — ModdedMap.itr: Calamity AstralDirt zero-count + AstralNormalSmallPiles Echo ammo

- **Category:** positive (tag kept)
- **Trigger:** `/tab.test run layer_R03`
- **Fixture join:** `RequireInteractionMapLoadable` → `RequireModsLoaded(CalamityMod)` → `MapFixturePaths(ModdedMap.itr)` → `InteractionMapPathFixture`
- **Steps:**
  1. Abandon if maps are not loadable or `CalamityMod` is missing.
  2. Fail if `src/tests/maps/ModdedMap.itr` is missing.
  3. Pin ModdedMap; assert AstralDirt zero-count visual item.
  4. Assert AstralNormalSmallPiles style 0 has Fake Echo + AstralDirt ammo.
- **Expected Report:** Pass when Calamity is loaded and ModdedMap rows match; Abandon without Calamity.

### layer_B04 — Zero-count `.itr` channel resolves a mushroom

- **Category:** boundary
- **Trigger:** `/tab.test run layer_B04`

### layer_N05 — Unmapped tile stays unresolved

- **Category:** negative
- **Trigger:** `/tab.test run layer_N05`

### layer_O06 — Identify twice is idempotent

- **Category:** other
- **Trigger:** `/tab.test run layer_O06`

### layer_P07 — Empty payload cells materialize as air and stone keeps a stable tile

- **Category:** positive
- **Trigger:** `/tab.test run layer_P07`
- **Steps:** Build two empty PasteTiles and one stone PasteTile; assert empty tiles are air and stone stays stone across two reads.
- **Expected Report:** Pass when PayloadTile materialization is stable. Background: [Payload tiles](../PAYLOAD_TILES.md).

### layer_B08 — Target Identify reports items and placement valid with an empty inventory

- **Category:** boundary
- **Trigger:** `/tab.test run layer_B08`
- **Steps:** Stamp stone, Identify as Target with an empty inventory lookup, assert PlacementValid and HasRequiredItems.
- **Expected Report:** Pass when clear Identify skips place-time checks.

### layer_N09 — Payload Identify claims Entity on an empty origin that has a chest sidecar

- **Category:** negative
- **Trigger:** `/tab.test run layer_N09`
- **Steps:** Build a 1x1 empty payload with a chest sidecar, Identify as Payload, assert Entity is claimed.
- **Expected Report:** Pass when the empty origin still identifies Entity.

## Coverage matrix

| Behavior | Positive | Boundary | Negative | Other |
|----------|----------|----------|----------|-------|
| Plant/frame vs block | layer_R01 | — | — | layer_O06 |
| Ambient rubble Echo | layer_R01, layer_R02 | — | — | — |
| Strict `.itr` zero-count | layer_R02, layer_R03 | layer_B04 | layer_N05 | — |
| Pinned VanillaMap | layer_R02 | — | — | — |
| Pinned ModdedMap (Calamity) | layer_R03 | — | — | — |
| PayloadTile cache | layer_P07 | — | — | — |
| Clear Identify skip | — | layer_B08 | — | — |
| Empty-origin Entity | — | — | layer_N09 | — |

## Runbook

1. Prerequisites: world + CHM origin. `layer_R02`/`layer_R03` need SP or listen host (or dedicated). `layer_R03` needs CalamityMod.
2. Trigger: `/tab.test run layer_R01` / `layer_R02` / `layer_R03`.
3. Report: chat, `testResult.log`, and `testResult.bugs/` on Fail or Error (`[ABANDON]` when topology/mods are wrong).
