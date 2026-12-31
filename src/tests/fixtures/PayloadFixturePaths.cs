#if DEBUG
#nullable enable

using System.IO;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Resolves payload fixture files from the ModSources tree.</summary>
    internal static class PayloadFixturePaths
    {
        /// <summary>Partition id and file name for each 7×7 layer module.</summary>
        public static readonly (string PartitionId, string FileName)[] LayerModules =
        [
            ("block", "BlockModule.tab"),
            ("wall", "WallModule.tab"),
            ("frame", "FrameModule.tab"),
            ("plant", "PlantModule.tab"),
            ("wire", "WireModule.tab"),
            ("fluid", "FluidModule.tab"),
            ("detail", "DetailModule.tab"),
            ("paint", "PaintModule.tab"),
            ("tree", "TreeModule.tab"),
            ("entity", "EntityModule.tab"),
            ("unknown", "UnknownModule.tab"),
        ];

        /// <summary>Maps a layer-module partition id onto its fixture file name.</summary>
        public static bool TryGetLayerModuleFile(string partitionId, out string fileName)
        {
            // --- Walk the module table and return the matching file name.

            fileName = string.Empty;
            if (string.IsNullOrWhiteSpace(partitionId))
                return false;

            for (int i = 0; i < LayerModules.Length; i++)
            {
                if (!string.Equals(LayerModules[i].PartitionId, partitionId, System.StringComparison.Ordinal))
                    continue;

                fileName = LayerModules[i].FileName;
                return true;
            }

            return false;
        }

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
