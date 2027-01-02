using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Architect;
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
        private const int ToolboxGridRows = 1;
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

        /// <summary>One toolbox button: icon, tooltip, click action, and selected chrome.</summary>
        private readonly record struct ToolboxSlot(
            string IconPath,
            string HoverKey,
            Action Activate,
            Func<bool> IsSelected,
            bool TintWhenSelected);

        private static readonly ToolboxSlot[] Slots =
        [
            new(
                ArchitectSystem.BrowserIconPath,
                "Mods.TheArchitectsBlueprintMod.UI.OpenBrowser",
                BlueprintCommands.ToggleBrowser,
                BlueprintCommands.IsBrowserOpen,
                TintWhenSelected: false),
            new(
                ArchitectSystem.CutIconPath,
                "Mods.TheArchitectsBlueprintMod.UI.ToggleCut",
                BlueprintCommands.ToggleCut,
                BlueprintCommands.IsFrontmostCutEnabled,
                TintWhenSelected: true),
            new(
                ArchitectSystem.SettingsIconPath,
                "Mods.TheArchitectsBlueprintMod.UI.OpenArchitectSettings",
                BlueprintCommands.OpenArchitectSettings,
                static () => false,
                TintWhenSelected: false),
        ];

        private Blueprint? _target;
        private int _hoveredButtonIndex = -1;
        private bool _prevLeftDown;
        private ToolboxSide? _lastSide;

        /// <summary>True when the local pointer is over a toolbox button.</summary>
        internal bool IsHovering => _hoveredButtonIndex >= 0;

        /// <summary>Tracks the frontmost defined selection or projection for the toolbox.</summary>
        internal void RegisterToolbox(Player player)
        {
            // --- Keep one tracked blueprint. Draw and hit-test run in the UI batch, not as a world overlay.

            ArgumentNullException.ThrowIfNull(player);

            Blueprint? next = ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection();
            if (!ReferenceEquals(_target, next))
                _lastSide = null;

            _target = next;
        }

        /// <summary>Updates toolbox hover and dispatches clicks to the selected tool.</summary>
        internal void UpdateUI(GameTime gameTime)
        {
            // --- Validate blueprint UI state, hit-test each grid button in UI space, then handle fresh clicks.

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

        /// <summary>Draws the toolbox in the current UI-scale sprite batch.</summary>
        internal void DrawToolbox()
        {
            // --- Skip hidden or closed-map cases, then draw the panel and its button icons in UI space.

            if (!CanDrawToolbox())
                return;

            ResolveLayout(out Rectangle toolboxRect, out int cols);
            Texture2D pixel = ModUtils.DummyTexture;
            Main.spriteBatch.Draw(pixel, toolboxRect, Theme.WindowPanelBackground);
            DrawBorder(toolboxRect, Theme.BlueprintHighlight * 0.7f);

            for (int i = 0; i < ToolboxButtonCount; i++)
                DrawButton(i, GetButtonRect(toolboxRect, cols, i), i == _hoveredButtonIndex);
        }

        /// <summary>Determines whether the toolbox should be drawn this frame.</summary>
        private bool CanDrawToolbox()
        {
            // --- Match overlay visibility: living world, held-tool scope, and Architect Mode on the fullscreen map.

            if (Main.dedServ || Main.gameMenu || _target is not { IsDefined: true })
                return false;

            // Closed-session map view does not host the toolbox, matching the old world overlay skip.
            if (ArchitectMapTransform.IsMapViewActive
                && !ModContent.GetInstance<ArchitectSystem>().Active)
                return false;

            Player player = Main.LocalPlayer;
            if (player is not { active: true })
                return false;

            string family = $"toolbox:{player.whoAmI}";
            ArchitectOverlayScope heldScope = player.GetModPlayer<ArchitectOverlayPlayer>().HeldOverlayScope;
            return ArchitectOverlayVisibility.IsFamilyVisible(family, heldScope);
        }

        /// <summary>Determines whether the local player can interact with the tracked toolbox.</summary>
        private bool CanInteractWithToolbox(out Player? player)
        {
            // --- Require a drawable toolbox and reject conflicting UI gestures.

            player = null;
            if (!CanDrawToolbox())
                return false;

            player = Main.LocalPlayer;
            if (player.dead)
                return false;

            return !ActionWheel.IsActive
                && !ActionWheel.IsPendingOpen
                && !ModContent.GetInstance<ProjectionControl>().IsActivelyDragging(player)
                && !ModContent.GetInstance<SelectionControl>().IsActivelyGesturing(player)
                && !ModContent.GetInstance<InclusionControl>().IsActivelyGesturing(player);
        }

        /// <summary>Runs the action assigned to a toolbox button.</summary>
        private static void ActivateButton(int buttonIndex)
        {
            // --- Dispatch by stable grid index from the slot table.

            if ((uint)buttonIndex >= (uint)Slots.Length)
                return;

            Slots[buttonIndex].Activate();
        }

        /// <summary>Draws one toolbox button from its stable grid index.</summary>
        private static void DrawButton(int buttonIndex, Rectangle rect, bool hovered)
        {
            // --- Draw the blueprint plate, then the icon. Cut keeps its ruby glyph.

            ToolboxSlot slot = Slots[buttonIndex];
            bool selected = slot.IsSelected();
            BlueprintButtonChrome.Draw(rect, hovered, selected, enabled: true);

            const int iconInset = 4;
            Rectangle iconRect = new(
                rect.X + iconInset,
                rect.Y + iconInset,
                rect.Width - iconInset * 2,
                rect.Height - iconInset * 2);
            Texture2D? icon = TryGetButtonIcon(buttonIndex);
            if (icon is null)
                return;

            Color iconTint = selected && slot.TintWhenSelected
                ? Palette.ProjectionCutColor
                : Color.White;
            Main.spriteBatch.Draw(icon, iconRect, iconTint * (hovered ? 1f : 0.85f));
        }

        /// <summary>Loads the toolbox button icon from Content/Icons.</summary>
        private static Texture2D? TryGetButtonIcon(int buttonIndex)
        {
            // --- Resolve the slot icon path through the shared Architect Mode loader.

            if ((uint)buttonIndex >= (uint)Slots.Length)
                return null;

            return ModContent.GetInstance<ArchitectSystem>().TryGetIconTexture(Slots[buttonIndex].IconPath);
        }

        /// <summary>Returns tooltip text for a toolbox button.</summary>
        private static string GetButtonHoverText(int buttonIndex)
        {
            // --- Map the stable grid index to the slot's localized tool description.

            if ((uint)buttonIndex >= (uint)Slots.Length)
                return string.Empty;

            return Language.GetTextValue(Slots[buttonIndex].HoverKey);
        }

        /// <summary>Resolves the toolbox panel rectangle and its oriented column count once per draw or hit-test pass.</summary>
        private void ResolveLayout(out Rectangle toolbox, out int cols)
        {
            // --- Place the panel on a rail or above the player in UI pixels, then expose the column count for button cells.

            Rectangle blueprintArea = _target!.Area;

            // Unflipped size for top/bottom/follow; flipped size for left/right. Sizes stay in UI pixels.
            int horizontalWidth = ToolboxPaddingPx * 2 + ToolboxGridCols * ButtonSizePx;
            int horizontalHeight = ToolboxPaddingPx * 2 + ToolboxGridRows * ButtonSizePx;
            int verticalWidth = ToolboxPaddingPx * 2 + ToolboxGridRows * ButtonSizePx;
            int verticalHeight = ToolboxPaddingPx * 2 + ToolboxGridCols * ButtonSizePx;

            // Blueprint and player positions start in world or map screen pixels, then convert into the UI batch.
            Rectangle bpScreen = OverlaySystem.GetTileRectangleScreenPixels(blueprintArea);
            Rectangle bpUi = UiRectFromCorners(
                LayoutPointToUi(new Vector2(bpScreen.Left, bpScreen.Top)),
                LayoutPointToUi(new Vector2(bpScreen.Right, bpScreen.Bottom)));
            Vector2 playerScreen = ArchitectMapTransform.IsMapViewActive
                ? ArchitectMapTransform.TileToScreen(Main.LocalPlayer.Center.ToTileCoordinates())
                : Main.LocalPlayer.Center - Main.screenPosition;
            Vector2 playerUi = LayoutPointToUi(playerScreen);

            // Dominant axis faces the player; keep the previous axis until the other wins past the deadzone.
            Vector2 offset = playerUi - bpUi.Center.ToVector2();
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
                    SlideOnRail((int)playerUi.X - horizontalWidth / 2, bpUi.Left, bpUi.Right, horizontalWidth),
                    bpUi.Top - horizontalHeight - ToolboxOffsetPx,
                    horizontalWidth,
                    horizontalHeight),
                ToolboxSide.Bottom => new Rectangle(
                    SlideOnRail((int)playerUi.X - horizontalWidth / 2, bpUi.Left, bpUi.Right, horizontalWidth),
                    bpUi.Bottom + ToolboxOffsetPx,
                    horizontalWidth,
                    horizontalHeight),
                ToolboxSide.Left => new Rectangle(
                    bpUi.Left - verticalWidth - ToolboxOffsetPx,
                    SlideOnRail((int)playerUi.Y - verticalHeight / 2, bpUi.Top, bpUi.Bottom, verticalHeight),
                    verticalWidth,
                    verticalHeight),
                _ => new Rectangle(
                    bpUi.Right + ToolboxOffsetPx,
                    SlideOnRail((int)playerUi.Y - verticalHeight / 2, bpUi.Top, bpUi.Bottom, verticalHeight),
                    verticalWidth,
                    verticalHeight),
            };

            Rectangle viewport = UiRectFromCorners(
                FramebufferPointToUi(Vector2.Zero),
                FramebufferPointToUi(new Vector2(Main.screenWidth, Main.screenHeight)));
            bool insideBlueprint = blueprintArea.Contains(Main.LocalPlayer.Center.ToTileCoordinates());

            // Horizontal follow panel above the player, with a larger gap than edge rails.
            int followX = Math.Clamp(
                (int)playerUi.X - horizontalWidth / 2,
                viewport.Left,
                Math.Max(viewport.Left, viewport.Right - horizontalWidth));
            int followY = Math.Clamp(
                (int)playerUi.Y - horizontalHeight - PlayerSlotOffsetPx,
                viewport.Top,
                Math.Max(viewport.Top, viewport.Bottom - horizontalHeight));
            var follow = new Rectangle(followX, followY, horizontalWidth, horizontalHeight);

            // Prefer a visible edge rail; when that rail is off screen and the player is inside, use follow.
            if (rail.Intersects(viewport))
            {
                if (_lastSide == ToolboxSide.Follow
                    && insideBlueprint
                    && Vector2.Distance(playerUi, follow.Center.ToVector2())
                        <= Vector2.Distance(playerUi, rail.Center.ToVector2()) + SlotDeadzonePx)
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

        /// <summary>Converts a world or map screen point into UI-batch coordinates.</summary>
        private static Vector2 LayoutPointToUi(Vector2 layoutScreen)
        {
            // --- Apply game zoom in the world, leave map pixels unscaled, then invert the UI matrix.

            Vector2 framebuffer = ArchitectMapTransform.IsMapViewActive
                ? layoutScreen
                : Vector2.Transform(layoutScreen, Main.GameViewMatrix.ZoomMatrix);
            return FramebufferPointToUi(framebuffer);
        }

        /// <summary>Converts a framebuffer point into UI-batch coordinates.</summary>
        private static Vector2 FramebufferPointToUi(Vector2 framebuffer)
        {
            // --- UI drawing multiplies by UIScaleMatrix, so hit-testing uses the inverse.

            return Vector2.Transform(framebuffer, Matrix.Invert(Main.UIScaleMatrix));
        }

        /// <summary>Builds an integer UI rectangle from two transformed corners.</summary>
        private static Rectangle UiRectFromCorners(Vector2 topLeft, Vector2 bottomRight)
        {
            // --- Round each edge and keep a positive size after scale conversion.

            int x = (int)Math.Round(topLeft.X);
            int y = (int)Math.Round(topLeft.Y);
            int right = (int)Math.Round(bottomRight.X);
            int bottom = (int)Math.Round(bottomRight.Y);
            return new Rectangle(x, y, Math.Max(1, right - x), Math.Max(1, bottom - y));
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

        /// <summary>Returns the UI rectangle for a toolbox button inside an already-resolved panel.</summary>
        private static Rectangle GetButtonRect(Rectangle toolbox, int cols, int buttonIndex)
        {
            // --- Place the button in row-major order inside the oriented grid.

            int row = buttonIndex / cols;
            int col = buttonIndex % cols;
            int x = toolbox.X + ToolboxPaddingPx + col * ButtonSizePx;
            int y = toolbox.Y + ToolboxPaddingPx + row * ButtonSizePx;
            return new Rectangle(x, y, ButtonSizePx, ButtonSizePx);
        }

        /// <summary>Draws a one-pixel border around a UI-space rectangle.</summary>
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
