using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Content.Items;
using TheArchitectsBlueprintMod.Core.Architect;
using TheArchitectsBlueprintMod.UI;
using TheArchitectsBlueprintMod.UI.Style;
using TheArchitectsBlueprintMod.Utils;
using static TheArchitectsBlueprintMod.Core.ToolActionManager;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>
    /// Camera-mode-like interactive gesture handler for the client <see cref="Selection"/> bounds.
    /// Driven by <see cref="ToolActionManager"/> for PIN/SET left-click/hold/release; right-click cancel is handled there.
    /// <para/>
    /// In-progress gestures can be canceled via <see cref="CancelGesture"/> (e.g. tool right-click).
    /// </summary>
    public sealed class SelectionControl : ModSystem
    {
        private const int TilePixelSize = 16;
        private const int HandleThicknessPx = 8;
        private const int CornerHandleSizePx = 16;
        private const int CornerHandlePopPx = 20;
        private const int EdgeHitInflatePx = 8;
        private const int FrameIdleThicknessPx = 2;
        private const int FrameActiveThicknessPx = 4;

        private enum Mode
        {
            None,
            EdgeSelection,
            Drag,
        }

        private enum DragKind
        {
            None,
            Move,
            ResizeLeft,
            ResizeRight,
            ResizeTop,
            ResizeBottom,
            ResizeTopLeft,
            ResizeTopRight,
            ResizeBottomLeft,
            ResizeBottomRight,
            PointA,
            PointB,
        }

        /// <summary>Screen-space hit region for selection SET chrome and gestures.</summary>
        private enum HitRegion
        {
            None,
            PointA,
            PointB,
            CornerTopLeft,
            CornerTopRight,
            CornerBottomLeft,
            CornerBottomRight,
            EdgeLeft,
            EdgeRight,
            EdgeTop,
            EdgeBottom,
            Inside,
        }

        private sealed class GestureState
        {
            public Mode Mode;
            public DragKind DragKind;

            public Point FixedPoint; // Used for EdgeSelection (anchor for point A).

            public Point DragStartCursorTile;
            public Rectangle DragStartBounds;
            public Point DragStartPointA;
            public Point DragStartPointB;
        }

        private readonly struct HandleGeometry(
            Rectangle cornerTopLeft,
            Rectangle cornerTopRight,
            Rectangle cornerBottomLeft,
            Rectangle cornerBottomRight,
            Rectangle edgeTop,
            Rectangle edgeBottom,
            Rectangle edgeLeft,
            Rectangle edgeRight,
            Rectangle inside)
        {
            public Rectangle CornerTopLeft { get; } = cornerTopLeft;
            public Rectangle CornerTopRight { get; } = cornerTopRight;
            public Rectangle CornerBottomLeft { get; } = cornerBottomLeft;
            public Rectangle CornerBottomRight { get; } = cornerBottomRight;
            public Rectangle EdgeTop { get; } = edgeTop;
            public Rectangle EdgeBottom { get; } = edgeBottom;
            public Rectangle EdgeLeft { get; } = edgeLeft;
            public Rectangle EdgeRight { get; } = edgeRight;
            public Rectangle Inside { get; } = inside;
        }

        private readonly GestureState _gesture = new();

        public static SelectionSystem SelectionSystem => ModContent.GetInstance<SelectionSystem>();

        /// <summary>True while the local player is mid-PIN edge define or SET drag.</summary>
        public bool IsActivelyGesturing(Player player)
        {
            // --- Reject remote or menu players, then treat any non-idle gesture mode as active.

            if (player is null || player.whoAmI != Main.myPlayer || Main.gameMenu)
                return false;

            return _gesture.Mode != Mode.None;
        }

        /// <summary>Returns the SET hit region under the cursor for the local player's selection chrome.</summary>
        private HitRegion GetHoveredRegion(Player player)
        {
            // --- Resolve screen bounds, then run the same hit test BeginSet uses.

            if (player is null || player.whoAmI != Main.myPlayer || Main.gameMenu)
                return HitRegion.None;

            Selection selection = SelectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
                return HitRegion.None;

            Rectangle screenBounds = GetSelectionScreenBounds(selection);
            return HitTest(player, screenBounds, new Point(Main.mouseX, Main.mouseY));
        }

        /// <summary>Returns the chrome region that should highlight (active drag, else hover).</summary>
        private HitRegion GetChromeHighlightRegion(Player player)
        {
            // --- A SET drag keeps its grip lit. PIN placement does not highlight.

            if (player is null || player.whoAmI != Main.myPlayer || Main.gameMenu)
                return HitRegion.None;

            if (_gesture.Mode == Mode.EdgeSelection)
                return HitRegion.None;

            if (_gesture.Mode == Mode.Drag)
                return HitRegionFromDragKind(_gesture.DragKind);

            return GetHoveredRegion(player);
        }

        /// <summary>Draws the selection frame and corner grips. Pins A and B are the white and blue corners.</summary>
        public void DrawChrome()
        {
            // --- Idle silver frame, then SET-only edge accents and popped corners.

            if (Main.myPlayer < 0 || Main.gameMenu)
                return;

            Player player = Main.LocalPlayer;
            Selection selection = SelectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
                return;

            Rectangle screenBounds = GetSelectionScreenBounds(selection);
            if (screenBounds.Width <= 0 || screenBounds.Height <= 0)
                return;

            bool setArmed = IsSetArmed();
            HitRegion highlight = setArmed ? GetChromeHighlightRegion(player) : HitRegion.None;
            HandleGeometry visual = BuildHandleGeometry(screenBounds, inflateEdges: false);
            Texture2D pixel = ModUtils.DummyTexture;
            var pixelSource = new Rectangle(0, 0, 1, 1);

            SelectionSystem.TryGetPoints(player, out Point a, out Point b);
            HitRegion cornerA = CornerForPoint(selection.Area, a);
            HitRegion cornerB = CornerForPoint(selection.Area, b);

            Color fill = Palette.CaptureFrameIdle * 0.08f;
            Main.spriteBatch.Draw(pixel, screenBounds, pixelSource, fill);
            DrawOutsideFrame(pixel, pixelSource, screenBounds, Palette.CaptureFrameIdle, FrameIdleThicknessPx);
            if (setArmed)
                DrawHighlightedEdges(pixel, pixelSource, screenBounds, highlight, cornerA, cornerB);

            (Rectangle Rect, HitRegion Corner)[] corners =
            [
                (visual.CornerTopLeft, HitRegion.CornerTopLeft),
                (visual.CornerTopRight, HitRegion.CornerTopRight),
                (visual.CornerBottomLeft, HitRegion.CornerBottomLeft),
                (visual.CornerBottomRight, HitRegion.CornerBottomRight),
            ];
            for (int i = 0; i < corners.Length; i++)
                DrawCornerGrip(pixel, pixelSource, corners[i].Rect, corners[i].Corner, cornerA, cornerB, highlight);
        }

        /// <summary>Begins a PIN gesture (left click).</summary>
        public void BeginPin(Player player, Point cursorTile)
        {
            var state = GetState(player);

            // PIN always starts a new selection (clears prior bounds and per-tile inclusion state).
            SelectionSystem.NewSelection(player);

            // Edge gesture: anchor point A on first click, drag point B while holding.
            SelectionSystem.SetPoints(player, cursorTile, cursorTile);
            state.Mode = Mode.EdgeSelection;
            state.FixedPoint = cursorTile; // point A
        }

        /// <summary>Begins a SET gesture on the current selection when the cursor hits it (handles or tiles).</summary>
        public bool BeginSet(Player player, Point cursorTile)
        {
            // --- Hit-test handles first, then treat a tile overlap as a move so SET keeps the selection over a projection.

            var state = GetState(player);

            Selection selection = SelectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
                return false;

            Rectangle screenBounds = GetSelectionScreenBounds(selection);
            Point mouse = new(Main.mouseX, Main.mouseY);

            HitRegion region = HitTest(player, screenBounds, mouse);
            DragKind dragKind = DragKindFromHit(region);

            // Cursor tile sits inside the selection even when the pixel test missed the deflated interior.
            if (dragKind == DragKind.None && selection.Area.Contains(cursorTile))
                dragKind = DragKind.Move;

            if (dragKind == DragKind.None)
                return false;

            // Focus the selection so the toolbox follows it instead of a later projection.
            ModContent.GetInstance<BlueprintSystem>().BringBlueprintToFront(selection);
            SelectionSystem.UpdateSelectionOverlay(player);
            BeginDrag(state, dragKind, player, selection, cursorTile);
            return true;
        }

        /// <summary>Updates an in-progress PIN or SET gesture while the left button is held.</summary>
        public void UpdateGesture(Player player, Point cursorTile)
        {
            var state = GetState(player);

            Selection selection = SelectionSystem.GetSelection();
            UpdateDrag(state, selection, player, cursorTile);
        }

        /// <summary>Ends the current left-button gesture (release).</summary>
        public void EndGesture(Player player)
        {
            var state = GetState(player);

            state.Mode = Mode.None;
            state.DragKind = DragKind.None;
        }

        /// <summary>
        /// Aborts an in-progress PIN edge-define or SET drag/resize and restores a sensible prior state.
        /// </summary>
        public void CancelGesture(Player player)
        {
            var state = GetState(player);
            if (state.Mode == Mode.None)
            {
                return;
            }

            var selection = SelectionSystem.GetSelection();

            if (state.Mode == Mode.EdgeSelection)
            {
                SelectionSystem.SetPoints(player, state.FixedPoint, state.FixedPoint);
                state.Mode = Mode.None;
                state.DragKind = DragKind.None;
                return;
            }

            if (state.Mode == Mode.Drag && selection is { IsDefined: true })
            {
                SelectionSystem.SetBounds(player, state.DragStartBounds);
                SelectionSystem.SetPoints(player, state.DragStartPointA, state.DragStartPointB);
                state.Mode = Mode.None;
                state.DragKind = DragKind.None;
            }

            state.Mode = Mode.None;
            state.DragKind = DragKind.None;
        }

        private static Rectangle GetSelectionScreenBounds(Selection selection)
        {
            // --- Map view uses map pixels; world view uses screen-space tile bounds.

            return ArchitectMapTransform.IsMapViewActive
                ? OverlaySystem.GetTileRectangleScreenPixels(selection.Area)
                : selection.GetScreenPixelBounds(Main.screenPosition, TilePixelSize);
        }

        private static void BeginDrag(GestureState state, DragKind kind, Player player, Selection selection, Point cursorTile)
        {
            state.Mode = Mode.Drag;
            state.DragKind = kind;
            state.DragStartCursorTile = cursorTile;
            state.DragStartBounds = selection.Area;

            if (SelectionSystem.TryGetPoints(player, out var a, out var b))
            {
                state.DragStartPointA = a;
                state.DragStartPointB = b;
            }
            else
            {
                // Shouldn't happen for a defined selection, but keep invariants safe.
                state.DragStartPointA = new Point(selection.Area.Left, selection.Area.Top);
                state.DragStartPointB = new Point(selection.Area.Right - 1, selection.Area.Bottom - 1);
            }
        }

        private static void UpdateDrag(GestureState state, Selection selection, Player player, Point cursorTile)
        {

            if (state.Mode == Mode.EdgeSelection)
            {
                SelectionSystem.SetPoints(player, state.FixedPoint, cursorTile);
                return;
            }

            if (state.Mode != Mode.Drag || state.DragKind == DragKind.None || !selection.IsDefined)
            {
                return;
            }

            switch (state.DragKind)
            {
                case DragKind.PointA:
                    SelectionSystem.SetPoints(player, cursorTile, state.DragStartPointB);
                    return;

                case DragKind.PointB:
                    SelectionSystem.SetPoints(player, state.DragStartPointA, cursorTile);
                    return;

                case DragKind.Move:
                {
                    Point delta = new(cursorTile.X - state.DragStartCursorTile.X, cursorTile.Y - state.DragStartCursorTile.Y);
                    if (delta.X != 0 || delta.Y != 0)
                    {
                        SelectionSystem.TranslateSelection(player, delta);
                        state.DragStartCursorTile = cursorTile;
                    }

                    return;
                }

                default:
                {
                    Rectangle r = ResizeFromCursor(state.DragStartBounds, state.DragKind, cursorTile);
                    SelectionSystem.SetBounds(player, r);
                    return;
                }
            }
        }

        private static DragKind DragKindFromHit(HitRegion region)
        {
            return region switch
            {
                HitRegion.PointA => DragKind.PointA,
                HitRegion.PointB => DragKind.PointB,
                HitRegion.Inside => DragKind.Move,

                HitRegion.EdgeLeft => DragKind.ResizeLeft,
                HitRegion.EdgeRight => DragKind.ResizeRight,
                HitRegion.EdgeTop => DragKind.ResizeTop,
                HitRegion.EdgeBottom => DragKind.ResizeBottom,

                HitRegion.CornerTopLeft => DragKind.ResizeTopLeft,
                HitRegion.CornerTopRight => DragKind.ResizeTopRight,
                HitRegion.CornerBottomLeft => DragKind.ResizeBottomLeft,
                HitRegion.CornerBottomRight => DragKind.ResizeBottomRight,

                _ => DragKind.None,
            };
        }

        private static HitRegion HitRegionFromDragKind(DragKind kind)
        {
            return kind switch
            {
                DragKind.PointA => HitRegion.PointA,
                DragKind.PointB => HitRegion.PointB,
                DragKind.Move => HitRegion.Inside,
                DragKind.ResizeLeft => HitRegion.EdgeLeft,
                DragKind.ResizeRight => HitRegion.EdgeRight,
                DragKind.ResizeTop => HitRegion.EdgeTop,
                DragKind.ResizeBottom => HitRegion.EdgeBottom,
                DragKind.ResizeTopLeft => HitRegion.CornerTopLeft,
                DragKind.ResizeTopRight => HitRegion.CornerTopRight,
                DragKind.ResizeBottomLeft => HitRegion.CornerBottomLeft,
                DragKind.ResizeBottomRight => HitRegion.CornerBottomRight,
                _ => HitRegion.None,
            };
        }

        private static HandleGeometry BuildHandleGeometry(Rectangle screenBounds, bool inflateEdges)
        {
            // --- Corner squares on outer pixel corners; edge strips between them; optional Capture-style inflate.

            Rectangle edgeTop = new(screenBounds.Left + CornerHandleSizePx, screenBounds.Top - HandleThicknessPx / 2, Math.Max(0, screenBounds.Width - 2 * CornerHandleSizePx), HandleThicknessPx);
            Rectangle edgeBottom = new(screenBounds.Left + CornerHandleSizePx, screenBounds.Bottom - HandleThicknessPx / 2, Math.Max(0, screenBounds.Width - 2 * CornerHandleSizePx), HandleThicknessPx);
            Rectangle edgeLeft = new(screenBounds.Left - HandleThicknessPx / 2, screenBounds.Top + CornerHandleSizePx, HandleThicknessPx, Math.Max(0, screenBounds.Height - 2 * CornerHandleSizePx));
            Rectangle edgeRight = new(screenBounds.Right - HandleThicknessPx / 2, screenBounds.Top + CornerHandleSizePx, HandleThicknessPx, Math.Max(0, screenBounds.Height - 2 * CornerHandleSizePx));

            if (inflateEdges)
            {
                edgeTop.Inflate(EdgeHitInflatePx, EdgeHitInflatePx);
                edgeBottom.Inflate(EdgeHitInflatePx, EdgeHitInflatePx);
                edgeLeft.Inflate(EdgeHitInflatePx, EdgeHitInflatePx);
                edgeRight.Inflate(EdgeHitInflatePx, EdgeHitInflatePx);
            }

            Rectangle inside = screenBounds;
            inside.Inflate(-HandleThicknessPx, -HandleThicknessPx);

            return new HandleGeometry(
                new(screenBounds.Left - CornerHandleSizePx / 2, screenBounds.Top - CornerHandleSizePx / 2, CornerHandleSizePx, CornerHandleSizePx),
                new(screenBounds.Right - CornerHandleSizePx / 2, screenBounds.Top - CornerHandleSizePx / 2, CornerHandleSizePx, CornerHandleSizePx),
                new(screenBounds.Left - CornerHandleSizePx / 2, screenBounds.Bottom - CornerHandleSizePx / 2, CornerHandleSizePx, CornerHandleSizePx),
                new(screenBounds.Right - CornerHandleSizePx / 2, screenBounds.Bottom - CornerHandleSizePx / 2, CornerHandleSizePx, CornerHandleSizePx),
                edgeTop,
                edgeBottom,
                edgeLeft,
                edgeRight,
                inside);
        }

        private static HitRegion HitTest(Player player, Rectangle screenBounds, Point mouse)
        {
            // --- Corners are the pin grips. A corner that holds point A or B drags that point.

            HandleGeometry geometry = BuildHandleGeometry(screenBounds, inflateEdges: true);
            Selection selection = SelectionSystem.GetSelection();
            HitRegion cornerA = HitRegion.None;
            HitRegion cornerB = HitRegion.None;
            if (selection is { IsDefined: true } && SelectionSystem.TryGetPoints(player, out Point a, out Point b))
            {
                cornerA = CornerForPoint(selection.Area, a);
                cornerB = CornerForPoint(selection.Area, b);
            }

            HitRegion corner = HitRegion.None;
            if (geometry.CornerTopLeft.Contains(mouse)) corner = HitRegion.CornerTopLeft;
            else if (geometry.CornerTopRight.Contains(mouse)) corner = HitRegion.CornerTopRight;
            else if (geometry.CornerBottomLeft.Contains(mouse)) corner = HitRegion.CornerBottomLeft;
            else if (geometry.CornerBottomRight.Contains(mouse)) corner = HitRegion.CornerBottomRight;

            if (corner != HitRegion.None)
            {
                if (corner == cornerA)
                    return HitRegion.PointA;
                if (corner == cornerB)
                    return HitRegion.PointB;
                return corner;
            }

            if (geometry.EdgeLeft.Contains(mouse)) return HitRegion.EdgeLeft;
            if (geometry.EdgeRight.Contains(mouse)) return HitRegion.EdgeRight;
            if (geometry.EdgeTop.Contains(mouse)) return HitRegion.EdgeTop;
            if (geometry.EdgeBottom.Contains(mouse)) return HitRegion.EdgeBottom;

            if (geometry.Inside.Contains(mouse))
                return HitRegion.Inside;

            return HitRegion.None;
        }

        /// <summary>True when Architect Mode or the held wand/stencil is armed on SET.</summary>
        private static bool IsSetArmed()
        {
            // --- Session ActionBar wins over a held item; otherwise read the wand or stencil wheel.

            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            if (architect.Active)
                return architect.SelectedAction == ToolAction.SET;

            Item held = Main.LocalPlayer.HeldItem;
            return held.ModItem switch
            {
                SelectionWand wand => wand.Mode == ToolAction.SET,
                ArchitectsStencil stencil => stencil.Mode == ToolAction.SET,
                _ => false,
            };
        }

        /// <summary>Maps a pin tile onto the selection corner it occupies.</summary>
        private static HitRegion CornerForPoint(Rectangle area, Point tile)
        {
            // --- Inclusive bounds: left/top are the min edges, right/bottom are the last tile.

            bool left = tile.X <= area.Left;
            bool right = tile.X >= area.Right - 1;
            bool top = tile.Y <= area.Top;
            bool bottom = tile.Y >= area.Bottom - 1;
            if (left && top)
                return HitRegion.CornerTopLeft;
            if (right && top)
                return HitRegion.CornerTopRight;
            if (left && bottom)
                return HitRegion.CornerBottomLeft;
            if (right && bottom)
                return HitRegion.CornerBottomRight;
            return HitRegion.None;
        }

        private static Rectangle ResizeFromCursor(Rectangle start, DragKind kind, Point cursorTile)
        {
            int left = start.Left;
            int top = start.Top;
            int right = start.Right - 1;   // inclusive
            int bottom = start.Bottom - 1; // inclusive

            switch (kind)
            {
                case DragKind.ResizeLeft:
                    left = Math.Min(cursorTile.X, right);
                    break;

                case DragKind.ResizeRight:
                    right = Math.Max(cursorTile.X, left);
                    break;

                case DragKind.ResizeTop:
                    top = Math.Min(cursorTile.Y, bottom);
                    break;

                case DragKind.ResizeBottom:
                    bottom = Math.Max(cursorTile.Y, top);
                    break;

                case DragKind.ResizeTopLeft:
                    left = Math.Min(cursorTile.X, right);
                    top = Math.Min(cursorTile.Y, bottom);
                    break;

                case DragKind.ResizeTopRight:
                    right = Math.Max(cursorTile.X, left);
                    top = Math.Min(cursorTile.Y, bottom);
                    break;

                case DragKind.ResizeBottomLeft:
                    left = Math.Min(cursorTile.X, right);
                    bottom = Math.Max(cursorTile.Y, top);
                    break;

                case DragKind.ResizeBottomRight:
                    right = Math.Max(cursorTile.X, left);
                    bottom = Math.Max(cursorTile.Y, top);
                    break;
            }

            return new Rectangle(left, top, right - left + 1, bottom - top + 1);
        }

        private static void DrawOutsideFrame(Texture2D pixel, Rectangle pixelSource, Rectangle screenBounds, Color color, int thickness)
        {
            // --- Stroke just outside the tile rectangle, matching CaptureInterface.DrawMarkedArea.

            int t = Math.Max(1, thickness);
            DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeTop, t, color);
            DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeBottom, t, color);
            DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeLeft, t, color);
            DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeRight, t, color);
        }

        private static void DrawHighlightedEdges(
            Texture2D pixel,
            Rectangle pixelSource,
            Rectangle screenBounds,
            HitRegion highlight,
            HitRegion cornerA,
            HitRegion cornerB)
        {
            // --- A corner lights only its two neighbor edges. An edge lights itself. White only.

            int t = FrameActiveThicknessPx;
            Color accent = Palette.CaptureFrameHover;
            HitRegion corner = highlight switch
            {
                HitRegion.PointA => cornerA,
                HitRegion.PointB => cornerB,
                _ => highlight,
            };
            switch (corner)
            {
                case HitRegion.CornerTopLeft:
                    DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeTop, t, accent);
                    DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeLeft, t, accent);
                    return;
                case HitRegion.CornerTopRight:
                    DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeTop, t, accent);
                    DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeRight, t, accent);
                    return;
                case HitRegion.CornerBottomLeft:
                    DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeBottom, t, accent);
                    DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeLeft, t, accent);
                    return;
                case HitRegion.CornerBottomRight:
                    DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeBottom, t, accent);
                    DrawEdge(pixel, pixelSource, screenBounds, HitRegion.EdgeRight, t, accent);
                    return;
            }

            DrawEdge(pixel, pixelSource, screenBounds, highlight, t, accent);
        }

        private static void DrawEdge(Texture2D pixel, Rectangle pixelSource, Rectangle screenBounds, HitRegion edge, int t, Color accent)
        {
            // --- One outside stroke for a single edge.

            Rectangle rect = edge switch
            {
                HitRegion.EdgeTop => new Rectangle(screenBounds.Left - t, screenBounds.Top - t, screenBounds.Width + 2 * t, t),
                HitRegion.EdgeBottom => new Rectangle(screenBounds.Left - t, screenBounds.Bottom, screenBounds.Width + 2 * t, t),
                HitRegion.EdgeLeft => new Rectangle(screenBounds.Left - t, screenBounds.Top, t, screenBounds.Height),
                HitRegion.EdgeRight => new Rectangle(screenBounds.Right, screenBounds.Top, t, screenBounds.Height),
                _ => Rectangle.Empty,
            };
            if (rect.IsEmpty)
                return;

            Main.spriteBatch.Draw(pixel, rect, pixelSource, accent);
        }

        private static void DrawCornerGrip(
            Texture2D pixel,
            Rectangle pixelSource,
            Rectangle rect,
            HitRegion corner,
            HitRegion cornerA,
            HitRegion cornerB,
            HitRegion highlight)
        {
            // --- White for pin A, blue for pin B, silver otherwise. SET hover grows the square.

            bool popped = highlight == corner
                || (highlight == HitRegion.PointA && corner == cornerA)
                || (highlight == HitRegion.PointB && corner == cornerB);
            if (popped)
            {
                int size = CornerHandlePopPx;
                rect = new Rectangle(rect.Center.X - size / 2, rect.Center.Y - size / 2, size, size);
            }

            Color fill = corner == cornerB
                ? Palette.PinBColor
                : corner == cornerA
                    ? Palette.PinAColor
                    : Palette.CaptureFrameIdle;
            Main.spriteBatch.Draw(pixel, rect, pixelSource, fill);
            DrawRectOutline(pixel, pixelSource, rect, Palette.HandleOutlineColor, 1);
        }

        private static void DrawRectOutline(Texture2D pixel, Rectangle pixelSource, Rectangle rect, Color color, int thickness)
        {
            // --- One-pixel ring around a grip so it reads on bright tiles.

            int t = Math.Max(1, thickness);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.Left, rect.Top, rect.Width, t), pixelSource, color);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.Left, rect.Bottom - t, rect.Width, t), pixelSource, color);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.Left, rect.Top, t, rect.Height), pixelSource, color);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.Right - t, rect.Top, t, rect.Height), pixelSource, color);
        }

        private GestureState GetState(Player player)
        {
            ArgumentNullException.ThrowIfNull(player);

            if (player.whoAmI != Main.myPlayer || Main.gameMenu)
            {
                throw new InvalidOperationException("Player is not valid");
            }

            return _gesture;
        }
    }
}
