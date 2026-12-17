#if DEBUG
#nullable enable

using System;
using System.IO;
using System.Reflection;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Resolves files under src/tests/ from the assembly tree or ModSources.</summary>
    internal static class TestSourcePaths
    {
        /// <summary>
        /// Finds <paramref name="relativeUnderTests"/> under src/tests by walking up from the assembly,
        /// then falling back to Documents/.../ModSources/&lt;mod&gt;/src/tests/.
        /// </summary>
        public static bool TryFind(string relativeUnderTests, out string fullPath)
        {
            // --- Same two roots the catalogue, payloads, and maps used to search separately.

            fullPath = string.Empty;
            if (string.IsNullOrWhiteSpace(relativeUnderTests))
                return false;

            string relative = relativeUnderTests.Replace('/', Path.DirectorySeparatorChar);
            string? dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            while (!string.IsNullOrEmpty(dir))
            {
                string candidate = Path.Combine(dir, "src", "tests", relative);
                if (File.Exists(candidate))
                {
                    fullPath = candidate;
                    return true;
                }

                dir = Path.GetDirectoryName(dir);
            }

            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            fullPath = Path.Combine(
                documents,
                "My Games",
                "Terraria",
                "tModLoader",
                "ModSources",
                global::TheArchitectsBlueprintMod.TheArchitectsBlueprintMod.ModInternalName,
                "src",
                "tests",
                relative);
            return File.Exists(fullPath);
        }

        /// <summary>Turns a CallerFilePath into the repo-relative src/tests/... form.</summary>
        public static string NormalizeSubjectPath(string callerFilePath)
        {
            // --- Discovery matches on src/tests/<layer>/<group>/test_<subject>.cs only.

            if (string.IsNullOrWhiteSpace(callerFilePath))
                return string.Empty;

            string normalized = callerFilePath.Replace('\\', '/');
            int index = normalized.IndexOf("src/tests/", StringComparison.OrdinalIgnoreCase);
            return index >= 0 ? normalized[index..] : normalized;
        }
    }
}
#endif
