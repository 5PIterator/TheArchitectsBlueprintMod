using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using TheArchitectsBlueprintMod.Core.TileMapping;

namespace TheArchitectsBlueprintMod.Core
{

    internal enum PasteSubject
    {
        /// <summary>Placement intent from <see cref="PasteTile.PayloadTile"/>.</summary>
        Payload,
        /// <summary>Live world at the copy/source area; used for source-area cut clears only.</summary>
        Source,
        /// <summary>Live world at the paste destination (clear-at-target planning).</summary>
        Target,
    }

    /// <summary>
    /// One relative index in a paste: <see cref="InteractionEntry"/>, payload intent, optional source-area world view, and target world view.
    /// <see cref="GetTileForIdentify"/> selects which face <see cref="Layer.Identify"/> uses.
    /// </summary>
    internal readonly struct PasteTile(
        PayloadCell payloadCell,
        InteractionEntry interaction,
        Tile source,
        Tile target,
        Point relative,
        Point world)
    {
        /// <summary>Shared air tile for empty payload cells so Identify does not allocate per hole.</summary>
        private static readonly Tile EmptyPayloadTile = new();

        /// <summary>Payload cell from the projection: not a real tile, just a data structure.</summary>
        public readonly PayloadCell PayloadCell = payloadCell;
        /// <summary>What is required to place <see cref="Target"/> (items, wiring, etc.) for the active layer.</summary>
        public readonly InteractionEntry Interaction = interaction;
        /// <summary>Live world at the source/copy area (<see cref="Projection.TryGetSourceTile"/>). Used for source-area cut clears, not placement intent.</summary>
        public readonly Tile Source = source;
        /// <summary>Target tile: live world tile in the target area at <see cref="World"/> (<see cref="Projection.TryGetTargetTile"/>).</summary>
        public readonly Tile Target = target;
        /// <summary>Offset in the payload grid / selection (same as <see cref="Projection.SourceTiles"/> / <see cref="Projection.TargetTiles"/> relatives).</summary>
        public readonly Point Relative = relative;
        /// <summary>World grid coordinates of the target tile (<see cref="Target"/>).</summary>
        public readonly Point World = world;
        /// <summary>Payload intent materialized once at lookup build so Identify does not call <see cref="PayloadCell.ToTile"/> per layer.</summary>
        public readonly Tile PayloadTile = payloadCell.IsEmpty ? EmptyPayloadTile : payloadCell.ToTile();
        /// <summary>Shorthand for <see cref="Relative"/>.X (not world; use <see cref="World"/> for <see cref="Main.tile"/>).</summary>
        public int X => Relative.X;
        /// <summary>Shorthand for <see cref="Relative"/>.Y (not world; use <see cref="World"/> for <see cref="Main.tile"/>).</summary>
        public int Y => Relative.Y;

        /// <summary>Payload intent, source-area world, or destination world for <see cref="Layer.Identify"/>.</summary>
        public static Tile GetTileForIdentify(in PasteTile tile, PasteSubject mode) => mode switch
        {
            PasteSubject.Payload => tile.PayloadTile,
            PasteSubject.Source => tile.Source,
            _ => tile.Target,
        };
    }

    /// <summary>
    /// Resolves <see cref="PasteTile"/> by <see cref="PasteTile.Relative"/> or <see cref="PasteTile.World"/>.
    /// Indexes are built once in the constructor (O(n)); lookups are O(1) average.
    /// </summary>
    internal sealed class PasteTileLookup
    {
        private readonly PasteTile[,] _pasteTiles;
        private readonly Dictionary<Point, PasteTile> _byRelative;
        private readonly Dictionary<Point, PasteTile> _byWorld;

        public PasteTileLookup(PasteTile[,] pasteTiles)
        {
            _pasteTiles = pasteTiles ?? throw new ArgumentNullException(nameof(pasteTiles));
            int width = pasteTiles.GetLength(0);
            int height = pasteTiles.GetLength(1);
            _byRelative = [];
            _byWorld = [];

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    PasteTile pasteTile = pasteTiles[x, y];
                    if (pasteTile.Relative.X != x || pasteTile.Relative.Y != y)
                        continue;

                    if (!_byRelative.TryAdd(pasteTile.Relative, pasteTile))
                        throw new InvalidOperationException($"Duplicate paste Relative ({pasteTile.Relative.X},{pasteTile.Relative.Y}); each cell must appear once.");
                    if (!_byWorld.TryAdd(pasteTile.World, pasteTile))
                        throw new InvalidOperationException($"Duplicate paste World ({pasteTile.World.X},{pasteTile.World.Y}); each target cell must appear once.");
                }
            }
        }

        public PasteTile[,] PasteTiles => _pasteTiles;

        public int Count => _pasteTiles.Length;

        /// <summary>True if <paramref name="relative"/> resolves to a paste grid cell (including vacant payload intent).</summary>
        public bool IsInPasteScope(Point relative) => TryGetPasteTile(relative, out _);

        public bool TryGetPasteTile(Point relative, out PasteTile pasteTile)
        {
            if (_byRelative.TryGetValue(relative, out pasteTile))
                return true;

            if ((uint)relative.X < (uint)_pasteTiles.GetLength(0) && (uint)relative.Y < (uint)_pasteTiles.GetLength(1))
            {
                pasteTile = _pasteTiles[relative.X, relative.Y];
                if (pasteTile.Relative == relative)
                    return true;
            }

            pasteTile = default;
            return false;
        }

        public bool TryGetPasteTileByWorld(Point world, out PasteTile pasteTile) => _byWorld.TryGetValue(world, out pasteTile);

        /// <summary>Gets a paste tile by relative coordinate.</summary>
        /// <exception cref="KeyNotFoundException">No tile at <paramref name="relative"/>.</exception>
        public PasteTile GetPasteTile(Point relative) =>
            TryGetPasteTile(relative, out PasteTile pasteTile)
                ? pasteTile
                : throw new KeyNotFoundException($"Paste tile not found for relative coordinate: ({relative.X},{relative.Y})");

        /// <summary>Gets a paste tile by target world position.</summary>
        /// <exception cref="KeyNotFoundException">No tile at <paramref name="world"/>.</exception>
        public PasteTile GetPasteTileByWorld(Point world) =>
            TryGetPasteTileByWorld(world, out PasteTile pasteTile)
                ? pasteTile
                : throw new KeyNotFoundException($"Paste tile not found for world coordinate: ({world.X},{world.Y})");

        /// <summary>Resolves each relative in order. Fails on the first missing key.</summary>
        /// <exception cref="KeyNotFoundException">Any relative is not in the paste.</exception>
        public IReadOnlyList<PasteTile> GetPasteTiles(IReadOnlyList<Point> relatives)
        {
            if (relatives is null) throw new ArgumentNullException(nameof(relatives));
            if (relatives.Count == 0) return Array.Empty<PasteTile>();

            var result = new PasteTile[relatives.Count];
            for (int i = 0; i < relatives.Count; i++)
            {
                Point rel = relatives[i];
                if (!TryGetPasteTile(rel, out result[i]))
                    throw new KeyNotFoundException($"Paste tile not found for relative coordinate: ({rel.X},{rel.Y}) (index {i}).");
            }

            return result;
        }

        /// <summary>Resolves each world position in order. Fails on the first missing key.</summary>
        /// <exception cref="KeyNotFoundException">Any world position is not in the paste.</exception>
        public IReadOnlyList<PasteTile> GetPasteTilesByWorld(IReadOnlyList<Point> worlds)
        {
            if (worlds is null) throw new ArgumentNullException(nameof(worlds));
            if (worlds.Count == 0) return Array.Empty<PasteTile>();

            var result = new PasteTile[worlds.Count];
            for (int i = 0; i < worlds.Count; i++)
            {
                Point w = worlds[i];
                if (!_byWorld.TryGetValue(w, out result[i]))
                    throw new KeyNotFoundException($"Paste tile not found for world coordinate: ({w.X},{w.Y}) (index {i}).");
            }

            return result;
        }

        /// <summary>
        /// For each entry <c>delta</c> in <paramref name="offsetMap"/>, resolves <c><paramref name="anchorRelative"/> + delta</c>.
        /// </summary>
        /// <exception cref="KeyNotFoundException">Any computed relative is not in the paste.</exception>
        public IReadOnlyList<PasteTile> GetPasteTileByOffsetMap(Point anchorRelative, IReadOnlyList<Point> offsetMap)
        {
            if (offsetMap is null) throw new ArgumentNullException(nameof(offsetMap));
            if (offsetMap.Count == 0) return Array.Empty<PasteTile>();

            var result = new PasteTile[offsetMap.Count];
            for (int i = 0; i < offsetMap.Count; i++)
            {
                Point offsetDelta = offsetMap[i];
                Point neighborRelative = new(anchorRelative.X + offsetDelta.X, anchorRelative.Y + offsetDelta.Y);
                if (!TryGetPasteTile(neighborRelative, out result[i]))
                    throw new KeyNotFoundException(
                        $"Paste tile not found for relative ({neighborRelative.X},{neighborRelative.Y}) = anchor ({anchorRelative.X},{anchorRelative.Y}) + offset ({offsetDelta.X},{offsetDelta.Y}) (index {i}).");
            }

            return result;
        }
    }
}
