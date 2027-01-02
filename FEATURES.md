# Features

Unscheduled behavior. Current 0.3.1 work stays in [TODO.md](TODO.md) and [ISSUES.md](ISSUES.md). The release sequence lives in [ROADMAP.md](ROADMAP.md).

## Paste rules

- [ ] Clear pickaxe power — Clear currently instantly destroys any selected tile. Clear should instead use pickaxe power. The specific mechanics are to be determined.
- [ ] Phase Strategy and Required still need the behaviors the empty groups were reserved for.
    - **Plan Required** has no settings. Add requirements for a successful plan, such as failure behavior when planning cannot finish.
    - **Clear Strategy** has item drop and entity items. Add a client preference for entity items. Item drop already has one.
    - **Clear Required** has mana per tile only. Add failure behavior for a clear that cannot finish, and a client preference for the mana rate.
    - **Cut Strategy** only forces a source clear. Add how cut items are handled: drop, void, reuse, or defer to the Clear item-drop strategy. Add a client preference for that choice.
    - **Cut Required** has no settings. Cut spends the Clear mana rate. Add Cut's own requirement and failure behavior, plus a client preference.
    - **Place Strategy** has placement style and entity items, both host-only. Add client preferences for both.
    - **Place Required** has require items, retries, and mana. Retries already have client preferences. Add client preferences for require items and mana.
    - **Sweep Strategy** has no settings. Add how a sweep blit treats the footprint when it replaces Clear, Cut, and Place.
    - **Sweep Required** has no settings. Add the requirements and failure behavior for a successful sweep.

## Rails and toolbox

- [ ] Rail-based system — A rail system that works alongside the Blueprint system. It handles the border of a blueprint and allows a number of behaviors:
    - GUI Hook: UI like the toolbox can hook onto it and ride along the rail.
    - Connect: Placing two blueprints next to each other with overlapping rails will connect them, allowing for more complex behaviors.
    - Glue: When connected, moving one blueprint will give the motion a deadzone that spans a whole tile, instead of a half tile.
    - Toolbox will have more options for merging, splitting, and locking.
    - Include and exclude actions will have a function to separate/extract a new payload from the included tiles, via the toolbox.
- [ ] Make a new behavior for the blueprint borders called rails. They should serve as a vizualisation for anything utilizing them. For example, the toolbox should be connected to the rails via a line. and should additionally visualize connected inventories via the same lines.
- [ ] Add indicator for whether the player is close enough to accept their items.
- [ ] Add a toolbox button to quickly copy the selected projection.

## Progression and paste options

- [ ] Execution Wand hell base — a pre-hardmode Underworld handle, not gated behind a boss. The other handles are locked: Wand of Frosting (Selection), Staff of Regrowth (Projection), Storm Spear (Inclusion)
- [ ] Client-side admin override — A client-side admin override that forces the server to accept the client's preferences and limits.
- [ ] Mana cost per tick-size — Config should have an option to toggle the mana cost into per Tick-size, so that the whole patch costs that mana.
    - Consider adding a requirement for ammunition.

## Already later

- [ ] Projection — rotate and mirror
- [ ] Paint mode — paint on top of a projection
- [ ] Payloads — remote or shared import; browser filters for session, local, and remote; denser tile encoding
- [ ] Paste quality — inventory removed mid-paste
- [ ] Scale and compatibility — per-tile mod tracking on export
- [ ] Progression — item art for every tier
