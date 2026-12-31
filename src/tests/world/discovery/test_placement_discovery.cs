#if DEBUG
#nullable enable

using System;
using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TheArchitectsBlueprintMod.Core.TileMapping;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.DiscoveryTests
{
    /// <summary>Probes placement items on the discovery chamber without writing Placement.itr.</summary>
    [TestSubject]
    internal sealed class TestPlacementProbe
    {
        [Positive]
        [CaseTag("discovery_P09")]
        [Scenario("Dirt Block placement probe maps Dirt")]
        public IEnumerator test_dirt_block_maps(Player player, ITestCaseReporter reporter)
        {
            // --- A solid block is the direct PlaceTile path on the focal cell.

            return ProbeAndAssert(
                player,
                reporter,
                "discovery_P09",
                ItemID.DirtBlock,
                TileID.Dirt);
        }

        [Positive]
        [CaseTag("discovery_P10")]
        [TestPartition("strange-plant")]
        [TestPartition("logic-gate-lamp")]
        [Scenario("Frame placement probes map Strange Plant and Logic Gate Lamp")]
        public IEnumerator test_frame_item_maps(Player player, ITestCaseReporter reporter, string partitionId)
        {
            // --- These CanPlace probes failed before the scaffold honored grass and lamp hosts.

            string caseTag = $"discovery_P10[{partitionId}]";
            int itemId;
            int tileId;
            if (partitionId == "strange-plant")
            {
                itemId = ItemID.StrangePlant1;
                tileId = TileID.DyePlants;
            }
            else if (partitionId == "logic-gate-lamp")
            {
                itemId = ItemID.LogicGateLamp_Off;
                tileId = TileID.LogicGateLamp;
            }
            else
            {
                reporter.Fail(caseTag, $"Unknown placement partition '{partitionId}'.");
                yield break;
            }

            IEnumerator probe = ProbeAndAssert(player, reporter, caseTag, itemId, tileId);
            while (probe.MoveNext())
                yield return probe.Current;
        }

        [Boundary]
        [CaseTag("discovery_B11")]
        [Scenario("A 1x1 dirt probe restores the discovery ring neighborhood")]
        public IEnumerator test_probe_restores_neighborhood(Player player, ITestCaseReporter reporter)
        {
            // --- Capture the ring, probe Dirt Block, and require the same cells after the probe closes.

            const string caseTag = "discovery_B11";
            if (!TestChamberSystem.Instance.TryGetOrigin(out Point origin))
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.");
                yield break;
            }

            var before = DiscoveryChamberFixture.CaptureNeighborhood(origin, 1);
            if (!PlacementDiscovery.TryProbePlacementItem(
                    DiscoveryChamberFixture.Mod,
                    player,
                    ItemID.DirtBlock,
                    out PlacementInteractionMap map,
                    out string? error))
            {
                reporter.Fail(caseTag, error ?? "Dirt Block probe failed.");
                yield break;
            }

            if (!DiscoveryChamberFixture.MapHasTileItem(map, TileID.Dirt, ItemID.DirtBlock))
            {
                reporter.Fail(caseTag, "Dirt Block probe did not map Dirt.");
                yield break;
            }

            string? restoreError = DiscoveryChamberFixture.DescribeRestore(before);
            if (restoreError is not null)
            {
                reporter.Fail(caseTag, restoreError);
                yield break;
            }

            reporter.Pass(caseTag, "Dirt Block probe mapped Dirt and restored the discovery neighborhood.");
            yield break;
        }

        [Negative]
        [CaseTag("discovery_N12")]
        [Scenario("A non-placeable item is rejected by the placement probe")]
        public IEnumerator test_non_placeable_item_is_rejected(Player player, ITestCaseReporter reporter)
        {
            // --- Copper Coin has no createTile, so the probe must refuse it.

            const string caseTag = "discovery_N12";
            bool probed = PlacementDiscovery.TryProbePlacementItem(
                DiscoveryChamberFixture.Mod,
                player,
                ItemID.CopperCoin,
                out _,
                out string? error);
            if (probed)
            {
                reporter.Fail(caseTag, "Copper Coin was accepted as a placement item.");
                yield break;
            }

            reporter.Pass(caseTag, error ?? "Copper Coin was rejected by the placement probe.");
            yield break;
        }

        [Other]
        [CaseTag("discovery_O13")]
        [Scenario("Two Dirt Block probes both map Dirt")]
        public IEnumerator test_probe_twice_still_maps(Player player, ITestCaseReporter reporter)
        {
            // --- The second probe must reopen a clean chamber after the first restore.

            const string caseTag = "discovery_O13";
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                if (!PlacementDiscovery.TryProbePlacementItem(
                        DiscoveryChamberFixture.Mod,
                        player,
                        ItemID.DirtBlock,
                        out PlacementInteractionMap map,
                        out string? error))
                {
                    reporter.Fail(caseTag, error ?? $"Dirt Block probe attempt {attempt} failed.");
                    yield break;
                }

                if (!DiscoveryChamberFixture.MapHasTileItem(map, TileID.Dirt, ItemID.DirtBlock))
                {
                    reporter.Fail(caseTag, $"Dirt Block probe attempt {attempt} did not map Dirt.");
                    yield break;
                }
            }

            reporter.Pass(caseTag, "Two Dirt Block probes both mapped Dirt.");
            yield break;
        }

        [Negative]
        [CaseTag("discovery_N14")]
        [Scenario("Cancelling placement discovery restores the chamber before Placement.itr is written")]
        public IEnumerator test_cancel_restores_chamber(Player player, ITestCaseReporter reporter)
        {
            // --- Open the enumerator until the ring is stamped, cancel, and require restore.

            const string caseTag = "discovery_N14";
            if (!TestChamberSystem.Instance.TryGetOrigin(out Point origin))
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.");
                yield break;
            }

            var before = DiscoveryChamberFixture.CaptureNeighborhood(origin, 1);
            (IEnumerator enumerator, Action onCancel) = PlacementDiscovery.CreateEnumeratorWithCancel(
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
                reporter.Fail(caseTag, "Placement discovery did not stamp the Demonite ring before cancel.");
                yield break;
            }

            string? restoreError = DiscoveryChamberFixture.DescribeRestore(before);
            if (restoreError is not null)
            {
                reporter.Fail(caseTag, restoreError);
                yield break;
            }

            reporter.Pass(caseTag, "Cancelled placement discovery restored the chamber neighborhood.");
        }

        /// <summary>Runs one placement probe and requires the item to appear on the expected tile.</summary>
        private static IEnumerator ProbeAndAssert(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            int itemId,
            int tileId)
        {
            // --- TryProbePlacementItem owns chamber open, scaffold, and restore.

            if (!PlacementDiscovery.TryProbePlacementItem(
                    DiscoveryChamberFixture.Mod,
                    player,
                    itemId,
                    out PlacementInteractionMap map,
                    out string? error))
            {
                reporter.Fail(caseTag, error ?? $"Placement probe for item {itemId} failed.");
                yield break;
            }

            if (!DiscoveryChamberFixture.MapHasTileItem(map, tileId, itemId))
            {
                reporter.Fail(caseTag, $"Placement probe did not map item {itemId} onto tile {tileId}.");
                yield break;
            }

            reporter.Pass(caseTag, $"Placement probe mapped item {itemId} onto tile {tileId}.");
            yield break;
        }
    }
}
#endif
