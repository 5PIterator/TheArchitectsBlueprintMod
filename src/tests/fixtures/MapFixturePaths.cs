#if DEBUG
#nullable enable

using System.IO;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Resolves InteractionMap fixture files from the ModSources tree.</summary>
    internal static class MapFixturePaths
    {
        /// <summary>Locates a fixture under src/tests/maps.</summary>
        public static bool TryResolve(string fileName, out string fullPath, out string? error)
        {
            // --- Validate the name, then ask the shared tests-path finder.

            fullPath = string.Empty;
            error = null;

            if (string.IsNullOrWhiteSpace(fileName))
            {
                error = "Fixture file name is required.";
                return false;
            }

            if (TestSourcePaths.TryFind(Path.Combine("maps", fileName), out fullPath))
                return true;

            error = $"Map fixture not found: {fileName} (searched assembly parents and ModSources).";
            return false;
        }
    }
}
#endif
