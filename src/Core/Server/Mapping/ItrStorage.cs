using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TheArchitectsBlueprintMod.Core.TileMapping
{
    /// <summary>
    /// Low-level .itr file parsing. Parses metadata+data wrapper and extracts item-first root.
    /// Used by ItrLoader and discovery config loaders.
    /// </summary>
    internal static class ItrFileProcessor
    {
        /// <summary>
        /// Parses a JSON file and invokes the callback with the data root and metadata. Requires metadata+data wrapper.
        /// </summary>
        public static void ProcessFile(string path, Action<JsonElement, InteractionMapMetadata> process)
        {
            var json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("metadata", out var metaEl) || !root.TryGetProperty("data", out var dataEl))
                throw new InvalidOperationException($"File lacks metadata+data wrapper: {path}");

            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var meta = JsonSerializer.Deserialize<InteractionMapMetadata>(metaEl.GetRawText(), opts)
                ?? throw new InvalidOperationException($"Invalid metadata in: {path}");
            process(dataEl, meta);
        }

        /// <summary>
        /// Gets the item-first root from a data element. Supports both data (direct) and data.itemInteractions (legacy).
        /// </summary>
        public static JsonElement? GetItemFirstRoot(JsonElement dataEl)
        {
            if (dataEl.TryGetProperty("itemInteractions", out var nested))
                return nested;
            if (dataEl.ValueKind == JsonValueKind.Object)
                return dataEl;
            return null;
        }
    }

    /// <summary>
    /// Ultimate authority for the CompiledMaps directory. Owns path resolution, loading at paste time,
    /// and the cached InteractionMap loaded from a unified InteractionMap document.
    /// </summary>
    /// <remarks>
    /// <para><b>Pipeline overview</b></para>
    /// <list type="number">
    ///   <item><b>Compile-time</b>: TileMappingSystem.Compile writes InteractionMap.itr and InteractionMap.itr.json.</item>
    ///   <item><b>Paste start</b>: PastingSystem calls PrepareForPaste, which ranks CompiledMaps unless <see cref="LoadPathOverride"/> is set.</item>
    ///   <item><b>Lookup</b>: Layers and PastingInventory use InteractionMapProvider.</item>
    ///   <item><b>Paste end</b>: When no operations remain, Release() clears the cache.</item>
    /// </list>
    /// </remarks>
    internal static class ItrStorage
    {
        private const string CompiledMapsDir = "CompiledMaps";
        private const string CompiledInteractionMapFileName = "InteractionMap.itr";
        private const string CompiledInteractionMapJsonFileName = "InteractionMap.itr.json";

        private static InteractionMap? _map;

        /// <summary>When set, paste loads this path instead of ranking files in CompiledMaps.</summary>
        internal static string? LoadPathOverride;

        private static bool _loadedAllTiles;
        private static bool _loadedAllWalls;
        private static HashSet<int>? _loadedTileIds;
        private static HashSet<int>? _loadedWallIds;

        /// <summary>
        /// Gets the CompiledMaps directory. Creates it if missing.
        /// </summary>
        public static string GetCompiledMapsDirectory()
        {
            var dir = Path.Combine(TileMappingSystem.GetModDirectory(), CompiledMapsDir);
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>
        /// Gets full path for a file in TheArchitectsBlueprintMod\CompiledMaps.
        /// </summary>
        public static string GetCompiledMapPath(string fileName) =>
            Path.Combine(GetCompiledMapsDirectory(), fileName);

        /// <summary>
        /// Gets full path for the compact compiled interaction map.
        /// </summary>
        public static string GetCompiledInteractionMapPath() =>
            GetCompiledMapPath(CompiledInteractionMapFileName);

        /// <summary>
        /// Gets full path for the readable compiled interaction map.
        /// </summary>
        public static string GetCompiledInteractionMapJsonPath() =>
            GetCompiledMapPath(CompiledInteractionMapJsonFileName);

        /// <summary>
        /// True when this game instance may load CompiledMaps from disk for paste
        /// (single-player, dedicated server, or listen-server host).
        /// </summary>
        internal static bool CanLoadPasteInteractionMaps() => TileMappingAuthority.UsesLocalMappingFilesystem();

        /// <summary>
        /// Prepares the interaction map for paste by loading only the given tile and wall IDs.
        /// Reuses the in-memory cache when it already covers the requested IDs.
        /// </summary>
        /// <param name="tileIds">Tile IDs to load from InteractionMap.itr. Null = load all.</param>
        /// <param name="wallIds">Wall IDs to load from InteractionMap.itr. Null = load all.</param>
        /// <returns>True when a map is loaded, or when this process does not load maps. False when a required load left no map.</returns>
        /// <remarks>Remote multiplayer clients do not load from disk; only single-player, dedicated server, or listen-server host.</remarks>
        public static bool PrepareForPaste(IReadOnlySet<int>? tileIds, IReadOnlySet<int>? wallIds)
        {
            // --- Skip disk I/O when the cached map already covers the requested tile/wall sets.

            if (!CanLoadPasteInteractionMaps())
                return true;

            if (InteractionMapProvider.Current is not null && CoversRequestedIds(tileIds, wallIds))
                return true;

            ClearLoadedCoverage();
            _map = null;
            InteractionMapProvider.Current = null;

            if (tileIds is null)
            {
                if (!TryLoadInteractionMap(null, wallIds))
                    return false;

                RememberCoverage(null, wallIds);
                return true;
            }

            var expandedTileIds = new HashSet<int>(tileIds);
            HashSet<int>? wallSet = wallIds is null ? null : new HashSet<int>(wallIds);
            if (!TryLoadInteractionMap(expandedTileIds, wallSet) || _map is null)
                return false;

            // Expand conversion bases and Echo/fake place targets, then reload the filtered map.
            bool expandedBases = ExpandTileIdsWithRequiredBases(expandedTileIds, _map);
            bool expandedFakes = ExpandTileIdsWithFakePlaceTargets(expandedTileIds, _map);
            if (expandedBases || expandedFakes)
            {
                _map = null;
                InteractionMapProvider.Current = null;
                if (!TryLoadInteractionMap(expandedTileIds, wallSet))
                    return false;
            }

            RememberCoverage(expandedTileIds, wallSet);
            TABLog.Info(
                $"Interaction map covers {expandedTileIds.Count} tile ids (payload + conversion bases + fakes).",
                "InteractionMap");
            return InteractionMapProvider.Current is not null;
        }

        /// <summary>True when the cached coverage already includes every requested tile and wall id.</summary>
        private static bool CoversRequestedIds(IReadOnlySet<int>? tileIds, IReadOnlySet<int>? wallIds)
        {
            // --- Full loads cover everything; filtered loads must contain each requested id.

            if (tileIds is null)
            {
                if (!_loadedAllTiles)
                    return false;
            }
            else if (!_loadedAllTiles)
            {
                if (_loadedTileIds is null)
                    return false;
                foreach (int id in tileIds)
                {
                    if (!_loadedTileIds.Contains(id))
                        return false;
                }
            }

            if (wallIds is null)
            {
                if (!_loadedAllWalls)
                    return false;
            }
            else if (!_loadedAllWalls)
            {
                if (_loadedWallIds is null)
                    return false;
                foreach (int id in wallIds)
                {
                    if (!_loadedWallIds.Contains(id))
                        return false;
                }
            }

            return true;
        }

        /// <summary>Records which tile/wall filters the current in-memory map satisfies.</summary>
        private static void RememberCoverage(IReadOnlySet<int>? tileIds, IReadOnlySet<int>? wallIds)
        {
            // --- Null filter means every main of that kind is present (Liquid/Wire/Paint always load).

            _loadedAllTiles = tileIds is null;
            _loadedAllWalls = wallIds is null;
            _loadedTileIds = tileIds is null ? null : new HashSet<int>(tileIds);
            _loadedWallIds = wallIds is null ? null : new HashSet<int>(wallIds);
        }

        /// <summary>Clears coverage tracking when the map is about to be replaced or released.</summary>
        private static void ClearLoadedCoverage()
        {
            _loadedAllTiles = false;
            _loadedAllWalls = false;
            _loadedTileIds = null;
            _loadedWallIds = null;
        }

        private enum CompiledMapFit
        {
            Failed = 0,
            Warning = 1,
            Compatible = 2,
            Exact = 3,
        }

        private enum VersionRelation
        {
            Equal,
            Older,
            Mismatch,
        }

        /// <summary>One compiled-map stem and how well its metadata matches the live game.</summary>
        private sealed class CompiledMapCandidate
        {
            public int Order;
            public string Stem = "";
            public string BinaryPath = "";
            public string JsonPath = "";
            public bool HasBinary;
            public bool HasJson;
            public bool BinarySchemaCurrent;
            public CompiledMapFit Fit;
            public DateTime GeneratedAt;
            public string Detail = "";
        }

        /// <summary>Loads the compiled interaction map from the override path, or the best file in CompiledMaps.</summary>
        private static bool TryLoadInteractionMap(IReadOnlySet<int>? tileIds, IReadOnlySet<int>? wallIds)
        {
            // --- A pinned path loads that file; otherwise rank every stem in CompiledMaps.

            if (!string.IsNullOrWhiteSpace(LoadPathOverride))
                return TryLoadPinnedPath(LoadPathOverride, tileIds, wallIds);

            return TryLoadBestCompiledMap(tileIds, wallIds);
        }

        /// <summary>Loads the binary map at the pinned path, then its JSON sibling.</summary>
        private static bool TryLoadPinnedPath(string configured, IReadOnlySet<int>? tileIds, IReadOnlySet<int>? wallIds)
        {
            // --- Resolve the override to a .itr / .itr.json pair and try the binary first.

            string trimmed = configured.Trim();
            string resolved = Path.IsPathRooted(trimmed)
                ? trimmed
                : Path.Combine(TileMappingSystem.GetModDirectory(), trimmed);

            string binaryPath;
            string jsonPath;
            if (resolved.EndsWith(".itr.json", StringComparison.OrdinalIgnoreCase))
            {
                jsonPath = resolved;
                binaryPath = resolved[..^5];
            }
            else if (resolved.EndsWith(".itr", StringComparison.OrdinalIgnoreCase))
            {
                binaryPath = resolved;
                jsonPath = resolved + ".json";
            }
            else
            {
                binaryPath = resolved + ".itr";
                jsonPath = resolved + ".itr.json";
            }

            TABLog.Info($"Loading interaction map binary='{binaryPath}' json='{jsonPath}'", "InteractionMap");

            if (!File.Exists(binaryPath))
            {
                TABLog.Info($"Compiled interaction map binary not found '{binaryPath}'. Trying JSON.", "InteractionMap");
            }
            else if (TryLoadBinaryFile(binaryPath, tileIds, wallIds, requireMatchingMods: true))
            {
                return true;
            }

            if (!File.Exists(jsonPath))
            {
                TABLog.Error(
                    $"Interaction map failed to load. Readable map not found '{jsonPath}'.",
                    "InteractionMap");
                return false;
            }

            return TryLoadJsonFile(jsonPath, tileIds, wallIds, warnOnModGap: true, failureIsError: true);
        }

        /// <summary>Ranks every stem in CompiledMaps and loads the best readable file.</summary>
        private static bool TryLoadBestCompiledMap(IReadOnlySet<int>? tileIds, IReadOnlySet<int>? wallIds)
        {
            // --- Group .itr and .itr.json by stem, rank metadata, then load from best to worst.

            string directory = GetCompiledMapsDirectory();
            string[] files;
            try
            {
                files = Directory.GetFiles(directory);
            }
            catch (Exception ex)
            {
                TABLog.Error($"Failed to read compiled maps directory '{directory}'.", ex, "InteractionMap");
                return false;
            }

            var stems = new Dictionary<string, (string? Binary, string? Json)>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (name.EndsWith(".itr.json", StringComparison.OrdinalIgnoreCase))
                {
                    string stem = name[..^".itr.json".Length];
                    if (stem.Length == 0)
                        continue;

                    stems.TryGetValue(stem, out var pair);
                    stems[stem] = (pair.Binary, files[i]);
                }
                else if (name.EndsWith(".itr", StringComparison.OrdinalIgnoreCase))
                {
                    string stem = name[..^".itr".Length];
                    if (stem.Length == 0)
                        continue;

                    stems.TryGetValue(stem, out var pair);
                    stems[stem] = (files[i], pair.Json);
                }
            }

            if (stems.Count == 0)
            {
                TABLog.Error($"Interaction map failed to load. No compiled maps in '{directory}'.", "InteractionMap");
                return false;
            }

            Mod? self = ModLoader.GetMod(global::TheArchitectsBlueprintMod.TheArchitectsBlueprintMod.ModInternalName);
            string currentModVersion = self?.Version?.ToString() ?? "";
            string currentTerrariaVersion = Main.versionNumber ?? "";
            List<string> currentMods = InteractionMapTagIO.CollectCurrentModNames();

            var candidates = new List<CompiledMapCandidate>(stems.Count);
            int order = 0;
            foreach (KeyValuePair<string, (string? Binary, string? Json)> entry in stems)
            {
                string binaryPath = entry.Value.Binary ?? Path.Combine(directory, entry.Key + ".itr");
                string jsonPath = entry.Value.Json ?? Path.Combine(directory, entry.Key + ".itr.json");
                candidates.Add(RankCompiledMap(
                    order++,
                    entry.Key,
                    binaryPath,
                    jsonPath,
                    entry.Value.Binary is not null,
                    entry.Value.Json is not null,
                    currentMods,
                    currentModVersion,
                    currentTerrariaVersion));
            }

            // Best fit first. Equal fits use the newer generatedAt, then directory order.
            candidates.Sort(static (a, b) =>
            {
                int byFit = b.Fit.CompareTo(a.Fit);
                if (byFit != 0)
                    return byFit;

                int byTime = b.GeneratedAt.CompareTo(a.GeneratedAt);
                if (byTime != 0)
                    return byTime;

                return a.Order.CompareTo(b.Order);
            });

            var notes = new List<string>();
            for (int i = 0; i < candidates.Count; i++)
            {
                CompiledMapCandidate candidate = candidates[i];
                if (candidate.Fit == CompiledMapFit.Failed)
                {
                    notes.Add($"{candidate.Stem}: {candidate.Detail}");
                    continue;
                }

                TABLog.Info(
                    $"Selected interaction map stem='{candidate.Stem}' fit={candidate.Fit}.",
                    "InteractionMap");
                if (TryLoadRankedCandidate(candidate, tileIds, wallIds))
                    return true;

                notes.Add($"{candidate.Stem}: {candidate.Detail}; file could not be loaded");
            }

            TABLog.Error(
                $"Interaction map failed to load. No usable file in '{directory}'. {string.Join(" | ", notes)}",
                "InteractionMap");
            return false;
        }

        /// <summary>Reads a stem's metadata and assigns Exact, Compatible, Warning, or Failed.</summary>
        private static CompiledMapCandidate RankCompiledMap(
            int order,
            string stem,
            string binaryPath,
            string jsonPath,
            bool hasBinary,
            bool hasJson,
            List<string> currentMods,
            string currentModVersion,
            string currentTerrariaVersion)
        {
            // --- Prefer JSON metadata, take schema from the binary, then compare mods and versions.

            var candidate = new CompiledMapCandidate
            {
                Order = order,
                Stem = stem,
                BinaryPath = binaryPath,
                JsonPath = jsonPath,
                HasBinary = hasBinary,
                HasJson = hasJson,
            };

            int schemaVersion = 0;
            bool binaryHeaderRead = false;
            string? binaryError = null;
            InteractionMapMetadata? binaryMeta = null;
            if (hasBinary)
            {
                binaryHeaderRead = InteractionMapTagIO.TryPeekBinaryHeader(
                    binaryPath, out schemaVersion, out binaryMeta, out binaryError);
            }

            InteractionMapMetadata? jsonMeta = null;
            string? jsonError = null;
            bool jsonHeaderRead = false;
            if (hasJson)
                jsonHeaderRead = TryPeekJsonMetadata(jsonPath, out jsonMeta, out jsonError);

            bool binarySchemaCurrent = binaryHeaderRead && schemaVersion == InteractionMapTagIO.SchemaVersion;
            candidate.BinarySchemaCurrent = binarySchemaCurrent;
            candidate.HasJson = jsonHeaderRead;

            if (!jsonHeaderRead && !binaryHeaderRead)
            {
                candidate.Fit = CompiledMapFit.Failed;
                candidate.Detail = jsonError ?? binaryError ?? "Metadata could not be read.";
                return candidate;
            }

            // An unsupported schema stays unread until a reader exists. A JSON sibling can still rank.
            if (hasBinary && !binarySchemaCurrent && !jsonHeaderRead)
            {
                candidate.Fit = CompiledMapFit.Failed;
                candidate.Detail = binaryHeaderRead
                    ? $"Unsupported interaction map schema version {schemaVersion}."
                    : (binaryError ?? "Metadata could not be read.");
                return candidate;
            }

            InteractionMapMetadata? meta = jsonHeaderRead ? jsonMeta : binaryMeta;
            if (meta is null)
            {
                candidate.Fit = CompiledMapFit.Failed;
                candidate.Detail = "Metadata could not be read.";
                return candidate;
            }

            candidate.GeneratedAt = meta.GeneratedAt ?? DateTime.MinValue;

            // JSON-only files have no schemaVersion; a readable JSON header counts as the current schema.
            bool schemaCurrent = binarySchemaCurrent || (!hasBinary && jsonHeaderRead);
            VersionRelation modRel = CompareCompiledVersion(meta.ModVersion, currentModVersion);
            VersionRelation terraRel = CompareCompiledVersion(meta.TerrariaVersion, currentTerrariaVersion);
            bool versionsExact = modRel == VersionRelation.Equal && terraRel == VersionRelation.Equal;
            bool versionsCurrentOrOlder = modRel != VersionRelation.Mismatch && terraRel != VersionRelation.Mismatch;

            List<string>? mods = meta.ModsLoaded;
            var missingNames = new List<string>();
            var active = new HashSet<string>(currentMods, StringComparer.OrdinalIgnoreCase);
            if (mods is { Count: > 0 })
            {
                for (int i = 0; i < mods.Count; i++)
                {
                    string name = mods[i];
                    if (!string.IsNullOrEmpty(name) && !active.Contains(name))
                        missingNames.Add(name);
                }
            }

            bool modsExact;
            if (mods is null || mods.Count == 0)
            {
                modsExact = currentMods.Count <= 1;
            }
            else
            {
                var compiled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < mods.Count; i++)
                {
                    if (!string.IsNullOrEmpty(mods[i]))
                        compiled.Add(mods[i]);
                }

                modsExact = compiled.SetEquals(active);
            }

            bool everyListedModLoaded = missingNames.Count == 0
                && (mods is { Count: > 0 } || currentMods.Count <= 1);

            if (schemaCurrent && modsExact && versionsExact)
            {
                candidate.Fit = CompiledMapFit.Exact;
                candidate.Detail = "schema, mods, and versions match";
                return candidate;
            }

            if ((binarySchemaCurrent || jsonHeaderRead) && everyListedModLoaded && versionsCurrentOrOlder)
            {
                candidate.Fit = CompiledMapFit.Compatible;
                candidate.Detail = "required mods are loaded and the file version is current or older";
                return candidate;
            }

            var reasons = new List<string>();
            if (mods is null || mods.Count == 0)
            {
                if (currentMods.Count > 1)
                    reasons.Add("modsLoaded is empty while content mods are active");
            }
            else if (missingNames.Count > 0)
            {
                reasons.Add("missing mods [" + string.Join(", ", missingNames) + "]");
            }

            if (modRel == VersionRelation.Older)
                reasons.Add($"modVersion '{meta.ModVersion}' is older than '{currentModVersion}'");
            else if (modRel == VersionRelation.Mismatch)
                reasons.Add($"modVersion '{meta.ModVersion ?? ""}' does not match '{currentModVersion}'");
            if (terraRel == VersionRelation.Older)
                reasons.Add($"terrariaVersion '{meta.TerrariaVersion}' is older than '{currentTerrariaVersion}'");
            else if (terraRel == VersionRelation.Mismatch)
                reasons.Add($"terrariaVersion '{meta.TerrariaVersion ?? ""}' does not match '{currentTerrariaVersion}'");

            candidate.Fit = CompiledMapFit.Warning;
            candidate.Detail = reasons.Count > 0
                ? string.Join("; ", reasons)
                : "compiled map does not match the live game";
            return candidate;
        }

        /// <summary>Compares a compiled version string with the live version.</summary>
        private static VersionRelation CompareCompiledVersion(string? compiled, string? live)
        {
            // --- Equal when the text matches; older when the file parses below the live version.

            if (string.IsNullOrWhiteSpace(compiled) || string.IsNullOrWhiteSpace(live))
                return VersionRelation.Mismatch;

            string compiledText = compiled.Trim();
            string liveText = live.Trim();
            if (string.Equals(compiledText, liveText, StringComparison.OrdinalIgnoreCase))
                return VersionRelation.Equal;

            if (!TryParse(compiledText, out Version? file) || file is null
                || !TryParse(liveText, out Version? current) || current is null)
                return VersionRelation.Mismatch;

            int cmp = file.CompareTo(current);
            if (cmp == 0)
                return VersionRelation.Equal;

            return cmp < 0 ? VersionRelation.Older : VersionRelation.Mismatch;

            static bool TryParse(string text, out Version? version)
            {
                if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                    text = text[1..];

                if (Version.TryParse(text, out Version? parsedVersion))
                {
                    version = parsedVersion;
                    return parsedVersion is not null;
                }

                version = null;
                return false;
            }
        }

        /// <summary>Reads the metadata object from a readable interaction map.</summary>
        private static bool TryPeekJsonMetadata(string path, out InteractionMapMetadata? metadata, out string? error)
        {
            // --- Parse the file and deserialize only the metadata object.

            metadata = null;
            error = null;
            try
            {
                using FileStream stream = File.OpenRead(path);
                using var doc = JsonDocument.Parse(stream);
                if (!doc.RootElement.TryGetProperty("metadata", out JsonElement metaEl)
                    || metaEl.ValueKind != JsonValueKind.Object)
                {
                    error = "Interaction map JSON is missing metadata.";
                    return false;
                }

                var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                metadata = JsonSerializer.Deserialize<InteractionMapMetadata>(metaEl.GetRawText(), opts);
                if (metadata is null)
                {
                    error = "Invalid metadata.";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>Loads the ranked file, using the binary only when the mod set matches exactly.</summary>
        private static bool TryLoadRankedCandidate(
            CompiledMapCandidate candidate,
            IReadOnlySet<int>? tileIds,
            IReadOnlySet<int>? wallIds)
        {
            // --- Exact loads the .itr. Other ranks load .itr.json, or the binary when that sibling is missing.

            if (candidate.Fit == CompiledMapFit.Exact
                && candidate.HasBinary
                && candidate.BinarySchemaCurrent)
            {
                if (TryLoadBinaryFile(candidate.BinaryPath, tileIds, wallIds, requireMatchingMods: true))
                    return true;

                if (!candidate.HasJson)
                    return false;

                TABLog.Warn(
                    $"Interaction map '{candidate.Stem}' exact binary failed; loading '{Path.GetFileName(candidate.JsonPath)}'.",
                    "InteractionMap");
            }
            else if (!candidate.HasJson && candidate.HasBinary && candidate.BinarySchemaCurrent)
            {
                TABLog.Warn(
                    $"Interaction map '{Path.GetFileName(candidate.BinaryPath)}': {candidate.Detail}. Loading binary numeric ids because no .itr.json sibling is readable.",
                    "InteractionMap");
                return TryLoadBinaryFile(candidate.BinaryPath, tileIds, wallIds, requireMatchingMods: false);
            }
            else if (candidate.Fit == CompiledMapFit.Warning && candidate.HasJson)
            {
                TABLog.Warn(
                    $"Interaction map '{Path.GetFileName(candidate.JsonPath)}': {candidate.Detail}",
                    "InteractionMap");
            }

            if (!candidate.HasJson)
                return false;

            if (TryLoadJsonFile(candidate.JsonPath, tileIds, wallIds, warnOnModGap: false, failureIsError: false))
                return true;

            // The name-resolved sibling failed. A current-schema binary is the remaining document for this stem.
            if (!candidate.HasBinary || !candidate.BinarySchemaCurrent || candidate.Fit == CompiledMapFit.Exact)
                return false;

            TABLog.Warn(
                $"Interaction map '{Path.GetFileName(candidate.BinaryPath)}': {candidate.Detail}. Loading binary numeric ids because '{Path.GetFileName(candidate.JsonPath)}' failed.",
                "InteractionMap");
            return TryLoadBinaryFile(candidate.BinaryPath, tileIds, wallIds, requireMatchingMods: false);
        }

        /// <summary>Reads a compiled .itr into the paste cache.</summary>
        private static bool TryLoadBinaryFile(
            string binaryPath,
            IReadOnlySet<int>? tileIds,
            IReadOnlySet<int>? wallIds,
            bool requireMatchingMods)
        {
            // --- Open the binary document and publish it when the tag reader accepts it.

            try
            {
                using var stream = File.OpenRead(binaryPath);
                if (!InteractionMapTagIO.TryReadBinaryDocument(
                    stream, out InteractionMap map, tileIds, wallIds, out string? error, requireMatchingMods))
                {
                    TABLog.Warn($"Failed to load compiled interaction map '{binaryPath}': {error}", "InteractionMap");
                    return false;
                }

                _map = map;
                InteractionMapProvider.Current = _map;
                TABLog.Info($"Loaded interaction map from '{binaryPath}'.", "InteractionMap");
                return true;
            }
            catch (Exception ex)
            {
                TABLog.Error($"Failed to read compiled interaction map '{binaryPath}'.", ex, "InteractionMap");
                return false;
            }
        }

        /// <summary>Reads a compiled .itr.json into the paste cache.</summary>
        private static bool TryLoadJsonFile(
            string jsonPath,
            IReadOnlySet<int>? tileIds,
            IReadOnlySet<int>? wallIds,
            bool warnOnModGap,
            bool failureIsError)
        {
            // --- Read the name-resolved document and publish it when the JSON reader accepts it.

            try
            {
                string json = File.ReadAllText(jsonPath);
                if (!InteractionMapTagIO.TryReadJsonDocument(
                    json, out InteractionMap map, tileIds, wallIds, out string? error, warnOnModGap))
                {
                    if (failureIsError)
                        TABLog.Error($"Interaction map failed to load '{jsonPath}': {error}", "InteractionMap");
                    else
                        TABLog.Warn($"Failed to load interaction map '{jsonPath}': {error}", "InteractionMap");

                    return false;
                }

                _map = map;
                InteractionMapProvider.Current = _map;
                TABLog.Info($"Loaded interaction map from '{jsonPath}'.", "InteractionMap");
                return true;
            }
            catch (Exception ex)
            {
                TABLog.Error($"Failed to read readable interaction map '{jsonPath}'.", ex, "InteractionMap");
                return false;
            }
        }

        /// <summary>Adds interaction-map base tile ids required by conversion placements in <paramref name="tileIds"/>.</summary>
        private static bool ExpandTileIdsWithRequiredBases(HashSet<int> tileIds, InteractionMap map)
        {
            int[] snapshot = [.. tileIds];

            for (int i = 0; i < snapshot.Length; i++)
                map.CollectConversionBaseTiles(snapshot[i], 0, tileIds);

            return tileIds.Count > snapshot.Length;
        }

        /// <summary>Adds FakeId / Echo place targets so filtered paste maps include Rubblemaker rows.</summary>
        private static bool ExpandTileIdsWithFakePlaceTargets(HashSet<int> tileIds, InteractionMap map)
        {
            // --- Snapshot first so newly added Echo ids are not re-walked in this pass.

            int[] snapshot = [.. tileIds];
            foreach ((int tileId, List<InteractionEntry> list) in map.GetAllTileEntries())
            {
                if (!tileIds.Contains(tileId))
                    continue;

                for (int i = 0; i < list.Count; i++)
                {
                    InteractionEntry entry = list[i];
                    if (entry.FakeId is int fakeId && fakeId > 0)
                        tileIds.Add(fakeId);
                    if (entry.GetPlaceMainId() is int placeMain && placeMain > 0)
                        tileIds.Add(placeMain);
                }
            }

            // Ambient rubble payloads also need their Echo TileObjectData counterparts.
            for (int i = 0; i < snapshot.Length; i++)
            {
                if (snapshot[i] == TileID.SmallPiles)
                {
                    tileIds.Add(TileID.SmallPiles1x1Echo);
                    tileIds.Add(TileID.SmallPiles2x1Echo);
                }
                else if (snapshot[i] == TileID.LargePiles)
                    tileIds.Add(TileID.LargePilesEcho);
                else if (snapshot[i] == TileID.LargePiles2)
                    tileIds.Add(TileID.LargePiles2Echo);
                else if (snapshot[i] == TileID.PlantDetritus)
                {
                    tileIds.Add(TileID.PlantDetritus3x2Echo);
                    tileIds.Add(TileID.PlantDetritus2x2Echo);
                }
            }

            return tileIds.Count > snapshot.Length;
        }

        /// <summary>
        /// Releases the cached interaction map. Call when no paste operations remain.
        /// </summary>
        public static void Release()
        {
            ClearLoadedCoverage();
            _map = null;
            InteractionMapProvider.Current = null;
        }
    }

    /// <summary>
    /// Loads source .itr.json files into InteractionMap. Standardized pipeline for custom, placement, biome, shimmer.
    /// Config files (baseContext, biomeConfig) are loaded separately by their consumers.
    /// </summary>
    internal static class ItrLoader
    {
        private static readonly string[] InteractionMapTypes = ["custom", "wand", "rubble", "paint", "plant", "placement", "conversion", "biome", "shimmer"];

        /// <summary>
        /// Loads all interaction .itr.json files from the directory into the map.
        /// Order: custom, wand, rubble, paint, plant, placement, conversion, biome, shimmer (shimmer applies Shimmer Bucket transform).
        /// Custom loads before generated maps so same-item curated overrides win export dedupe;
        /// cross-item priority still comes from <see cref="InteractionPriorityComparer"/> (e.g. yield 1 before bombs).
        /// </summary>
        public static void LoadAllInto(string directory, InteractionMap map)
        {
            var cfg = ModContent.GetInstance<TileMappingConfig>();
            foreach (var mapType in InteractionMapTypes)
            {
                if (!IsMapTypeEnabled(cfg, mapType))
                    continue;

                var path = TileMappingSystem.FindFileByMetadata(directory, null, mapType);
                if (path is null) continue;

                try
                {
                    ItrFileProcessor.ProcessFile(path, (dataEl, meta) =>
                    {
                        var format = meta.Format ?? "";
                        if (string.Equals(mapType, "shimmer", StringComparison.OrdinalIgnoreCase))
                            LoadShimmer(dataEl, map);
                        else if (string.Equals(format, "item-first", StringComparison.OrdinalIgnoreCase))
                            LoadItemFirst(dataEl, map);
                        else if (string.Equals(format, "tile-first", StringComparison.OrdinalIgnoreCase))
                            LoadTileFirst(dataEl, map);
                    });
                }
                catch (Exception ex)
                {
                    TABLog.Warn($"{mapType}: {ex.Message}", "TileMapping");
                }
            }
        }

        private static bool IsMapTypeEnabled(TileMappingConfig cfg, string mapType) =>
            mapType switch
            {
                "custom" => cfg.EnableCustomInteractionMap,
                "wand" => cfg.EnableWandDiscovery,
                "rubble" => cfg.EnableRubbleDiscovery,
                "paint" => cfg.EnablePaintDiscovery,
                "plant" => cfg.EnablePlantDiscovery,
                "placement" => cfg.EnablePlacementDiscovery,
                "conversion" => cfg.EnableConversionDiscovery,
                "biome" => cfg.EnableBiomeConversions,
                "shimmer" => cfg.EnableShimmerTransforms,
                _ => true,
            };

        private static void LoadItemFirst(JsonElement dataEl, InteractionMap map)
        {
            var itemEl = ItrFileProcessor.GetItemFirstRoot(dataEl);
            if (!itemEl.HasValue) return;

            foreach (var itemProp in itemEl.Value.EnumerateObject())
            {
                string item = itemProp.Name;
                if (!itemProp.Value.TryGetProperty("interactions", out var arr)) continue;

                foreach (var ia in arr.EnumerateArray())
                {
                    var entry = ParseItemFirstInteraction(ia, item);
                    if (entry is not null)
                        map.Add(entry);
                }
            }
        }

        private static void LoadShimmer(JsonElement dataEl, InteractionMap map)
        {
            var shimmerBucket = ShimmerDiscovery.BucketName;
            var itemEl = ItrFileProcessor.GetItemFirstRoot(dataEl);
            if (!itemEl.HasValue) return;

            foreach (var itemProp in itemEl.Value.EnumerateObject())
            {
                string sourceItem = itemProp.Name;
                if (!itemProp.Value.TryGetProperty("interactions", out var arr)) continue;

                foreach (var ia in arr.EnumerateArray())
                {
                    var entry = ParseItemFirstInteraction(ia, shimmerBucket);
                    if (entry is not null)
                    {
                        entry.Ammo = sourceItem;
                        map.Add(entry);
                    }
                }
            }
        }

        private static InteractionEntry? ParseItemFirstInteraction(JsonElement ia, string item)
        {
            var layer = ia.TryGetProperty("layer", out var l) ? l.GetString() : null;
            if (string.IsNullOrEmpty(layer))
            {
                TABLog.Warn($"Interaction skipped (layer missing, item={item})", "InteractionMap");
                return null;
            }
            var normLayer = ContentNameResolver.NormalizeLayer(layer);
            if (normLayer is null) return null;

            string? main = ResolveMainFromJson(ia, normLayer);
            if (string.IsNullOrEmpty(main))
            {
                TABLog.Warn($"Interaction skipped (main missing, item={item})", "InteractionMap");
                return null;
            }

            var entry = new InteractionEntry
            {
                Layer = normLayer,
                Item = item,
                Main = main,
                Yield = ia.TryGetProperty("yield", out var y) && y.TryGetInt32(out int yv) ? yv : null,
                Ammo = ia.TryGetProperty("ammo", out var a) ? a.GetString() : null,
                Fake = ia.TryGetProperty("fake", out var f) ? f.GetString() : null,
                Alias = ReadAliasNames(ia),
            };

            if (string.Equals(normLayer, "Tile", StringComparison.OrdinalIgnoreCase) || string.Equals(normLayer, "Wall", StringComparison.OrdinalIgnoreCase))
            {
                entry.Base = ia.TryGetProperty("base", out var b) && b.ValueKind != JsonValueKind.Null ? b.GetString() : null;
                entry.Style = ia.TryGetProperty("style", out var s) && s.TryGetInt32(out int sv) ? sv : null;
            }

            return entry;
        }

        /// <summary>Reads camelCase or PascalCase alias string arrays from an interaction element.</summary>
        private static List<string>? ReadAliasNames(JsonElement ia)
        {
            // --- Prefer camelCase alias, then PascalCase Alias.

            if (ia.TryGetProperty("alias", out var aliasEl) || ia.TryGetProperty("Alias", out aliasEl))
            {
                if (aliasEl.ValueKind != JsonValueKind.Array)
                    return null;

                var list = new List<string>();
                foreach (var el in aliasEl.EnumerateArray())
                {
                    if (el.ValueKind != JsonValueKind.String)
                        continue;
                    string? name = el.GetString();
                    if (!string.IsNullOrEmpty(name))
                        list.Add(name);
                }

                return list.Count > 0 ? list : null;
            }

            return null;
        }

        private static string? ResolveMainFromJson(JsonElement ia, string layer)
        {
            if (ia.TryGetProperty("main", out var m))
            {
                var s = m.GetString();
                if (!string.IsNullOrEmpty(s)) return s;
            }
            if (string.Equals(layer, "Wire", StringComparison.OrdinalIgnoreCase) &&
                ia.TryGetProperty("resultWireKind", out var rwk) && rwk.TryGetInt32(out int kind))
            {
                return ContentNameResolver.GetWireKindName(kind);
            }
            return null;
        }

        private static void LoadTileFirst(JsonElement dataEl, InteractionMap map)
        {
            if (dataEl.TryGetProperty("tiles", out var tilesEl) || dataEl.TryGetProperty("Tiles", out tilesEl))
            {
                foreach (var tileProp in tilesEl.EnumerateObject())
                {
                    string main = tileProp.Name;
                    if (!tileProp.Value.TryGetProperty("interactions", out var arr)) continue;

                    foreach (var ia in arr.EnumerateArray())
                    {
                        var entry = ParseTileFirstInteraction(ia, "Tile", main);
                        if (entry is not null)
                            map.Add(entry);
                    }
                }
            }

            if (dataEl.TryGetProperty("walls", out var wallsEl) || dataEl.TryGetProperty("Walls", out wallsEl))
            {
                foreach (var wallProp in wallsEl.EnumerateObject())
                {
                    string main = wallProp.Name;
                    var val = wallProp.Value;

                    if (val.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in val.EnumerateArray())
                        {
                            string? item = el.ValueKind == JsonValueKind.String ? el.GetString() : null;
                            if (string.IsNullOrEmpty(item))
                            {
                                TABLog.Warn($"Placement: interaction skipped (item missing, main={main})", "InteractionMap");
                                continue;
                            }
                            map.Add(new InteractionEntry { Layer = "Wall", Main = main, Item = item });
                        }
                    }
                    else if (val.TryGetProperty("interactions", out var arr))
                    {
                        foreach (var ia in arr.EnumerateArray())
                        {
                            var entry = ParseTileFirstInteraction(ia, "Wall", main);
                            if (entry is not null)
                                map.Add(entry);
                        }
                    }
                }
            }
        }

        private static InteractionEntry? ParseTileFirstInteraction(JsonElement ia, string layer, string main)
        {
            string? item = ia.TryGetProperty("Item", out var i) ? i.GetString() : null;
            if (string.IsNullOrEmpty(item))
            {
                TABLog.Warn("Placement: interaction skipped (item missing)", "InteractionMap");
                return null;
            }

            var entry = new InteractionEntry
            {
                Layer = layer,
                Main = main,
                Item = item,
                Base = ia.TryGetProperty("Base", out var b) && b.ValueKind != JsonValueKind.Null ? b.GetString() : null,
                Style = ia.TryGetProperty("Style", out var s) && s.TryGetInt32(out int sv) ? sv : null,
                Yield = ia.TryGetProperty("Yield", out var y) && y.TryGetInt32(out int yv) ? yv : null,
                Ammo = ia.TryGetProperty("Ammo", out var a) ? a.GetString() : null,
                Fake = ia.TryGetProperty("Fake", out var f) ? f.GetString() : null,
                Alias = ReadAliasNames(ia),
            };

            if (string.Equals(layer, "Wall", StringComparison.OrdinalIgnoreCase))
                entry.Base = null;

            return entry;
        }
    }
}
