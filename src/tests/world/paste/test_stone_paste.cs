#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Phases;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteTests
{
    /// <summary>Places one stone, stocks required items from the manifest, pastes, and diffs.</summary>
    [TestSubject]
    internal sealed class TestCopyOntoAir
    {
        private const string CaseId = "paste_P01";

        [Positive]
        [CaseTag("paste_P01")]
        [Scenario("1x1 stone copy, give required items, paste onto air, cell diff")]
        public IEnumerator test_target_matches_copied_cell(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → in-range chamber → ProjectionMoved → GiveRequiredItems → paste+diff+teardown.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true), reporter, CaseId));
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            Core.Projection? projection = null;
            Payload expected = Payload.Empty;
            Point source = default;
            Point target = default;
            bool joined = false;
            string? setupError = null;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                CaseId,
                (ok, proj, payload, src, tgt, err) =>
                {
                    joined = ok;
                    projection = proj;
                    expected = payload;
                    source = src;
                    target = tgt;
                    setupError = err;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            IEnumerator materials = InventoryHelpers.RunWithInventoryRestore(
                player,
                PasteWithMaterials(player, projection, expected, source, target, reporter));
            while (materials.MoveNext())
                yield return materials.Current;
        }

        private IEnumerator PasteWithMaterials(
            Player player,
            Core.Projection projection,
            Payload expected,
            Point source,
            Point target,
            ITestCaseReporter reporter)
        {
            // --- Give, paste/diff, clear chamber cells; inventory restore wraps the caller.

            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, CaseId))
            {
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clear.MoveNext())
                    yield return clear.Current;
                yield break;
            }

            IEnumerator paste = StonePasteFixture.PasteDiffAndTeardown(
                player,
                projection,
                expected,
                CaseId,
                reporter,
                "1x1 stone paste matched the copied cell.");
            while (paste.MoveNext())
                yield return paste.Current;

            IEnumerator cleanup = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (cleanup.MoveNext())
                yield return cleanup.Current;
        }
    }

    /// <summary>Paste with cut enabled: stocks materials, fills target, clears source.</summary>
    [TestSubject]
    internal sealed class TestCutClearsSource
    {
        private const string CaseId = "paste_P02";

        [Positive]
        [CaseTag("paste_P02")]
        [Scenario("1x1 cut paste with required items: target matches and source clears")]
        public IEnumerator test_source_clears(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → in-range chamber → ProjectionMoved → cut → materials → paste+diff.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true), reporter, CaseId));
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            Core.Projection? projection = null;
            Payload expected = Payload.Empty;
            Point source = default;
            Point target = default;
            bool joined = false;
            string? setupError = null;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                CaseId,
                (ok, proj, payload, src, tgt, err) =>
                {
                    joined = ok;
                    projection = proj;
                    expected = payload;
                    source = src;
                    target = tgt;
                    setupError = err;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            projection.SetCut(true);
            if (!projection.CutSource)
            {
                reporter.Fail(CaseId, "Failed to enable CutSource.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearCut = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clearCut.MoveNext())
                    yield return clearCut.Current;
                yield break;
            }

            IEnumerator materials = InventoryHelpers.RunWithInventoryRestore(
                player,
                CutPasteWithMaterials(player, projection, expected, source, target, reporter));
            while (materials.MoveNext())
                yield return materials.Current;
        }

        private IEnumerator CutPasteWithMaterials(
            Player player,
            Core.Projection projection,
            Payload expected,
            Point source,
            Point target,
            ITestCaseReporter reporter)
        {
            // --- Give, cut-paste/diff, clear chamber cells; inventory restore wraps the caller.

            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, CaseId))
            {
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearMats = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clearMats.MoveNext())
                    yield return clearMats.Current;
                yield break;
            }

            IEnumerator paste = StonePasteFixture.PasteDiffAndTeardown(
                player,
                projection,
                expected,
                CaseId,
                reporter,
                "Cut paste matched the target and cleared the source.",
                alsoAssertSourceCleared: true,
                sourceTile: source);
            while (paste.MoveNext())
                yield return paste.Current;

            IEnumerator cleanup = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (cleanup.MoveNext())
                yield return cleanup.Current;
        }
    }

    /// <summary>Strips required paste materials and asserts place does not write tiles.</summary>
    [TestSubject]
    internal sealed class TestRejectsWithoutMaterials
    {
        private const string CaseId = "paste_N03";

        [Negative]
        [CaseTag("paste_N03")]
        [Scenario("Removes required items then expects paste to leave the target empty")]
        public IEnumerator test_target_stays_air(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → in-range chamber → strip materials → paste → target stays air.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true), reporter, CaseId));
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;
            string? setupError = null;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                CaseId,
                (ok, proj, _, src, tgt, err) =>
                {
                    joined = ok;
                    projection = proj;
                    source = src;
                    target = tgt;
                    setupError = err;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            IEnumerator materials = InventoryHelpers.RunWithInventoryRestore(
                player,
                StripAndPaste(player, projection, source, target, reporter));
            while (materials.MoveNext())
                yield return materials.Current;
        }

        private IEnumerator StripAndPaste(
            Player player,
            Core.Projection projection,
            Point source,
            Point target,
            ITestCaseReporter reporter)
        {
            // --- Give then strip so place has nothing; restore puts pre-existing stacks back.

            InventoryHelpers.GiveRequiredItems(player, projection, reporter: null, caseTag: CaseId);
            if (!InventoryHelpers.RemoveRequiredItems(player, projection, reporter, CaseId))
            {
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clear.MoveNext())
                    yield return clear.Current;
                yield break;
            }

            IEnumerator paste = StonePasteFixture.PasteExpectNoPlaceAndCleanup(
                player,
                projection,
                CaseId,
                reporter,
                "Paste left the target empty without required materials.",
                clearSource: source,
                clearTarget: target);
            while (paste.MoveNext())
                yield return paste.Current;
        }
    }

    /// <summary>Gives materials but stands out of inventory reach so place does not consume or write.</summary>
    [TestSubject]
    internal sealed class TestRejectsOutOfReach
    {
        private const string CaseId = "paste_N04";

        [Negative]
        [CaseTag("paste_N04")]
        [Scenario("Gives required items out of paste inventory reach; expects no place and unchanged player stacks")]
        public IEnumerator test_inventory_out_of_reach(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → in-range seat → give → out-of-range seat → paste → no place, stacks unchanged.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true), reporter, CaseId));
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;
            string? setupError = null;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                CaseId,
                (ok, proj, _, src, tgt, err) =>
                {
                    joined = ok;
                    projection = proj;
                    source = src;
                    target = tgt;
                    setupError = err;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            IEnumerator materials = InventoryHelpers.RunWithInventoryRestore(
                player,
                OutOfReachPaste(player, projection, source, target, reporter));
            while (materials.MoveNext())
                yield return materials.Current;
        }

        private IEnumerator OutOfReachPaste(
            Player player,
            Core.Projection projection,
            Point source,
            Point target,
            ITestCaseReporter reporter)
        {
            // --- Stock the player while in range, then step past reach before the paste.

            if (!InventoryHelpers.GivePlayerDemand(player, projection, reporter, CaseId))
            {
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearGive = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clearGive.MoveNext())
                    yield return clearGive.Current;
                yield break;
            }

            int stoneBefore = InventoryHelpers.CountItem(player, ItemID.StoneBlock);
            if (stoneBefore <= 0)
            {
                reporter.Fail(CaseId, "Give left the player with no stone.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearStone = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clearStone.MoveNext())
                    yield return clearStone.Current;
                yield break;
            }

            ChamberStack? stack = TestChamberSystem.Instance.ActiveStack;
            if (stack is null)
            {
                reporter.Fail(CaseId, "Chamber stack is not active after seating.", TestPhase.Setup);
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            IEnumerator leaveReach = stack.MoveToSeat(
                player,
                reporter,
                CaseId,
                inRange: false,
                reach: new Rectangle(target.X, target.Y, 1, 1));
            while (leaveReach.MoveNext())
                yield return leaveReach.Current;

            if (InventoryManager.IsPlayerInInventoryRange(player, new Rectangle(target.X, target.Y, 1, 1)))
            {
                Point live = player.Center.ToTileCoordinates();
                reporter.Fail(
                    CaseId,
                    $"Player stayed in paste inventory reach at ({live.X},{live.Y}) after the out-of-range seat.",
                    TestPhase.Setup);
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearReach = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clearReach.MoveNext())
                    yield return clearReach.Current;
                yield break;
            }

            bool pasteFinished = false;
            string? pasteError = null;
            IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                projection,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    pasteFinished = ok;
                    pasteError = err;
                },
                maxSteps: 180,
                toleratePlacementErrors: true);
            while (paste.MoveNext())
                yield return paste.Current;

            if (!pasteFinished)
            {
                reporter.Fail(CaseId, pasteError ?? PasteHelpers.InterruptedMessage);
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearInterrupt = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clearInterrupt.MoveNext())
                    yield return clearInterrupt.Current;
                yield break;
            }

            Tile targetTile = Main.tile[target.X, target.Y];
            if (targetTile.HasTile)
            {
                reporter.Fail(
                    CaseId,
                    $"Out-of-reach paste placed tile type {targetTile.TileType} at ({target.X},{target.Y}).");
                IEnumerator teardown = PasteHelpers.TeardownPasteArea(
                    projection, projection.Payload.Width, projection.Payload.Height, reporter, CaseId);
                while (teardown.MoveNext())
                    yield return teardown.Current;
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearFail = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clearFail.MoveNext())
                    yield return clearFail.Current;
                yield break;
            }

            int stoneAfter = InventoryHelpers.CountItem(player, ItemID.StoneBlock);
            if (stoneAfter != stoneBefore)
            {
                reporter.Fail(
                    CaseId,
                    $"Expected player stone stacks unchanged out of reach (before={stoneBefore}, after={stoneAfter}).");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearStacks = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clearStacks.MoveNext())
                    yield return clearStacks.Current;
                yield break;
            }

            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (clear.MoveNext())
                yield return clear.Current;
            reporter.Pass(CaseId, "Out-of-reach paste left the target empty and kept player materials.");
        }
    }

    /// <summary>A 1×1 paste at the exact reach distance of its policy is allowed.</summary>
    [TestSubject]
    internal sealed class TestExactReachAllowsPlace
    {
        private const string CaseId = "paste_B06";

        /// <summary>Validates at Chebyshev distance equal to the cap, then pastes the stone.</summary>
        [Boundary]
        [CaseTag("paste_B06")]
        [Scenario("A paste at the exact reach edge is allowed")]
        public IEnumerator test_exact_reach_allows(Player player, ITestCaseReporter reporter)
        {
            // --- Reach clamp is 16 and volume is 1. The explicit policy uses the live distance as the cap.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.ReachClamped,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true),
                    reporter,
                    CaseId));
        }

        /// <summary>Joins the moved stone, checks the exact-distance policy, then pastes.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Volume 1 must still admit the single cell.

            Core.Projection? projection = null;
            Payload expected = Payload.Empty;
            bool joined = false;
            Point target = default;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player, reporter, CaseId,
                (ok, proj, payload, _, tgt, _) =>
                {
                    joined = ok;
                    projection = proj;
                    expected = payload;
                    target = tgt;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            Point playerTile = player.Center.ToTileCoordinates();
            int distance = System.Math.Max(System.Math.Abs(playerTile.X - target.X), System.Math.Abs(playerTile.Y - target.Y));
            var policy = new EffectiveSafeguardPolicy
            {
                RestrictToRevealedTiles = false,
                LimitToPlayerReach = true,
                MaxReachDistanceTiles = distance,
            };
            if (!BlueprintGuard.TryValidateIncludedTiles(player, projection, in policy, out BlueprintGuardFailure failure)
                || failure != BlueprintGuardFailure.None)
            {
                reporter.Fail(CaseId, $"Exact reach {distance} was refused ({failure}).");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            if (PasteLimits.ExceedsVolume(projection, ModContent.GetInstance<LimitsConfig>()))
            {
                reporter.Fail(CaseId, "Volume limit 1 refused the 1x1 paste.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            IEnumerator materials = InventoryHelpers.RunWithInventoryRestore(
                player,
                ExactReachPaste(player, projection, expected, reporter));
            while (materials.MoveNext())
                yield return materials.Current;
        }

        private IEnumerator ExactReachPaste(
            Player player,
            Core.Projection projection,
            Payload expected,
            ITestCaseReporter reporter)
        {
            // --- Give and paste at the exact reach edge; inventory restore wraps the caller.

            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, CaseId))
            {
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            IEnumerator paste = StonePasteFixture.PasteDiffAndTeardown(
                player, projection, expected, CaseId, reporter, "Exact-reach paste matched the copied cell.");
            while (paste.MoveNext())
                yield return paste.Current;
        }
    }

    /// <summary>A paste one tile beyond the reach clamp does not start.</summary>
    [TestSubject]
    internal sealed class TestBeyondReachRefuses
    {
        private const string CaseId = "paste_N07";

        /// <summary>Stands 17 tiles from the target, which is past the clamp of 16.</summary>
        [Negative]
        [CaseTag("paste_N07")]
        [Scenario("A paste one tile beyond reach is refused and does not write")]
        public IEnumerator test_beyond_reach_refuses(Player player, ITestCaseReporter reporter)
        {
            // --- The clamp floor is 16, so 17 is the first refused distance.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.ReachClamped,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true),
                    reporter,
                    CaseId));
        }

        /// <summary>Teleports past the clamp, refuses StartPaste, and checks the target cell.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Put the player back even when the refusal throws.

            Core.Projection? projection = null;
            bool joined = false;
            Point source = default;
            Point target = default;
            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player, reporter, CaseId,
                (ok, proj, _, src, tgt, _) =>
                {
                    joined = ok;
                    projection = proj;
                    source = src;
                    target = tgt;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            if (!TryTileAtDistance(target, 17, out Point stand))
            {
                reporter.Fail(CaseId, "Could not find an in-world tile 17 steps from the target.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            bool hadTile = Main.tile[target.X, target.Y].HasTile;
            ushort tileType = Main.tile[target.X, target.Y].TileType;
            Vector2 saved = player.position;
            bool started;
            PasteRejectReason reason;
            try
            {
                player.Teleport(new Vector2(stand.X * 16f + 8f, stand.Y * 16f + 8f) - player.Size / 2f, Style: 0);
                started = ModContent.GetInstance<PastingSystem>().StartPaste(projection, out reason);
            }
            finally
            {
                player.Teleport(saved, Style: 0);
            }

            if (started)
                ModContent.GetInstance<PastingSystem>().StopAllPastes();

            Tile after = Main.tile[target.X, target.Y];
            bool afterHasTile = after.HasTile;
            ushort afterType = after.TileType;

            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (clear.MoveNext())
                yield return clear.Current;

            if (started)
            {
                reporter.Fail(CaseId, "Paste started 17 tiles beyond the reach clamp.");
                yield break;
            }

            if (reason != PasteRejectReason.OutOfRange)
            {
                reporter.Fail(CaseId, $"Expected OutOfRange, got {reason}.");
                yield break;
            }

            if (afterHasTile != hadTile || (hadTile && afterType != tileType))
            {
                reporter.Fail(CaseId, "Refused paste changed the target cell.");
                yield break;
            }

            reporter.Pass(CaseId, "Paste one tile beyond reach was refused.");
        }

        /// <summary>Picks an in-world tile at the given Chebyshev distance from <paramref name="target"/>.</summary>
        private static bool TryTileAtDistance(Point target, int distance, out Point tile)
        {
            // --- Try the four axis neighbors so a world edge still has a stand.

            Point[] candidates =
            [
                new(target.X + distance, target.Y),
                new(target.X - distance, target.Y),
                new(target.X, target.Y + distance),
                new(target.X, target.Y - distance),
            ];
            for (int i = 0; i < candidates.Length; i++)
            {
                if (WorldGen.InWorld(candidates[i].X, candidates[i].Y))
                {
                    tile = candidates[i];
                    return true;
                }
            }

            tile = default;
            return false;
        }
    }

    /// <summary>Pasting the same stone twice leaves a single matching cell.</summary>
    [TestSubject]
    internal sealed class TestSecondPasteKeepsCell
    {
        private const string CaseId = "paste_O08";

        /// <summary>Runs the stone paste twice and diffs the target after each run.</summary>
        [Other]
        [CaseTag("paste_O08")]
        [Scenario("A second paste of the same cell does not duplicate it")]
        public IEnumerator test_second_paste_keeps_cell(Player player, ITestCaseReporter reporter)
        {
            // --- Default paste config. The second run must still match the one copied cell.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true),
                    reporter,
                    CaseId));
        }

        /// <summary>Gives materials, pastes, pastes again, then tears the area down.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Both diffs use the payload captured at join time.

            Core.Projection? projection = null;
            Payload expected = Payload.Empty;
            Point source = default;
            Point target = default;
            bool joined = false;
            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player, reporter, CaseId,
                (ok, proj, payload, src, tgt, _) =>
                {
                    joined = ok;
                    projection = proj;
                    expected = payload;
                    source = src;
                    target = tgt;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            IEnumerator materials = InventoryHelpers.RunWithInventoryRestore(
                player,
                DoublePaste(player, projection, expected, source, target, reporter));
            while (materials.MoveNext())
                yield return materials.Current;
        }

        private IEnumerator DoublePaste(
            Player player,
            Core.Projection projection,
            Payload expected,
            Point source,
            Point target,
            ITestCaseReporter reporter)
        {
            // --- Give once, paste twice, tear down; inventory restore wraps the caller.

            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, CaseId))
            {
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            bool matched = false;
            string? matchError = null;
            IEnumerator passes = PasteHelpers.RunPasteMatchPassesThenTeardown(
                projection,
                expected,
                reporter,
                CaseId,
                passes: 2,
                (ok, err) =>
                {
                    matched = ok;
                    matchError = err;
                });
            while (passes.MoveNext())
                yield return passes.Current;

            if (!matched)
            {
                if (matchError is not null)
                    reporter.Fail(CaseId, matchError);
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (clear.MoveNext())
                yield return clear.Current;
            reporter.Pass(CaseId, "Second paste left a single matching cell.");
        }
    }

    /// <summary>A full main inventory refuses GiveRequiredItems without mutating slots.</summary>
    [TestSubject]
    internal sealed class TestGiveRequiredItemsFailsWhenFull
    {
        private const string CaseId = "paste_N09";

        [Negative]
        [CaseTag("paste_N09")]
        [Scenario("GiveRequiredItems fails when the main inventory has no free space")]
        public IEnumerator test_give_fails_when_inventory_full(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → in-range chamber → fill inventory → give must fail unchanged.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true),
                    reporter,
                    CaseId));
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                CaseId,
                (ok, proj, _, src, tgt, _) =>
                {
                    joined = ok;
                    projection = proj;
                    source = src;
                    target = tgt;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            InventoryHelpers.InventorySnapshot before = InventoryHelpers.SnapshotInventory(player);
            InventoryHelpers.FillMainInventory(player, ItemID.DirtBlock);
            InventoryHelpers.InventorySnapshot full = InventoryHelpers.SnapshotInventory(player);

            bool given = InventoryHelpers.GiveRequiredItems(player, projection, reporter: null, caseTag: CaseId);
            bool unchanged = InventoryHelpers.InventoryEquals(player, full);

            InventoryHelpers.RestoreInventory(player, before);
            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (clear.MoveNext())
                yield return clear.Current;

            if (given)
            {
                reporter.Fail(CaseId, "GiveRequiredItems succeeded with a full main inventory.");
                yield break;
            }

            if (!unchanged)
            {
                reporter.Fail(CaseId, "GiveRequiredItems mutated the inventory after a space failure.");
                yield break;
            }

            reporter.Pass(CaseId, "GiveRequiredItems failed without mutating a full inventory.");
        }
    }

    /// <summary>A paste-style chamber stack seats the player in range, then one step past the reach inflate.</summary>
    [TestSubject]
    internal sealed class TestChamberSeatContract
    {
        private const string CaseId = "paste_O10";

        [Other]
        [CaseTag("paste_O10")]
        [Scenario("Paste chamber seats the player in range and out of range")]
        public IEnumerator test_in_and_out_of_range_seats(Player player, ITestCaseReporter reporter)
        {
            // --- Pack the stone paste stack, assert the in-range stand, then the out-of-range stand.

            return FixtureEnumerators.Pump(
                StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true));
        }

        /// <summary>Checks both seat contracts against the target chamber reach ring.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- The stack stays active for the body, so seat picks and the live player tile can be compared.

            ChamberStack? stack = TestChamberSystem.Instance.ActiveStack;
            if (stack is null)
            {
                reporter.Fail(CaseId, "Chamber stack is not active after seating.", TestPhase.Setup);
                yield break;
            }

            Rectangle target = stack.Require("target").Subject;
            Rectangle search = InventoryManager.GetInventorySearchArea(target);
            Point live = player.Center.ToTileCoordinates();
            if (!search.Contains(live.X, live.Y))
            {
                reporter.Fail(CaseId, $"In-range seat left the player at ({live.X},{live.Y}), outside the target reach ring.");
                yield break;
            }

            Rectangle subject = new(target.X * 16, target.Y * 16, target.Width * 16, target.Height * 16);
            if (player.Hitbox.Intersects(subject))
            {
                reporter.Fail(CaseId, $"In-range seat left the player hitbox inside the target subject at ({live.X},{live.Y}).");
                yield break;
            }

            if (!stack.TryPickSeat(target, inRange: true, out Point inSeat, out string? inError))
            {
                reporter.Fail(CaseId, inError ?? "In-range seat pick failed.");
                yield break;
            }

            if (!stack.TryPickSeat(target, inRange: false, out Point outSeat, out string? outError))
            {
                reporter.Fail(CaseId, outError ?? "Out-of-range seat pick failed.");
                yield break;
            }

            if (inSeat.Y != target.Bottom || (inSeat.X >= target.Left && inSeat.X < target.Right))
            {
                reporter.Fail(CaseId, $"In-range seat ({inSeat.X},{inSeat.Y}) occupies the target subject columns.");
                yield break;
            }

            if (!search.Contains(inSeat.X, inSeat.Y))
            {
                reporter.Fail(CaseId, $"In-range seat ({inSeat.X},{inSeat.Y}) is outside the target reach ring.");
                yield break;
            }

            if (search.Contains(outSeat.X, outSeat.Y))
            {
                reporter.Fail(CaseId, $"Out-of-range seat ({outSeat.X},{outSeat.Y}) is still inside the target reach ring.");
                yield break;
            }

            IEnumerator leaveReach = stack.MoveToSeat(player, reporter, CaseId, inRange: false, reach: target);
            while (leaveReach.MoveNext())
                yield return leaveReach.Current;

            live = player.Center.ToTileCoordinates();
            if (live != outSeat || search.Contains(live.X, live.Y))
            {
                reporter.Fail(
                    CaseId,
                    $"Out-of-range move left the player at ({live.X},{live.Y}); expected ({outSeat.X},{outSeat.Y}).");
                yield break;
            }

            reporter.Pass(CaseId, "Paste chamber seated the player in range, then out of range.");
        }
    }

    /// <summary>An empty payload clears tiles already sitting in the target area.</summary>
    [TestSubject]
    internal sealed class TestEmptyPayloadClearsTarget
    {
        private const string CaseId = "paste_P11";

        [Positive]
        [CaseTag("paste_P11")]
        [Scenario("An empty payload clears the occupied paste target")]
        public IEnumerator test_empty_payload_clears_target(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → in-range chamber → stone on target → empty payload paste → air.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true),
                    reporter,
                    CaseId));
        }

        /// <summary>Places stone on the target, pastes empty air, and asserts the cell is clear.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Copy the source stone so the projection is defined, then replace the payload with air.

            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                CaseId,
                (ok, proj, _, src, tgt, _) =>
                {
                    joined = ok;
                    projection = proj;
                    source = src;
                    target = tgt;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            if (!StonePasteFixture.PlaceStone(target, out string? placeError))
            {
                reporter.Fail(CaseId, placeError ?? "Failed to occupy the target with stone.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            projection.SetPayload(PasteHelpers.CreateEmptyPayload(1, 1));

            bool pasted = false;
            string? pasteError = null;
            IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                projection,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    pasted = ok;
                    pasteError = err;
                });
            while (paste.MoveNext())
                yield return paste.Current;

            bool targetCleared = !Main.tile[target.X, target.Y].HasTile;
            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (clear.MoveNext())
                yield return clear.Current;

            if (!pasted)
            {
                reporter.Fail(CaseId, pasteError ?? "Empty payload paste did not complete.");
                yield break;
            }

            if (!targetCleared)
            {
                reporter.Fail(CaseId, "Empty payload left the target occupied.");
                yield break;
            }

            reporter.Pass(CaseId, "Empty payload cleared the occupied target.");
        }
    }

    /// <summary>A Store clear with a full inventory finishes instead of hanging.</summary>
    [TestSubject]
    internal sealed class TestStoreClearFinishesWhenInventoryFull
    {
        private const string CaseId = "paste_N12";

        [Negative]
        [CaseTag("paste_N12")]
        [Scenario("Store clear with a full inventory finishes and does not hang")]
        public IEnumerator test_store_clear_finishes_when_inventory_full(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → Store drop → fill inventory → empty payload over stone → paste completes.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true),
                    reporter,
                    CaseId));
        }

        /// <summary>Fills inventory, stores a clear of the occupied target, and requires completion.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Store cannot take the stone into a full inventory; the paste must still finish.

            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                CaseId,
                (ok, proj, _, src, tgt, _) =>
                {
                    joined = ok;
                    projection = proj;
                    source = src;
                    target = tgt;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            if (!StonePasteFixture.PlaceStone(target, out string? placeError))
            {
                reporter.Fail(CaseId, placeError ?? "Failed to occupy the target with stone.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            PreferencesConfig client = ModContent.GetInstance<PreferencesConfig>();
            PolicyConfig server = ModContent.GetInstance<PolicyConfig>();
            client.Phases.Clear.Strategy.ItemDrop = ClearItemDropStyle.Store;
            server.Phases.Clear.Strategy.ItemDrop = ClearItemDropStyle.Store;

            InventoryHelpers.InventorySnapshot before = InventoryHelpers.SnapshotInventory(player);
            InventoryHelpers.FillMainInventory(player, ItemID.DirtBlock);
            projection.SetPayload(PasteHelpers.CreateEmptyPayload(1, 1));

            bool pasted = false;
            string? pasteError = null;
            IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                projection,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    pasted = ok;
                    pasteError = err;
                },
                toleratePlacementErrors: true);
            while (paste.MoveNext())
                yield return paste.Current;

            bool stoneRemains = Main.tile[target.X, target.Y].HasTile
                && Main.tile[target.X, target.Y].TileType == TileID.Stone;
            InventoryHelpers.RestoreInventory(player, before);
            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (clear.MoveNext())
                yield return clear.Current;

            if (!pasted)
            {
                reporter.Fail(CaseId, pasteError ?? "Store clear hung or interrupted with a full inventory.");
                yield break;
            }

            if (!stoneRemains)
            {
                reporter.Fail(CaseId, "Store clear removed the stone even though inventory was full.");
                yield break;
            }

            reporter.Pass(CaseId, "Store clear finished with a full inventory and left the stone.");
        }
    }

    /// <summary>A 2x1 empty payload clears mixed stone and air cells.</summary>
    [TestSubject]
    internal sealed class TestEmptyPayloadClearsMixedRow
    {
        private const string CaseId = "paste_B13";

        [Boundary]
        [CaseTag("paste_B13")]
        [Scenario("A 2x1 empty payload clears mixed stone and air")]
        public IEnumerator test_empty_payload_clears_mixed_row(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → 2x1 chamber → stone on the left target cell → empty paste → both air.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunSizedChamber(player, RunBody(player, reporter), reporter, CaseId, width: 2, height: 1),
                    reporter,
                    CaseId));
        }

        /// <summary>Occupies one of two target cells, pastes empty air, and requires both cells clear.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Transparent clear must cover the empty payload cell and the occupied neighbor.

            MpCoordinator.GetStoneCells(out Point source, out Point target);
            Core.Projection? projection = null;
            try
            {
                if (!StonePasteFixture.PlaceStone(target, out string? placeError))
                {
                    reporter.Fail(CaseId, placeError ?? "Failed to occupy the left target cell.");
                    yield break;
                }

                StonePasteFixture.ClearTile(new Point(target.X + 1, target.Y));

                var area = new Rectangle(target.X, target.Y, 2, 1);
                if (!StonePasteFixture.TryCreateProjection(
                        player,
                        area,
                        copyWorldPayload: false,
                        out projection,
                        out string? setupError)
                    || projection is null)
                {
                    reporter.Fail(CaseId, setupError ?? "Projection setup failed.");
                    yield break;
                }

                projection.SetPayload(PasteHelpers.CreateEmptyPayload(2, 1));

                bool pasted = false;
                string? pasteError = null;
                IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                    projection,
                    reporter,
                    CaseId,
                    (ok, err) =>
                    {
                        pasted = ok;
                        pasteError = err;
                    });
                while (paste.MoveNext())
                    yield return paste.Current;

                bool leftClear = !Main.tile[target.X, target.Y].HasTile;
                bool rightClear = !Main.tile[target.X + 1, target.Y].HasTile;
                if (!pasted)
                {
                    reporter.Fail(CaseId, pasteError ?? "Empty 2x1 paste did not complete.");
                    yield break;
                }

                if (!leftClear || !rightClear)
                {
                    reporter.Fail(CaseId, "Empty 2x1 payload left a target cell occupied.");
                    yield break;
                }

                reporter.Pass(CaseId, "Empty 2x1 payload cleared mixed stone and air.");
            }
            finally
            {
                StonePasteFixture.Cleanup(player, projection);
                StonePasteFixture.ClearTile(source);
                StonePasteFixture.ClearTile(target);
                StonePasteFixture.ClearTile(new Point(target.X + 1, target.Y));
            }
        }
    }

    /// <summary>An empty payload onto already-air target completes and stays air.</summary>
    [TestSubject]
    internal sealed class TestEmptyPayloadOnAir
    {
        private const string CaseId = "paste_O14";

        [Other]
        [CaseTag("paste_O14")]
        [Scenario("An empty payload onto air completes and stays air")]
        public IEnumerator test_empty_payload_on_air_stays_air(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → in-range chamber → air target → empty paste → still air.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true),
                    reporter,
                    CaseId));
        }

        /// <summary>Pastes empty air onto an already empty target and requires completion.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Copy is unused; the payload is replaced with air before paste.

            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                CaseId,
                (ok, proj, _, src, tgt, _) =>
                {
                    joined = ok;
                    projection = proj;
                    source = src;
                    target = tgt;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            StonePasteFixture.ClearTile(target);
            projection.SetPayload(PasteHelpers.CreateEmptyPayload(1, 1));

            bool pasted = false;
            string? pasteError = null;
            IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                projection,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    pasted = ok;
                    pasteError = err;
                });
            while (paste.MoveNext())
                yield return paste.Current;

            bool stayedAir = !Main.tile[target.X, target.Y].HasTile;
            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (clear.MoveNext())
                yield return clear.Current;

            if (!pasted)
            {
                reporter.Fail(CaseId, pasteError ?? "Empty payload paste onto air did not complete.");
                yield break;
            }

            if (!stayedAir)
            {
                reporter.Fail(CaseId, "Empty payload paste onto air left the target occupied.");
                yield break;
            }

            reporter.Pass(CaseId, "Empty payload onto air completed and stayed air.");
        }
    }

    /// <summary>A two-cell Store clear with a full inventory finishes and leaves both stones.</summary>
    [TestSubject]
    internal sealed class TestStoreClearTwoCellsFinishWhenInventoryFull
    {
        private const string CaseId = "paste_N13";

        [Negative]
        [CaseTag("paste_N13")]
        [Scenario("Store clear of two cells with a full inventory finishes and leaves the stones")]
        public IEnumerator test_store_clear_two_cells_finish_when_inventory_full(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → 2x1 chamber → Store → full inventory → empty paste → both stones remain.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunSizedChamber(player, RunBody(player, reporter), reporter, CaseId, width: 2, height: 1),
                    reporter,
                    CaseId));
        }

        /// <summary>Occupies both target cells, stores a clear with a full inventory, and requires both stones.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Each blocked Store clear must skip instead of hanging the second cell.

            MpCoordinator.GetStoneCells(out Point source, out Point target);
            Core.Projection? projection = null;
            Point right = new(target.X + 1, target.Y);
            try
            {
                if (!StonePasteFixture.PlaceStone(target, out string? leftError))
                {
                    reporter.Fail(CaseId, leftError ?? "Failed to occupy the left target cell.");
                    yield break;
                }

                if (!StonePasteFixture.PlaceStone(right, out string? rightError))
                {
                    reporter.Fail(CaseId, rightError ?? "Failed to occupy the right target cell.");
                    yield break;
                }

                PreferencesConfig client = ModContent.GetInstance<PreferencesConfig>();
                PolicyConfig server = ModContent.GetInstance<PolicyConfig>();
                client.Phases.Clear.Strategy.ItemDrop = ClearItemDropStyle.Store;
                server.Phases.Clear.Strategy.ItemDrop = ClearItemDropStyle.Store;

                var area = new Rectangle(target.X, target.Y, 2, 1);
                if (!StonePasteFixture.TryCreateProjection(
                        player,
                        area,
                        copyWorldPayload: false,
                        out projection,
                        out string? setupError)
                    || projection is null)
                {
                    reporter.Fail(CaseId, setupError ?? "Projection setup failed.");
                    yield break;
                }

                InventoryHelpers.InventorySnapshot before = InventoryHelpers.SnapshotInventory(player);
                InventoryHelpers.FillMainInventory(player, ItemID.DirtBlock);
                projection.SetPayload(PasteHelpers.CreateEmptyPayload(2, 1));

                bool pasted = false;
                string? pasteError = null;
                IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                    projection,
                    reporter,
                    CaseId,
                    (ok, err) =>
                    {
                        pasted = ok;
                        pasteError = err;
                    },
                    toleratePlacementErrors: true);
                while (paste.MoveNext())
                    yield return paste.Current;

                bool leftStone = Main.tile[target.X, target.Y].HasTile && Main.tile[target.X, target.Y].TileType == TileID.Stone;
                bool rightStone = Main.tile[right.X, right.Y].HasTile && Main.tile[right.X, right.Y].TileType == TileID.Stone;
                InventoryHelpers.RestoreInventory(player, before);

                if (!pasted)
                {
                    reporter.Fail(CaseId, pasteError ?? "Two-cell Store clear hung or interrupted with a full inventory.");
                    yield break;
                }

                if (!leftStone || !rightStone)
                {
                    reporter.Fail(CaseId, "Two-cell Store clear removed a stone even though inventory was full.");
                    yield break;
                }

                reporter.Pass(CaseId, "Two-cell Store clear finished and left both stones.");
            }
            finally
            {
                StonePasteFixture.Cleanup(player, projection);
                StonePasteFixture.ClearTile(source);
                StonePasteFixture.ClearTile(target);
                StonePasteFixture.ClearTile(right);
            }
        }
    }

    /// <summary>A stuck Store clear finishes, leaves the stone, and records one skip.</summary>
    [TestSubject]
    internal sealed class TestStoreClearRecordsOneSkip
    {
        private const string CaseId = "paste_N18";

        [Negative]
        [CaseTag("paste_N18")]
        [Scenario("Store clear with a full inventory finishes, leaves the stone, and records one skip")]
        public IEnumerator test_store_clear_records_one_skip(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → Store → full inventory → empty paste → one recorded skip and leftover stone.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true),
                    reporter,
                    CaseId));
        }

        /// <summary>Occupies the target, refuses the Store clear, and requires one skip in the placement summary.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- The skip is the placement summary; the stone itself is paste_N12's leftover assertion.

            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;
            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                CaseId,
                (ok, proj, _, src, tgt, _) =>
                {
                    joined = ok;
                    projection = proj;
                    source = src;
                    target = tgt;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
                yield break;

            if (!StonePasteFixture.PlaceStone(target, out string? placeError))
            {
                reporter.Fail(CaseId, placeError ?? "Failed to occupy the target with stone.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            PreferencesConfig client = ModContent.GetInstance<PreferencesConfig>();
            PolicyConfig server = ModContent.GetInstance<PolicyConfig>();
            client.Phases.Clear.Strategy.ItemDrop = ClearItemDropStyle.Store;
            server.Phases.Clear.Strategy.ItemDrop = ClearItemDropStyle.Store;
            InventoryHelpers.InventorySnapshot before = InventoryHelpers.SnapshotInventory(player);
            InventoryHelpers.FillMainInventory(player, ItemID.DirtBlock);
            projection.SetPayload(PasteHelpers.CreateEmptyPayload(1, 1));

            PastingSystem pastingSystem = ModContent.GetInstance<PastingSystem>();
            if (!pastingSystem.StartPaste(projection, out PasteRejectReason rejectReason))
            {
                reporter.Fail(CaseId, $"Paste rejected: {rejectReason}.");
                InventoryHelpers.RestoreInventory(player, before);
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            int steps = 0;
            while (pastingSystem.HasActiveOperationFor(projection) && steps < 200)
            {
                steps++;
                yield return null;
            }

            string? placementSummary = null;
            bool pasted = !pastingSystem.HasActiveOperationFor(projection)
                && pastingSystem.TryConsumePasteEnded(projection, out bool completed, out placementSummary)
                && completed;
            if (!pasted)
            {
                pastingSystem.StopPaste(projection);
                reporter.Fail(CaseId, "Store clear hung or interrupted with a full inventory.");
                InventoryHelpers.RestoreInventory(player, before);
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            bool stoneRemains = Main.tile[target.X, target.Y].HasTile
                && Main.tile[target.X, target.Y].TileType == TileID.Stone;
            InventoryHelpers.RestoreInventory(player, before);
            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
            while (clear.MoveNext())
                yield return clear.Current;

            if (!stoneRemains)
            {
                reporter.Fail(CaseId, "Store clear removed the stone even though inventory was full.");
                yield break;
            }

            if (placementSummary is null || !placementSummary.StartsWith("1 ", System.StringComparison.Ordinal))
            {
                reporter.Fail(CaseId, $"Expected one recorded skip, got '{placementSummary ?? "none"}'.");
                yield break;
            }

            reporter.Pass(CaseId, $"Store clear finished, left the stone, and recorded one skip ({placementSummary}).");
        }
    }
}
#endif
