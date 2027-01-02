# The Architect's Blueprint — 0.3.1

Engineering tracker for 0.3.1. Shipped and planned features: [ROADMAP.md](ROADMAP.md). Player-facing summary: [README](../README.md).

GUI defects and chrome work: [ISSUES.md](ISSUES.md).

## Quick notes:

## Open

- [ ] Client preferences and server limits — Clarify the relationship between client preferences and server limits.
    - Client preferences are settings that can be freely manipulated by the client. They will be sent to the server alongside a paste request and verified by the server's preferences.
    - The server will verify using its own per-client limits and server-wide limits. If verification fails, send the client the appropriate error message.
    - Policy refers to options the client can control to some extent. Limits are strictly enforced by the server. Keep three separate categories:
        - Client Preferences: Settings that can be freely manipulated by the client, and verified later by the server.
        - Paste Policy: Server-side settings that act as server preferences/defaults for verification. Each should be able to be selectively configured to override the client preference.
        - Global Limits: Server-side hard limits that act as the bulk of verification.
    - Change the config order to: Client Preferences, Paste Policy, Global Limits, Tile Mapping, Diagnostic.
- [ ] Client-side admin override — A client-side admin override that forces the server to accept the client's preferences and limits.

## Done (archive)

- Paste Reach — one host Global Limit, default 5000, range 0–99999. 0 means no limit. Clients cannot change it.
- Blueprint possession — Architect's Blueprint grants Architect Mode and Hand of Creation effects while it is in inventory or an open Void Bag, using `UpdateInventory`. The panic-clear config is gone.
- Architect Mode toolbar input — opening the session selects COPY. Number keys, scroll wheel, and hotbar-cycle keys go to the toolbar.
- Planning lookup — payload tiles are materialized once in `PasteTile`, and clear Identify skips place-time item checks
- Stuck clear — a failed clear leaves the queue on the first failure and the owner gets one chat line
- Empty payload — vacant cells stay in the transparent clear footprint, so an empty payload clears the target (`paste_P11`)
- Entity layer — enabled by default; Clear `EntityItems` extracts chest/TE items, Place `EntityItems` fills them through paste arrows
- Action colors — PIN white, SET obsidian, COPY sapphire, INCLUDE topaz, EXCLUDE amber, PASTE emerald, CUT ruby, RESET amethyst (`Palette`); Copy Stick Sapphire; Selection Wand Obsidian + Wand of Frosting; Projection Wand Ruby + Staff of Regrowth; Inclusion Wand Storm Spear; Execution Wand Amethyst tip (Hell handle open)
- Architect Settings TmodGUI — toolbar + payload toolbox open `TmodArchitectSettingsWidget`; Hand reach/pickup/stool toggles live there (hidden from the inventory builder row); paste prefs still planned
- PIN/SET Capture-parity chrome — outside silver/white/gold frame, visible corner grips, outlined pins 16/20px with matching hit size; COPY projection border sky blue (`Palette.ProjectionCopyColor`)
- Payload browser selection highlight — previewed entry glows in the grid; world projection gets the cyan IO border. Selected-vs-applied overhaul deferred ([ISSUES.md](ISSUES.md)).
- CUT toggle — toolbox-only (`BlueprintCommands.ToggleCut`); Debug Stick CUT removed; chat warns on no projection / no payload
- Architect Mode session tests — open/close, toolbar hotkeys, map PIN/cursor (`architect_P11`–`architect_O22`); inventory give preflight + restore; compact layer-sample for `paste_P04`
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
