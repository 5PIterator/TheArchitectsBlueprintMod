#if DEBUG
#nullable enable

using System.Collections;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteTests
{
    /// <summary>
    /// Pastes a compact layer-sample payload (block, wall, paint, wire, one liquid) and diffs the target.
    /// Full <c>TABModularTest.tab</c> stays on <c>paste_F05</c> (timing only; no inventory stock).
    /// </summary>
    [TestSubject]
    internal sealed class TestModularPasteMatches
    {
        private const string CaseId = "paste_P04";

        [Positive]
        [CaseTag("paste_P04")]
        [Scenario("Pastes a compact layer-sample payload and diffs the target")]
        public IEnumerator test_modular_cells_match(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → small layer-sample chamber with a bottom platform.

            if (!PayloadCellFixture.TryCreateLayerSamplePayload(out Payload source, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Layer-sample payload build failed.");
                yield break;
            }

            IEnumerator run = FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    TabPasteFixture.RunWithPayload(
                        player,
                        reporter,
                        CaseId,
                        source,
                        modsLoaded: null,
                        "Layer-sample paste matched the source payload.",
                        sourceLabel: "layer-sample",
                        compareFrames: false),
                    reporter,
                    CaseId));
            while (run.MoveNext())
                yield return run.Current;
        }
    }
}
#endif
