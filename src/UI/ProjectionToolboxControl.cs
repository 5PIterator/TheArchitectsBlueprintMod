using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Architect;
using TheArchitectsBlueprintMod.UI.TmodGUI.Widgets;
using TheArchitectsBlueprintMod.UI.TmodGUI.Elements;
using TheArchitectsBlueprintMod.Utils;
using TheArchitectsBlueprintMod.UI.Style;

namespace TheArchitectsBlueprintMod.UI
{
    /// <summary>Displays and handles the extensible toolbox attached to the frontmost defined selection or projection.</summary>
    public sealed class ProjectionToolboxControl
    {
        private const int ButtonSizePx = 24;
        private const int ToolboxPaddingPx = 2;
        private const int ToolboxOffsetPx = 4;
        private const int PlayerSlotOffsetPx = 56;
        private const int ToolboxGridRows = 2;
        private const int ToolboxGridCols = 3;
        private const int ToolboxButtonCount = ToolboxGridRows * ToolboxGridCols;
        private const int SlotDeadzonePx = 48;
        private const int SideDeadzonePx = 32;

        private enum ToolboxSide
        {
            Top,
            Bottom,
            Left,
            Right,
            Follow,
        }

        private Blueprint? _target;
        private int _hoveredButtonIndex = -1;
        private bool _prevLeftDown;
        private ToolboxSide? _lastSide;

        /// <summary>True when the local pointer is over a toolbox button.</summary>
        internal bool IsHovering => _hoveredButtonIndex >= 0;

        /// <summary>Registers a toolbox overlay for the frontmost defined selection or projection.</summary>
        internal void RegisterToolbox(Player player)
        {
            // --- Attach one toolbox drawable to the frontmost defined selection or projection.

            ArgumentNullException.ThrowIfNull(player);

            string family = $"toolbox:{player.whoAmI}";
            Blueprint? next = ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection();
            if (!ReferenceEquals(_target, next))
                _lastSide = null;

            _target = next;
            if (_target is not { IsDefined: true })
            {
                OverlaySystem.UnregisterFamily(family);
                return;
            }

            // WorldMap draws in the world late pass and on the fullscreen map (Screen does not).
            OverlaySystem.RegWorldMap(
                "toolbox",
                DrawToolbox,
                family);
        }

        /// <summary>Updates toolbox hover and dispatches clicks to the selected tool.</summary>
        internal void UpdateUI(GameTime gameTime)
        {
            // --- Validate blueprint UI state, hit-test each grid button, then handle fresh clicks.

            _hoveredButtonIndex = -1;

            if (!CanInteractWithToolbox(out Player? player))
            {
                _prevLeftDown = Main.mouseLeft;
                return;
            }

            ResolveLayout(out Rectangle toolbox, out int cols);
            Point mouse = new(Main.mouseX, Main.mouseY);
            for (int i = 0; i < ToolboxButtonCount; i++)
            {
                if (!GetButtonRect(toolbox, cols, i).Contains(mouse))
                    continue;

                _hoveredButtonIndex = i;
                player.mouseInterface = true;
                Main.instance.MouseText(GetButtonHoverText(i), 0, 0);
                break;
            }

            bool leftDown = Main.mouseLeft;
            bool clicked = leftDown && !_prevLeftDown;
            _prevLeftDown = leftDown;

            if (clicked && _hoveredButtonIndex >= 0)
                ActivateButton(_hoveredButtonIndex);
        }

        /// <summary>Clears toolbox state when leaving the current world.</summary>
        internal void OnWorldUnload()
        {
            // --- Release the tracked blueprint and reset pointer edge state.

            _target = null;
            _hoveredButtonIndex = -1;
            _prevLeftDown = false;
            _lastSide = null;
        }

        /// <summary>Determines whether the local player can interact with the tracked toolbox.</summary>
        private bool CanInteractWithToolbox(out Player? player)
        {
            // --- Require an active toolbox overlay and reject conflicting UI gestures.

            player = null;
            if (Main.dedServ || Main.gameMenu || _target is not { IsDefined: true })
                return false;

            // Map tools (and this toolbox) only run while Architect Mode owns the fullscreen map.
            if (ArchitectMapTransform.IsMapViewActive
                && !ModContent.GetInstance<ArchitectSystem>().Active)
                return false;

            player = Main.LocalPlayer;
            if (player is not { active: true } || player.dead)
                return false;

            string family = $"toolbox:{player.whoAmI}";
            ArchitectOverlayScope heldScope = player.GetModPlayer<ArchitectOverlayPlayer>().HeldOverlayScope;
            if (!ArchitectOverlayVisibility.IsFamilyVisible(family, heldScope))
                return false;

            return !ActionWheel.IsActive
                && !ActionWheel.IsPendingOpen
                && !ModContent.GetInstance<ProjectionControl>().IsActivelyDragging(player)
                && !ModContent.GetInstance<SelectionControl>().IsActivelyGesturing(player)
                && !ModContent.GetInstance<InclusionControl>().IsActivelyGesturing(player);
        }

        /// <summary>Runs the action assigned to a toolbox button.</summary>
        private void ActivateButton(int buttonIndex)
        {
            // --- Dispatch by stable grid index so more projection tools can be appended later.

            switch (buttonIndex)
            {
                case 0:
                    BlueprintCommands.OpenBrowser(BrowserTab.Active);
                    break;
                case 1:
                    BlueprintCommands.OpenBrowser(BrowserTab.Local);
                    break;
                case 2:
                    BlueprintCommands.OpenBrowser(BrowserTab.Remote);
                    break;
                case 3:
                    BlueprintCommands.OpenBrowser(BrowserTab.Manifest);
                    break;
                case 4:
                    BlueprintCommands.ToggleCut();
                    break;
                case 5:
                    BlueprintCommands.OpenArchitectSettings();
                    break;
            }
        }

        /// <summary>Draws the toolbox grid and each registered projection tool button.</summary>
        private void DrawToolbox()
        {
            // --- Draw a compact grid on the preferred blueprint edge, followed by its button icons.

            if (_target is not { IsDefined: true })
                return;

            ResolveLayout(out Rectangle toolboxRect, out int cols);
            Texture2D pixel = ModUtils.DummyTexture;
            Main.spriteBatch.Draw(pixel, toolboxRect, Theme.WindowPanelBackground);
            DrawBorder(toolboxRect, Theme.BlueprintHighlight * 0.7f);

            for (int i = 0; i < ToolboxButtonCount; i++)
                DrawButton(i, GetButtonRect(toolboxRect, cols, i), i == _hoveredButtonIndex);
        }

        /// <summary>Draws one toolbox button from its stable grid index.</summary>
        private static void DrawButton(int buttonIndex, Rectangle rect, bool hovered)
        {
            // --- Draw the blueprint plate, then the icon. Cut keeps its ruby glyph.

            bool cutSelected = buttonIndex == 4 && BlueprintCommands.IsFrontmostCutEnabled();
            bool browserSelected = buttonIndex switch
            {
                0 => BlueprintCommands.IsBrowserTabOpen(BrowserTab.Active),
                1 => BlueprintCommands.IsBrowserTabOpen(BrowserTab.Local),
                2 => BlueprintCommands.IsBrowserTabOpen(BrowserTab.Remote),
                3 => BlueprintCommands.IsBrowserTabOpen(BrowserTab.Manifest),
                _ => false
            };
            BlueprintButtonChrome.Draw(rect, hovered, cutSelected || browserSelected, enabled: true);

            const int iconInset = 4;
            Rectangle iconRect = new(
                rect.X + iconInset,
                rect.Y + iconInset,
                rect.Width - iconInset * 2,
                rect.Height - iconInset * 2);
            Texture2D? icon = TryGetButtonIcon(buttonIndex);
            if (icon is null)
                return;

            Color iconTint = cutSelected
                ? Palette.ProjectionCutColor
                : Color.White;
            Main.spriteBatch.Draw(icon, iconRect, iconTint * (hovered ? 1f : 0.85f));
        }

        /// <summary>Loads the toolbox button icon from Architect Mode assets, falling back to vanilla search.</summary>
        private static Texture2D? TryGetButtonIcon(int buttonIndex)
        {
            // --- Prefer Content/Icons for each toolbox slot.

            var architect = ModContent.GetInstance<ArchitectSystem>();

            // Tab buttons use the matching browser icons; Cut and Settings keep their existing art.
            return buttonIndex switch
            {
                0 => architect.TryGetIconTexture(ArchitectSystem.ActiveIconPath),
                1 => architect.TryGetIconTexture(ArchitectSystem.LocalIconPath),
                2 => architect.TryGetIconTexture(ArchitectSystem.RemoteIconPath),
                3 => architect.TryGetIconTexture(ArchitectSystem.ManifestIconPath),
                4 => architect.TryGetIconTexture(ArchitectSystem.CutIconPath),
                5 => architect.TryGetIconTexture(ArchitectSystem.SettingsIconPath),
                _ => null
            };
        }

        /// <summary>Returns tooltip text for a toolbox button.</summary>
        private static string GetButtonHoverText(int buttonIndex)
        {
            // --- Map stable grid indices to localized tool descriptions.

            return buttonIndex switch
            {
                0 => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.OpenBrowserActive"),
                1 => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.OpenBrowserLocal"),
                2 => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.OpenBrowserRemote"),
                3 => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.OpenBrowserManifest"),
                4 => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ToggleCut"),
                5 => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.OpenArchitectSettings"),
                _ => string.Empty
            };
        }

        /// <summary>Resolves the toolbox panel rectangle and its oriented column count once per draw or hit-test pass.</summary>
        private void ResolveLayout(out Rectangle toolbox, out int cols)
        {
            // --- Place the panel on a rail or above the player, then expose the column count for button cells.

            Rectangle blueprintArea = _target!.Area;

            // Unflipped size for top/bottom/follow; flipped size for left/right.
            int horizontalWidth = ToolboxPaddingPx * 2 + ToolboxGridCols * ButtonSizePx;
            int horizontalHeight = ToolboxPaddingPx * 2 + ToolboxGridRows * ButtonSizePx;
            int verticalWidth = ToolboxPaddingPx * 2 + ToolboxGridRows * ButtonSizePx;
            int verticalHeight = ToolboxPaddingPx * 2 + ToolboxGridCols * ButtonSizePx;

            Rectangle bpScreen = OverlaySystem.GetTileRectangleScreenPixels(blueprintArea);
            Vector2 playerScreen = ArchitectMapTransform.IsMapViewActive
                ? ArchitectMapTransform.TileToScreen(Main.LocalPlayer.Center.ToTileCoordinates())
                : Main.LocalPlayer.Center - Main.screenPosition;

            // Dominant axis faces the player; keep the previous axis until the other wins past the deadzone.
            Vector2 offset = playerScreen - bpScreen.Center.ToVector2();
            float absX = Math.Abs(offset.X);
            float absY = Math.Abs(offset.Y);
            ToolboxSide vertical = offset.Y < 0f ? ToolboxSide.Top : ToolboxSide.Bottom;
            ToolboxSide horizontal = offset.X < 0f ? ToolboxSide.Left : ToolboxSide.Right;

            ToolboxSide side;
            if (_lastSide is null or ToolboxSide.Follow)
                side = absY >= absX ? vertical : horizontal;
            else if (_lastSide is ToolboxSide.Top or ToolboxSide.Bottom)
                side = absX > absY + SideDeadzonePx ? horizontal : vertical;
            else
                side = absY > absX + SideDeadzonePx ? vertical : horizontal;

            // Slide along the chosen wall toward the player.
            Rectangle rail = side switch
            {
                ToolboxSide.Top => new Rectangle(
                    SlideOnRail((int)playerScreen.X - horizontalWidth / 2, bpScreen.Left, bpScreen.Right, horizontalWidth),
                    bpScreen.Top - horizontalHeight - ToolboxOffsetPx,
                    horizontalWidth,
                    horizontalHeight),
                ToolboxSide.Bottom => new Rectangle(
                    SlideOnRail((int)playerScreen.X - horizontalWidth / 2, bpScreen.Left, bpScreen.Right, horizontalWidth),
                    bpScreen.Bottom + ToolboxOffsetPx,
                    horizontalWidth,
                    horizontalHeight),
                ToolboxSide.Left => new Rectangle(
                    bpScreen.Left - verticalWidth - ToolboxOffsetPx,
                    SlideOnRail((int)playerScreen.Y - verticalHeight / 2, bpScreen.Top, bpScreen.Bottom, verticalHeight),
                    verticalWidth,
                    verticalHeight),
                _ => new Rectangle(
                    bpScreen.Right + ToolboxOffsetPx,
                    SlideOnRail((int)playerScreen.Y - verticalHeight / 2, bpScreen.Top, bpScreen.Bottom, verticalHeight),
                    verticalWidth,
                    verticalHeight),
            };

            var viewport = new Rectangle(0, 0, Main.screenWidth, Main.screenHeight);
            bool insideBlueprint = blueprintArea.Contains(Main.LocalPlayer.Center.ToTileCoordinates());

            // Horizontal follow panel above the player, with a larger gap than edge rails.
            int followX = Math.Clamp(
                (int)playerScreen.X - horizontalWidth / 2,
                viewport.Left,
                Math.Max(viewport.Left, viewport.Right - horizontalWidth));
            int followY = Math.Clamp(
                (int)playerScreen.Y - horizontalHeight - PlayerSlotOffsetPx,
                viewport.Top,
                Math.Max(viewport.Top, viewport.Bottom - horizontalHeight));
            var follow = new Rectangle(followX, followY, horizontalWidth, horizontalHeight);

            // Prefer a visible edge rail; when that rail is off screen and the player is inside, use follow.
            if (rail.Intersects(viewport))
            {
                if (_lastSide == ToolboxSide.Follow
                    && insideBlueprint
                    && Vector2.Distance(playerScreen, follow.Center.ToVector2())
                        <= Vector2.Distance(playerScreen, rail.Center.ToVector2()) + SlotDeadzonePx)
                {
                    _lastSide = ToolboxSide.Follow;
                    toolbox = follow;
                }
                else
                {
                    _lastSide = side;
                    toolbox = rail;
                }
            }
            else if (insideBlueprint)
            {
                _lastSide = ToolboxSide.Follow;
                toolbox = follow;
            }
            else
            {
                _lastSide = side;
                toolbox = rail;
            }

            bool flip = _lastSide is ToolboxSide.Left or ToolboxSide.Right;
            cols = flip ? ToolboxGridRows : ToolboxGridCols;
        }

        /// <summary>Slides a toolbox origin along a rail so it stays within the edge span and as close as possible to the desired point.</summary>
        private static int SlideOnRail(int desiredOrigin, int railMin, int railMax, int size)
        {
            // --- Clamp to the usable span; if the toolbox is longer than the wall, center the overhang.

            int maxOrigin = railMax - size;
            if (maxOrigin < railMin)
                return railMin + (railMax - railMin - size) / 2;

            return Math.Clamp(desiredOrigin, railMin, maxOrigin);
        }

        /// <summary>Returns the screen rectangle for a toolbox button inside an already-resolved panel.</summary>
        private static Rectangle GetButtonRect(Rectangle toolbox, int cols, int buttonIndex)
        {
            // --- Place the button in row-major order inside the oriented grid.

            int row = buttonIndex / cols;
            int col = buttonIndex % cols;
            int x = toolbox.X + ToolboxPaddingPx + col * ButtonSizePx;
            int y = toolbox.Y + ToolboxPaddingPx + row * ButtonSizePx;
            return new Rectangle(x, y, ButtonSizePx, ButtonSizePx);
        }

        /// <summary>Draws a one-pixel border around a screen-space rectangle.</summary>
        private static void DrawBorder(Rectangle rect, Color color)
        {
            // --- Draw four pixel strips along the toolbox edges.

            Texture2D pixel = ModUtils.DummyTexture;
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), color);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), color);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), color);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), color);
        }
    }
}
