#if DEBUG
#nullable enable

using System;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Shared payload cell builders for Test Fixtures.</summary>
    internal static class PayloadCellFixture
    {
        /// <summary>Builds a stone cell via TagIO tile name Tile_1.</summary>
        public static bool TryCreateStone(out PayloadCell stone, out string? error)
        {
            // --- Parse the canonical stone tag body used across payload Cases.
            stone = default;
            error = null;
            if (PayloadTagIO.TryCellFromTag(new TagCompound { ["tile"] = "Tile_1", ["style"] = 0 }, out stone))
                return true;

            error = "Failed to build stone test cell.";
            return false;
        }

        /// <summary>Builds a one-cell stone payload at (0,0).</summary>
        public static bool TryCreateStonePayload(out Payload payload, out PayloadCell stone, out string? error)
        {
            // --- Wrap TryCreateStone in a 1x1 sparse document.
            payload = Payload.Empty;
            if (!TryCreateStone(out stone, out error))
                return false;

            payload = Payload.FromSparse([new Payload.Entry(new Point(0, 0), stone)], width: 1, height: 1);
            return true;
        }

        /// <summary>
        /// Builds a compact layer-sample payload: block, wall, paint, wire, and one liquid cell.
        /// Sized so player inventory can stock the paste without flooding.
        /// </summary>
        public static bool TryCreateLayerSamplePayload(out Payload payload, out string? error)
        {
            // --- One cell per family: stone, wall-only, painted stone, wired stone, one water cell.
            payload = Payload.Empty;
            error = null;

            if (!TryCell(new TagCompound { ["tile"] = "Tile_1", ["style"] = 0 }, out PayloadCell block, out error)
                || !TryCell(new TagCompound { ["wall"] = "Wall_1" }, out PayloadCell wall, out error)
                || !TryCell(new TagCompound { ["tile"] = "Tile_1", ["style"] = 0, ["paintT"] = (byte)1 }, out PayloadCell paint, out error)
                || !TryCell(new TagCompound { ["tile"] = "Tile_1", ["style"] = 0, ["flags"] = 1 << 10 }, out PayloadCell wire, out error)
                || !TryCell(new TagCompound { ["liquid"] = "Water", ["lAmt"] = (byte)255 }, out PayloadCell liquid, out error))
            {
                return false;
            }

            payload = Payload.FromSparse(
                [
                    new Payload.Entry(new Point(0, 0), block),
                    new Payload.Entry(new Point(1, 0), wall),
                    new Payload.Entry(new Point(2, 0), paint),
                    new Payload.Entry(new Point(3, 0), wire),
                    new Payload.Entry(new Point(4, 0), liquid),
                ],
                width: 5,
                height: 1);
            return true;
        }

        /// <summary>Parses one TagCompound cell body or returns a build error.</summary>
        private static bool TryCell(TagCompound tag, out PayloadCell cell, out string? error)
        {
            // --- Delegate to TagIO; surface a stable message when the tag is rejected.
            cell = default;
            error = null;
            if (PayloadTagIO.TryCellFromTag(tag, out cell))
                return true;

            error = "Failed to build a layer-sample cell.";
            return false;
        }

        /// <summary>Builds a cell whose tile type is outside TileLoader.TileCount (unresolvable).</summary>
        public static PayloadCell CreateUnresolvableTileCell()
        {
            // --- Force HasTile with a type past the loaded tile table.
            ushort badType = (ushort)Math.Min(ushort.MaxValue, TileLoader.TileCount + 100);
            if (badType < TileLoader.TileCount)
                badType = ushort.MaxValue;

            var data = new PayloadCell.TileData
            {
                TileType = default,
                WallType = default,
                LiquidData = default,
                TWBIData = default,
                TWWStateData = default,
                TileStyle = 0,
                TileAlternate = 0,
            };
            data.TileType.Type = badType;
            data.TWWStateData.HasTile = true;
            return PayloadCell.FromData(data);
        }
    }
}
#endif
