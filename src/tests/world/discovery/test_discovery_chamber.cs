#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.DiscoveryTests
{
    /// <summary>Stamps the discovery Demonite ring on ChamberStack and restores the captured cells.</summary>
    [TestSubject]
    internal sealed class TestStampDiscoverySite
    {
        [Positive]
        [CaseTag("discovery_P01")]
        [Scenario("Discovery stamp writes the Demonite ring and restore puts the cells back")]
        public IEnumerator test_stamp_and_restore_ring(Player player, ITestCaseReporter reporter)
        {
            // --- extraRadius 0 stamps origin air plus the eight DemoniteBrick neighbors.

            const string caseTag = "discovery_P01";
            return DiscoveryChamberFixture.RunStamped(
                player,
                reporter,
                caseTag,
                extraRadius: 0,
                (origin, before) => AssertRingThenPass(reporter, caseTag, origin, before));
        }

        [Boundary]
        [CaseTag("discovery_B02")]
        [Scenario("Biome extraRadius 3 restores a convert-neighborhood cell outside the ring")]
        public IEnumerator test_convert_neighborhood_restores(Player player, ITestCaseReporter reporter)
        {
            // --- Mutate a radius-3 cell, restore the stack, and require the pre-stamp snapshot.

            const string caseTag = "discovery_B02";
            return DiscoveryChamberFixture.RunStamped(
                player,
                reporter,
                caseTag,
                extraRadius: 3,
                (origin, before) => MutateEdgeThenPass(reporter, caseTag, origin, before));
        }

        [Negative]
        [CaseTag("discovery_N03")]
        [Scenario("A second BeginStack is rejected while a discovery stack is active")]
        public IEnumerator test_second_stack_is_rejected(Player player, ITestCaseReporter reporter)
        {
            // --- Discovery keeps one active stack; a second BeginStack must throw.

            const string caseTag = "discovery_N03";
            return DiscoveryChamberFixture.RunStamped(
                player,
                reporter,
                caseTag,
                extraRadius: 0,
                (origin, before) => AssertSecondStackRejected(reporter, caseTag));
        }

        [Other]
        [CaseTag("discovery_O04")]
        [Scenario("A second discovery stamp after restore writes the same Demonite ring")]
        public IEnumerator test_restamp_after_restore(Player player, ITestCaseReporter reporter)
        {
            // --- Restore, stamp again on a fresh stack, and require the same ring contract.

            const string caseTag = "discovery_O04";
            return Workflow.Run(
                reporter,
                caseTag,
                RestampBody(reporter, caseTag),
                precondition: () => TestChamberSystem.Instance.HasOrigin ? null : "Test chamber origin is not set.");
        }

        /// <summary>Passes when the stamped ring is present; restore is the fixture teardown.</summary>
        private static IEnumerator AssertRingThenPass(
            ITestCaseReporter reporter,
            string caseTag,
            Point origin,
            IReadOnlyList<DiscoveryChamberFixture.CapturedCell> before)
        {
            // --- The fixture already asserted the stamp; this body only records the pass.

            reporter.Pass(caseTag, $"Discovery ring stamped at ({origin.X},{origin.Y}) over {before.Count} captured cell(s).");
            yield break;
        }

        /// <summary>Writes a stone at radius 3 so restore has to cover the convert neighborhood.</summary>
        private static IEnumerator MutateEdgeThenPass(
            ITestCaseReporter reporter,
            string caseTag,
            Point origin,
            IReadOnlyList<DiscoveryChamberFixture.CapturedCell> before)
        {
            // --- Convert size 3 can touch this cell; extraRadius 3 must snapshot it.

            int x = origin.X + 3;
            int y = origin.Y;
            TestChamberSystem.Instance.WriteStampedCell(x, y, TileID.Stone, 0, 0);
            Tile mutated = Main.tile[x, y];
            if (!mutated.HasTile || mutated.TileType != TileID.Stone)
            {
                reporter.Fail(caseTag, $"Could not mutate convert-neighborhood cell ({x},{y}).");
                yield break;
            }

            reporter.Pass(caseTag, $"Convert-neighborhood cell ({x},{y}) mutated; fixture restore covers {before.Count} cell(s).");
            yield break;
        }

        /// <summary>Requires BeginStack to throw while the discovery stack is still open.</summary>
        private static IEnumerator AssertSecondStackRejected(ITestCaseReporter reporter, string caseTag)
        {
            // --- The active discovery stack is the one-stack lock.

            bool threw = false;
            try
            {
                TestChamberSystem.Instance.BeginStack();
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            if (!threw)
            {
                reporter.Fail(caseTag, "BeginStack succeeded while a discovery stack was already active.");
                yield break;
            }

            reporter.Pass(caseTag, "BeginStack rejected a second active chamber stack.");
            yield break;
        }

        /// <summary>Stamps, restores, stamps again, and restores the original cells.</summary>
        private static IEnumerator RestampBody(ITestCaseReporter reporter, string caseTag)
        {
            // --- Two stamp/restore cycles must leave the CHM neighborhood unchanged.

            if (!TestChamberSystem.Instance.TryGetOrigin(out Point origin))
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.");
                yield break;
            }

            List<DiscoveryChamberFixture.CapturedCell> before = DiscoveryChamberFixture.CaptureNeighborhood(origin, 1);
            for (int cycle = 0; cycle < 2; cycle++)
            {
                ChamberStack stack = TestChamberSystem.Instance.BeginStack();
                stack.StampDiscoverySite(extraRadius: 0);
                Tile ring = Main.tile[origin.X - 1, origin.Y];
                if (!ring.HasTile || ring.TileType != TileID.DemoniteBrick)
                {
                    stack.RestoreLocal();
                    stack.Dispose();
                    reporter.Fail(caseTag, $"Restamp cycle {cycle + 1} did not write DemoniteBrick.");
                    yield break;
                }

                if (!stack.RestoreLocal())
                {
                    stack.Dispose();
                    reporter.Fail(caseTag, $"Restamp cycle {cycle + 1} restore did not match snapshots.");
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

            reporter.Pass(caseTag, "Two discovery stamp/restore cycles left the ring neighborhood unchanged.");
            yield break;
        }
    }

    /// <summary>Pins a CHM origin for discovery, keeping an existing pin or defaulting above the player.</summary>
    [TestSubject]
    internal sealed class TestEnsureDiscoveryOrigin
    {
        [Positive]
        [CaseTag("discovery_P05")]
        [Scenario("EnsureOrigin keeps an existing CHM pin")]
        public IEnumerator test_keeps_existing_pin(Player player, ITestCaseReporter reporter)
        {
            // --- A configured origin must survive EnsureOrigin unchanged.

            const string caseTag = "discovery_P05";
            if (!TestChamberSystem.Instance.TryGetOrigin(out Point pinned))
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.");
                yield break;
            }

            if (!TestChamberSystem.Instance.EnsureOrigin(player, DiscoveryChamberFixture.Mod, out Point resolved)
                || resolved != pinned)
            {
                reporter.Fail(caseTag, $"EnsureOrigin moved the pin from ({pinned.X},{pinned.Y}) to ({resolved.X},{resolved.Y}).");
                yield break;
            }

            reporter.Pass(caseTag, $"EnsureOrigin kept CHM pin ({pinned.X},{pinned.Y}).");
            yield break;
        }

        [Boundary]
        [CaseTag("discovery_B06")]
        [Scenario("EnsureOrigin pins the tile above the player when CHM is unset")]
        public IEnumerator test_defaults_above_player(Player player, ITestCaseReporter reporter)
        {
            // --- Clear the pin, default it, then put the original CHM origin back.

            const string caseTag = "discovery_B06";
            return Workflow.Run(
                reporter,
                caseTag,
                DefaultOriginBody(player, reporter, caseTag),
                precondition: () => TestChamberSystem.Instance.HasOrigin ? null : "Test chamber origin is not set.",
                forward: () => TestChamberSystem.Instance.ClearOrigin(),
                teardown: RestorePinnedOrigin(player),
                restorationPostcondition: () =>
                    TestChamberSystem.Instance.HasOrigin ? null : "CHM origin was not restored after the default-pin case.");
        }

        [Negative]
        [CaseTag("discovery_N07")]
        [Scenario("BeginStack throws when discovery has not pinned a CHM origin")]
        public IEnumerator test_stack_requires_origin(Player player, ITestCaseReporter reporter)
        {
            // --- Clear the pin, require BeginStack to throw, then restore CHM.

            const string caseTag = "discovery_N07";
            return Workflow.Run(
                reporter,
                caseTag,
                MissingOriginBody(reporter, caseTag),
                precondition: () => TestChamberSystem.Instance.HasOrigin ? null : "Test chamber origin is not set.",
                forward: () => TestChamberSystem.Instance.ClearOrigin(),
                teardown: RestorePinnedOrigin(player),
                restorationPostcondition: () =>
                    TestChamberSystem.Instance.HasOrigin ? null : "CHM origin was not restored after the missing-origin case.");
        }

        [Other]
        [CaseTag("discovery_O08")]
        [Scenario("A second EnsureOrigin keeps the pin created by the first call")]
        public IEnumerator test_second_ensure_keeps_default_pin(Player player, ITestCaseReporter reporter)
        {
            // --- Default once, call again, and require the same stored origin.

            const string caseTag = "discovery_O08";
            return Workflow.Run(
                reporter,
                caseTag,
                SecondEnsureBody(player, reporter, caseTag),
                precondition: () => TestChamberSystem.Instance.HasOrigin ? null : "Test chamber origin is not set.",
                forward: () => TestChamberSystem.Instance.ClearOrigin(),
                teardown: RestorePinnedOrigin(player),
                restorationPostcondition: () =>
                    TestChamberSystem.Instance.HasOrigin ? null : "CHM origin was not restored after the second EnsureOrigin case.");
        }

        /// <summary>Defaults the origin from the player tile and asserts the historical Y-5 offset.</summary>
        private static IEnumerator DefaultOriginBody(Player player, ITestCaseReporter reporter, string caseTag)
        {
            // --- The unset fallback is the tile five above the player.

            Point playerTile = player.Center.ToTileCoordinates();
            Point expected = new(playerTile.X, playerTile.Y - 5);
            if (!WorldGen.InWorld(expected.X, expected.Y))
            {
                reporter.Fail(caseTag, "Player is too close to the world edge for the default discovery origin.");
                yield break;
            }

            if (!TestChamberSystem.Instance.EnsureOrigin(player, DiscoveryChamberFixture.Mod, out Point resolved)
                || resolved != expected
                || TestChamberSystem.Instance.Origin != expected)
            {
                reporter.Fail(
                    caseTag,
                    $"EnsureOrigin defaulted to ({resolved.X},{resolved.Y}); expected ({expected.X},{expected.Y}).");
                yield break;
            }

            reporter.Pass(caseTag, $"EnsureOrigin pinned default origin ({expected.X},{expected.Y}).");
            yield break;
        }

        /// <summary>Requires BeginStack to throw while the origin is unset.</summary>
        private static IEnumerator MissingOriginBody(ITestCaseReporter reporter, string caseTag)
        {
            // --- Discovery BeginStack still demands a pin; EnsureOrigin is what creates one.

            bool threw = false;
            try
            {
                TestChamberSystem.Instance.BeginStack();
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            if (!threw)
            {
                reporter.Fail(caseTag, "BeginStack succeeded with no CHM origin.");
                yield break;
            }

            reporter.Pass(caseTag, "BeginStack rejected a missing CHM origin.");
            yield break;
        }

        /// <summary>Pins the default origin twice and requires the stored point to stay put.</summary>
        private static IEnumerator SecondEnsureBody(Player player, ITestCaseReporter reporter, string caseTag)
        {
            // --- The second call must keep the first default rather than recompute from a moved player.

            if (!TestChamberSystem.Instance.EnsureOrigin(player, DiscoveryChamberFixture.Mod, out Point first))
            {
                reporter.Fail(caseTag, "First EnsureOrigin failed to pin a default origin.");
                yield break;
            }

            if (!TestChamberSystem.Instance.EnsureOrigin(player, DiscoveryChamberFixture.Mod, out Point second)
                || second != first
                || TestChamberSystem.Instance.Origin != first)
            {
                reporter.Fail(caseTag, $"Second EnsureOrigin changed ({first.X},{first.Y}) to ({second.X},{second.Y}).");
                yield break;
            }

            reporter.Pass(caseTag, $"Second EnsureOrigin kept ({first.X},{first.Y}).");
            yield break;
        }

        /// <summary>Rebuilds the original CHM pin from the player-independent stored origin captured at case start.</summary>
        private static Action RestorePinnedOrigin(Player player)
        {
            // --- Capture the pin now; teardown writes it back after ClearOrigin cases.

            Point pinned = TestChamberSystem.Instance.Origin;
            bool hadOrigin = TestChamberSystem.Instance.HasOrigin;
            return () =>
            {
                if (hadOrigin)
                    TestChamberSystem.Instance.SetOrigin(pinned);
                else
                    TestChamberSystem.Instance.EnsureOrigin(player, DiscoveryChamberFixture.Mod, out _);
            };
        }
    }
}
#endif
