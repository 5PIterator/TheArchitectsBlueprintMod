# The Architect's Blueprint — Pre-Release (0.2.0)

Engineering tracker for the pre-release. Shipped and planned features: [ROADMAP.md](ROADMAP.md). Player-facing summary: [README](../README.md).

Open defects, in priority order: [ISSUES.md](ISSUES.md).

## Open

### Architect Mode

- [ ] Dedicated Architect paste-preferences window is only a sketch.
    - Architect Mode Settings already opens `ClientPasteConfig`.
    - A later window could surface retry, clear style, and arrow speeds without the full config UI.
    - Plan only. Do not build the window yet.
- [ ] The step stool has no inventory toggle.
    - While the Hand is equipped or the Blueprint has been used, hold Up to grow one tile higher.
    - Reach and item pickup can be switched off. The stool cannot.
    - Add a builder toggle later, next to those two. Do not build it yet.

## Done (archive)

- PIN/SET Capture-parity chrome — outside silver/white/gold frame, visible corner grips, outlined pins 16/20px with matching hit size; COPY projection border sky blue (`Palette.ProjectionCopyColor`)
- Payload browser selection highlight — previewed entry glows in the grid; world projection gets the cyan IO border. Selected-vs-applied overhaul deferred ([ISSUES.md](ISSUES.md)).
- CUT toggle — toolbox-only (`BlueprintCommands.ToggleCut`); Debug Stick CUT removed; chat warns on no projection / no payload
- Architect Mode session tests — open/close, toolbar hotkeys, map PIN/cursor (`architect_P11`–`architect_O22`); inventory give preflight + restore; compact layer-sample for `paste_P04`
- Fullscreen map controls — Camera Mode's map button, drag gate, map-frame cursor, and session-only map overlays.
- Hand of Creation effects — the Hand grants them while equipped; the Blueprint makes them permanent. Reach and item pickup have inventory toggles. Auto-paint uses the vanilla paint button.
- Architect Mode entry tab — fourth inventory page slot, one stride left of Capture (`ArchitectModeHud.GetEntryTabRect`). Overlay-minimap shift, short-screen accessory squeeze, and the 0.9 draw scale. A held item does not hover or open the tab.
- Map overlays + map cursor input — [ArchitectOverlayMapLayer.cs](src/UI/ArchitectOverlayMapLayer.cs), [ArchitectSystem.cs](src/Core/Client/Architect/ArchitectSystem.cs)
- Projection sprite preview overlay — `PayloadPreview`, `ProjectionSystem`
- Blueprint data model — `Blueprint` / `Selection` / `Projection`, `BlueprintSystem`
- Local import/export browser — `PayloadBrowser`, `TmodPayloadBrowserWidget`
- Payload browser click-through, search hint text, and panel layout — accepted as ordinary Terraria UI limits. Do not patch them.
- Export metadata — project name, author, player name, mods, versions, thumbnail
- Host-authoritative multiplayer paste — separate operations per player, per-player and server caps, owner-only ACK and overlay — `PasteNetworking`, `PastingSystem`
- Automated MP paste cases — `paste-mp_P01`, `P02`, `N03`, `B04` (playtest still open in [ISSUES.md](ISSUES.md))
- Discovery + interaction mapping + phased paste stack
- Mod rename to The Architect's Blueprint
- Tier 1–3 tools + Stencil; Tier 4 Hand (accessory); Tier 5 Blueprint unlocks and opens Architect Mode
- In-game Test Case suite + Test Plans — [TESTING.md](docs/TESTING.md), [test-plans/](docs/test-plans/)
- Plants / tile-anchored objects — `FrameLayer` and `PlantLayer` classify mushrooms, candles, and pebbles. Confirm with `layer_R01`.
- Mod resistance — session `modsLoaded`, skip/Unloaded placeholders, and `ComputeMissingMods` (`payload_N08`). Per-tile export tracking is still open (`payload_R09`, [ISSUES.md](ISSUES.md)).
