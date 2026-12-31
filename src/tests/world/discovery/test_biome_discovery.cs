#if DEBUG
#nullable enable

using System;
using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TheArchitectsBlueprintMod.Core.TileMapping;
using TheArchitectsBlueprintMod.Debug;
using TheArchitectsBlueprintMod.Utils;

namespace TheArchitectsBlueprintMod.Core.TestCases.DiscoveryTests
{
    /// <summary>Biome discovery stamps extraRadius 3 and restores convert mutations.</summary>
    [TestSubject]
    internal sealed class TestBiomeConvertRestore
    {
        [Positive]
        [CaseTag("discovery_P15")]
        [Scenario("Corruption convert of stone restores the biome discovery neighborhood")]
        public IEnumerator test_stone_convert_restores(Player player, ITestCaseReporter reporter)
        {
            // --- Place stone, convert to corruption, then let the fixture restore extraRadius 3.

            const string caseTag = "discovery_P15";
            return DiscoveryChamberFixture.RunStamped(
                player,
                reporter,
                caseTag,
                extraRadius: 3,
                (origin, before) => ConvertStoneThenPass(reporter, caseTag, origin));
        }

        [Boundary]
        [CaseTag("discovery_B16")]
        [Scenario("A radius-3 cell mutated during biome convert is restored")]
        public IEnumerator test_radius_three_cell_restores(Player player, ITestCaseReporter reporter)
        {
            // --- Write the convert edge, restore through the fixture, and compare the capture.

            const string caseTag = "discovery_B16";
            return DiscoveryChamberFixture.RunStamped(
                player,
                reporter,
                caseTag,
                extraRadius: 3,
                (origin, before) => MutateRadiusThreeThenPass(reporter, caseTag, origin, before.Count));
        }

        [Negative]
        [CaseTag("discovery_N17")]
        [Scenario("Cancelling biome discovery restores the convert neighborhood")]
        public IEnumerator test_cancel_restores_chamber(Player player, ITestCaseReporter reporter)
        {
            // --- Open biome discovery until the ring is stamped, cancel, and require restore.

            const string caseTag = "discovery_N17";
            if (!TestChamberSystem.Instance.TryGetOrigin(out Point origin))
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.");
                yield break;
            }

            var before = DiscoveryChamberFixture.CaptureNeighborhood(origin, 3);
            (IEnumerator enumerator, Action onCancel) = BiomeDiscovery.CreateEnumeratorWithCancel(
                DiscoveryChamberFixture.Mod,
                player);
            bool stamped = false;
            IEnumerator cancel = DiscoveryChamberFixture.CancelAfterStamp(
                enumerator,
                onCancel,
                origin,
                value => stamped = value);
            while (cancel.MoveNext())
                yield return cancel.Current;

            if (!stamped)
            {
                reporter.Fail(caseTag, "Biome discovery did not stamp the Demonite ring before cancel.");
                yield break;
            }

            string? restoreError = DiscoveryChamberFixture.DescribeRestore(before);
            if (restoreError is not null)
            {
                reporter.Fail(caseTag, restoreError);
                yield break;
            }

            reporter.Pass(caseTag, "Cancelled biome discovery restored the convert neighborhood.");
        }

        [Other]
        [CaseTag("discovery_O18")]
        [Scenario("Two stone converts on the biome chamber both restore")]
        public IEnumerator test_convert_twice_restores(Player player, ITestCaseReporter reporter)
        {
            // --- Each convert cycle opens extraRadius 3, mutates stone, and restores.

            const string caseTag = "discovery_O18";
            if (!TestChamberSystem.Instance.TryGetOrigin(out Point origin))
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.");
                yield break;
            }

            var before = DiscoveryChamberFixture.CaptureNeighborhood(origin, 3);
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                ChamberStack stack = TestChamberSystem.Instance.BeginStack();
                stack.StampDiscoverySite(extraRadius: 3);
                ConvertStone(origin);
                if (!stack.RestoreLocal())
                {
                    stack.Dispose();
                    reporter.Fail(caseTag, $"Biome convert cycle {attempt} restore did not match snapshots.");
                    yield break;
                }

                stack.Dispose();
            }

            string? restoreError = DiscoveryChamberFixture.DescribeRestore(before);
            if (restoreError is not null)
            {
                reporter.Fail(caseTag, restoreError);
                yield break;
            }

            reporter.Pass(caseTag, "Two biome convert cycles restored the neighborhood.");
            yield break;
        }

        /// <summary>Places stone, converts it, and passes when the focal tile changed or stayed stone.</summary>
        private static IEnumerator ConvertStoneThenPass(ITestCaseReporter reporter, string caseTag, Point origin)
        {
            // --- The restore contract matters even when Convert leaves stone unchanged.

            ConvertStone(origin);
            reporter.Pass(caseTag, $"Converted stone at ({origin.X},{origin.Y}); fixture restore covers extraRadius 3.");
            yield break;
        }

        /// <summary>Mutates the radius-3 edge so restore has a cell outside the Demonite ring.</summary>
        private static IEnumerator MutateRadiusThreeThenPass(
            ITestCaseReporter reporter,
            string caseTag,
            Point origin,
            int capturedCount)
        {
            // --- extraRadius 3 snapshots this cell even though the stamp does not rewrite it.

            int x = origin.X + 3;
            int y = origin.Y;
            TestChamberSystem.Instance.WriteStampedCell(x, y, TileID.Ebonstone, 0, 0);
            Tile mutated = Main.tile[x, y];
            if (!mutated.HasTile || mutated.TileType != TileID.Ebonstone)
            {
                reporter.Fail(caseTag, $"Could not mutate biome edge cell ({x},{y}).");
                yield break;
            }

            reporter.Pass(caseTag, $"Biome edge cell ({x},{y}) mutated; restore covers {capturedCount} cell(s).");
            yield break;
        }

        /// <summary>Places stone at the origin and runs a corruption convert of size 3.</summary>
        private static void ConvertStone(Point origin)
        {
            // --- Match biome discovery: place the candidate, then Convert size 3.

            SuppressTileDrop.KillTile(origin.X, origin.Y);
            WorldGen.PlaceTile(origin.X, origin.Y, TileID.Stone, mute: true, forced: true, plr: -1, style: 0);
            WorldGen.Convert(origin.X, origin.Y, BiomeConversionID.Corruption, size: 3, tiles: true, walls: false);
        }
    }
}
#endif
