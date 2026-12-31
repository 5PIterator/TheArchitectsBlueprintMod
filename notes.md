Let's add the tools into this decision process:

Tier1:
- CopyStick: Sapphire on a stick
- PinStick: Diamond on a stick
- IncStick: Topaz on a stick
- ExcStick: Amber on a stick
- PasteStick: Emerald on a stick

Tier2:
- SelectionWand: Diamond and Amethyst on a wand? (Adds SET, so set could be amethyst?)
- ProjectionWand: Sapphire and Ruby on a wand. (Adds CUT to COPY, though red and blue do not mesh that well.)
- InclusionWand: Topaz and Amber on a wand. (Works just fine)
- ExecutionWand: Obsidian and Emerald on a wand. (Works just fine)


I got the decision down to these decisions.

1. I define SET as Amethyst.
    + This would make a full set of the gems.
    + Selection / Projection have white and blue theme.
    - Selection wand would turn into Diamond and Amethyst on a wand, which does not mesh that well.
    - Projection wand would turn into Sapphire and Ruby on a wand, which does not mesh that well.
2. I keep things as it is.
    + This would make a full set of the gems.
    + Selection Wand would be Diamond and Sapphire on a wand, which stick well with the blueprint theme.
    + Projection Wand would be Sapphire and Ruby on a wand, The two colors mesh well together.
    - The Projection blueprint would be purple, which does not mesh well with the blueprint theme. Selection is white, and Projection should be blue.

3. I define both PIN and SET as Diamond.
    + Selection / Projection have white and blue theme.
    - Amethyst is not utilized.
    - Selection wand would turn into just Diamond on a wand, which is fine, but it does not make it that different in progress from PIN stick.
    - Projection wand would turn into Sapphire and Ruby on a wand, which does not mesh that well.

4. I define SET as OBSIDIAN and RESET as Amethyst.
    + Selection / Projection have white and blue theme.
    + Full set of the gems.
    + Selection Wand would be Diamond and Obsidian on a wand, which would make it define a monochrome theme for Selection.
    - Projection wand would turn into Sapphire and Ruby on a wand, which does not mesh that well.

Very well, I have made my decison. Now, let's make this plan:
CPY - BLUE
PST - GREEN
RST - PURPLE
PIN - WHITE
SET - BLACK
INC - YELLOW
EXC - ORANGE
CUT - RED

Copy Stick - Sapphire
Paste Stick - Emerald
Pin Stick - Diamond
Set Stick - Amethyst
Include Stick - Topaz
Exclude Stick - Amber

Selection Wand - Diamond and Obsidian (Snow, monochrome)
    - Handle: Wand of Frosting
Projection Wand - Sapphire and Ruby (Jungle)
    - Handle: Staff of Regrowth
Inclusion Wand - Topaz and Amber (Desert)
    - Handle: Storm Spear
Execution Wand - Emerald and Amethyst (Hell)
    - Handle: open. Hell base is in TODO.

## Unified browser GUI

Design Progress:
- Answer string: ABCFKNQXAD
- Letter cursor: G
- Control: ABCFKNQXAD — grouped Projection body with left padding
- Liked: A separate tabs; B searchbar and Refresh; C selected projection on the right; F list rows; K selected-first Active; N selected detail; Q aligned Manifest rows; X source rows, compact and detailed; A arrow pager; D grouped Projection body
- Shell refinements: search/refresh in Local/Remote frames; tab order Active, Local, Remote, Manifest; payload frame bare with left scrollbar; projection frame highlighted with right scrollbar; Clear/Apply/Export horizontal; Active, Local, and Remote all load into the selected projection
- Frame split: Payload header tab label, then Sort | Filter | export format | Search | Refresh; payload body scrollbar + items; payload footer actions + status. Projection header name edit field + thumbnail; projection body scrollbar + metadata; projection footer action buttons
- Round 7 locked: A arrow pager. Print To Chat prints the current page. Copy To Clipboard copies the whole manifest.
- Pages hold up to 20 entries.
- Latest cleanup: always-visible scrollbars; projection name edit field; projection footer buttons centered, tighter, expanded; payload frame separators removed; Revert renamed to Clear
- Draft: canvases/browser-gui-ab.canvas.tsx
- Functions: Active Browser, Local Browser, Remote Browser (later), Manifest
- Active states: Pasting, Interrupted (yellow bar), Error, Idle, Focused. No automatic sorting.
- Manifest rows restyled as a compact checklist: icon | Name | Storage | current/total | Checkmark. Storage is the player name or a chest icon, matching chat manifest sources.
- Round 8 locked: D grouped Projection body. Left padding added.
- Implemented ABCFKNQXAD in the payload browser. Remote catalog remains later.


Let's split up each frame into three sections. Header, Body, footer.
Payload Header: Tab Label, then Sort | Filter | export format | Search | Refresh.
Payload Body: Scrollbar, main items
Payload Footer: Action buttons, status messages.
Projection Header: Name edit field, thumbnail.
Projection Body: Scrollbar, grouped metadata with left padding
Projection Footer: Clear | Apply | Export.

