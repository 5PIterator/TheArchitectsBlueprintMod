# The Architect's Blueprint — Pre-Release (0.2.0)

Engineering tracker for the pre-release. Shipped and planned features: [ROADMAP.md](ROADMAP.md). Player-facing summary: [README](../README.md).

Open defects, in priority order: [ISSUES.md](ISSUES.md). Architect Mode is first.

## Done (archive)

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
