#if DEBUG
#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Authored bug-report text for one outcome, loaded from case_catalogue.json.</summary>
    internal sealed class CaseCatalogueEntry
    {
        public string? Title { get; set; }
        public string? Summary { get; set; }
        public string? Expected { get; set; }
        public List<string>? Preconditions { get; set; }
        public List<string>? Steps { get; set; }
        public List<string>? Fixtures { get; set; }
        public string? Severity { get; set; }
        public string? Priority { get; set; }
    }

    /// <summary>Loads case_catalogue.json from the ModSources tree. Missing entries yield no authored fields.</summary>
    internal static class CaseCatalogue
    {
        private static readonly Regex ParamSuffix = new(@"\[.*]$", RegexOptions.Compiled);
        private static Dictionary<string, CaseCatalogueEntry>? _cases;

        /// <summary>Strips a trailing [partition-id] and normalizes slashes.</summary>
        public static string CatalogueKey(string nodeId)
        {
            // --- One catalogue entry covers every partition of an outcome.

            string normalized = nodeId.Replace('\\', '/');
            return ParamSuffix.Replace(normalized, string.Empty);
        }

        /// <summary>Returns the authored entry for a node id, or null when the catalogue has none.</summary>
        public static CaseCatalogueEntry? Lookup(string nodeId)
        {
            // --- Load once, then key by the function identity.

            EnsureLoaded();
            if (_cases is null)
                return null;

            return _cases.TryGetValue(CatalogueKey(nodeId), out CaseCatalogueEntry? entry) ? entry : null;
        }

        /// <summary>Reads the catalogue file the first time a report asks for it.</summary>
        private static void EnsureLoaded()
        {
            // --- An absent file is an empty catalogue, not a collection failure.

            if (_cases is not null)
                return;

            _cases = [];
            if (!TestSourcePaths.TryFind(Path.Combine("support", "case_catalogue.json"), out string path))
                return;

            try
            {
                using FileStream stream = File.OpenRead(path);
                CatalogueFile? file = JsonSerializer.Deserialize<CatalogueFile>(stream, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    ReadCommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true,
                });
                if (file?.Cases is null)
                    return;

                foreach (KeyValuePair<string, CaseCatalogueEntry> pair in file.Cases)
                {
                    if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value is null)
                        continue;
                    _cases[CatalogueKey(pair.Key)] = pair.Value;
                }
            }
            catch (Exception ex)
            {
                _cases = [];
                throw new InvalidOperationException($"Could not read case catalogue at {path}.", ex);
            }
        }

        private sealed class CatalogueFile
        {
            public int Version { get; set; }
            public Dictionary<string, CaseCatalogueEntry>? Cases { get; set; }
        }
    }
}
#endif
