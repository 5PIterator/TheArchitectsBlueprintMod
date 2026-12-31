using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>One payload file entry for the import dialog (no UI).</summary>
    public readonly record struct PayloadImportListEntry(
        string DisplayName,
        string FullPath,
        bool IsValid = true,
        string PlayerName = PayloadMetadata.UnknownPlayer,
        int Width = 0,
        int Height = 0,
        string? CreatedUtc = null,
        string? ModifiedUtc = null,
        string? ModVersion = null,
        string? TerrariaVersion = null,
        IReadOnlyList<string>? ModsLoaded = null,
        bool IsLegacy = false,
        string? ErrorSummary = null,
        byte[]? ThumbnailPng = null)
    {
        /// <summary>Lists every payload file from catalog stamps and header reads.</summary>
        internal static IReadOnlyList<PayloadImportListEntry> DiscoverInDirectory(string directory)
        {
            // --- Reuse a matching catalog row. On a miss, read the file header and never the payload body.

            if (!Directory.Exists(directory))
                return [];

            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string pattern in new[] { $"*{PayloadMetadata.TabExtension}", $"*{PayloadMetadata.LegacyJsonExtension}" })
            {
                foreach (string path in Directory.EnumerateFiles(directory, pattern))
                    paths.Add(path);
            }

            PayloadCatalogIndex index = PayloadCatalogIndex.Load(directory);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var entries = new List<PayloadImportListEntry>();
            bool dirty = false;
            foreach (string path in paths.OrderByDescending(File.GetLastWriteTimeUtc))
            {
                string fileName = Path.GetFileName(path);
                if (string.Equals(fileName, PayloadCatalogIndex.FileName, StringComparison.OrdinalIgnoreCase))
                    continue;

                seen.Add(fileName);
                long length = 0;
                long writeUtc = 0;
                bool stamped = false;
                try
                {
                    var info = new FileInfo(path);
                    length = info.Length;
                    writeUtc = info.LastWriteTimeUtc.Ticks;
                    stamped = true;
                }
                catch (Exception)
                {
                    stamped = false;
                }

                if (stamped && index.TryTake(fileName, length, writeUtc, path, out PayloadImportListEntry cached))
                {
                    entries.Add(cached with { ThumbnailPng = null });
                    continue;
                }

                TryRead(path, out PayloadImportListEntry entry, out _, includeThumbnail: false);
                entries.Add(entry);
                if (!stamped)
                    continue;

                index.Remember(fileName, length, writeUtc, entry);
                dirty = true;
            }

            if (index.DropExcept(seen))
                dirty = true;
            if (dirty)
                index.Save(directory);

            return entries;
        }

        /// <summary>Reads list metadata from a payload file. Thumbnails stay off unless a visible row asks for them.</summary>
        internal static bool TryRead(string fullPath, out PayloadImportListEntry entry, out string? error, bool includeThumbnail = true)
        {
            // --- Header-only metadata. A list row never loads payload cells.

            string fileStem = PayloadMetadata.FileStemFromName(Path.GetFileName(fullPath));
            string modified = PayloadMetadata.FormatModifiedLine(fullPath);

            if (PayloadMetadata.IsJsonPath(fullPath))
                return TryReadJson(fullPath, fileStem, modified, includeThumbnail, out entry, out error);

            try
            {
                using FileStream stream = File.OpenRead(fullPath);
                if (!PayloadTagIO.TryReadDocumentInfo(stream, out PayloadDocumentInfo docInfo, out error))
                {
                    entry = Invalid(fileStem, fullPath, modified, $"Invalid TAB file | {modified}");
                    return false;
                }

                entry = new PayloadImportListEntry(
                    PayloadMetadata.ResolveProjectName(docInfo.ProjectName, fileStem),
                    fullPath,
                    true,
                    PayloadMetadata.ResolvePlayerName(docInfo.PlayerName),
                    docInfo.Width,
                    docInfo.Height,
                    docInfo.CreatedUtc,
                    modified,
                    docInfo.ModVersion,
                    docInfo.TerrariaVersion,
                    docInfo.ModsLoaded,
                    ThumbnailPng: includeThumbnail ? docInfo.ThumbnailPng : null);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                entry = Invalid(fileStem, fullPath, modified, $"Read error | {modified}");
                return false;
            }
        }

        /// <summary>Loads the thumbnail bytes for one payload file when a visible row needs them.</summary>
        internal static byte[]? TryLoadThumbnail(string fullPath)
        {
            // --- Read the same header as the list row, then keep only the thumbnail.

            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
                return null;

            if (!TryRead(fullPath, out PayloadImportListEntry entry, out _, includeThumbnail: true))
                return null;

            return entry.ThumbnailPng is { Length: > 0 } png ? png : null;
        }

        private static PayloadImportListEntry Invalid(string displayName, string fullPath, string modified, string errorSummary) =>
            new(displayName, fullPath, false, ModifiedUtc: modified, ErrorSummary: errorSummary);

        /// <summary>Reads JSON list metadata from the file header and never loads the payload body.</summary>
        private static bool TryReadJson(
            string fullPath,
            string fileStem,
            string modified,
            bool includeThumbnail,
            out PayloadImportListEntry entry,
            out string? error)
        {
            // --- Stream the mirror header. A failed peek becomes an invalid row instead of a full-file parse.

            entry = default;
            error = null;

            try
            {
                PayloadDocumentInfo docInfo = default;
                bool headerRead = false;
                using (FileStream stream = File.OpenRead(fullPath))
                using (var text = new StreamReader(stream, Encoding.UTF8))
                {
                    headerRead = PayloadTagIO.TryPeekMirrorHeader(text, out docInfo, out error, out bool fallback);
                    if (!headerRead)
                    {
                        string reason = fallback
                            ? $"JSON payload header is incomplete | {modified}"
                            : $"Invalid JSON payload | {modified}";
                        entry = Invalid(fileStem, fullPath, modified, reason);
                        return false;
                    }
                }

                entry = new PayloadImportListEntry(
                    PayloadMetadata.ResolveProjectName(docInfo.ProjectName, fileStem),
                    fullPath,
                    docInfo.Width > 0 && docInfo.Height > 0,
                    PayloadMetadata.ResolvePlayerName(docInfo.PlayerName),
                    docInfo.Width,
                    docInfo.Height,
                    docInfo.CreatedUtc,
                    modified,
                    docInfo.ModVersion,
                    docInfo.TerrariaVersion,
                    docInfo.ModsLoaded,
                    IsLegacy: false,
                    ThumbnailPng: includeThumbnail ? docInfo.ThumbnailPng : null);
                return entry.IsValid;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                entry = Invalid(fileStem, fullPath, modified, $"Read error | {modified}");
                return false;
            }
        }
    }
}
