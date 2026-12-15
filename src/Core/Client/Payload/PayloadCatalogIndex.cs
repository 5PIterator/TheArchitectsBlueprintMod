using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>Remembers payload list rows so an unchanged file is not parsed again.</summary>
    internal sealed class PayloadCatalogIndex
    {
        public const string FileName = "browser-catalog.json";

        private readonly Dictionary<string, Row> _rows;

        private PayloadCatalogIndex(Dictionary<string, Row> rows) => _rows = rows;

        /// <summary>Loads the index beside the payload files, or an empty index when the file is missing or unreadable.</summary>
        public static PayloadCatalogIndex Load(string directory)
        {
            // --- Parse the cache file; a broken cache is discarded and rebuilt from the files.
            var rows = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
            string path = Path.Combine(directory, FileName);
            if (!File.Exists(path))
                return new PayloadCatalogIndex(rows);

            try
            {
                JObject root = JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
                if (root["entries"] is not JArray entries)
                    return new PayloadCatalogIndex(rows);

                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i] is not JObject obj || !Row.TryRead(obj, out Row row))
                        continue;
                    rows[row.FileName] = row;
                }
            }
            catch (Exception)
            {
                return new PayloadCatalogIndex(new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase));
            }

            return new PayloadCatalogIndex(rows);
        }

        /// <summary>Returns the cached row when the file name, length, and write time still match.</summary>
        public bool TryTake(string fileName, long length, long writeUtc, string fullPath, out PayloadImportListEntry entry)
        {
            // --- Reject a stale row so the caller reads the file and replaces it.
            entry = default;
            if (!_rows.TryGetValue(fileName, out Row? row) || row.Length != length || row.WriteUtc != writeUtc)
                return false;

            entry = row.ToEntry(fullPath);
            return true;
        }

        /// <summary>Stores the list row for this file's current length and write time.</summary>
        public void Remember(string fileName, long length, long writeUtc, PayloadImportListEntry entry)
        {
            // --- Replace any older row for the same file name.
            _rows[fileName] = Row.From(fileName, length, writeUtc, entry);
        }

        /// <summary>Removes rows whose files are no longer in the directory.</summary>
        public bool DropExcept(HashSet<string> fileNames)
        {
            // --- Collect stale keys first so the dictionary can be edited safely.
            var stale = new List<string>();
            foreach (string key in _rows.Keys)
            {
                if (!fileNames.Contains(key))
                    stale.Add(key);
            }

            for (int i = 0; i < stale.Count; i++)
                _rows.Remove(stale[i]);

            return stale.Count > 0;
        }

        /// <summary>Writes the index, ignoring a failure so browsing still works.</summary>
        public void Save(string directory)
        {
            // --- The index is a cache; the next open rebuilds it if this write fails.
            try
            {
                var entries = new JArray();
                foreach (Row row in _rows.Values)
                    entries.Add(row.ToJson());

                var root = new JObject { ["entries"] = entries };
                File.WriteAllText(Path.Combine(directory, FileName), root.ToString(Formatting.Indented), Encoding.UTF8);
            }
            catch (Exception)
            {
            }
        }

        private sealed class Row
        {
            public string FileName { get; init; } = string.Empty;
            public long Length { get; init; }
            public long WriteUtc { get; init; }
            public string DisplayName { get; init; } = string.Empty;
            public bool IsValid { get; init; }
            public string PlayerName { get; init; } = PayloadMetadata.UnknownPlayer;
            public int Width { get; init; }
            public int Height { get; init; }
            public string? CreatedUtc { get; init; }
            public string? ModVersion { get; init; }
            public string? TerrariaVersion { get; init; }
            public IReadOnlyList<string>? ModsLoaded { get; init; }
            public bool IsLegacy { get; init; }
            public string? ErrorSummary { get; init; }
            public byte[]? ThumbnailPng { get; init; }

            /// <summary>Copies a list entry into a cache row.</summary>
            public static Row From(string fileName, long length, long writeUtc, PayloadImportListEntry entry)
            {
                // --- Keep the identity fields and the thumbnail; the modified line is recomputed on read.
                return new Row
                {
                    FileName = fileName,
                    Length = length,
                    WriteUtc = writeUtc,
                    DisplayName = entry.DisplayName,
                    IsValid = entry.IsValid,
                    PlayerName = entry.PlayerName,
                    Width = entry.Width,
                    Height = entry.Height,
                    CreatedUtc = entry.CreatedUtc,
                    ModVersion = entry.ModVersion,
                    TerrariaVersion = entry.TerrariaVersion,
                    ModsLoaded = entry.ModsLoaded,
                    IsLegacy = entry.IsLegacy,
                    ErrorSummary = entry.ErrorSummary,
                    ThumbnailPng = entry.ThumbnailPng,
                };
            }

            /// <summary>Reads one index object, returning false when the file name or stamps are missing.</summary>
            public static bool TryRead(JObject obj, out Row row)
            {
                // --- Require the cache key; optional display fields fall back to empty.
                row = new Row();
                if (obj["file"] is not { Type: JTokenType.String } fileToken)
                    return false;
                string? fileName = fileToken.Value<string>();
                if (string.IsNullOrWhiteSpace(fileName))
                    return false;
                if (obj["length"] is not { Type: JTokenType.Integer } lengthToken)
                    return false;
                if (obj["writeUtc"] is not { Type: JTokenType.Integer } writeToken)
                    return false;

                IReadOnlyList<string>? mods = null;
                if (obj["modsLoaded"] is JArray modsArray && modsArray.Count > 0)
                {
                    var list = new List<string>(modsArray.Count);
                    for (int i = 0; i < modsArray.Count; i++)
                    {
                        if (modsArray[i].Type != JTokenType.String)
                            continue;
                        string? name = modsArray[i].Value<string>();
                        if (!string.IsNullOrEmpty(name))
                            list.Add(name);
                    }

                    if (list.Count > 0)
                        mods = list;
                }

                byte[]? thumbnail = null;
                if (obj["thumbnail"] is { Type: JTokenType.String } thumbToken)
                {
                    string? encoded = thumbToken.Value<string>();
                    if (!string.IsNullOrEmpty(encoded))
                    {
                        try
                        {
                            thumbnail = Convert.FromBase64String(encoded);
                        }
                        catch (FormatException)
                        {
                            thumbnail = null;
                        }
                    }
                }

                row = new Row
                {
                    FileName = fileName,
                    Length = lengthToken.Value<long>(),
                    WriteUtc = writeToken.Value<long>(),
                    DisplayName = StringOrEmpty(obj, "displayName"),
                    IsValid = obj["valid"] is { Type: JTokenType.Boolean } valid && valid.Value<bool>(),
                    PlayerName = StringOrEmpty(obj, "playerName"),
                    Width = IntOrZero(obj, "width"),
                    Height = IntOrZero(obj, "height"),
                    CreatedUtc = StringOrNull(obj, "createdUtc"),
                    ModVersion = StringOrNull(obj, "modVersion"),
                    TerrariaVersion = StringOrNull(obj, "terrariaVersion"),
                    ModsLoaded = mods,
                    IsLegacy = obj["legacy"] is { Type: JTokenType.Boolean } legacy && legacy.Value<bool>(),
                    ErrorSummary = StringOrNull(obj, "error"),
                    ThumbnailPng = thumbnail,
                };
                return true;
            }

            /// <summary>Rebuilds a list entry using the live path and the file's current modified line.</summary>
            public PayloadImportListEntry ToEntry(string fullPath)
            {
                // --- Modified text comes from the file clock so the cache does not freeze a display stamp.
                return new PayloadImportListEntry(
                    DisplayName,
                    fullPath,
                    IsValid,
                    string.IsNullOrWhiteSpace(PlayerName) ? PayloadMetadata.UnknownPlayer : PlayerName,
                    Width,
                    Height,
                    CreatedUtc,
                    PayloadMetadata.FormatModifiedLine(fullPath),
                    ModVersion,
                    TerrariaVersion,
                    ModsLoaded,
                    IsLegacy,
                    ErrorSummary,
                    ThumbnailPng);
            }

            /// <summary>Writes one cache row.</summary>
            public JObject ToJson()
            {
                // --- Store the thumbnail as base64 and omit it when the file has none.
                var obj = new JObject
                {
                    ["file"] = FileName,
                    ["length"] = Length,
                    ["writeUtc"] = WriteUtc,
                    ["displayName"] = DisplayName,
                    ["valid"] = IsValid,
                    ["playerName"] = PlayerName,
                    ["width"] = Width,
                    ["height"] = Height,
                    ["legacy"] = IsLegacy,
                };
                if (!string.IsNullOrEmpty(CreatedUtc))
                    obj["createdUtc"] = CreatedUtc;
                if (!string.IsNullOrEmpty(ModVersion))
                    obj["modVersion"] = ModVersion;
                if (!string.IsNullOrEmpty(TerrariaVersion))
                    obj["terrariaVersion"] = TerrariaVersion;
                if (!string.IsNullOrEmpty(ErrorSummary))
                    obj["error"] = ErrorSummary;
                if (ModsLoaded is { Count: > 0 })
                {
                    var mods = new JArray();
                    for (int i = 0; i < ModsLoaded.Count; i++)
                        mods.Add(ModsLoaded[i]);
                    obj["modsLoaded"] = mods;
                }

                if (ThumbnailPng is { Length: > 0 })
                    obj["thumbnail"] = Convert.ToBase64String(ThumbnailPng);
                return obj;
            }

            private static string StringOrEmpty(JObject obj, string name) =>
                obj[name] is { Type: JTokenType.String } token ? token.Value<string>() ?? string.Empty : string.Empty;

            private static string? StringOrNull(JObject obj, string name)
            {
                if (obj[name] is not { Type: JTokenType.String } token)
                    return null;
                string? value = token.Value<string>();
                return string.IsNullOrEmpty(value) ? null : value;
            }

            private static int IntOrZero(JObject obj, string name) =>
                obj[name] is { Type: JTokenType.Integer } token ? token.Value<int>() : 0;
        }
    }
}
