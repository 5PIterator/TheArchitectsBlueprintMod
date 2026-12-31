using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;
using TheArchitectsBlueprintMod.UI.Preview;

namespace TheArchitectsBlueprintMod.Core.Layers
{
    /// <summary>Shared preview draw strategies for item-holder and player-doll TileEntities.</summary>
    internal static class EntityPreviewStrategies
    {
        private const int ItemFrameMaxSize = 20;
        private const int WeaponsRackMaxSize = 40;
        private const int DisplayDollArmorSlots = 8;
        private const int HatRackSlots = 2;
        private const int MaxPreviewLoadWarnKeys = 256;
        private const string PreviewLogCategory = "EntityPreview";

        private static Player? _dollPlayer;
        private static Item[]? _armorScratch;
        private static Item[]? _dyeScratch;
        private static readonly HashSet<string> PreviewLoadWarnKeys = new(StringComparer.Ordinal);

        /// <summary>True when this pass invoked PlayerRenderer and the sprite batch must be restored.</summary>
        public static bool UsedPlayerRenderer { get; private set; }

        /// <summary>Clears per-pass player-renderer state before drawing payload entities.</summary>
        public static void BeginPass()
        {
            // --- Reset the DrawPlayer flag so the overlay pass can restore SpriteBatch afterward.

            UsedPlayerRenderer = false;
        }

        private const float CompanionMarkerMaxSize = 8f;
        private const float SoleMarkerMaxSize = 12f;

        /// <summary>Draws a type marker (item icon or color+shape glyph) at the entity origin cell.</summary>
        public static bool TryDrawTypeMarker(in PreviewEntityDrawArgs args, bool soleMarker)
        {
            // --- Resolve FullName → marker, then draw at the origin cell center.

            PreviewDrawContext ctx = args.Ctx;
            float cell = PreviewDrawContext.TilePixelSize;
            Vector2 cellCenter = ctx.ToScreen(new Vector2(
                (args.RelX + 0.5f) * cell,
                (args.RelY + 0.5f) * cell));

            EntityTypeMarker marker = EntityPreviewIconResolve.ResolveMarker(in args);
            DrawTypeMarkerAt(in ctx, cellCenter, in marker, soleMarker);
            return true;
        }

        /// <summary>Draws a live-host type marker using FullName and the world host tile.</summary>
        public static bool TryDrawLiveEntityBadge(
            in PreviewDrawContext ctx,
            int relX,
            int relY,
            string fullName,
            int worldX,
            int worldY)
        {
            // --- Live markers skip rich content; always draw a sole type marker from FullName.

            if (string.IsNullOrEmpty(fullName))
                return false;

            float cell = PreviewDrawContext.TilePixelSize;
            Vector2 cellCenter = ctx.ToScreen(new Vector2(
                (relX + 0.5f) * cell,
                (relY + 0.5f) * cell));

            EntityTypeMarker marker = EntityPreviewIconResolve.ResolveLiveMarker(fullName, worldX, worldY);
            DrawTypeMarkerAt(in ctx, cellCenter, in marker, soleMarker: true);
            return true;
        }

        /// <summary>Draws an item icon or glyph marker at the given screen position.</summary>
        private static void DrawTypeMarkerAt(
            in PreviewDrawContext ctx,
            Vector2 cellCenter,
            in EntityTypeMarker marker,
            bool soleMarker)
        {
            // --- Item icons use vanilla textures; glyphs use MagicPixel primitives.

            float maxSize = (soleMarker ? SoleMarkerMaxSize : CompanionMarkerMaxSize) * ctx.Scale;
            if (marker.IsItemIcon)
            {
                DrawItemIconAt(in ctx, cellCenter, marker.ItemType, maxSize);
                return;
            }

            DrawGlyphAt(in ctx, cellCenter, marker.Shape, marker.Color, maxSize);
        }

        /// <summary>Draws a small transparent item icon with no backing plate.</summary>
        private static void DrawItemIconAt(
            in PreviewDrawContext ctx,
            Vector2 cellCenter,
            int itemType,
            float maxSize)
        {
            // --- Direct item texture draw so the icon stays transparent and fits inside one tile.

            var item = new Item();
            item.SetDefaults(itemType);
            if (item.IsAir)
                item.SetDefaults(ItemID.Chest);

            Main.GetItemDrawFrame(item.type, out Texture2D texture, out Rectangle frame);
            float scale = 1f;
            if (frame.Width > maxSize || frame.Height > maxSize)
                scale = frame.Width <= frame.Height ? maxSize / frame.Height : maxSize / frame.Width;
            scale *= item.scale;

            Color color = ctx.Tint;
            float lightScale = 1f;
            ItemSlot.GetItemLight(ref color, ref lightScale, item);
            scale *= lightScale;

            Vector2 origin = new(frame.Width / 2f, frame.Height / 2f);
            ctx.SpriteBatch.Draw(
                texture,
                cellCenter,
                frame,
                color,
                0f,
                origin,
                scale,
                SpriteEffects.None,
                0f);
            if (item.color != default)
            {
                ctx.SpriteBatch.Draw(
                    texture,
                    cellCenter,
                    frame,
                    item.GetColor(ctx.Tint),
                    0f,
                    origin,
                    scale,
                    SpriteEffects.None,
                    0f);
            }
        }

        /// <summary>Draws a filled color+shape glyph with a dark outline at the cell center.</summary>
        private static void DrawGlyphAt(
            in PreviewDrawContext ctx,
            Vector2 cellCenter,
            EntityMarkerShape shape,
            Color fill,
            float maxSize)
        {
            // --- Outline slightly larger than the fill so markers stay readable on any tint.

            float size = Math.Max(3f, maxSize * 0.85f);
            float outlinePad = Math.Max(1f, ctx.Scale * 1.5f);
            Color border = new Color(20, 20, 24, fill.A);

            DrawGlyphShape(in ctx, cellCenter, shape, border, size + outlinePad);
            DrawGlyphShape(in ctx, cellCenter, shape, fill, size);
        }

        /// <summary>Draws one filled glyph shape using MagicPixel primitives.</summary>
        private static void DrawGlyphShape(
            in PreviewDrawContext ctx,
            Vector2 center,
            EntityMarkerShape shape,
            Color color,
            float size)
        {
            // --- Approximate each shape with axis-aligned or rotated 1x1 pixel quads.

            switch (shape)
            {
                case EntityMarkerShape.Diamond:
                    DrawPixelQuad(in ctx, center, color, size, size, MathHelper.PiOver4);
                    break;

                case EntityMarkerShape.Square:
                    DrawPixelQuad(in ctx, center, color, size, size, 0f);
                    break;

                case EntityMarkerShape.Circle:
                    DrawPixelQuad(in ctx, center, color, size, size, 0f);
                    DrawPixelQuad(in ctx, center, color, size, size, MathHelper.PiOver4);
                    break;

                case EntityMarkerShape.Triangle:
                    DrawTriangleGlyph(in ctx, center, color, size);
                    break;

                case EntityMarkerShape.Plus:
                    float bar = size * 0.35f;
                    DrawPixelQuad(in ctx, center, color, size, bar, 0f);
                    DrawPixelQuad(in ctx, center, color, bar, size, 0f);
                    break;

                case EntityMarkerShape.Hexagon:
                    DrawPixelQuad(in ctx, center, color, size * 0.85f, size * 0.85f, 0f);
                    DrawPixelQuad(in ctx, center, color, size, size, MathHelper.PiOver4);
                    break;

                default:
                    DrawPixelQuad(in ctx, center, color, size, size, MathHelper.PiOver4);
                    break;
            }
        }

        /// <summary>Draws an upward triangle as stacked horizontal MagicPixel bars.</summary>
        private static void DrawTriangleGlyph(
            in PreviewDrawContext ctx,
            Vector2 center,
            Color color,
            float size)
        {
            // --- Wider bars toward the bottom form a filled triangle silhouette.

            int layers = Math.Max(4, (int)(size / 1.5f));
            float layerHeight = size / layers;
            float top = center.Y - size * 0.5f;
            for (int i = 0; i < layers; i++)
            {
                float t = (i + 1) / (float)layers;
                float width = Math.Max(1f, size * t);
                float y = top + (i + 0.5f) * layerHeight;
                DrawPixelQuad(in ctx, new Vector2(center.X, y), color, width, layerHeight + 0.5f, 0f);
            }
        }

        /// <summary>Draws a centered MagicPixel quad with optional rotation.</summary>
        private static void DrawPixelQuad(
            in PreviewDrawContext ctx,
            Vector2 center,
            Color color,
            float width,
            float height,
            float rotation)
        {
            // --- Unit pixel scaled to width/height; origin at pixel center.

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            ctx.SpriteBatch.Draw(
                pixel,
                center,
                new Rectangle(0, 0, 1, 1),
                color,
                rotation,
                new Vector2(0.5f, 0.5f),
                new Vector2(width, height),
                SpriteEffects.None,
                0f);
        }

        /// <summary>Draws a single displayed item using vanilla tile-type anchors, or a 16,16 fallback.</summary>
        public static bool TryDrawItemOverlay(in PreviewEntityDrawArgs args)
        {
            // --- Load d.item via ItemIO, then place it with the matching vanilla special-draw recipe.

            if (!TryLoadSingleItem(args.Entity.Data, out Item item))
                return false;

            ushort tileType = args.OriginCell.Block.Type;
            Vector2 originPixels = new(
                args.RelX * PreviewDrawContext.TilePixelSize,
                args.RelY * PreviewDrawContext.TilePixelSize);
            PreviewDrawContext ctx = args.Ctx;

            if (tileType == TileID.WeaponsRack)
            {
                DrawWeaponsRackItem(in ctx, item, args.OriginCell.Block.FrameX, originPixels);
                return true;
            }

            if (tileType == TileID.FoodPlatter)
            {
                DrawFoodPlatterItem(in ctx, item, args.OriginCell.Block.FrameX, originPixels);
                return true;
            }

            // Item frames and unknown d.item TEs use the 2x2 frame-center icon.
            Vector2 center = ctx.ToScreen(
                originPixels + new Vector2(PreviewDrawContext.TilePixelSize, PreviewDrawContext.TilePixelSize));
            ItemSlot.DrawItemIcon(
                item,
                31,
                ctx.SpriteBatch,
                center,
                item.scale,
                ItemFrameMaxSize * ctx.Scale,
                ctx.Tint);
            return true;
        }

        /// <summary>Draws a mannequin or hat-rack dummy player from FrameX and copied inventories.</summary>
        public static bool TryDrawPlayerDoll(in PreviewEntityDrawArgs args)
        {
            // --- Load items/dyes when present, then draw a cached dummy player like TEDisplayDoll.Draw.

            ushort tileType = args.OriginCell.Block.Type;
            if (tileType == TileID.HatRack || args.Entity.FullName == PayloadEntityNames.HatRack)
                return TryDrawHatRack(in args);

            Player doll = GetOrCreateDollPlayer();
            ResetDollAppearance(doll);

            // Gender and facing come from the pedestal FrameX, not from entity data.
            short frameX = args.OriginCell.Block.FrameX;
            doll.direction = frameX % 72 == 36 ? 1 : -1;
            doll.Male = frameX / 72 != 1;
            doll.isDisplayDollOrInanimate = true;
            doll.isHatRackDoll = false;
            doll.invis = false;

            EnsureScratchInventories(DisplayDollArmorSlots);
            ClearInventory(_armorScratch!);
            ClearInventory(_dyeScratch!);
            TryLoadInventories(args.Entity.Data, _armorScratch!, _dyeScratch!);

            for (int i = 0; i < DisplayDollArmorSlots; i++)
            {
                doll.armor[i] = _armorScratch![i];
                doll.dye[i] = _dyeScratch![i];
            }

            PrepareDollFrame(doll);

            Vector2 localPos = new Vector2(args.RelX + 1, args.RelY + 3) * PreviewDrawContext.TilePixelSize
                + new Vector2(-doll.width / 2f, -doll.height - 6f);
            PreviewDrawContext ctx = args.Ctx;
            DrawDollAtLocal(in ctx, doll, localPos);
            return true;
        }

        /// <summary>Invokes a public Draw(int,int) on a scratch TileEntity after LoadData, without registering it in the world.</summary>
        public static bool TryDrawGenericTileEntity(in PreviewEntityDrawArgs args)
        {
            // --- Construct a detached TE, load payload tags, and call Draw at scratch coords if that method exists.
            // Phase 2: ModTile.SpecialDraw still needs a live ByPosition TE plus DrawEffects queueing; skip that here.

            if (!TryCreateScratchTileEntity(args.Entity.FullName, out TileEntity? te) || te is null)
                return false;

            TagCompound? data = args.Entity.Data;
            if (data is { Count: > 0 })
            {
                NbtTagValues.PrepareForLoader(data);
                try
                {
                    te.LoadData(data);
                }
                catch (Exception ex)
                {
                    WarnPreviewLoadOnce(
                        $"{args.Entity.FullName}|{ex.Message}",
                        $"EntityPreview NBT load failed {args.Entity.FullName}: {ex.Message}");
                    return false;
                }
            }

            MethodInfo? draw = te.GetType().GetMethod(
                "Draw",
                BindingFlags.Instance | BindingFlags.Public,
                binder: null,
                types: [typeof(int), typeof(int)],
                modifiers: null);
            if (draw is null)
                return false;

            PreviewTileDraw.GetSafePreviewCoords(out int scratchX, out int scratchY);
            if (!WorldGen.InWorld(scratchX, scratchY))
                return false;

            Tile live = Main.tile[scratchX, scratchY];
            Tile backup = TilePool.Backup;
            backup.CopyFrom(live);
            args.OriginCell.CopyToWorldTile(scratchX, scratchY);
            te.Position = new Point16(scratchX, scratchY);

            try
            {
                draw.Invoke(te, [scratchX, scratchY]);
                UsedPlayerRenderer = true;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                live.CopyFrom(backup);
            }
        }

        /// <summary>Draws a weapons-rack item at vanilla (+24,+24) with FrameX facing.</summary>
        private static void DrawWeaponsRackItem(in PreviewDrawContext ctx, Item item, short frameX, Vector2 originPixels)
        {
            // --- Scale to 40px, flip when the rack's FrameX is on the right-facing half.

            Main.GetItemDrawFrame(item.type, out Texture2D texture, out Rectangle frame);
            float scale = 1f;
            float max = WeaponsRackMaxSize;
            if (frame.Width > max || frame.Height > max)
                scale = frame.Width <= frame.Height ? max / frame.Height : max / frame.Width;
            scale *= item.scale;

            Color color = ctx.Tint;
            float lightScale = 1f;
            ItemSlot.GetItemLight(ref color, ref lightScale, item);
            scale *= lightScale;

            SpriteEffects effects = frameX < 54 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            Vector2 pos = ctx.ToScreen(originPixels + new Vector2(24f, 24f));
            Vector2 origin = new(frame.Width / 2f, frame.Height / 2f);
            ctx.SpriteBatch.Draw(texture, pos, frame, color, 0f, origin, scale * ctx.Scale, effects, 0f);
            if (item.color != default)
                ctx.SpriteBatch.Draw(texture, pos, frame, item.GetColor(ctx.Tint), 0f, origin, scale * ctx.Scale, effects, 0f);
        }

        /// <summary>Draws a food-platter item at vanilla (+8,+18) using the plated food frame when needed.</summary>
        private static void DrawFoodPlatterItem(in PreviewDrawContext ctx, Item item, short frameX, Vector2 originPixels)
        {
            // --- Use the plated food sheet row for food items, and flip from FrameX.

            Main.instance.LoadItem(item.type);
            Texture2D texture = TextureAssets.Item[item.type].Value;
            Rectangle frame = ItemID.Sets.IsFood[item.type] ? texture.Frame(1, 3, 0, 2) : texture.Frame();

            Color color = ctx.Tint;
            float scale = 1f;
            ItemSlot.GetItemLight(ref color, ref scale, item);

            SpriteEffects effects = frameX == 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            Vector2 pos = ctx.ToScreen(originPixels + new Vector2(8f, 18f));
            Vector2 origin = new(frame.Width / 2f, frame.Height);
            ctx.SpriteBatch.Draw(texture, pos, frame, color, 0f, origin, scale * ctx.Scale, effects, 0f);
            if (item.color != default)
                ctx.SpriteBatch.Draw(texture, pos, frame, item.GetColor(ctx.Tint), 0f, origin, scale * ctx.Scale, effects, 0f);
        }

        /// <summary>Draws the two hat-rack dummy heads using copied hat and dye slots.</summary>
        private static bool TryDrawHatRack(in PreviewEntityDrawArgs args)
        {
            // --- Two invisible doll passes, matching TEHatRack.Draw offsets and facing.

            Player doll = GetOrCreateDollPlayer();
            ResetDollAppearance(doll);
            doll.isDisplayDollOrInanimate = true;
            doll.isHatRackDoll = true;
            doll.Male = true;

            short frameX = args.OriginCell.Block.FrameX;
            doll.direction = frameX % 216 == 54 ? 1 : -1;

            EnsureScratchInventories(HatRackSlots);
            ClearInventory(_armorScratch!);
            ClearInventory(_dyeScratch!);
            TryLoadInventories(args.Entity.Data, _armorScratch!, _dyeScratch!);

            Vector2 rackOrigin = new Vector2(args.RelX + 1.5f, args.RelY + 4f) * PreviewDrawContext.TilePixelSize;
            PreviewDrawContext ctx = args.Ctx;

            // First hat: invert facing, offset 14px sideways and -2px up.
            doll.armor[0] = _armorScratch![0];
            doll.dye[0] = _dyeScratch![0];
            doll.invis = true;
            PrepareDollFrame(doll);
            doll.direction *= -1;
            Vector2 firstOffset = new Vector2(-doll.width / 2f, -doll.height - 6f)
                + new Vector2(doll.direction * 14f, -2f);
            DrawDollAtLocal(in ctx, doll, rackOrigin + firstOffset);

            // Second hat: invert facing again, offset 12px sideways and +16px down.
            doll.armor[0] = _armorScratch[1];
            doll.dye[0] = _dyeScratch[1];
            doll.invis = true;
            doll.skipAnimatingValuesInPlayerFrame = true;
            PrepareDollFrame(doll);
            doll.skipAnimatingValuesInPlayerFrame = false;
            doll.direction *= -1;
            Vector2 secondOffset = new Vector2(-doll.width / 2f, -doll.height - 6f)
                + new Vector2(doll.direction * 12f, 16f);
            DrawDollAtLocal(in ctx, doll, rackOrigin + secondOffset);
            return true;
        }

        /// <summary>Runs vanilla dummy-player update so armor frames are ready to draw.</summary>
        private static void PrepareDollFrame(Player doll)
        {
            // --- Match TEDisplayDoll.Draw's ResetEffects through PlayerFrame sequence.

            doll.ResetEffects();
            doll.ResetVisibleAccessories();
            doll.UpdateDyes();
            doll.DisplayDollUpdate();
            doll.UpdateSocialShadow();
            doll.PlayerFrame();
        }

        /// <summary>Draws the dummy player so its world position lands on the preview sprite batch.</summary>
        private static void DrawDollAtLocal(in PreviewDrawContext ctx, Player doll, Vector2 localPixels)
        {
            // --- Convert preview-local pixels to a Camera world position, then scale the player sprite.

            Vector2 worldPos = ctx.ToScreen(localPixels) + Main.screenPosition;
            doll.position = worldPos;
            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                doll,
                doll.position,
                0f,
                doll.fullRotationOrigin,
                0f,
                ctx.Scale);
            UsedPlayerRenderer = true;
        }

        /// <summary>Returns the cached dummy player, creating it with vanilla display-doll defaults.</summary>
        private static Player GetOrCreateDollPlayer()
        {
            // --- One Player instance for all dolls this session; appearance is reset per draw.

            if (_dollPlayer is not null)
                return _dollPlayer;

            _dollPlayer = new Player();
            ResetDollAppearance(_dollPlayer);
            return _dollPlayer;
        }

        /// <summary>Applies vanilla display-doll hair, skin, and inanimate flags.</summary>
        private static void ResetDollAppearance(Player doll)
        {
            // --- White skin, hair 15, and skinVariant 10 match TEDisplayDoll's constructor.

            doll.hair = 15;
            doll.skinColor = Color.White;
            doll.skinVariant = 10;
            doll.isDisplayDollOrInanimate = true;
            doll.isFullbright = true;
        }

        /// <summary>Ensures scratch armor and dye arrays exist at least <paramref name="length"/> slots long.</summary>
        private static void EnsureScratchInventories(int length)
        {
            // --- Grow the cached arrays when switching between hat racks and mannequins.

            if (_armorScratch is null || _armorScratch.Length < length)
                _armorScratch = CreateEmptyItems(length);
            if (_dyeScratch is null || _dyeScratch.Length < length)
                _dyeScratch = CreateEmptyItems(length);
        }

        /// <summary>Allocates an Item array filled with empty item instances.</summary>
        private static Item[] CreateEmptyItems(int length)
        {
            // --- PlayerIO.LoadInventory expects pre-sized slots, not null entries.

            var items = new Item[length];
            for (int i = 0; i < length; i++)
                items[i] = new Item();
            return items;
        }

        /// <summary>Clears every scratch slot back to air before loading payload inventories.</summary>
        private static void ClearInventory(Item[] items)
        {
            // --- Drop leftover armor from the previous entity so empty dolls stay empty.

            for (int i = 0; i < items.Length; i++)
            {
                items[i] ??= new Item();
                items[i].TurnToAir();
            }
        }

        /// <summary>Loads identity items and dyes lists from a payload tag when those keys exist.</summary>
        private static void TryLoadInventories(TagCompound? data, Item[] items, Item[] dyes)
        {
            // --- Empty d is valid: the dummy body still draws without clothes.

            if (data is null)
                return;

            try
            {
                if (data.ContainsKey("items"))
                    LoadInventorySlots(items, data.GetList<TagCompound>("items"));
                if (data.ContainsKey("dyes"))
                    LoadInventorySlots(dyes, data.GetList<TagCompound>("dyes"));
            }
            catch
            {
                // Leave slots empty when the tag is not an identity inventory.
            }
        }

        /// <summary>Applies sparse identity slot compounds onto a pre-sized item array.</summary>
        private static void LoadInventorySlots(Item[] dest, IList<TagCompound> slots)
        {
            // --- Per-slot best-effort identity load; failures log once.

            for (int i = 0; i < slots.Count; i++)
            {
                TagCompound tag = slots[i];
                int slot = TryReadSlotIndex(tag, i);
                if (slot < 0 || slot >= dest.Length)
                    continue;

                if (!PayloadEntityHandlers.TryLoadIdentityItem(tag, out Item loaded))
                {
                    WarnPreviewLoadOnce($"slot={slot}");
                    continue;
                }

                dest[slot] = loaded;
            }
        }

        /// <summary>Reads an identity <c>slot</c> index stored as short or int, or the list index when omitted.</summary>
        private static int TryReadSlotIndex(TagCompound tag, int fallback) =>
            PayloadEntityHandlers.ReadSlotIndex(tag, fallback);

        /// <summary>Loads a non-air item from an identity-only ItemIO <c>item</c> compound on the entity tag.</summary>
        private static bool TryLoadSingleItem(TagCompound? data, out Item item)
        {
            // --- Require a compound ItemIO blob; skip air and malformed tags.

            item = null!;
            if (data is null || !data.ContainsKey("item") || data["item"] is not TagCompound itemTag)
                return false;

            if (!PayloadEntityHandlers.TryLoadItemIOTag(itemTag, out item))
            {
                WarnPreviewLoadOnce("singleItem");
                return false;
            }

            return item is { IsAir: false };
        }

        /// <summary>Logs one EntityPreview warn per distinct key to avoid per-frame spam.</summary>
        private static void WarnPreviewLoadOnce(string key, string? message = null)
        {
            // --- Cap the set so long sessions cannot grow without bound.

            if (PreviewLoadWarnKeys.Count >= MaxPreviewLoadWarnKeys)
                PreviewLoadWarnKeys.Clear();

            if (!PreviewLoadWarnKeys.Add(key))
                return;

            TABLog.Warn(
                message ?? $"EntityPreview item load miss {key}",
                PreviewLogCategory);
        }

        /// <summary>Creates a detached TileEntity instance from a payload FullName without placing it in the world.</summary>
        private static bool TryCreateScratchTileEntity(string fullName, out TileEntity? te)
        {
            // --- Prefer ModTileEntity.ConstructFromBase; vanilla names fall back to Activator.

            te = null;
            if (string.IsNullOrEmpty(fullName))
                return false;

            foreach (ModTileEntity template in ModContent.GetContent<ModTileEntity>())
            {
                if (!string.Equals(template.FullName, fullName, StringComparison.Ordinal))
                    continue;

                te = ModTileEntity.ConstructFromBase(template);
                return te is not null;
            }

            if (fullName.StartsWith("Terraria:", StringComparison.Ordinal))
            {
                string className = fullName["Terraria:".Length..];
                Type? type = typeof(TileEntity).Assembly.GetType($"Terraria.GameContent.Tile_Entities.{className}");
                if (type is null || !typeof(TileEntity).IsAssignableFrom(type))
                    return false;

                te = Activator.CreateInstance(type) as TileEntity;
                return te is not null;
            }

            return false;
        }
    }
}
