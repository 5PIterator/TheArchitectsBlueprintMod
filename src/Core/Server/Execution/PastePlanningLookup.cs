using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;
using TheArchitectsBlueprintMod.Core.TileMapping;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>Builds paste-tile lookups for planning, execution, and manifest demand passes.</summary>
    internal static class PastePlanningLookup
    {
        /// <summary>Dummy interaction for unindexed holes; those slots are never consumed.</summary>
        private static readonly InteractionEntry UnindexedInteraction = InteractionEntry.Create("Tile", mainId: -1);

        /// <summary>
        /// Creates a lookup that pairs each included payload-relative cell with source and target world state.
        /// </summary>
        public static PasteTileLookup Build(PasteExecutionContext execution)
        {
            // --- Fill a WxH grid, leaving excluded and unresolved cells unindexed so cluster Identify stops at those holes.

            Point size = execution.PayloadSize;
            int w = size.X;
            int h = size.Y;
            var list = new PasteTile[w, h];
            TilePool.ResetPersistent();

            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    Point rel = new(x, y);

                    // Leave excluded and missing target cells unindexed so TryGetPasteTile fails at those holes.
                    if (!execution.IsIncluded(rel) || !execution.TryGetTargetTile(rel, out Tile targetTile))
                    {
                        list[x, y] = UnindexedPasteTile();
                        continue;
                    }

                    execution.TryGetSourceTile(rel, out Tile sourceTile);
                    Point world = execution.RelativeToWorld(rel);

                    PayloadCell cell = default;
                    InteractionEntry interaction;
                    if (execution.Payload.TryGetCell(rel, out PayloadCell payloadCell) && !payloadCell.IsEmpty)
                    {
                        cell = payloadCell;
                        interaction = ResolveInteraction(cell);
                    }
                    else
                    {
                        interaction = InteractionEntry.Create("Tile", mainId: -1);
                    }

                    list[x, y] = new PasteTile(
                        payloadCell: cell,
                        interaction: interaction,
                        source: sourceTile,
                        target: targetTile,
                        relative: rel,
                        world: world);
                }
            }

            return new PasteTileLookup(list);
        }

        /// <summary>
        /// Creates a lookup from a live projection (manifest / client planning helpers).
        /// </summary>
        public static PasteTileLookup Build(Projection projection) =>
            Build(PasteExecutionContext.FromProjection(projection));

        /// <summary>Returns a grid slot that <see cref="PasteTileLookup"/> will not index.</summary>
        private static PasteTile UnindexedPasteTile()
        {
            // --- Stamp a Relative that cannot match any array index so holes stay out of TryGetPasteTile.
            return new PasteTile(
                payloadCell: default,
                interaction: UnindexedInteraction,
                source: default,
                target: default,
                relative: new Point(-1, -1),
                world: default);
        }

        /// <summary>Resolves the interaction category and main ID for a payload cell.</summary>
        public static InteractionEntry ResolveInteraction(in PayloadCell cell)
        {
            // --- Prefer stored placement style, then fall back to wall/liquid/default markers.

            if (cell.HasTile())
            {
                int style = cell.ResolvePlacementStyle();
                return InteractionMapProvider.GetFirstTileInteraction(cell.Block.Type, style)
                    ?? InteractionEntry.Create("Tile", mainId: cell.Block.Type);
            }

            if (cell.Wall.Type != WallID.None)
                return InteractionEntry.Create("Wall", mainId: cell.Wall.Type);

            if (cell.Liquid.Amount > 0)
                return InteractionEntry.Create("Liquid", mainId: cell.Liquid.Type);

            return InteractionEntry.Create("Tile", mainId: -1);
        }

        /// <summary>Resolves the interaction category and main ID for a live or scratch tile.</summary>
        public static InteractionEntry ResolveInteraction(in Tile sourceTile)
        {
            // --- Prefer tile interaction metadata, then fall back to wall/liquid/default markers.

            if (sourceTile.HasTile)
            {
                int style = 0, alternate = 0;
                TileObjectData.GetTileInfo(sourceTile, ref style, ref alternate);
                return InteractionMapProvider.GetFirstTileInteraction(sourceTile.TileType, style)
                    ?? InteractionEntry.Create("Tile", mainId: sourceTile.TileType);
            }

            if (sourceTile.WallType != WallID.None)
                return InteractionEntry.Create("Wall", mainId: sourceTile.WallType);

            if (sourceTile.LiquidAmount > 0)
                return InteractionEntry.Create("Liquid", mainId: sourceTile.LiquidType);

            return InteractionEntry.Create("Tile", mainId: -1);
        }
    }
}
