# Known issues

Architect Mode is first. Feature work is in [TODO.md](TODO.md). Planned work stays in [ROADMAP.md](ROADMAP.md).

## Architect Mode

- [ ] The Architect Mode page icon does not look right.
    - The slot and the click work.
    - The icon sits poorly next to the vanilla page icons.
- [x] The world toolbox is fixed to the projection's top-left corner.
    - On a large structure the controls sit far from the player, often high in the air with no footing.
    - Reaching them means traveling to that corner instead of using the toolbox near the player.
- [x] Loading a payload into a projection flashes the whole screen black.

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

- [ ] Architect Settings still needs paste preferences.
    - The TmodGUI settings window already hosts Hand reach, item-pickup, and step-stool toggles.
    - Later: surface retry, clear style, and arrow speeds here (leave `ClientPasteConfig` until then).
    - Plan only. Do not add those controls yet.

## Multiplayer

- [ ] Paste playtest is not signed off.
    - Cases `paste-mp_P01` through `paste-mp_O05` are written.
    - Dedicated server, host-and-play, and a remote client are not signed off.
    - Topologies A, B, and C are in `docs/TESTING.md`.

## Browser

- [ ] Payload browser selected-vs-applied UX needs an overhaul.
    - Clicking an entry already highlights it and live-previews onto the projection; Revert restores the snapshot.
    - Apply commits the preview and clears the grid glow, so “selected” and “on the projection” diverge.
    - Later: make selected, previewed, and applied states distinct in the UI. Do not redesign now.

## Tests

- [ ] The test chamber system sets chambers up incorrectly.
    - `TestChamberSystem` packs or places chamber stacks wrong, so world geometry and reach do not match what the case expects.
    - Seen on `/tab.test all` (2026-12-17): `paste_N04` (`Manifest still missing after give: item 3 x1`) and `paste_P04` (`Paste placement errors: 4 missing items`).
    - Treat those two reds as chamber-setup failures until packing/placement is fixed; re-run them after the fix.
- [ ] Payload browser cases are dormant.
    - `browser_P01` through `browser_O04` stay behind `#if false`.
    - `PayloadBrowser.Open` scans the whole payload directory and stalls `/tab.test`.
    - Plan: `docs/test-plans/browser.md`. Re-enable when that scan is bounded.
- [ ] The pre-release suite is not the release gate yet.
    - `/tab.test all` has not been run as a release-adjacent check.
    - Plans are in `docs/test-plans/`.
