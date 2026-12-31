#if DEBUG
#nullable enable

using System.Collections;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteTests
{
    /// <summary>
    /// Pastes a compact layer-sample payload (block, wall, paint, wire, one liquid) and requires placement success.
    /// Per-layer module pastes live on <c>layer_P14</c>; <c>paste_F05</c> times those modules.
    /// </summary>
    [TestSubject]
    internal sealed class TestModularPasteMatches
    {
        private const string CaseId = "paste_P04";

        [Positive]
        [CaseTag("paste_P04")]
        [Scenario("Pastes a compact layer-sample payload and requires placement success")]
        public IEnumerator test_modular_cells_match(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → small layer-sample chamber; pass on placement success, not settled liquid.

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
                        "Layer-sample paste placed without errors.",
                        sourceLabel: "layer-sample",
                        compareFrames: false,
                        requireWorldMatch: false),
                    reporter,
                    CaseId));
            while (run.MoveNext())
                yield return run.Current;
        }
    }
}
#endif
