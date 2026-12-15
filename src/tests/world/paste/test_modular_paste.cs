#if DEBUG
#nullable enable

using System.Collections;
using Terraria;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteTests
{
    /// <summary>
    /// Pastes <c>TABModularTest.tab</c> (3×4 grid of 7×7 layer modules) and diffs the target world.
    /// Module map from bottom-left: entity, block, wall, frame / unloaded, plant, wire, liquid / empty, slope, paint, tree.
    /// </summary>
    [TestSubject("src/tests/world/paste/test_modular_paste.cs")]
    internal sealed class TestModularPasteMatches
    {
        private const string FixtureFileName = "TABModularTest.tab";

        private const string CaseId = "paste_P04";

        [Positive]
        [CaseTag("paste_P04")]
        [Scenario("Pastes TABModularTest.tab (3x4 of 7x7 layer modules) and diffs the target")]
        public IEnumerator test_modular_cells_match(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → payload chamber with a bottom platform.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    TabPasteFixture.Run(
                        player,
                        reporter,
                        CaseId,
                        FixtureFileName,
                        "Modular layer fixture paste matched the source payload."),
                    reporter,
                    CaseId));
        }
    }
}
#endif
