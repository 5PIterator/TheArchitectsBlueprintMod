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

## In progress

### 0.3.0

- Architect's Hand, while equipped, and Architect's Blueprint, permanently, grant the Hand of Creation effects. Reach and item pickup have inventory toggles.
- Map controls in Architect Mode: cursor, pan, and tool use on the fullscreen map
- CUT toggle tells the player when the projection has no payload
- Clearer PIN/SET selection handles
- Which payload is selected in the browser
- Plan a payload-toolbar window for client paste preferences (do not build it yet)
- Resolved large scale paste lag.
- Resolved large scale manifest.
- Every task requires mana to perform. Balanced around the tiers.

## Later

- **Projection** — rotate and mirror
- **Paint mode** — paint on top of a projection
- **Payloads** — remote or shared import; browser filters for session, local, and remote; denser tile encoding
- **Paste quality** — entity item arrows for chests and signs; an empty payload clears the target; skip a stuck clear and say so in chat; inventory removed mid-paste
- **UX** — an export target picker; export still always uses the topmost projection with a payload
- **Scale and compatibility** — paste planning lag; very large structures; per-tile mod tracking on export
- **Progression** — item art for every tier
- **Multiplayer** — playtest sign-off on a dedicated server, host-and-play, and a remote client
