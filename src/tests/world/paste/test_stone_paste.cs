#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core;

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
            // --- DefaultPaste → out-of-range chamber → give items → paste → no place, stacks unchanged.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: false), reporter, CaseId));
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
            // --- Give while seated past reach; stacks must stay put during the paste.

            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, CaseId))
            {
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearGive = StonePasteFixture.ClearWorldCells(player, source, target, reporter, CaseId);
                while (clearGive.MoveNext())
                    yield return clearGive.Current;
                yield break;
            }

            int stoneBefore = InventoryHelpers.CountItem(player, ItemID.StoneBlock);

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

            if (PasteLimits.ExceedsVolume(projection, ModContent.GetInstance<PastingConfig>()))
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
}
#endif
