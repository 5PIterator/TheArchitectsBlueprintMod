#if DEBUG
#nullable enable

using System.Collections;
using Terraria;
using Terraria.ID;
using TheArchitectsBlueprintMod.Core.Layers;
using TheArchitectsBlueprintMod.Core.TileMapping;

using TheArchitectsBlueprintMod.Core.TestCases.Layers;

namespace TheArchitectsBlueprintMod.Core.TestCases.Mapping
{
    /// <summary>
    /// Pins VanillaMap.itr and asserts Plants style-8 zero-count visual plus SmallPiles Echo decode.
    /// </summary>
    [TestSubject("src/tests/core/mapping/test_vanilla_map.cs")]
    internal sealed class TestVanillaPlantAndEchoRows
    {
        private const string MapFileName = "VanillaMap.itr";

        private const string CaseId = "layer_R02";

        [Positive]
        [CaseTag("layer_R02")]
        [Scenario("VanillaMap.itr: Plants style 8 zero-count resolves Mushroom; SmallPiles Echo maps style 3")]
        public IEnumerator test_vanilla_rows(Player player, ITestCaseReporter reporter)
        {
            // --- Guard loadability, pin VanillaMap, assert Plants channel + SmallPiles Echo.

            if (!TestCaseGuards.RequireInteractionMapLoadable(CaseId, reporter))
                yield break;

            if (!MapFixturePaths.TryResolve(MapFileName, out string mapPath, out string? pathError))
            {
                reporter.Fail(CaseId, pathError ?? $"Missing map fixture {MapFileName}.");
                yield break;
            }

            IEnumerator body = RunWithPinnedMap(reporter, mapPath);
            IEnumerator pinned = InteractionMapPathFixture.RunWith(mapPath, body);
            while (pinned.MoveNext())
                yield return pinned.Current;
        }

        private IEnumerator RunWithPinnedMap(ITestCaseReporter reporter, string mapPath)
        {
            // --- Assert map-backed Plants visual and classifier Echo for SmallPiles.

            if (!LayerIdentifyFixture.TryObserveZeroCountPlantChannel(
                    TileID.Plants,
                    style: 8,
                    expectedVisualItemId: ItemID.Mushroom,
                    out string? channelFail))
            {
                reporter.Fail(CaseId, channelFail ?? "VanillaMap Plants style-8 channel assert failed.");
                yield break;
            }

            if (!FrameOperations.TryResolveAmbientRubbleEcho(
                    TileID.SmallPiles,
                    frameX: 3 * 18,
                    frameY: 0,
                    out FrameOperations.AmbientRubbleEcho echo)
                || echo.EchoType != TileID.SmallPiles1x1Echo
                || echo.Style != 3)
            {
                reporter.Fail(
                    CaseId,
                    $"Small pebble Echo resolve expected SmallPiles1x1Echo style 3, "
                    + $"got type={echo.EchoType} style={echo.Style}.");
                yield break;
            }

            reporter.Pass(
                CaseId,
                $"Pinned {mapPath}: Plants style 8 → Mushroom; SmallPiles style 3 → SmallPiles1x1Echo.");
            yield break;
        }
    }
}
#endif
