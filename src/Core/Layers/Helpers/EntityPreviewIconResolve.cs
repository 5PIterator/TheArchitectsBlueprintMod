using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.TileMapping;

namespace TheArchitectsBlueprintMod.Core.Layers
{
    /// <summary>Geometric glyph shapes for unknown or modded entity type markers.</summary>
    internal enum EntityMarkerShape
    {
        Diamond = 0,
        Square = 1,
        Circle = 2,
        Triangle = 3,
        Plus = 4,
        Hexagon = 5,
    }

    /// <summary>Resolved entity preview marker: either a vanilla item icon or a color+shape glyph.</summary>
    internal readonly struct EntityTypeMarker
    {
        public bool IsItemIcon { get; }
        public int ItemType { get; }
        public EntityMarkerShape Shape { get; }
        public Color Color { get; }

        private EntityTypeMarker(bool isItemIcon, int itemType, EntityMarkerShape shape, Color color)
        {
            IsItemIcon = isItemIcon;
            ItemType = itemType;
            Shape = shape;
            Color = color;
        }

        /// <summary>Creates an item-icon marker for a known vanilla placeable.</summary>
        public static EntityTypeMarker FromItem(int itemType) =>
            new(isItemIcon: true, itemType, default, default);

        /// <summary>Creates a procedural color+shape glyph marker.</summary>
        public static EntityTypeMarker FromGlyph(EntityMarkerShape shape, Color color) =>
            new(isItemIcon: false, itemType: 0, shape, color);
    }

    /// <summary>Resolves type markers for entity preview overlays (vanilla item icons or color+shape glyphs).</summary>
    internal static class EntityPreviewIconResolve
    {
        private const int ShapeCount = 6;

        private static readonly Color[] GlyphPalette =
        [
            new Color(220, 60, 60),
            new Color(40, 120, 220),
            new Color(40, 180, 90),
            new Color(230, 180, 40),
            new Color(180, 80, 200),
            new Color(40, 200, 200),
            new Color(230, 120, 40),
            new Color(200, 200, 210),
        ];

        private static readonly Dictionary<string, int> VanillaFullNameItems = new(StringComparer.Ordinal)
        {
            [PayloadEntityNames.Chest] = ItemID.Chest,
            [PayloadEntityNames.Sign] = ItemID.Sign,
            [PayloadEntityNames.ItemFrame] = ItemID.ItemFrame,
            [PayloadEntityNames.DisplayDoll] = ItemID.Mannequin,
            [PayloadEntityNames.WeaponsRack] = ItemID.WeaponRack,
            [PayloadEntityNames.HatRack] = ItemID.HatRack,
            [PayloadEntityNames.FoodPlatter] = ItemID.FoodPlatter,
        };

        /// <summary>Resolves a type marker for a payload entity preview.</summary>
        public static EntityTypeMarker ResolveMarker(in PreviewEntityDrawArgs args)
        {
            // --- Modded/unknown → glyph; chests prefer host-tile drop; other vanilla use map then host tile.

            string fullName = args.Entity.FullName;
            if (IsModdedOrUnmapped(fullName) && !VanillaFullNameItems.ContainsKey(fullName))
                return ResolveGlyph(fullName);

            if (fullName == PayloadEntityNames.Chest)
            {
                if (TryResolveFromHostTile(in args.OriginCell, out int chestDrop))
                    return EntityTypeMarker.FromItem(chestDrop);
                if (TryResolveVanillaMap(fullName, out int chestFallback))
                    return EntityTypeMarker.FromItem(chestFallback);
                return ResolveGlyph(fullName);
            }

            if (TryResolveVanillaMap(fullName, out int fromMap))
                return EntityTypeMarker.FromItem(fromMap);

            if (TryResolveFromHostTile(in args.OriginCell, out int fromHost))
                return EntityTypeMarker.FromItem(fromHost);

            return ResolveGlyph(fullName);
        }

        /// <summary>Resolves a type marker for a live world host at tile coordinates.</summary>
        public static EntityTypeMarker ResolveLiveMarker(string fullName, int worldX, int worldY)
        {
            // --- Same rules as payload, with world-tile drop filling the host-tile step.

            if (string.IsNullOrEmpty(fullName))
                return ResolveGlyph(string.Empty);

            if (IsModdedOrUnmapped(fullName) && !VanillaFullNameItems.ContainsKey(fullName))
                return ResolveGlyph(fullName);

            if (fullName == PayloadEntityNames.Chest)
            {
                if (TryResolveFromWorldTile(worldX, worldY, out int chestDrop))
                    return EntityTypeMarker.FromItem(chestDrop);
                if (TryResolveVanillaMap(fullName, out int chestFallback))
                    return EntityTypeMarker.FromItem(chestFallback);
                return ResolveGlyph(fullName);
            }

            if (TryResolveVanillaMap(fullName, out int fromMap))
                return EntityTypeMarker.FromItem(fromMap);

            if (TryResolveFromWorldTile(worldX, worldY, out int fromWorld))
                return EntityTypeMarker.FromItem(fromWorld);

            return ResolveGlyph(fullName);
        }

        /// <summary>Builds a one-line caption for the entity badge from FullName and sidecar tags.</summary>
        public static string ResolveBadgeCaption(in PreviewEntityDrawArgs args)
        {
            // --- Prefer chest name / sign text / item counts; otherwise a short type label.

            string fullName = args.Entity.FullName;
            TagCompound? data = args.Entity.Data;

            if (fullName == PayloadEntityNames.Chest)
                return FormatChestCaption(data);

            if (fullName == PayloadEntityNames.Sign)
                return FormatSignCaption(data);

            if (VanillaFullNameItems.ContainsKey(fullName))
                return FormatVanillaTypeLabel(fullName);

            return FormatModOrUnknownLabel(fullName);
        }

        /// <summary>Hashes FullName into a stable color+shape glyph marker.</summary>
        public static EntityTypeMarker ResolveGlyph(string fullName)
        {
            // --- Independent shape and color buckets so types stay distinguishable.

            string key = string.IsNullOrEmpty(fullName) ? string.Empty : fullName.Trim();
            uint hash = Fnv1a32(key);
            var shape = (EntityMarkerShape)(hash % ShapeCount);
            Color color = GlyphPalette[(hash / ShapeCount) % (uint)GlyphPalette.Length];
            return EntityTypeMarker.FromGlyph(shape, color);
        }

        /// <summary>True when FullName is empty, non-Terraria, or an unmapped Terraria TE name.</summary>
        private static bool IsModdedOrUnmapped(string fullName)
        {
            // --- Known VanillaFullNameItems are handled by the item-icon cascade instead.

            if (string.IsNullOrEmpty(fullName))
                return true;

            return !fullName.StartsWith("Terraria:", StringComparison.Ordinal);
        }

        /// <summary>Resolves a placeable drop from the host origin cell's tile type and placement style.</summary>
        private static bool TryResolveFromHostTile(in PayloadCell originCell, out int itemType)
        {
            // --- Styled drop from the furniture the player placed (safe vs dresser vs chest).

            itemType = 0;
            if (!originCell.HasTile())
                return false;

            ushort tileType = originCell.Block.Type;
            if (tileType == 0 || tileType >= TileLoader.TileCount)
                return false;

            int style = originCell.ResolvePlacementStyle();
            int drop = TileLoader.GetItemDropFromTypeAndStyle(tileType, style);
            if (drop <= 0)
                return false;

            itemType = drop;
            return true;
        }

        /// <summary>Looks up a fixed vanilla FullName → ItemID mapping.</summary>
        private static bool TryResolveVanillaMap(string fullName, out int itemType)
        {
            // --- Synthetic chest/sign names and known TE class FullNames.

            if (VanillaFullNameItems.TryGetValue(fullName, out itemType))
                return itemType > 0;

            itemType = 0;
            return false;
        }

        /// <summary>Formats a chest caption from optional custom name or filled slot count.</summary>
        private static string FormatChestCaption(TagCompound? data)
        {
            // --- Named chests show the name; otherwise show how many identity slots were captured.

            if (data is not null && data.ContainsKey("name"))
            {
                string name = data.GetString("name") ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(name))
                    return TruncateCaption(name.Trim());
            }

            int count = CountIdentitySlots(data);
            return count == 1 ? "1 item" : $"{count} items";
        }

        /// <summary>Formats a sign caption from the first line of captured text.</summary>
        private static string FormatSignCaption(TagCompound? data)
        {
            // --- Empty signs still need a type label; otherwise show the first text line.

            if (data is null || !data.ContainsKey("text"))
                return "Sign";

            string text = data.GetString("text") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
                return "Sign";

            string firstLine = text.Replace('\r', '\n');
            int newline = firstLine.IndexOf('\n');
            if (newline >= 0)
                firstLine = firstLine[..newline];

            firstLine = firstLine.Trim();
            return string.IsNullOrEmpty(firstLine) ? "Sign" : TruncateCaption(firstLine);
        }

        /// <summary>Turns a Terraria TE FullName into a short spaced label (e.g. TEItemFrame → Item Frame).</summary>
        private static string FormatVanillaTypeLabel(string fullName)
        {
            // --- Strip Terraria: and TE prefixes, then insert spaces before capitals.

            string leaf = fullName;
            int colon = leaf.LastIndexOf(':');
            if (colon >= 0 && colon + 1 < leaf.Length)
                leaf = leaf[(colon + 1)..];

            if (leaf.StartsWith("TE", StringComparison.Ordinal) && leaf.Length > 2)
                leaf = leaf[2..];

            return SpacePascalCase(leaf);
        }

        /// <summary>Formats a mod or unknown FullName for the badge caption.</summary>
        private static string FormatModOrUnknownLabel(string fullName)
        {
            // --- Prefer Mod:Name display form; fall back to the last path segment.

            if (string.IsNullOrWhiteSpace(fullName))
                return "Entity";

            string display = ContentNameResolver.FormatContentDisplayName(fullName.Trim());
            int colon = display.LastIndexOf(':');
            if (colon >= 0 && colon + 1 < display.Length)
            {
                string mod = display[..colon];
                string leaf = SpacePascalCase(display[(colon + 1)..]);
                return TruncateCaption($"{mod}:{leaf}");
            }

            return TruncateCaption(SpacePascalCase(display));
        }

        /// <summary>Counts loadable identity slots in a chest-style items list.</summary>
        private static int CountIdentitySlots(TagCompound? data)
        {
            // --- Best-effort count; malformed lists read as empty.

            if (data is null || !data.ContainsKey("items"))
                return 0;

            try
            {
                IList<TagCompound> slots = data.GetList<TagCompound>("items");
                int count = 0;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (PayloadEntityHandlers.TryLoadIdentityItem(slots[i], out Item loaded) && !loaded.IsAir)
                        count++;
                }

                return count;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>Truncates caption text to a preview-friendly length with an ellipsis.</summary>
        private static string TruncateCaption(string text, int maxChars = 24)
        {
            // --- Keep badges compact over multitile hosts.

            if (string.IsNullOrEmpty(text) || text.Length <= maxChars)
                return text;

            return text[..(maxChars - 1)] + "…";
        }

        /// <summary>Inserts spaces between PascalCase segments for readable labels.</summary>
        private static string SpacePascalCase(string value)
        {
            // --- ItemFrame → Item Frame; leave already-spaced strings alone.

            if (string.IsNullOrEmpty(value) || value.Contains(' '))
                return value;

            var chars = new char[value.Length * 2];
            int n = 0;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(value[i - 1]))
                    chars[n++] = ' ';
                chars[n++] = c;
            }

            return new string(chars, 0, n);
        }

        /// <summary>Computes a stable FNV-1a 32-bit hash of a UTF-16 string.</summary>
        private static uint Fnv1a32(string value)
        {
            // --- Deterministic across sessions; not String.GetHashCode (randomized).

            const uint Offset = 2166136261u;
            const uint Prime = 16777619u;
            uint hash = Offset;
            for (int i = 0; i < value.Length; i++)
            {
                hash ^= value[i];
                hash *= Prime;
            }

            return hash;
        }

        /// <summary>Resolves a host-tile drop icon from a live world cell when the payload origin cell is empty.</summary>
        public static bool TryResolveFromWorldTile(int worldX, int worldY, out int itemType)
        {
            // --- Live-host markers often lack OriginCell; read Main.tile and styled drop instead.

            itemType = 0;
            if (!WorldGen.InWorld(worldX, worldY))
                return false;

            Tile tile = Main.tile[worldX, worldY];
            if (!tile.HasTile)
                return false;

            int style = 0;
            int alternate = 0;
            TileObjectData.GetTileInfo(tile, ref style, ref alternate);
            int drop = TileLoader.GetItemDropFromTypeAndStyle(tile.TileType, style);
            if (drop <= 0)
                return false;

            itemType = drop;
            return true;
        }
    }
}
