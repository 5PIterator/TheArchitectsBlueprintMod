# The Architect's Blueprint — Roadmap

Pre-release until 1.0. This page is the feature summary for players and contributors. Engineering checkboxes live in [TODO.md](TODO.md).

## Shipped

### 0.1.x — Selection and paste

- Select a rectangle, include or exclude tiles, copy a projection, and paste it
- Tier-1 sticks and tier-2 wands cover PIN, SET, INCLUDE, EXCLUDE, COPY, PASTE, and RESET. The Architect's Stencil is a 0.2.0 tool.

### 0.2.0 — Local payloads, map, multiplayer, Stencil

- Local `.tab` / `.tab.json` import and export, and the in-game payload browser
- Fullscreen map tool use
- Multiplayer: the host or dedicated server runs pastes; other players send a payload
- Architect's Stencil
- Phased paste that consumes inventory and nearby chests; optional cut clears the source first
- Interaction maps and discovery

Architect's Hand, Architect's Blueprint, and Architect Mode are in the build. The Hand crafts at a Hellforge and shimmers into the Blueprint.

- Architect Mode / Map mode session tests (`architect_P11`–`architect_O22`); paste inventory give preflight + restore

### 0.2.1 — Overlay

- Removed the on-screen cursor tile-coordinate overlay

### Through 5 Dec 2026 — Copy, preview, manifests

- Capture is named Copy in the tools, chat, and localization
- Projection preview can cache a blit, or draw only nearby tiles, so large projections stay responsive
- Large paste manifests print in pages in chat
- Paste arrows keep the placed item type in sync
- Client paste safeguards for copy and paste

### 0.3.0 — Architect Mode

- Architect's Hand, while equipped, and Architect's Blueprint, permanently, grant the Hand of Creation effects. Reach, item pickup, and the step stool toggle in Architect Settings.
- Map controls in Architect Mode: cursor, pan, and tool use on the fullscreen map
- World toolbox follows the nearest blueprint edge rail (and the player inside large footprints)
- Plan a payload-toolbar window for client paste preferences (do not build it yet)

## In progress

### 0.3.1 — Browser UX, mana, paste quality

- Architect's Blueprint grants Architect Mode while carried in inventory or an open Void Bag. Architect Mode opens on COPY, and scroll plus hotbar-cycle input go to the toolbar.
- Paste Reach is one host Global Limit: default 5000 tiles, 0–99999, and 0 means no limit. Clients cannot change it.
- Action color palette: COPY is sapphire; SET is obsidian; RESET is amethyst.
- Unified browser ABCFKNQXAD: Active, Local, reserved Remote, and Manifest tabs, with the selected projection always visible
- Improve the remaining browser UX: selected/previewed/applied overhaul; an export target picker; export still always uses the selected projection
- Move the client preferences to Architect Settings
- Architect Mode page icon polish
- Paste Clear and Place spend mana per tile, with separate host settings. Cut uses the Clear rate.
- Paste planning no longer rebuilds a payload tile per Identify layer; `paste_F05` still times the remaining cost
- Stuck clears skip after the first failure and say so in chat; an empty payload clears the target
- Entity layer is on by default, with Clear/Place settings that fly chest and tile-entity items
- Manifest centric gui

## Later

- **Projection** — rotate and mirror
- **Paint mode** — paint on top of a projection
- **Payloads** — remote or shared import; browser filters for session, local, and remote; denser tile encoding
- **Paste quality** — inventory removed mid-paste
- **Scale and compatibility** — playtest of structures around 548×339; per-tile mod tracking on export
- **Progression** — item art for every tier
- **Multiplayer** — playtest sign-off on a dedicated server, host-and-play, and a remote client
