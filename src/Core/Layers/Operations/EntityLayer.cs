using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.Layers
{
    /// <summary>
    /// Chest, sign, and TileEntity sidecar data. Host tiles are placed by Frame/Block;
    /// this layer overrides entity contents after those hosts exist.
    /// </summary>
    internal sealed class EntityLayer : Layer
    {
        public static readonly EntityLayer Definition = new();

        private EntityLayer() : base("Entity", LayerType.Entity) { }

        /// <summary>
        /// Always false so Transparent planning still queues a content override.
        /// Live contents are replaced or filled at Place time.
        /// </summary>
        public override bool Match(in PasteTile tile) => false;

        /// <summary>True when fill is off, Sweep is on, or inventory can supply every payload item.</summary>
        public override bool HasRequiredItems(in PasteTile tile, in PasteTileLookup lookup, in PasteContext context)
        {
            // --- Fill arrows consume identity items; override paste does not.

            if (!context.FillEntityItems || !context.RequireItems || context.IsSweep || context.InventoryLookup is null)
                return true;
            if (context.Payload is null || !context.Payload.TryGetEntity(tile.Relative, out PayloadEntity entity))
                return true;

            var items = new List<PayloadEntityHandlers.EntityItemSlot>();
            PayloadEntityHandlers.CollectPayloadItems(in entity, items);
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i].Item;
                if (!context.InventoryLookup.HasItem(item.type, item.stack, item.prefix))
                    return false;
            }

            return true;
        }

        /// <summary>Claims the origin cell of a payload entity (place) or a live chest/sign/TE (clear).</summary>
        public override LayerResult Identify(
            in PasteTile tile,
            in PasteTileLookup lookup,
            in PasteContext context,
            PasteSubject identifySubject)
        {
            // --- Payload sidecar for place; live FullName at the world cell for clear.

            if (identifySubject == PasteSubject.Payload)
            {
                if (context.Payload is null || !context.Payload.TryGetEntity(tile.Relative, out PayloadEntity entity))
                    return LayerResult.IdentifyNone();

                return LayerResult.Identified(
                    TileBatch.FromCells([new Blueprint.BlueprintCell(tile.Relative, tile.World, true)]),
                    LayerLogFormat.FormatEntity(entity.FullName));
            }

            if (!PayloadEntityHandlers.TryGetLiveFullName(tile.World.X, tile.World.Y, out string liveName))
                return LayerResult.IdentifyNone();

            return LayerResult.Identified(
                TileBatch.FromCells([new Blueprint.BlueprintCell(tile.Relative, tile.World, true)]),
                LayerLogFormat.FormatEntity(liveName));
        }

        /// <summary>True when a live chest, sign, or TileEntity exists at the target cell.</summary>
        public override bool CanClear(in PasteTile tile, in PasteTileLookup lookup, in PasteContext context) =>
            PayloadEntityHandlers.TryGetLiveFullName(tile.World.X, tile.World.Y, out _);

        /// <summary>True when the payload has sidecar data for this origin; host tiles are Frame's job.</summary>
        public override bool PlacementValid(in PasteTile tile, in PasteTileLookup lookup, in PasteContext context)
        {
            // --- Sidecar presence is enough at plan time; Place fails if Frame left no live host.

            return context.Payload is not null && context.Payload.TryGetEntity(tile.Relative, out _);
        }

        /// <summary>Extracts or wipes live entity contents without destroying the host tile.</summary>
        public override LayerResult Clear(TileBatch batch, in PasteContext context)
        {
            // --- EntityItems extracts occupied slots through paste arrows, then wipes leftover name/text.

            IReadOnlyList<PasteTile> tiles = batch.Tiles;
            if (tiles.Count == 0)
                return LayerResult.Ok();

            var remaining = new List<PasteTile>();
            var liveItems = new List<PayloadEntityHandlers.EntityItemSlot>();
            string? message = null;
            for (int i = 0; i < tiles.Count; i++)
            {
                PasteTile tile = tiles[i];
                if (!PayloadEntityHandlers.TryGetLiveFullName(tile.World.X, tile.World.Y, out string liveName))
                    continue;

                message ??= LayerLogFormat.FormatEntity(liveName);

                if (context.ClearEntityItems
                    && PayloadEntityHandlers.TryCollectLiveItems(tile.World.X, tile.World.Y, liveItems)
                    && liveItems.Count > 0)
                {
                    bool extracted = true;
                    for (int s = 0; s < liveItems.Count; s++)
                    {
                        PayloadEntityHandlers.EntityItemSlot slot = liveItems[s];
                        if (!TileExecutor.EnqueueExtractEntityItem(tile.World.X, tile.World.Y, slot.Slot, slot.Item, in context))
                        {
                            extracted = false;
                            break;
                        }
                    }

                    if (!extracted)
                    {
                        remaining.Add(tile);
                        continue;
                    }

                    // Leave item slots for extract mutations; wipe name/text now so leftovers do not survive.
                    PayloadEntityHandlers.TryClearEntityMetadata(liveName, tile.World.X, tile.World.Y);
                    continue;
                }

                if (!WorldEntityOps.TryClearEntity(tile.World, in context))
                    remaining.Add(tile);
            }

            if (remaining.Count == 0)
                return LayerResult.Ok(message, LayerLogFormat.ClearedLabel);
            if (remaining.Count < tiles.Count)
                return LayerResult.OkWithRemaining(remaining, message, LayerLogFormat.ClearedLabel);
            return LayerResult.Fail(LayerFailReason.ClearBlocked, message);
        }

        /// <summary>Finds the live host and replaces its data with the payload sidecar.</summary>
        public override LayerResult Place(TileBatch batch, in PasteContext context)
        {
            // --- Direct override (no item consume). Missing host is InvalidPlacement, same as other layers.

            IReadOnlyList<PasteTile> tiles = batch.Tiles;
            if (tiles.Count == 0)
                return LayerResult.Ok();

            Payload? payload = context.Payload;
            if (payload is null || !payload.IsDefined)
                return LayerResult.Fail(LayerFailReason.InvalidPlacement);

            var remaining = new List<PasteTile>();
            string? message = null;
            string okLabel = LayerLogFormat.PlacedLabel(in context);
            for (int i = 0; i < tiles.Count; i++)
            {
                PasteTile tile = tiles[i];
                if (!payload.TryGetEntity(tile.Relative, out PayloadEntity entity))
                    continue;

                message ??= LayerLogFormat.FormatEntity(entity.FullName);

                if (context.FillEntityItems && !context.IsSweep)
                {
                    if (!TryFillEntityFromInventory(tile.World, in entity, in context))
                        remaining.Add(tile);
                    continue;
                }

                if (!WorldEntityOps.TryPasteEntity(tile.World, in entity, in context))
                    remaining.Add(tile);
            }

            if (remaining.Count == 0)
                return LayerResult.Ok(message, okLabel);
            if (remaining.Count < tiles.Count)
                return LayerResult.OkWithRemaining(remaining, message, okLabel);
            return LayerResult.Fail(LayerFailReason.InvalidPlacement, message);
        }

        /// <summary>Ensures the host exists, writes name/text, then flies payload items into slots.</summary>
        private static bool TryFillEntityFromInventory(Point world, in PayloadEntity entity, in PasteContext context)
        {
            // --- Host first, metadata next, then one insert arrow per occupied payload slot.

            if (!PayloadEntityHandlers.TryFind(entity.FullName, world.X, world.Y)
                && !PayloadEntityHandlers.TryEnsureHost(entity.FullName, world.X, world.Y))
                return false;

            if (!PayloadEntityHandlers.TryWipe(entity.FullName, world.X, world.Y))
                return false;

            if (!PayloadEntityHandlers.TryApplyEntityMetadata(in entity, world.X, world.Y))
                return false;

            var items = new List<PayloadEntityHandlers.EntityItemSlot>();
            PayloadEntityHandlers.CollectPayloadItems(in entity, items);
            bool consume = context.RequireItems;
            for (int i = 0; i < items.Count; i++)
            {
                PayloadEntityHandlers.EntityItemSlot slot = items[i];
                if (consume
                    && context.InventoryLookup is not null
                    && !context.InventoryLookup.HasItem(slot.Item.type, slot.Item.stack, slot.Item.prefix))
                    return false;

                if (!TileExecutor.EnqueueInsertEntityItem(world.X, world.Y, slot.Slot, slot.Item, in context, consume))
                    return false;
            }

            return true;
        }

        public override void BeginPass(in PreviewDrawContext ctx) =>
            EntityPreviewStrategies.BeginPass();

        public override void DrawPass(in PreviewDrawContext ctx)
        {
            // --- Payload sidecars get content+pin or type icon; live hosts under the projection get icons.

            var covered = new HashSet<Point>();
            IReadOnlyList<PayloadEntity>? entities = ctx.Entities;
            if (entities is not null)
            {
                for (int i = 0; i < entities.Count; i++)
                {
                    PayloadEntity entity = entities[i];
                    Point rel = entity.Relative;
                    if (!ctx.IsCellVisible(rel.X, rel.Y))
                        continue;

                    covered.Add(rel);

                    PayloadCell originCell = default;
                    if (ctx.CellLookup is not null)
                        ctx.CellLookup.TryGetValue(rel, out originCell);

                    var args = new PreviewEntityDrawArgs
                    {
                        Ctx = ctx,
                        Entity = entity,
                        OriginCell = originCell,
                        RelX = rel.X,
                        RelY = rel.Y,
                    };
                    EntityPreviewResolver.TryDraw(in args);
                }
            }

            if (ctx.WorldOriginX is int worldOriginX && ctx.WorldOriginY is int worldOriginY)
                DrawLiveHosts(in ctx, worldOriginX, worldOriginY, covered);

            if (EntityPreviewStrategies.UsedPlayerRenderer)
                RestoreSpriteBatch(in ctx);
        }

        /// <summary>
        /// Draws live chest/sign/TE badges for a cached world blit that omitted world-origin passes.
        /// </summary>
        public static void DrawLiveHostMarkers(
            SpriteBatch sb,
            int worldOriginX,
            int worldOriginY,
            int minX,
            int maxX,
            int minY,
            int maxY,
            Color tint,
            Func<Point, bool>? includeCell)
        {
            // --- Build a minimal preview context and reuse the live-host marker path.

            var ctx = new PreviewDrawContext
            {
                SpriteBatch = sb,
                Position = new Vector2(worldOriginX * PreviewDrawContext.TilePixelSize, worldOriginY * PreviewDrawContext.TilePixelSize)
                    - Main.screenPosition,
                Scale = 1f,
                Tint = tint,
                MinX = minX,
                MaxX = maxX,
                MinY = minY,
                MaxY = maxY,
                IncludeCell = includeCell,
                WorldOriginX = worldOriginX,
                WorldOriginY = worldOriginY,
            };

            EntityPreviewStrategies.BeginPass();
            DrawLiveHosts(in ctx, worldOriginX, worldOriginY, covered: null);
            if (EntityPreviewStrategies.UsedPlayerRenderer)
                RestoreSpriteBatch(in ctx);
        }

        /// <summary>Draws live entity-host badges under the visible footprint that are not already covered.</summary>
        private static void DrawLiveHosts(
            in PreviewDrawContext ctx,
            int worldOriginX,
            int worldOriginY,
            HashSet<Point>? covered)
        {
            // --- Scan world chests/signs/TEs; badge from FullName only (no inventory/text peek).

            var worldBounds = new Rectangle(
                worldOriginX + ctx.MinX,
                worldOriginY + ctx.MinY,
                ctx.MaxX - ctx.MinX,
                ctx.MaxY - ctx.MinY);

            foreach (PayloadEntityHandlers.HostAtOrigin host in PayloadEntityHandlers.EnumerateHostsInBounds(worldBounds))
            {
                int relX = host.WorldX - worldOriginX;
                int relY = host.WorldY - worldOriginY;
                if (!ctx.IsCellVisible(relX, relY))
                    continue;
                if (covered is not null && !covered.Add(new Point(relX, relY)))
                    continue;

                EntityPreviewStrategies.TryDrawLiveEntityBadge(
                    in ctx,
                    relX,
                    relY,
                    host.FullName,
                    host.WorldX,
                    host.WorldY);
            }
        }

        private static void RestoreSpriteBatch(in PreviewDrawContext ctx)
        {
            SpriteBatch sb = ctx.SpriteBatch;
            try
            {
                sb.End();
            }
            catch
            {
                // Batch may already be ended by DrawPlayer.
            }

            if (ctx.WorldOriginX is null)
            {
                sb.Begin();
                return;
            }

            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix);
        }
    }
}
