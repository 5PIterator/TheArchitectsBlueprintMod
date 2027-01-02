# Known issues

Open GUI defects and chrome work, in priority order. Non-GUI tasks and paste defects live in [TODO.md](TODO.md). Planned work stays in [ROADMAP.md](ROADMAP.md).

## Quick notes:
    - Add strategy to CUT. whether to drop, void, reuse, plus defer to clear strategy.
    - Change settings descriptions to be more uniform.

- [ ] Clear pickaxe power — Clear currently instantly destroys any selected tile. Clear should instead use pickaxe power. The specific mechanics are to be determined.
- [ ] Falling support — Falling blocks are too reliant on support that could come in a later layer. Add a behavior that stops placement without support, using similar behavior in Frame.
- [ ] Execution Wand hell base — a pre-hardmode Underworld handle, not gated behind a boss. The other handles are locked: Wand of Frosting (Selection), Staff of Regrowth (Projection), Storm Spear (Inclusion)
- [ ] Very large payloads — `payload_B21` covers clone and export of the 536×303 fixture. Move of a live projection at that size is still untested in a world
- [ ] Multiplayer paste playtest — `paste-mp_P01` through `paste-mp_O05` are written. Dedicated server, host-and-play, and a remote client are not signed off

## Toolbox
- [ ] The toolbox slot should evade the immediate player location so to not obscure the player.
- [ ] Add indicator for whether the player is close enough to accept their items.
- [ ] Add a toolbox button to quickly copy the selected projection.
- [ ] Make a new behavior for the blueprint borders called rails. They should serve as a vizualisation for anything utilizing them. For example, the toolbox should be connected to the rails via a line. and should additionally visualize connected inventories via the same lines.

## Architect Mode
- [ ] The Architect Mode page icon does not look right.
    - The slot and the click work.
    - The icon sits poorly next to the vanilla page icons.

## Browser
- [ ] Browser Buttons are missing proper chrome. Make custom sprites for the buttons.
- [ ] Thumbnail border chrome is stretched into the thumbnail area. Make a custom sprite for the thumbnail border chrome.
- [ ] Remove the toolbox slots for individual browser tabs and leave only one.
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
- [x] Thumbnail should fill out available space.
- [x] Browser should work with the Blueprint's selection system, so that the selected projection can be natively changed. Even if a the selected blueprint is a selection, the browser should simply turn it into a projection when a user action needs it. For example, User creates a selection, and opens the browser; the browser turns it into a projection. When a user creates a new selection, the projection frame is cleared, and the browser is idle. Then when the user selects an item within the browser, the browser re-checks what is the currently selected blueprint and proceeds with the action.
- [x] Cyan outline for the Projection should signalize that there is an unapplied payload, both in the Projection Frame and in the Projection. Otherwise it should not have an outline.
- [x] There is some strange interaction when the projection is selected, a payload is selected and then discarded. The projection moves to its original position. I would rather to keep things simple and have the browser only interact with the payload instead of the projection configuration.
- [x] The Payload icons of the Payload Frame are incorrectly scaled within the browser items.
- [x] The Payload thumbnail of the Projection Frame should have a frame around it.
- [x] The Projection Frame should have the same chrome as the Bestiary.
    - Thumbnail within the body.
    - Even padding for elements between the edge and the scrollbar.
    - Separators between sections.
- [x] Remove the corner button. The browser will close via the button that opens it, and ESC.
- [x] The Focused state, should signalize that this blueprint has the internal focus (e.g. toolbox controls are visible on it). It should not be something that the browser itself manage.
- [x] Hide and disable filters and deffer the functionality to a later stage.

## Later
- [ ] Architect Settings still needs paste preferences.
    - The TmodGUI settings window already hosts Hand reach, item-pickup, and step-stool toggles.
    - Later: surface retry, clear style, and arrow speeds here (leave `ClientPasteConfig` until then).
    - Plan only. Do not add those controls yet.

## Done

### Architect Mode
- [x] The world toolbox is fixed to the projection's top-left corner.
    - On a large structure the controls sit far from the player, often high in the air with no footing.
    - Reaching them means traveling to that corner instead of using the toolbox near the player.
- [x] Loading a payload into a projection flashes the whole screen black.
