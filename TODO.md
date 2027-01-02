# The Architect's Blueprint — 0.3.1

Engineering tracker for 0.3.1. Shipped and planned features: [ROADMAP.md](ROADMAP.md). Player-facing summary: [README](../README.md).

GUI defects and chrome work: [ISSUES.md](ISSUES.md). Unscheduled features: [FEATURES.md](FEATURES.md). New feature ideas go there.

## Quick notes:

## Open

### Toolbox
- [ ] The toolbox slot should evade the immediate player location so to not obscure the player.

### Architect Mode
- [ ] The Architect Mode ActionBar needs an initial focus before it registers other actions.

### Browser
- [ ] Browser Buttons are missing proper chrome. Make custom sprites for the buttons.
- [ ] Thumbnail border chrome is stretched into the thumbnail area. Make a custom sprite for the thumbnail border chrome.
- [ ] Payload browser selected-vs-applied UX needs an overhaul.
    - Clicking an entry already highlights it and live-previews onto the projection; Revert restores the snapshot.
    - Apply commits the preview and clears the grid glow, so “selected” and “on the projection” diverge.
    - Later: make selected, previewed, and applied states distinct in the UI. Do not redesign now.
- [ ] Payload frame scrollbar is cut off at the top and bottom.
- [ ] Status bar is pushed out of bounds.
- [ ] Edit project name field should remove the search button, and leave the hint text blank.
- [ ] Compact toggle should be moved on the right of the export button and take 1/3 of the button space: Clear | Apply | Export | (.json/.tab)
- [ ] Remove the tab label on the top.
- [ ] Put the tab buttons to the outside of the window.

## Done (archive)

- Toolbox browser icon — the slot draws one book from `Content/Icons/Toolbox/Browser.png`.
- Toolbox hitbox — the panel draws and hit-tests in UI space, so the slot grows with UI scale.
- Toolbox browser slot — the four tab buttons are one browser toggle. Click opens the browser, click again closes it. The slot draws `Content/Icons/Toolbox/Browser.png`.
- Preferences, Policy, and Limits — paste configs are split into client Preferences, host Policy, and host Limits. Each phase has Operation, Strategy, and Required, and each of those categories has Allow Preferences. Policy caps overridden preferences with a warning. Limits reject the paste with an error.
- Paste Reach — one host Global Limit, default 5000, range 0–99999. 0 means no limit. Clients cannot change it.
- Blueprint possession — Architect's Blueprint grants Architect Mode and Hand of Creation effects while it is in inventory or an open Void Bag, using `UpdateInventory`. The panic-clear config is gone.
- Architect Mode ActionBar input — opening the session selects COPY. Number keys, scroll wheel, and hotbar-cycle keys go to the ActionBar.
- Planning lookup — payload tiles are materialized once in `PasteTile`, and clear Identify skips place-time item checks
- Stuck clear — a failed clear leaves the queue on the first failure and the owner gets one chat line
- Empty payload — vacant cells stay in the transparent clear footprint, so an empty payload clears the target (`paste_P11`)
- Entity layer — enabled by default; Clear `EntityItems` extracts chest/TE items, Place `EntityItems` fills them through paste arrows
- Action colors — PIN white, SET obsidian, COPY sapphire, INCLUDE topaz, EXCLUDE amber, PASTE emerald, CUT ruby, RESET amethyst (`Palette`); Copy Stick Sapphire; Selection Wand Obsidian + Wand of Frosting; Projection Wand Ruby + Staff of Regrowth; Inclusion Wand Storm Spear; Execution Wand Amethyst tip (Hell handle open)
- Architect Settings TmodGUI — ActionBar + payload toolbox open `TmodArchitectSettingsWidget`; Hand reach/pickup/stool toggles live there (hidden from the inventory builder row); paste prefs still planned
- PIN/SET Capture-parity chrome — outside silver/white/gold frame, visible corner grips, outlined pins 16/20px with matching hit size; COPY projection border sky blue (`Palette.ProjectionCopyColor`)
- Payload browser selection highlight — previewed entry glows in the grid; world projection gets the cyan IO border. Selected-vs-applied overhaul deferred ([TODO.md](TODO.md)).
- CUT toggle — toolbox-only (`BlueprintCommands.ToggleCut`); Debug Stick CUT removed; chat warns on no projection / no payload
- Architect Mode session tests — open/close, ActionBar hotkeys, map PIN/cursor (`architect_P11`–`architect_O22`); inventory give preflight + restore; compact layer-sample for `paste_P04`
- Fullscreen map controls — Camera Mode's map button, drag gate, map-frame cursor, and session-only map overlays.
- Hand of Creation effects — the Hand grants them while equipped; the Blueprint grants them while carried. Reach and item pickup toggle in Architect Settings. Auto-paint uses the vanilla paint button.
- Architect Mode entry tab — fourth inventory page slot, one stride left of Capture (`ArchitectModeHud.GetEntryTabRect`). Overlay-minimap shift, short-screen accessory squeeze, and the 0.9 draw scale. A held item does not hover or open the tab.
- Map overlays + map cursor input — [ArchitectOverlayMapLayer.cs](src/UI/ArchitectOverlayMapLayer.cs), [ArchitectSystem.cs](src/Core/Client/Architect/ArchitectSystem.cs)
- Projection sprite preview overlay — `PayloadPreview`, `ProjectionSystem`
- Blueprint data model — `Blueprint` / `Selection` / `Projection`, `BlueprintSystem`
- Local import/export browser — `PayloadBrowser`, `TmodPayloadBrowserWidget`
- Payload browser click-through, search hint text, and panel layout — accepted as ordinary Terraria UI limits. Do not patch them.
- Export metadata — project name, author, player name, mods, versions, thumbnail
- Host-authoritative multiplayer paste — separate operations per player, per-player and server caps, owner-only ACK and overlay — `PasteNetworking`, `PastingSystem`
- Automated MP paste cases — `paste-mp_P01`, `P02`, `N03`, `B04` (playtest still open above)
- Discovery + interaction mapping + phased paste stack
- Mod rename to The Architect's Blueprint
- Tier 1–3 tools + Stencil; Tier 4 Hand (accessory); Tier 5 Blueprint unlocks and opens Architect Mode
- In-game Test Case suite + Test Plans — [TESTING.md](docs/TESTING.md), [test-plans/](docs/test-plans/)
- Plants / tile-anchored objects — `FrameLayer` and `PlantLayer` classify mushrooms, candles, and pebbles. Confirm with `layer_R01`.
- Mod resistance — session `modsLoaded`, skip/Unloaded placeholders, and `ComputeMissingMods` (`payload_N08`). Per-tile export tracking is still open (`payload_R09`).
- Paste mana — Clear and Place spend mana per successful tile (Cut uses the Clear rate). Defaults are 1; host settings can change each rate. A paste pauses and waits for regen when the owner cannot pay the next tile.
- Unified browser ABCFKNQXAD — Active, Local, reserved Remote, and Manifest tabs; selected projection strip; Clear/Apply/Export; Manifest paging
- Export uses the selected projection that has a payload, matching import's selected-projection choice
