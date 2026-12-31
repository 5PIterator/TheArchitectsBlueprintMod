using System;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>Formats paste manifests for chat; clients request authoritative builds instead of loading maps.</summary>
    internal static class ManifestPrinter
    {
        public static readonly Color HeaderColor = new(135, 206, 250);
        public static readonly Color OkColor = new(144, 238, 144);
        public static readonly Color MissingColor = new(255, 160, 122);
        public static readonly Color WarningColor = new(255, 215, 0);

        private const int MainWidth = 35;
        private const string CellSeparator = " | ";
        internal const string ChatTagName = "tabmanifest";

        private static int CachedPageCount;
        private static Manifest? CachedManifest;
        private static string CachedPlayerName = string.Empty;
        private static int CachedGuiPageSize;

        /// <summary>Number of pages in the last received manifest (0 when empty).</summary>
        internal static int CachedTotalPages => CachedPageCount;

        /// <summary>Writes one manifest line to local chat and queues it for the batched mod info log.</summary>
        public static void EmitLocal(string message, Color color)
        {
            // --- Immediate single-line path for errors; paged manifests use EmitPage instead.

            Main.NewText(message, color);
            TABLog.Info(
                message,
                TABLog.ManifestCategory,
                chatColor: color,
                ownerPlayer: null,
                echoToChat: false);
        }

        /// <summary>Prints one cached Manifest GUI page from a chat paging tag.</summary>
        public static void PrintPage(int page)
        {
            // --- Reuse the last printed GUI page cache.
            if (CachedManifest is not Manifest cached || CachedGuiPageSize <= 0)
                return;

            PrintGuiPage(cached, CachedPlayerName, page - 1, CachedGuiPageSize);
        }

        /// <summary>Prints one Manifest GUI page of up to <paramref name="pageSize"/> entries to chat.</summary>
        public static void PrintGuiPage(Manifest manifest, string playerName, int page, int pageSize)
        {
            // --- Format the visible page only, then send it as one chat message.

            if (manifest is null)
                return;

            CachedManifest = manifest;
            CachedPlayerName = playerName ?? string.Empty;
            CachedGuiPageSize = Math.Max(1, pageSize);

            int safeSize = CachedGuiPageSize;
            int pageCount = Math.Max(1, (manifest.Entries.Count + safeSize - 1) / safeSize);
            CachedPageCount = pageCount;
            int safePage = Math.Clamp(page, 0, pageCount - 1);
            int start = safePage * safeSize;
            int end = Math.Min(manifest.Entries.Count, start + safeSize);

            var builder = new StringBuilder(512);
            builder.Append(WrapWithColorTag(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.Header"),
                HeaderColor));

            if (manifest.IsEmpty)
            {
                builder.Append('\n');
                builder.Append(WrapWithColorTag(
                    Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.Empty"),
                    OkColor));
                Main.NewText(builder.ToString());
                return;
            }

            builder.Append('\n');
            builder.Append(WrapWithColorTag(FormatHeaderRow(), HeaderColor));
            for (int i = start; i < end; i++)
            {
                ManifestEntry entry = manifest.Entries[i];
                Color color = entry.MissingCount > 0 || entry.ToolMissingCount > 0
                    ? MissingColor
                    : OkColor;
                builder.Append('\n');
                builder.Append(WrapWithColorTag(FormatEntry(entry, playerName), color));
            }

            if (safePage + 1 < pageCount)
            {
                builder.Append('\n');
                builder.Append('[').Append(ChatTagName).Append(':').Append(safePage + 2).Append(']');
            }
            else if (pageCount > 1)
            {
                builder.Append('\n');
                builder.Append(WrapWithColorTag(
                    Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.PageEnd", safePage + 1, pageCount),
                    HeaderColor));
            }

            Main.NewText(builder.ToString());
        }

        /// <summary>Formats the unpadded column header row for the manifest table.</summary>
        private static string FormatHeaderRow()
        {
            // --- Short locale labels joined with the same separators as data rows.

            return JoinRow(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.ColItems"),
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.ColQty"),
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.ColMissing"),
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.ColMain"),
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.ColSources"));
        }

        /// <summary>Formats one material row as pipe-separated cells without space padding.</summary>
        private static string FormatEntry(ManifestEntry entry, string playerName)
        {
            // --- Items | Qty | Missing | Main | Sources; paired missing only when tool and ammo differ.

            int total = entry.TotalCount;
            int available = entry.AvailableCount;

            return JoinRow(
                FormatItemsCell(entry),
                Language.GetTextValue(
                    "Mods.TheArchitectsBlueprintMod.UI.Manifest.EntryQty",
                    available,
                    total),
                FormatMissingCell(entry),
                Ellipsize(entry.MainName ?? string.Empty, MainWidth),
                FormatSourcesCell(entry, playerName));
        }

        /// <summary>Builds the items cell as adjacent tool+ammo tags or a single item tag, without stacks.</summary>
        private static string FormatItemsCell(ManifestEntry entry)
        {
            // --- Qty owns the count; tags stay stackless so ammo is not shown twice.

            if (entry.HasDistinctTool)
                return $"{FormatItemTag(entry.ToolItemId)}{FormatItemTag(entry.ConsumableItemId)}";

            return FormatItemTag(entry.ItemId);
        }

        /// <summary>Formats missing as tool+ammo pairs only when those items differ.</summary>
        private static string FormatMissingCell(ManifestEntry entry)
        {
            // --- Single-item rows need one missing group; wand rows keep tool then ammo.

            if (entry.HasDistinctTool)
            {
                return Language.GetTextValue(
                    "Mods.TheArchitectsBlueprintMod.UI.Manifest.EntryMissingPaired",
                    entry.ToolMissingCount,
                    entry.MissingCount);
            }

            return Language.GetTextValue(
                "Mods.TheArchitectsBlueprintMod.UI.Manifest.EntryMissing",
                entry.MissingCount);
        }

        /// <summary>Joins inventory sources into a single comma-separated sources cell.</summary>
        private static string FormatSourcesCell(ManifestEntry entry, string playerName)
        {
            // --- Empty sources stay blank so the trailing pipe still marks the column.

            if (entry.Sources.Count == 0)
                return string.Empty;

            var builder = new StringBuilder(64);
            for (int i = 0; i < entry.Sources.Count; i++)
            {
                if (i > 0)
                    builder.Append(',');
                builder.Append(FormatSource(entry.Sources[i], playerName));
            }

            return builder.ToString();
        }

        /// <summary>Formats a contributing inventory as the player name or a chest item tag.</summary>
        private static string FormatSource(ManifestInventorySource source, string playerName)
        {
            // --- Player inventories show the owner name; chests show their container item tag.

            if (source.IsPlayer)
                return string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;

            return FormatItemTag(source.IconItemId);
        }

        /// <summary>Joins cells with the table separator, keeping empty trailing cells.</summary>
        private static string JoinRow(params string[] cells)
        {
            // --- Pipe-separate every cell in order, including a blank sources cell.

            return string.Join(CellSeparator, cells);
        }

        /// <summary>Truncates text with an ellipsis when it exceeds the character limit.</summary>
        private static string Ellipsize(string text, int width)
        {
            // --- Cap Main names by character count; do not pad.

            text ??= string.Empty;
            if (width <= 0)
                return string.Empty;

            if (text.Length <= width)
                return text;

            if (width <= 3)
                return text[..width];

            return text[..(width - 3)] + "...";
        }

        /// <summary>Formats a stackless item chat tag for the given item id.</summary>
        private static string FormatItemTag(int itemId)
        {
            // --- Manifest qty already carries counts; tags only identify the item.

            if (itemId <= ItemID.None)
                return "[i:0]";

            return $"[i:{itemId}]";
        }

        /// <summary>Wraps plain text in a vanilla color chat tag.</summary>
        private static string WrapWithColorTag(string text, Color color)
        {
            // --- Nested [i:id] tags parse inside the colored span.

            return $"[c/{color.R:X2}{color.G:X2}{color.B:X2}:{text}]";
        }
    }
}
