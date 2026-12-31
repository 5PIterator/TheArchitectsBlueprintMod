#if DEBUG
#nullable enable

using System.Collections;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.BrowserTests
{
    /// <summary>Payload browser list, filter, select, and close.</summary>
    [TestSubject]
    internal sealed class TestPayloadBrowser
    {
        private const string CopiedName = "tab-suite-browser.tab";

        /// <summary>A copied fixture file shows up in the open browser.</summary>
        [Positive]
        [CaseTag("browser_P01")]
        [Scenario("A known payload file is listed")]
        public IEnumerator test_known_file_is_listed(Player player, ITestCaseReporter reporter)
        {
            // --- Copy the modular fixture into the payload directory, then open the browser.

            return Run(player, reporter, "browser_P01", browser =>
            {
                if (!Listed(browser))
                    return "Copied fixture was not listed.";
                return null;
            }, "Copied fixture was listed.");
        }

        /// <summary>A search that matches nothing shows no rows.</summary>
        [Boundary]
        [CaseTag("browser_B02")]
        [Scenario("A search that matches nothing shows no rows")]
        public IEnumerator test_empty_filter_shows_no_rows(Player player, ITestCaseReporter reporter)
        {
            // --- The query is valid and simply matches zero names.

            return Run(player, reporter, "browser_B02", browser =>
            {
                browser.SetSearch("___no_such_payload___");
                return browser.Entries.Count == 0 ? null : $"Expected no rows, got {browser.Entries.Count}.";
            }, "Unmatched search showed no rows.");
        }

        /// <summary>Selecting a path that is not a payload file fails.</summary>
        [Negative]
        [CaseTag("browser_N03")]
        [Scenario("Selecting a missing payload path fails")]
        public IEnumerator test_missing_path_fails(Player player, ITestCaseReporter reporter)
        {
            // --- The entry claims to be valid so the failure is the missing file, not the flag.

            return Run(player, reporter, "browser_N03", browser =>
            {
                string missing = Path.Combine(PayloadSerialization.GetPayloadDirectory(), "tab-suite-missing.tab");
                var entry = new PayloadImportListEntry("missing", missing, IsValid: true);
                if (browser.TrySelectEntry(entry, out _))
                    return "Missing path was selected.";
                return null;
            }, "Missing path was rejected.");
        }

        /// <summary>Close after a failed select leaves no active browser.</summary>
        [Other]
        [CaseTag("browser_O04")]
        [Scenario("Close after a failed select leaves the browser inactive")]
        public IEnumerator test_close_after_failed_select(Player player, ITestCaseReporter reporter)
        {
            // --- HasActive must be false after Close, including when select failed.

            return Run(player, reporter, "browser_O04", browser =>
            {
                string missing = Path.Combine(PayloadSerialization.GetPayloadDirectory(), "tab-suite-missing.tab");
                var entry = new PayloadImportListEntry("missing", missing, IsValid: true);
                browser.TrySelectEntry(entry, out _);
                PayloadBrowser.Close();
                return PayloadBrowser.HasActive ? "Browser stayed active after Close." : null;
            }, "Browser was inactive after Close.");
        }

        /// <summary>Export writes a document that reloads to the projection size.</summary>
        [Positive]
        [CaseTag("browser_P05")]
        [Scenario("Export writes a document that reloads to the same width and height")]
        public IEnumerator test_export_reloads_size(Player player, ITestCaseReporter reporter)
        {
            // --- Give the browser projection a 1x1 payload, export it, and read the size back.

            return Run(player, reporter, "browser_P05", browser =>
            {
                Core.Projection? projection = null;
                foreach (Core.Projection candidate in ModContent.GetInstance<BlueprintSystem>().GetProjections())
                    projection = candidate;
                if (projection is null)
                    return "Browser has no projection.";
                if (!PayloadCellFixture.TryCreateStonePayload(out Payload stone, out _, out string? cellError))
                    return cellError ?? "Stone payload build failed.";
                projection.SetPayload(stone);
                if (!browser.Export("tab-suite-browser-export", out string? exportError))
                    return exportError ?? "Export failed.";

                string? exported = null;
                string directory = PayloadSerialization.GetPayloadDirectory();
                foreach (string path in Directory.GetFiles(directory, "tab-suite-browser-export*"))
                    exported = path;
                if (exported is null)
                    return "Export did not write a file.";

                if (!PayloadSerialization.TryReadPayloadFromFile(exported, out Payload loaded, out _, out string? readError)
                    || !loaded.IsDefined)
                {
                    return readError ?? "Exported document did not reload.";
                }

                if (loaded.Width != stone.Width || loaded.Height != stone.Height)
                    return $"Reloaded {loaded.Width}x{loaded.Height}; expected {stone.Width}x{stone.Height}.";
                return null;
            }, "Exported document reloaded to the same size.");
        }

        /// <summary>Copies a fixture, opens the browser on a projection, runs the check, then deletes the copy.</summary>
        private static IEnumerator Run(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            System.Func<PayloadBrowser, string?> check,
            string passMessage)
        {
            // --- The copied file and the browser session are both restored.

            if (!PayloadFixturePaths.TryResolve("TABModularTest.tab", out string source, out string? pathError))
            {
                reporter.Fail(caseTag, pathError ?? "Fixture path resolve failed.", TestPhase.Setup);
                yield break;
            }

            string directory = PayloadSerialization.GetPayloadDirectory();
            Directory.CreateDirectory(directory);
            string destination = Path.Combine(directory, CopiedName);
            Core.Projection? projection = null;
            PayloadBrowser? browser = null;
            try
            {
                File.Copy(source, destination, overwrite: true);
                if (!TryProjection(player, out projection, out string? projectionError) || projection is null)
                {
                    reporter.Fail(caseTag, projectionError ?? "Projection setup failed.", TestPhase.Setup);
                    yield break;
                }

                browser = PayloadBrowser.Open(projection);
                if (browser is null)
                {
                    reporter.Fail(caseTag, "Payload browser did not open.", TestPhase.Setup);
                    yield break;
                }

                string? problem = check(browser);
                if (problem is not null)
                    reporter.Fail(caseTag, problem);
                else if (PayloadBrowser.HasActive || caseTag == "browser_O04")
                    reporter.Pass(caseTag, passMessage);
                else
                    reporter.Fail(caseTag, "Browser was not active during the check.");
            }
            finally
            {
                PayloadBrowser.Close();
                if (File.Exists(destination))
                    File.Delete(destination);
                foreach (string path in Directory.GetFiles(directory, "tab-suite-browser-export*"))
                    File.Delete(path);
                if (projection is not null)
                    ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection);
                ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
            }

            yield break;
        }

        /// <summary>True when the copied fixture path is in the current entry list.</summary>
        private static bool Listed(PayloadBrowser browser)
        {
            // --- Match the file name so a player's other payloads do not hide the fixture.

            for (int i = 0; i < browser.Entries.Count; i++)
            {
                if (browser.Entries[i].FullPath.EndsWith(CopiedName, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>Creates a 1×1 projection the browser can bind to.</summary>
        private static bool TryProjection(Player player, out Core.Projection? projection, out string? error)
        {
            // --- Select needs an active projection before it tries to read a file.

            projection = null;
            error = null;
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
            {
                error = "Selection was not defined.";
                return false;
            }

            projection = ModContent.GetInstance<ProjectionSystem>().NewProjection(player, selection, copyWorldPayload: false);
            if (projection is null)
            {
                error = "NewProjection failed.";
                selectionSystem.ClearSelection(player);
                return false;
            }

            return true;
        }
    }
}
#endif
