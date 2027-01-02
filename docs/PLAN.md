# The Architect's Blueprint / TheArchitectsBlueprintMod (TAB)

TAB is a Terraria mod that allows players to copy and paste structures using the materials they have.

## Definitions

- **Blueprint:** Data structure representing a user-selected region TAB will work with. It is a 2D grid of tiles that are included or excluded.
- **Selection:** An instance of a Blueprint, acting as a selected region of the world that TAB will consider as a source of tiles to copy.
- **Projection:** An instance of a Blueprint, acting as a movable ghost of a Selection that TAB will consider as a target of tiles to paste.

**CUT**: When enabled on a projection, a paste also clears tiles in that projection's source copy area, so the operation behaves like a move instead of a duplicate (`Projection.CutSource` / `PastingOperation.ApplySourceClear`).

## Internal vs dedicated actions

- **PIN**, **INCLUDE**, **EXCLUDE**, **COPY**, and **PASTE** map to dedicated tier‑1 sticks and to combined wands.
- **SET** and **RESET** are **selection / projection manipulators**: they appear on the **Selection Wand**, **Projection Wand**, **Execution Wand**, **Architect's Stencil**, and Architect Mode (SET only), not as separate tier‑1 sticks.
- **CUT** is not a `ToolAction`. It is a per-projection flag.

## Actions

- **PIN:** Pins two points to define a new Blueprint. (White/Diamond/<>)
  - Creates a new Blueprint with each interaction.
- **SET:** Edits bounds of an existing Blueprint (grab pins, edges, corners, inside). (Obsidian/|>)
  - If no Blueprint exists, behaves like PIN.
- **RESET:** Clears the Blueprint bounds and tile selection mask. (Purple/Amethyst/#)
  - Internal to blueprint tools.
- **ADD:** Adds tiles to the selection of the Blueprint or Projection. (Yellow/Topaz/+)
- **REMOVE:** Removes tiles from the selection of the Blueprint or Projection. (Orange/Amber/-)
- **COPY:** Creates or moves a **Projection** of the current Blueprint payload at the cursor. (Blue/Sapphire/C)
  - There is a single projection type; optional cut is not a separate “Cut Projection.”
- **PASTE:** Starts the pasting process for a Projection under the cursor. (Green/Emerald/V)
  - Uses the player’s inventory or an inventory adjacent to the Blueprint or Projection.
  - Clears tiles in the **target** area according to paste rules, then fills from inventory. If **CUT** is on for that projection, the paste pipeline also clears the **source copy area**.
  - Clear and Place spend mana per successful tile. Cut uses the Clear mana rate. Host settings `Phases.Clear.ManaPerTile` and `Phases.Place.ManaPerTile` default to 1; 0 disables that phase's mana. If the owner cannot pay the next tile, the paste pauses until mana regenerates.
- **CUT** (per projection, optional): **Target UX** — toggle with an interactive control on the projection overlay. **Current build** — see Temporary implementation below.

## Action and accent colors

Source of truth: `src/UI/Style/Palette.cs`.

| Affordance | Color | Gem / accent | Notes |
|------------|-------|--------------|-------|
| PIN | White | Diamond | Selection bounds; Pin Stick. |
| SET | Obsidian gray | Obsidian | Pin B / bounds edit; Selection Wand. |
| INCLUDE | Yellow | Topaz | Include Stick. |
| EXCLUDE | Amber | Amber | Exclude Stick. |
| COPY | Sapphire | Sapphire | Copy Stick; projection border when cut is off. |
| PASTE | Emerald | Emerald | Paste Stick. |
| Selection frame | Silver / white | Capture | Idle frame. SET hover lights a corner's two edges. Pins A and B are the white and gray corners. |
| CUT | Ruby | Ruby | Source-area chrome and the CUT toggle. The projection target stays the COPY color. Not a tier‑1 stick. |
| RESET | Amethyst | Amethyst | Internal manipulator; Execution Wand tip. |

## Current items by tier (`Content/Items/`)

- **Tier 1:** `PinStick`, `IncludeStick`, `ExcludeStick`, `CopyStick`, `PasteStick`
- **Tier 2:** `SelectionWand`, `InclusionWand`, `ProjectionWand`, `ExecutionWand`, `BlueprintCore` (crafting ingredient)
- **Tier 3:** `ArchitectsStencil`, `DebugStick`
- **Tier 4:** `ArchitectsHand` (accessory; temporary Architect Mode access while equipped)
- **Tier 5:** `ArchitectsBlueprint` (carried item; Architect Mode while in inventory or an open Void Bag)

### PIN STICK — PIN

- Left click: Place Pin B and start a new Selection.
- Left hold: Drag Pin A to define bounds.
- Left release: Finalize pins.
- Right click: RESET the Selection (also cancels an in-progress PIN drag).
- Does not SET an existing Selection; click always starts a new PIN flow.

### INCLUDE STICK — INCLUDE

- Left click / hold / release: Drag a rectangle; release includes tiles in the mask.
- Right click: Cancel the rectangle preview.

### EXCLUDE STICK — EXCLUDE

- Left click / hold / release: Drag a rectangle; release excludes tiles from the mask.
- Right click: Cancel the rectangle preview.

### COPY STICK — COPY

- Left click / hold / release: Place or drag the Projection.
- Right click: Remove the Projection under the cursor.

### PASTE STICK — PASTE

- Left click: Start pasting on the projection under the cursor.
- Right click / hold left + right: Stop an active paste on that projection.

### SELECTION WAND — PIN / SET / RESET

- Left click: Execute the action selected in the action wheel.
- Right click: Open the action wheel.
- Action wheel: PIN, SET, RESET.

### INCLUSION WAND — INCLUDE / EXCLUDE

- Left click: Execute the action selected in the action wheel (rectangle gesture).
- Right click: Open the action wheel (or cancel an active rectangle preview).
- Action wheel: INCLUDE, EXCLUDE.

### PROJECTION WAND — COPY / PASTE / RESET

- Left click: Execute the action selected in the action wheel.
- Right click: Open the action wheel.
- Action wheel: COPY, PASTE, RESET.
- CUT is not on this wheel.

### EXECUTION WAND — PASTE / RESET

- Left click: Execute the action selected in the action wheel.
- Right click: Open the action wheel.
- Action wheel: PASTE, RESET.

### ARCHITECT'S STENCIL — PIN / SET / INCLUDE / EXCLUDE / COPY / PASTE / RESET

- Left click: Execute the action selected in the action wheel.
- Right click: Open the action wheel.
- Action wheel: PIN, SET, INC, EXC, COPY, PASTE, RESET.

### DEBUG STICK — debug helpers (not a player progression tool)

- Right click: Action wheel — STP (stepped paste), CHM (test chamber origin). Debug builds also get TST (Test Cases).

### ARCHITECT'S HAND / ARCHITECT'S BLUEPRINT

- **Hand:** Accessory. While equipped, the player can open Architect Mode and gains the Hand of Creation's reach, tile and wall placement speed, auto-paint, mining speed, item pickup range, and step stool. Reach, item pickup, and the step stool toggle in Architect Settings. Auto-paint uses the vanilla paint button. Crafted at a Hellforge from the Stencil, Hand of Creation, wood, and Aetherium Blocks. Shimmer transforms it into Architect's Blueprint.
- **Blueprint:** Obtained by shimmering Architect's Hand. While it is in inventory or an open Void Bag, the player can open Architect Mode and gains those same effects.

## Architect Mode

Camera Mode–style session owned by `ArchitectSystem` (`src/Core/Client/Architect/`): equip-page tab, a session that hides the HUD without closing it, dedicated ActionBar, fullscreen-map interaction, TmodGUI hosting, overlays, toolbox, and action wheel. Held sticks/wands do not fire while the session is open.

**Entry:** Equip-page tab (inventory open) or the Toggle Architect Mode key (default F5) when `ArchitectModePlayer.CanAccessArchitectGui` is true (Hand equipped or Architect's Blueprint carried). The session stops the interface walk, so the inventory, fancy UI, and modded UI stay open in state and are only hidden. F5 closes Camera Mode and opens Architect Mode; the camera key closes Architect Mode so Camera Mode can open on that draw. Esc or the inventory key leaves the session and does not collapse the inventory. The same keybind also exits. The tab hides itself while the session is open.

**ActionBar** (`src/UI/ActionBar.cs`): COPY, PASTE, RESET, PIN/SET toggle, Include/Exclude toggle, fullscreen map, Settings (`TmodArchitectSettingsWidget`), exit. Opening the session selects COPY. Number keys, the scroll wheel, and hotbar-cycle keys go to the ActionBar. The map button uses Camera Mode's slot, icons, and tooltips. World tool clicks select `ToolAction` and feed mouse edges through `ToolActionManager.Handle` (same path as held sticks/wands).

**Map:** The ActionBar map button toggles the fullscreen map the same way Camera Mode does, and the vanilla map key still works. Tool use on that map runs only while Architect Mode is active. Left-drag pans unless a selection, inclusion, or projection gesture is in progress, or the pointer is on the ActionBar or a TmodGUI window. Map overlays draw during the session only. Held items do not edit on the map.

**World toolbox** (`ProjectionToolboxControl`, hosted by `ArchitectSystem`): payload browser + print manifest + CUT toggle + Settings on the frontmost defined selection or projection via `BlueprintCommands`. Drawn with `RegWorldMap` so it appears in the world and on the fullscreen map while Architect Mode is open.

**Settings** (`TmodArchitectSettingsWidget`): TmodGUI window opened from the ActionBar or the world toolbox (`BlueprintCommands.OpenArchitectSettings`). Hosts Hand of Creation effect toggles first; paste preferences move here later.

## Temporary implementation (current build)

- **CUT** player toggle is the world toolbox (`BlueprintCommands`). `EnableCutPasteProcess` remains a host paste-policy debug override.

## Notes / future optimizations

- Blueprint and Projection share behavior (tile mask, bounds, gestures, overlay). Consider shared helpers to reduce duplication and cost (e.g. fewer per-tile rebuilds).
- ActionWheel: consider caching slot centers, avoiding redundant RebuildVisibleEntries, pooling entries, optional skip Draw when idle.
- Execution policy belongs in `src/Core/Client/ToolActionManager.cs` rather than scattered in items.
- RESET could be simplified to a boolean.
- BlueprintSystem and ProjectionSystem: cleaner class hierarchy over time.
