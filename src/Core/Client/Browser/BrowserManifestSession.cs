using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.Server;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>Holds the Manifest tab data for the open browser session.</summary>
    internal static class BrowserManifestSession
    {
        internal const int PageSize = 20;

        private static Manifest _manifest = new([], []);
        private static string _playerName = string.Empty;
        private static string _searchText = string.Empty;
        private static List<ManifestEntry>? _filtered;
        private static int _page;
        private static int _revision;

        public static Manifest Current => _manifest;
        public static string PlayerName => _playerName;
        public static int Page => _page;
        public static int Revision => _revision;

        public static int PageCount
        {
            get
            {
                int count = FilteredEntries().Count;
                if (count <= 0)
                    return 1;

                return (count + PageSize - 1) / PageSize;
            }
        }

        /// <summary>Clears cached manifest data when the browser closes.</summary>
        public static void Clear()
        {
            // --- Drop entries, page, and pending state.
            _manifest = new Manifest([], []);
            _playerName = string.Empty;
            _searchText = string.Empty;
            _filtered = null;
            _page = 0;
            _revision++;
        }

        /// <summary>Filters Manifest rows by item name.</summary>
        public static void SetSearch(string text)
        {
            // --- Store the needle, reset to the first page, and bump the revision.
            _searchText = text ?? string.Empty;
            _filtered = null;
            _page = 0;
            _revision++;
        }

        /// <summary>Requests a fresh manifest for the selected projection.</summary>
        public static void Request(Projection? projection)
        {
            // --- Single-player builds immediately; multiplayer waits for the structured response.

            _revision++;

            if (projection is not { IsDefined: true, HasPayload: true })
            {
                Receive(new Manifest([], []), Main.LocalPlayer?.name ?? string.Empty);
                return;
            }

            Mod mod = ModContent.GetInstance<TheArchitectsBlueprintMod>()!;
            PasteManifestNetworking.RequestGui(mod, projection);
        }

        /// <summary>Stores a built manifest and clamps the current page.</summary>
        public static void Receive(Manifest manifest, string playerName)
        {
            // --- Replace the cache, then keep the page inside the new range.
            _manifest = manifest ?? new Manifest([], []);
            _playerName = playerName ?? string.Empty;
            _filtered = null;
            if (_page >= PageCount)
                _page = Math.Max(0, PageCount - 1);
            _revision++;
        }

        /// <summary>Moves the Manifest tab to another page when it exists.</summary>
        public static void SetPage(int page)
        {
            // --- Clamp to the available page range.
            _page = Math.Clamp(page, 0, PageCount - 1);
            _revision++;
        }

        /// <summary>Returns the entries on the current Manifest page.</summary>
        public static IReadOnlyList<ManifestEntry> CurrentPageEntries()
        {
            // --- Slice the filtered list by the 20-entry page size.
            IReadOnlyList<ManifestEntry> filtered = FilteredEntries();
            int start = _page * PageSize;
            if (start >= filtered.Count)
                return [];

            int count = Math.Min(PageSize, filtered.Count - start);
            var page = new List<ManifestEntry>(count);
            for (int i = 0; i < count; i++)
                page.Add(filtered[start + i]);

            return page;
        }

        /// <summary>Returns manifest entries whose names match the current search.</summary>
        private static List<ManifestEntry> FilteredEntries()
        {
            // --- Empty search keeps every entry; otherwise match the item name.
            if (_filtered is not null)
                return _filtered;

            if (string.IsNullOrWhiteSpace(_searchText))
            {
                _filtered = [.. _manifest.Entries];
                return _filtered;
            }

            string needle = _searchText.Trim();
            _filtered = [];
            for (int i = 0; i < _manifest.Entries.Count; i++)
            {
                ManifestEntry entry = _manifest.Entries[i];
                if (!string.IsNullOrWhiteSpace(entry.MainName)
                    && entry.MainName.Contains(needle, StringComparison.OrdinalIgnoreCase))
                    _filtered.Add(entry);
            }

            return _filtered;
        }

        /// <summary>Prints the current Manifest page to chat.</summary>
        public static void PrintCurrentPage()
        {
            // --- Format only the visible page, up to 20 entries.
            ManifestPrinter.PrintGuiPage(new Manifest(FilteredEntries(), _manifest.Unresolved), _playerName, _page, PageSize);
        }

        /// <summary>Builds a plain-text dump of the whole manifest for the clipboard.</summary>
        public static string FormatClipboardText()
        {
            // --- Write every entry as name, storage, and current/total.
            var builder = new StringBuilder();
            builder.AppendLine(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.Header"));
            for (int i = 0; i < _manifest.Entries.Count; i++)
            {
                ManifestEntry entry = _manifest.Entries[i];
                builder.Append(entry.MainName);
                builder.Append(" | ");
                builder.Append(FormatStorage(entry, _playerName));
                builder.Append(" | ");
                builder.Append(entry.AvailableCount);
                builder.Append('/');
                builder.Append(entry.TotalCount);
                builder.AppendLine();
            }

            return builder.ToString();
        }

        /// <summary>Formats the first contributing source as a player name or chest label.</summary>
        public static string FormatStorage(ManifestEntry entry, string playerName)
        {
            // --- Empty sources stay as a dash; player sources use the owner name.
            if (entry.Sources.Count == 0)
                return "—";

            ManifestInventorySource source = entry.Sources[0];
            if (source.IsPlayer)
                return string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;

            return Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.ChestStorage");
        }

        /// <summary>Writes a structured manifest to a packet or local cache.</summary>
        public static void Write(BinaryWriter writer, Manifest manifest, string playerName)
        {
            // --- Player name, unresolved lines, then every entry and its sources.
            writer.Write(playerName ?? string.Empty);
            writer.Write(manifest.Unresolved.Count);
            for (int i = 0; i < manifest.Unresolved.Count; i++)
                writer.Write(manifest.Unresolved[i] ?? string.Empty);

            writer.Write(manifest.Entries.Count);
            for (int i = 0; i < manifest.Entries.Count; i++)
            {
                ManifestEntry entry = manifest.Entries[i];
                writer.Write(entry.MainName ?? string.Empty);
                writer.Write(entry.ToolItemId);
                writer.Write(entry.ConsumableItemId);
                writer.Write(entry.TotalCount);
                writer.Write(entry.AvailableCount);
                writer.Write(entry.MissingCount);
                writer.Write(entry.ToolAvailableCount);
                writer.Write(entry.ToolMissingCount);
                writer.Write(entry.Sources.Count);
                for (int s = 0; s < entry.Sources.Count; s++)
                {
                    ManifestInventorySource source = entry.Sources[s];
                    writer.Write(source.IsPlayer);
                    writer.Write(source.IconItemId);
                    writer.Write(source.ChestX);
                    writer.Write(source.ChestY);
                }
            }
        }

        /// <summary>Reads a structured manifest from a packet.</summary>
        public static void Read(BinaryReader reader)
        {
            // --- Rebuild entries and sources, then store them in the GUI cache.
            string playerName = reader.ReadString();
            int unresolvedCount = reader.ReadInt32();
            if (unresolvedCount < 0 || unresolvedCount > 100_000)
                throw new InvalidDataException("Invalid manifest unresolved count.");

            var unresolved = new List<string>(unresolvedCount);
            for (int i = 0; i < unresolvedCount; i++)
                unresolved.Add(reader.ReadString());

            int entryCount = reader.ReadInt32();
            if (entryCount < 0 || entryCount > 100_000)
                throw new InvalidDataException("Invalid manifest entry count.");

            var entries = new List<ManifestEntry>(entryCount);
            for (int i = 0; i < entryCount; i++)
            {
                string mainName = reader.ReadString();
                int toolItemId = reader.ReadInt32();
                int consumableItemId = reader.ReadInt32();
                int total = reader.ReadInt32();
                int available = reader.ReadInt32();
                int missing = reader.ReadInt32();
                int toolAvailable = reader.ReadInt32();
                int toolMissing = reader.ReadInt32();
                int sourceCount = reader.ReadInt32();
                if (sourceCount < 0 || sourceCount > 1024)
                    throw new InvalidDataException("Invalid manifest source count.");

                var sources = new List<ManifestInventorySource>(sourceCount);
                for (int s = 0; s < sourceCount; s++)
                {
                    sources.Add(new ManifestInventorySource(
                        reader.ReadBoolean(),
                        reader.ReadInt32(),
                        reader.ReadInt32(),
                        reader.ReadInt32()));
                }

                entries.Add(new ManifestEntry(
                    mainName,
                    toolItemId,
                    consumableItemId,
                    total,
                    available,
                    missing,
                    toolAvailable,
                    toolMissing,
                    sources));
            }

            Receive(new Manifest(entries, unresolved), playerName);
        }
    }
}
