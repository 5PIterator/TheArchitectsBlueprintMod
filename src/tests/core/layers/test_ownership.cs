#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Layers;
using TheArchitectsBlueprintMod.Core.TileMapping;

namespace TheArchitectsBlueprintMod.Core.TestCases.Layers
{
    /// <summary>Anchored plant and frame ownership against stamped chamber columns.</summary>
    [TestSubject]
    internal sealed class TestAnchoredOwnership
    {
        /// <summary>Stamps the four ownership columns and checks Plant, Frame, and Block routing.</summary>
        [Positive]
        [CaseTag("layer_R01")]
        [Scenario("Normal mushrooms, water candles, and small pebbles classify as Plant/Frame; stone stays Block")]
        public IEnumerator test_plants_and_frames_route_off_block(Player player, ITestCaseReporter reporter)
        {
            // --- Stamp the chamber columns, then observe each subject once.

            return LayerColumnFixture.RunColumns(
                player,
                reporter,
                "layer_R01",
                columns => ObserveRouting(
                    reporter,
                    columns.Mushroom,
                    columns.Candle,
                    columns.Pebble,
                    columns.Stone));
        }

        /// <summary>Resolves the zero-count Plants style-8 channel to a mushroom.</summary>
        [Boundary]
        [CaseTag("layer_B04")]
        [Scenario("A zero-count .itr channel still resolves the mushroom visual")]
        public IEnumerator test_zero_count_channel(Player player, ITestCaseReporter reporter)
        {
            // --- Pin VanillaMap so this cannot drift from layer_R02.

            return RunWithVanillaMap(reporter, "layer_B04", ZeroCountBody(reporter));
        }

        /// <summary>Rejects a tile that the pinned interaction map does not name.</summary>
        [Negative]
        [CaseTag("layer_N05")]
        [Scenario("An unmapped tile fails interaction resolution")]
        public IEnumerator test_unmapped_tile_fails(Player player, ITestCaseReporter reporter)
        {
            // --- Pin VanillaMap so the unmapped tile is judged against the same rows as layer_R02.

            return RunWithVanillaMap(reporter, "layer_N05", UnmappedBody(reporter));
        }

        private static IEnumerator ZeroCountBody(ITestCaseReporter reporter)
        {
            // --- The channel has no item counts. Style 8 is the mushroom edge of that table.

            if (!LayerIdentifyFixture.TryObserveZeroCountPlantChannel(
                    TileID.Plants,
                    style: 8,
                    expectedVisualItemId: ItemID.Mushroom,
                    out string? channelFail))
            {
                reporter.Fail("layer_B04", channelFail ?? "Zero-count mushroom channel assert failed.");
                yield break;
            }

            reporter.Pass("layer_B04", "Zero-count Plants style 8 resolves Mushroom.");
            yield break;
        }

        private static IEnumerator UnmappedBody(ITestCaseReporter reporter)
        {
            // --- The fixture picks a tile outside the compiled map.

            if (!LayerIdentifyFixture.TryObserveUnresolvedWhenUnmapped(out string? unresolvedFail))
            {
                reporter.Fail("layer_N05", unresolvedFail ?? "UnresolvedInteraction assert failed.");
                yield break;
            }

            reporter.Pass("layer_N05", "Unmapped tile stayed unresolved.");
            yield break;
        }

        /// <summary>Pins VanillaMap.itr for identify cases that must match layer_R02.</summary>
        private static IEnumerator RunWithVanillaMap(
            ITestCaseReporter reporter,
            string caseTag,
            IEnumerator body)
        {
            // --- Same loadability and path resolve as the mapping subject.

            if (!TestCaseGuards.RequireInteractionMapLoadable(caseTag, reporter))
                yield break;

            if (!MapFixturePaths.TryResolve("VanillaMap.itr", out string mapPath, out string? pathError))
            {
                reporter.Fail(caseTag, pathError ?? "Missing map fixture VanillaMap.itr.");
                yield break;
            }

            IEnumerator pinned = InteractionMapPathFixture.RunWith(mapPath, body);
            while (pinned.MoveNext())
                yield return pinned.Current;
        }

        /// <summary>Identifies the same mushroom column twice and requires the same ownership.</summary>
        [Other]
        [CaseTag("layer_O06")]
        [Scenario("Identify on the same anchored mushroom is idempotent")]
        public IEnumerator test_identify_twice_matches(Player player, ITestCaseReporter reporter)
        {
            // --- Stamp one mushroom column and observe it twice.

            return LayerColumnFixture.RunMushroom(player, reporter, "layer_O06", subject => ObserveTwice(reporter, subject));
        }

        /// <summary>Asserts plant, frame, block, and the pebble echo decode.</summary>
        private static IEnumerator ObserveRouting(
            ITestCaseReporter reporter,
            Point mushroomSubject,
            Point candleSubject,
            Point pebbleSubject,
            Point stonePos)
        {
            // --- Each subject has one ownership contract. The echo decode stays with the pebble.

            if (!LayerIdentifyFixture.TryObserveAnchoredOrPlantOwnership(mushroomSubject, "normal mushroom", out string? mushroomFail))
            {
                reporter.Fail("layer_R01", mushroomFail ?? "Normal mushroom ownership assert failed.");
                yield break;
            }

            if (!LayerIdentifyFixture.TryObserveAnchoredOrPlantOwnership(candleSubject, "water candle", out string? candleFail))
            {
                reporter.Fail("layer_R01", candleFail ?? "Water candle ownership assert failed.");
                yield break;
            }

            if (!LayerIdentifyFixture.TryObserveFrameOwnership(pebbleSubject, "small pebble", out string? pebbleFail))
            {
                reporter.Fail("layer_R01", pebbleFail ?? "Small pebble ownership assert failed.");
                yield break;
            }

            if (!LayerIdentifyFixture.TryObserveBlockOwnership(stonePos, "stone control", out string? stoneFail))
            {
                reporter.Fail("layer_R01", stoneFail ?? "Stone control ownership assert failed.");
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
                    "layer_R01",
                    $"Small pebble Echo resolve expected SmallPiles1x1Echo style 3, got type={echo.EchoType} style={echo.Style}.");
                yield break;
            }

            reporter.Pass("layer_R01", "Mushroom/Plant, candle/Frame, pebble/Frame+Echo, stone Block.");
            yield break;
        }

        /// <summary>Runs the mushroom ownership check twice.</summary>
        private static IEnumerator ObserveTwice(ITestCaseReporter reporter, Point subject)
        {
            // --- Both passes must accept the same column.

            if (!LayerIdentifyFixture.TryObserveAnchoredOrPlantOwnership(subject, "normal mushroom", out string? first))
            {
                reporter.Fail("layer_O06", first ?? "First identify failed.");
                yield break;
            }

            if (!LayerIdentifyFixture.TryObserveAnchoredOrPlantOwnership(subject, "normal mushroom", out string? second))
            {
                reporter.Fail("layer_O06", second ?? "Second identify failed.");
                yield break;
            }

            reporter.Pass("layer_O06", "Identify accepted the mushroom column twice.");
            yield break;
        }
    }
}
#endif
