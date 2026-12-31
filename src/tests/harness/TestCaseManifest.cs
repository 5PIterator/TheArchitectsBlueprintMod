#if DEBUG
#nullable enable

using System;
using System.Collections.Generic;
using System.IO;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Loads the ordered token list that one world session should run.</summary>
    internal static class TestCaseManifest
    {
        /// <summary>File name shared by the source manifest and the save-folder override.</summary>
        public const string FileName = "test_manifest.txt";

        /// <summary>Reads the active manifest and returns its tokens in file order.</summary>
        public static bool TryLoad(out IReadOnlyList<string> tokens, out string? error)
        {
            // --- Prefer the save-folder override, then the ModSources file, then parse tokens.

            tokens = [];
            error = null;

            if (!TryResolvePath(out string path, out error))
                return false;

            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (IOException ex)
            {
                error = $"Could not read test manifest '{path}': {ex.Message}";
                return false;
            }

            List<string> parsed = ParseTokens(text);
            if (parsed.Count == 0)
            {
                error = $"Test manifest '{path}' lists no tokens.";
                return false;
            }

            tokens = parsed;
            return true;
        }

        /// <summary>Finds the save-folder override, or the source manifest under src/tests/support.</summary>
        private static bool TryResolvePath(out string path, out string? error)
        {
            // --- An existing save-folder file wins so a launch can change the list without a rebuild.

            path = Path.Combine(TestCasePaths.GetTestsDirectory(), FileName);
            error = null;
            if (File.Exists(path))
                return true;

            if (TestSourcePaths.TryFind(Path.Combine("support", FileName), out path))
                return true;

            error = $"Test manifest not found. Write {FileName} under src/tests/support or the tests dump folder.";
            path = string.Empty;
            return false;
        }

        /// <summary>Splits manifest text into tokens, dropping blanks and comment lines.</summary>
        private static List<string> ParseTokens(string text)
        {
            // --- Each non-comment line may hold one token or a comma-separated list.

            var tokens = new List<string>();
            string[] lines = text.Split(['\r', '\n'], StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                    continue;

                string[] parts = line.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                for (int p = 0; p < parts.Length; p++)
                {
                    string token = parts[p].Trim();
                    if (token.Length == 0 || token.StartsWith('#'))
                        continue;

                    tokens.Add(token);
                }
            }

            return tokens;
        }
    }
}
#endif
