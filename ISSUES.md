# Known issues

Architect Mode is first. Planned work stays in [ROADMAP.md](ROADMAP.md).

## Architect Mode

- [x] Hand of Creation is consumed and not replaced.
    - The Hand grants the seven effects while equipped. The Blueprint makes them permanent.
    - Reach and item pickup have inventory toggles. Auto-paint uses the vanilla paint button.
- [x] The Architect Mode button is in the wrong place.
    - The entry tab is the fourth inventory page slot, one stride left of Capture (`ArchitectModeHud.GetEntryTabRect`).
    - It follows `DrawPageIcons`: overlay-minimap shift, short-screen accessory squeeze, and the 0.9 draw scale.
    - A held item does not hover or open the tab.
- [ ] The Architect Mode page icon does not look right.
    - The slot and the click work.
    - The icon sits poorly next to the vanilla page icons.
- [ ] Fullscreen map controls are unfinished.
    - `ArchitectSystem.TryGetCursorTile` returns a map tile only while Architect Mode is active.
    - The map pan locks while a selection, inclusion, or projection gesture is dragging.
    - Overlays still draw when the mode is off. Held tools cannot edit on the map.
    - The toolbar has no map button. The vanilla map key opens the map.
    - Investigate the cursor, the pan lock, and tool use, then fix what is wrong.
- [ ] Architect Mode and Map mode have no session tests.
    - `architect_P01` through `architect_O05` cover access and the map cursor while the mode is off.
    - There is no case for an open session, the toolbar, or editing on the map.
    - Devise that arrangement. Plan: `docs/test-plans/architect.md`.
- [ ] CUT toggle is silent when it cannot run.
    - The toolbar, world toolbox, and Debug Stick call `ToggleCut`.
    - It returns false when the projection has no payload.
    - Nothing is said in chat.
    - Tell the player why the toggle did nothing.
- [ ] PIN/SET handles are easy to miss.
    - Handles are 12px, 16px on hover (`OverlaySystem.PointHandleSizePx`).
    - Strengthen the idle and hover states.
- [ ] The browser does not show which payload is selected.
    - Mark the payload that is current in the open browser.
- [ ] Payload-toolbar preferences are only a sketch.
    - The toolbar is search, manifest, PIN, SET, include, copy, paste, cut, and exit.
    - A later window would list client paste preferences: retry, clear style, and arrow speeds (`ClientPasteConfig`).
    - Plan only. Do not build the window yet.
- [ ] The step stool has no inventory toggle.
    - While the Hand is equipped or the Blueprint has been used, hold Up to grow one tile higher.
    - Reach and item pickup can be switched off. The stool cannot.
    - Add a builder toggle later, next to those two. Do not build it yet.

## Paste

- [ ] Planning stalls on a moderate payload.
    - The spike is in Identify or `BuildLookup`.
    - It shows up before the payload is huge.
    - `paste_F05` times the spike with a 2 second tripwire and does not locate the cause.
    - Find which stage allocates the spike, then cut that cost.
- [ ] A stuck clear can hang.
    - A clear that cannot take items from an inventory never gives up.
    - There is no chat message.
    - Skip after the first failure and say so in chat.
- [ ] An empty payload does not clear the target.
    - Place planning skips empty cells.
    - Tiles already in that area stay.
    - An empty payload should clear the area.
- [ ] Chest, sign, and tile-entity contents have no paste arrows.
    - Wipe and `LoadData` replace the contents in place.
    - Clear/Store should fly items out. Place/RequireItems should fly items in (`TODO(entity-arrows)` in `EntityLayer.cs`).
    - Add a Clear-stage setting and a Place-stage setting for filling and clearing entity items.
    - The entity layer defaults off, so a cut can leave source chests, signs, and tile entities after the host tiles are cleared.
- [ ] Export lists every loaded mod.
    - `CreateExportMetadata` writes the whole session mod list.
    - A vanilla stone export should omit unused session mods.
    - `payload_R09` stays red until export tracks mods per tile.
- [ ] Export has no target picker.
    - Export always uses the topmost projection that has a payload.
    - Import can choose an entry. Export needs that same choice.
- [ ] Very large payloads are untested.
    - Move, scale, and export have not been checked around 548×339.

## Multiplayer

- [ ] Paste playtest is not signed off.
    - Cases `paste-mp_P01` through `paste-mp_B04` are written.
    - Dedicated server, host-and-play, and a remote client are not signed off.
    - Topologies A, B, and C are in `docs/TESTING.md`.

## Tests

- [ ] Payload browser cases are disabled.
    - `browser_P01` through `browser_O04` are off.
    - `PayloadBrowser.Open` scans the whole payload directory and stalls `/tab.test`.
    - Re-enable `src/tests/client/browser/test_browser.cs` when that scan is bounded.
- [ ] The pre-release suite is not the release gate yet.
    - `/tab.test all` has not been run as a release-adjacent check.
    - `paste_P04` has not been smoke-checked with Journey materials.
    - Plans are in `docs/test-plans/`.
