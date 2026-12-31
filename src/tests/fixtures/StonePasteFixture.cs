#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>
    /// Test Fixture chain for stone paste (SP, listen host, or remote joiner):
    /// StoneWorldPrepared → ProjectionCopied → ProjectionMoved → (Materials*) → PasteExecuted → Teardown.
    /// </summary>
    internal static class StonePasteFixture
    {
        /// <summary>Fixture node StoneWorldPrepared: place a single stone tile.</summary>
        public static bool PlaceStone(Point tile, out string? error)
        {
            // --- Clear the cell, then PlaceTile stone forced and mute.
            error = null;
            if (!WorldGen.InWorld(tile.X, tile.Y))
            {
                error = $"Tile out of world: ({tile.X},{tile.Y}).";
                return false;
            }

            TestChamberSystem.Instance.ClearCell(tile.X, tile.Y);
            bool placed = WorldGen.PlaceTile(tile.X, tile.Y, TileID.Stone, mute: true, forced: true, plr: -1, style: 0);
            if (!placed || !Main.tile[tile.X, tile.Y].HasTile || Main.tile[tile.X, tile.Y].TileType != TileID.Stone)
            {
                error = $"Failed to place stone at ({tile.X},{tile.Y}).";
                return false;
            }

            return true;
        }

        /// <summary>Clears a single world tile without dropping items.</summary>
        public static void ClearTile(Point tile)
        {
            TestChamberSystem.Instance.ClearCell(tile.X, tile.Y);
        }

        /// <summary>Fixture node ProjectionCopied: selection + projection over an area.</summary>
        public static bool TryCreateProjection(
            Player player,
            Rectangle area,
            bool copyWorldPayload,
            out Core.Projection? projection,
            out string? error)
        {
            // --- NewSelection + SetBounds, then NewProjection from that selection.
            projection = null;
            error = null;
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();

            selectionSystem.NewSelection(player);
            selectionSystem.SetBounds(player, area);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                error = "Failed to define selection for paste setup.";
                return false;
            }

            projection = projectionSystem.NewProjection(player, selection, copyWorldPayload);
            if (projection is null || !projection.IsDefined)
            {
                error = "Failed to create projection for paste setup.";
                selectionSystem.ClearSelection(player);
                return false;
            }

            return true;
        }

        /// <summary>Removes the projection and clears the player's selection.</summary>
        public static void Cleanup(Player player, Core.Projection? projection)
        {
            // --- Unlock/remove projection if present, then clear selection state.
            if (projection is not null)
            {
                ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
                if (projection.IsLocked)
                    projection.Unlock();
                projectionSystem.RemoveProjection(projection);
            }

            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
        }

        /// <summary>
        /// Packs source and target chambers, seats the player, applies supports, then runs <paramref name="body"/>.
        /// </summary>
        public static IEnumerator RunChamber(
            Player player,
            IEnumerator body,
            ITestCaseReporter reporter,
            string caseTag,
            bool inRange,
            bool chest = false,
            bool secondTarget = false)
        {
            // --- Bottom support is obsidian brick. A chest, when requested, shares the top edge of the targets.

            if (!TestChamberSystem.Instance.HasOrigin)
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.", TestPhase.Setup);
                yield break;
            }

            ChamberStack stack = TestChamberSystem.Instance.BeginStack();
            IEnumerator? run = null;
            try
            {
                stack.Push(1, 1, SupportSide.Bottom, supportTile: TileID.ObsidianBrick, name: "source");
                Chamber target = stack.Push(1, 1, SupportSide.Bottom, supportTile: TileID.ObsidianBrick, name: "target");
                var anchors = new List<Chamber> { target };
                if (secondTarget)
                {
                    Chamber targetB = stack.Push(1, 1, SupportSide.Bottom, supportTile: TileID.ObsidianBrick, name: "targetB");
                    anchors.Add(targetB);
                }

                if (chest)
                {
                    stack.PushAgainst(
                        anchors,
                        SupportSide.Top,
                        width: 2,
                        height: 2,
                        support: SupportSide.Bottom,
                        supportTile: TileID.ObsidianBrick,
                        chest: true,
                        name: "chest");
                }

                run = stack.Run(player, reporter, caseTag, body, inRange, target.Subject);
                while (run.MoveNext())
                    yield return run.Current;
            }
            finally
            {
                if (run is null)
                    stack.Dispose();
                (run as IDisposable)?.Dispose();
            }
        }

        /// <summary>
        /// Packs source and target chambers of the given size, seats the player, then runs <paramref name="body"/>.
        /// </summary>
        public static IEnumerator RunSizedChamber(
            Player player,
            IEnumerator body,
            ITestCaseReporter reporter,
            string caseTag,
            int width,
            int height)
        {
            // --- Same bottom platform as the 1x1 stone stack, sized to the payload under test.

            if (!TestChamberSystem.Instance.HasOrigin)
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.", TestPhase.Setup);
                yield break;
            }

            ChamberStack stack = TestChamberSystem.Instance.BeginStack();
            IEnumerator? run = null;
            try
            {
                stack.Push(width, height, SupportSide.Bottom, supportTile: TileID.ObsidianBrick, name: "source");
                Chamber target = stack.Push(width, height, SupportSide.Bottom, supportTile: TileID.ObsidianBrick, name: "target");
                run = stack.Run(player, reporter, caseTag, body, seatInRange: true, reach: target.Subject);
                while (run.MoveNext())
                    yield return run.Current;
            }
            finally
            {
                if (run is null)
                    stack.Dispose();
                (run as IDisposable)?.Dispose();
            }
        }

        /// <summary>
        /// Join at ProjectionMoved via authority world setup (SP / listen host / remote).
        /// Caller must Cleanup projection; use <see cref="ClearWorldCells"/> for chamber tiles.
        /// </summary>
        public static IEnumerator JoinProjectionMoved(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            System.Action<bool, Core.Projection?, Payload, Point, Point, string?> onComplete)
        {
            // --- Authority place stone + clear target, then copy/move like paste-mp stone Cases.

            MpCoordinator.GetStoneCells(out Point source, out Point target);

            if (Workflow.FailIf(
                    reporter,
                    caseTag,
                    TestPhase.Setup,
                    WorldGen.InWorld(source.X, source.Y) && WorldGen.InWorld(target.X, target.Y)
                        ? null
                        : $"Stone cells are outside the world: ({source.X},{source.Y}) ({target.X},{target.Y})."))
            {
                onComplete(false, null, Payload.Empty, source, target, "Stone cells are outside the world.");
                yield break;
            }

            bool setupOk = false;
            string? setupError = null;
            IEnumerator worldSetup = MpCoordinator.RequestWorldSetup(
                player,
                source,
                target,
                placeStoneAtSource: true,
                reporter,
                caseTag,
                (ok, err) =>
                {
                    setupOk = ok;
                    setupError = err;
                });
            while (worldSetup.MoveNext())
                yield return worldSetup.Current;

            if (!setupOk)
            {
                string error = setupError ?? "World setup failed.";
                Workflow.FailIf(reporter, caseTag, TestPhase.Setup, error);
                onComplete(false, null, Payload.Empty, source, target, error);
                yield break;
            }

            if (!MpCoordinator.TryCreateMovedStoneProjection(
                    player,
                    source,
                    target,
                    out Core.Projection? projection,
                    out Payload expected,
                    out string? projectionError)
                || projection is null)
            {
                string error = projectionError ?? "Projection setup failed.";
                Workflow.FailIf(reporter, caseTag, TestPhase.Setup, error);
                onComplete(false, null, Payload.Empty, source, target, error);
                yield break;
            }

            if (Workflow.FailIf(
                    reporter,
                    caseTag,
                    TestPhase.Setup,
                    projection.IsDefined ? null : "Moved stone projection is not defined."))
            {
                onComplete(false, null, Payload.Empty, source, target, "Moved stone projection is not defined.");
                yield break;
            }

            onComplete(true, projection, expected, source, target, null);
        }

        /// <summary>Clears chamber stone cells and the material chest, when this case placed one, on the paste authority.</summary>
        public static IEnumerator ClearWorldCells(
            Player player,
            Point source,
            Point target,
            ITestCaseReporter reporter,
            string caseTag)
        {
            // --- Reuse MP cleanup so remote joiners do not leave authoritative residue.

            bool clearChest = MpCoordinator.HasChestChamber();
            Point chestOrigin = clearChest ? MpCoordinator.GetMaterialChestOrigin() : source;
            IEnumerator cleanup = MpCoordinator.RequestCleanup(
                player,
                source,
                target,
                chestOrigin,
                reporter,
                caseTag,
                (_, _) => { },
                clearChest);
            while (cleanup.MoveNext())
                yield return cleanup.Current;
        }

        /// <summary>Runs a paste, diffs expected vs world, then tears down the paste area.</summary>
        public static IEnumerator PasteDiffAndTeardown(
            Player player,
            Core.Projection projection,
            Payload expected,
            string caseTag,
            ITestCaseReporter reporter,
            string passMessage,
            bool alsoAssertSourceCleared = false,
            Point? sourceTile = null,
            bool compareFrames = true,
            bool compareEntities = false,
            bool requireWorldMatch = true)
        {
            // --- Yielded paste, optional target diff, optional source-clear check, teardown, cleanup.

            bool pasteOk = false;
            string? pasteError = null;
            IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                projection,
                reporter,
                caseTag,
                (ok, err) =>
                {
                    pasteOk = ok;
                    pasteError = err;
                });

            while (paste.MoveNext())
                yield return paste.Current;

            if (!pasteOk)
            {
                reporter.Fail(caseTag, pasteError ?? "Paste execution failed.");
                IEnumerator teardownFailed = PasteHelpers.TeardownPasteArea(
                    projection, expected.Width, expected.Height, reporter, caseTag);
                while (teardownFailed.MoveNext())
                    yield return teardownFailed.Current;
                Cleanup(player, projection);
                yield break;
            }

            if (requireWorldMatch)
            {
                Payload actual = Payload.FromWorld(projection.TargetArea);
                if (!PayloadAssert.TryMatch(caseTag, reporter, expected, actual, projection.TargetArea, compareFrames))
                {
                    IEnumerator teardownFail = PasteHelpers.TeardownPasteArea(
                        projection, expected.Width, expected.Height, reporter, caseTag);
                    while (teardownFail.MoveNext())
                        yield return teardownFail.Current;
                    Cleanup(player, projection);
                    yield break;
                }

                if (compareEntities && !PayloadAssert.TryMatchEntities(caseTag, reporter, expected, actual))
                {
                    IEnumerator teardownEntities = PasteHelpers.TeardownPasteArea(
                        projection, expected.Width, expected.Height, reporter, caseTag);
                    while (teardownEntities.MoveNext())
                        yield return teardownEntities.Current;
                    Cleanup(player, projection);
                    yield break;
                }
            }

            if (alsoAssertSourceCleared && sourceTile is Point src)
            {
                Tile source = Main.tile[src.X, src.Y];
                if (source.HasTile)
                {
                    reporter.Fail(caseTag, $"Cut paste left source tile at ({src.X},{src.Y}).");
                    IEnumerator teardownCut = PasteHelpers.TeardownPasteArea(
                        projection, expected.Width, expected.Height, reporter, caseTag);
                    while (teardownCut.MoveNext())
                        yield return teardownCut.Current;
                    Cleanup(player, projection);
                    yield break;
                }
            }

            IEnumerator teardown = PasteHelpers.TeardownPasteArea(
                projection, expected.Width, expected.Height, reporter, caseTag);
            while (teardown.MoveNext())
                yield return teardown.Current;

            Cleanup(player, projection);
            reporter.Pass(caseTag, passMessage);
        }

        /// <summary>
        /// Runs a paste that should not place tiles (missing materials); asserts the target stays air.
        /// Paste ops finish quickly when RetryOnMissingItems is false — they do not hang.
        /// </summary>
        public static IEnumerator PasteExpectNoPlaceAndCleanup(
            Player player,
            Core.Projection projection,
            string caseTag,
            ITestCaseReporter reporter,
            string passMessage,
            Point clearSource,
            Point clearTarget,
            int maxSteps = 180)
        {
            // --- Yield the paste, then require the target cell still empty.

            bool pasteFinished = false;
            string? pasteError = null;
            IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                projection,
                reporter,
                caseTag,
                (ok, err) =>
                {
                    pasteFinished = ok;
                    pasteError = err;
                },
                maxSteps,
                toleratePlacementErrors: true);

            while (paste.MoveNext())
                yield return paste.Current;

            if (!pasteFinished)
            {
                reporter.Fail(caseTag, pasteError ?? PasteHelpers.InterruptedMessage);
                Cleanup(player, projection);
                IEnumerator clearInterrupt = ClearWorldCells(player, clearSource, clearTarget, reporter, caseTag);
                while (clearInterrupt.MoveNext())
                    yield return clearInterrupt.Current;
                yield break;
            }

            Tile targetTile = Main.tile[clearTarget.X, clearTarget.Y];
            if (targetTile.HasTile)
            {
                reporter.Fail(
                    caseTag,
                    $"Paste placed tile type {targetTile.TileType} at ({clearTarget.X},{clearTarget.Y}) without required materials.");
                IEnumerator teardown = PasteHelpers.TeardownPasteArea(
                    projection, projection.Payload.Width, projection.Payload.Height, reporter, caseTag);
                while (teardown.MoveNext())
                    yield return teardown.Current;
                Cleanup(player, projection);
                IEnumerator clearFail = ClearWorldCells(player, clearSource, clearTarget, reporter, caseTag);
                while (clearFail.MoveNext())
                    yield return clearFail.Current;
                yield break;
            }

            reporter.Info($"{caseTag}: paste finished without placing.");
            Cleanup(player, projection);
            IEnumerator clear = ClearWorldCells(player, clearSource, clearTarget, reporter, caseTag);
            while (clear.MoveNext())
                yield return clear.Current;
            reporter.Pass(caseTag, passMessage);
        }
    }
}
#endif
