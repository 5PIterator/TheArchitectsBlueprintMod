using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.Capture;

namespace TheArchitectsBlueprintMod.Core.Architect
{
    /// <summary>
    /// Tile ↔ screen conversion for the fullscreen map, using the same offset math as Main.DrawMap.
    /// </summary>
    internal static class ArchitectMapTransform
    {
        internal const float FullscreenEdgePaddingTiles = 10f;

        /// <summary>Screen pixels per map tile on the current map view.</summary>
        public static float PixelsPerTile => Main.mapFullscreenScale;

        /// <summary>Fullscreen map or Camera Mode framing from the map.</summary>
        public static bool IsMapViewActive =>
            Main.mapFullscreen
            || (CaptureManager.Instance is { Active: true, UsingMap: true });

        public static Vector2 TileToScreen(Point tile) => TileToScreen(new Vector2(tile.X, tile.Y));

        public static Vector2 TileToScreen(Vector2 tile)
        {
            // --- Same offset DrawMap uses for fullscreen map tiles.

            GetMapTransform(out Vector2 mapPosition, out Vector2 mapOffset, out float mapScale);
            return (tile - mapPosition) * mapScale + mapOffset;
        }

        /// <summary>Converts screen coordinates to a tile using vanilla fullscreen-map integer casting.</summary>
        public static bool TryScreenToTile(Vector2 screen, out Point tile)
        {
            // --- Reject the menu and the 10-tile frame Camera Mode's GetMapCoords ignores.

            if (!IsMapViewActive)
            {
                tile = default;
                return false;
            }

            GetMapTransform(out _, out Vector2 mapOffset, out float mapScale);
            if (mapScale <= 0f)
            {
                tile = default;
                return false;
            }

            tile = new Point(
                (int)((-mapOffset.X + screen.X) / mapScale + FullscreenEdgePaddingTiles),
                (int)((-mapOffset.Y + screen.Y) / mapScale + FullscreenEdgePaddingTiles));

            int margin = (int)FullscreenEdgePaddingTiles;
            return tile.X >= margin
                && tile.Y >= margin
                && tile.X < Main.maxTilesX - margin
                && tile.Y < Main.maxTilesY - margin;
        }

        /// <summary>Replicates Main.DrawMap's fullscreen map position, offset, and scale.</summary>
        private static void GetMapTransform(out Vector2 mapPosition, out Vector2 mapOffset, out float mapScale)
        {
            // --- The map is centered on mapFullscreenPos, inset by the 10-tile frame.

            mapPosition = new Vector2(FullscreenEdgePaddingTiles, FullscreenEdgePaddingTiles);
            mapScale = Main.mapFullscreenScale;
            if (mapScale <= 0f)
            {
                mapOffset = Vector2.Zero;
                return;
            }

            float centerX = Main.mapFullscreenPos.X * mapScale;
            float centerY = Main.mapFullscreenPos.Y * mapScale;
            mapOffset = new Vector2(
                -centerX + Main.screenWidth / 2f + FullscreenEdgePaddingTiles * mapScale,
                -centerY + Main.screenHeight / 2f + FullscreenEdgePaddingTiles * mapScale);
        }
    }
}
