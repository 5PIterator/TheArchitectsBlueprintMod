#if DEBUG
#nullable enable

using System.IO;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Resolves payload fixture files from the ModSources tree.</summary>
    internal static class PayloadFixturePaths
    {
        /// <summary>Locates a fixture under src/tests/payloads.</summary>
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

            if (TestSourcePaths.TryFind(Path.Combine("payloads", fileName), out fullPath))
                return true;

            error = $"Fixture not found: {fileName} (searched assembly parents and ModSources).";
            return false;
        }
    }
}
#endif
