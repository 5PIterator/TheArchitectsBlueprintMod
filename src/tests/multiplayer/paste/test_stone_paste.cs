#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Server;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteMpTests
{
    /// <summary>Topology-neutral MP 1x1 stone paste with chest consumption and world sync asserts.</summary>
    [TestSubject]
    internal sealed class TestCopyOntoAir
    {
        private const string CaseId = "paste-mp_P01";

        [Positive]
        [CaseTag("paste-mp_P01")]
        [Scenario("Multiplayer 1x1 stone paste: authority setup, chest materials, paste, consumption, cell diff")]
        public IEnumerator test_target_matches_copied_cell(Player player, ITestCaseReporter reporter)
        {
            if (!TestCaseGuards.RequireMultiplayerClient(CaseId, reporter))
                yield break;

            IEnumerator chain = FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true, chest: true), reporter, CaseId));
            try
            {
                while (chain.MoveNext())
                    yield return chain.Current;
            }
            finally
            {
                (chain as System.IDisposable)?.Dispose();
            }
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            MpCoordinator.GetStoneCells(out Point source, out Point target);
            Point chestOrigin = MpCoordinator.GetMaterialChestOrigin();

            bool setupOk = false;
            string? setupError = null;
            IEnumerator worldSetup = MpCoordinator.RequestWorldSetup(
                player,
                source,
                target,
                placeStoneAtSource: true,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    setupOk = ok;
                    setupError = err;
                });
            while (worldSetup.MoveNext())
                yield return worldSetup.Current;

            if (!setupOk)
            {
                reporter.Fail(CaseId, setupError ?? "World setup failed.");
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
                reporter.Fail(CaseId, projectionError ?? "Projection setup failed.");
                IEnumerator failCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (failCleanup.MoveNext())
                    yield return failCleanup.Current;
                yield break;
            }

            bool chestOk = false;
            string? chestError = null;
            IEnumerator chestPrepare = MpCoordinator.RequestChestPrepare(
                player,
                chestOrigin,
                projection,
                MpChestMode.Stock,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    chestOk = ok;
                    chestError = err;
                });
            while (chestPrepare.MoveNext())
                yield return chestPrepare.Current;

            if (!chestOk)
            {
                reporter.Fail(CaseId, chestError ?? "Chest prepare failed.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator chestFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (chestFailCleanup.MoveNext())
                    yield return chestFailCleanup.Current;
                yield break;
            }

            int consumableId = MpCoordinator.GetPrimaryConsumableItemId(projection);
            int beforeCount = MpCoordinator.CountPrimaryConsumableInChest(chestOrigin, projection);

            bool pasteOk = false;
            string? pasteError = null;
            IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                projection,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    pasteOk = ok;
                    pasteError = err;
                });
            while (paste.MoveNext())
                yield return paste.Current;

            if (!pasteOk)
            {
                reporter.Fail(CaseId, pasteError ?? "Paste execution failed.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator pasteFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (pasteFailCleanup.MoveNext())
                    yield return pasteFailCleanup.Current;
                yield break;
            }

            bool matchOk = false;
            string? matchError = null;
            IEnumerator waitMatch = MpCoordinator.WaitForTargetMatch(
                projection.TargetArea,
                expected,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    matchOk = ok;
                    matchError = err;
                });
            while (waitMatch.MoveNext())
                yield return waitMatch.Current;

            if (!matchOk)
            {
                Payload actual = Payload.FromWorld(projection.TargetArea);
                PayloadAssert.TryMatch(CaseId, reporter, expected, actual, projection.TargetArea);
                reporter.Fail(CaseId, matchError ?? "Target mismatch after paste.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator matchFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (matchFailCleanup.MoveNext())
                    yield return matchFailCleanup.Current;
                yield break;
            }

            if (consumableId > 0)
            {
                // Allow SyncChestItem from paste consumption to land on remote clients.
                for (int i = 0; i < 60; i++)
                    yield return null;

                int afterCount = MpCoordinator.CountChestItem(chestOrigin, consumableId);
                if (afterCount >= beforeCount)
                {
                    reporter.Fail(
                        CaseId,
                        $"Expected chest consumable item {consumableId} to decrease (before={beforeCount}, after={afterCount}).");
                    StonePasteFixture.Cleanup(player, projection);
                    IEnumerator consumeFailCleanup = MpCoordinator.RequestCleanup(
                        player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                    while (consumeFailCleanup.MoveNext())
                        yield return consumeFailCleanup.Current;
                    yield break;
                }

                reporter.Info($"{CaseId}: chest consumable {consumableId} {beforeCount} -> {afterCount}.");
            }

            if (projection.IsLocked)
            {
                reporter.Fail(CaseId, "Projection remained locked after paste completion.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator lockFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (lockFailCleanup.MoveNext())
                    yield return lockFailCleanup.Current;
                yield break;
            }

            StonePasteFixture.Cleanup(player, projection);

            bool cleanupOk = false;
            string? cleanupError = null;
            IEnumerator cleanup = MpCoordinator.RequestCleanup(
                player,
                source,
                target,
                chestOrigin,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    cleanupOk = ok;
                    cleanupError = err;
                });
            while (cleanup.MoveNext())
                yield return cleanup.Current;

            if (!cleanupOk)
            {
                reporter.Error(CaseId, cleanupError ?? "Cleanup failed.");
                yield break;
            }

            reporter.Pass(CaseId, "Multiplayer 1x1 stone paste matched, consumed chest materials, and unlocked.");
        }
    }

    /// <summary>Topology-neutral MP cut paste: target matches and source clears using chest materials.</summary>
    [TestSubject]
    internal sealed class TestCutClearsSource
    {
        private const string CaseId = "paste-mp_P02";

        [Positive]
        [CaseTag("paste-mp_P02")]
        [Scenario("Multiplayer 1x1 cut paste: stocked chest, target matches, source clears")]
        public IEnumerator test_source_clears(Player player, ITestCaseReporter reporter)
        {
            if (!TestCaseGuards.RequireMultiplayerClient(CaseId, reporter))
                yield break;

            IEnumerator chain = FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true, chest: true), reporter, CaseId));
            try
            {
                while (chain.MoveNext())
                    yield return chain.Current;
            }
            finally
            {
                (chain as System.IDisposable)?.Dispose();
            }
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            MpCoordinator.GetStoneCells(out Point source, out Point target);
            Point chestOrigin = MpCoordinator.GetMaterialChestOrigin();

            bool setupOk = false;
            string? setupError = null;
            IEnumerator worldSetup = MpCoordinator.RequestWorldSetup(
                player,
                source,
                target,
                placeStoneAtSource: true,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    setupOk = ok;
                    setupError = err;
                });
            while (worldSetup.MoveNext())
                yield return worldSetup.Current;

            if (!setupOk)
            {
                reporter.Fail(CaseId, setupError ?? "World setup failed.");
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
                reporter.Fail(CaseId, projectionError ?? "Projection setup failed.");
                IEnumerator failCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (failCleanup.MoveNext())
                    yield return failCleanup.Current;
                yield break;
            }

            projection.SetCut(true);
            if (!projection.CutSource)
            {
                reporter.Fail(CaseId, "Failed to enable CutSource.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator cutFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (cutFailCleanup.MoveNext())
                    yield return cutFailCleanup.Current;
                yield break;
            }

            bool chestOk = false;
            string? chestError = null;
            IEnumerator chestPrepare = MpCoordinator.RequestChestPrepare(
                player,
                chestOrigin,
                projection,
                MpChestMode.Stock,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    chestOk = ok;
                    chestError = err;
                });
            while (chestPrepare.MoveNext())
                yield return chestPrepare.Current;

            if (!chestOk)
            {
                reporter.Fail(CaseId, chestError ?? "Chest prepare failed.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator chestFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (chestFailCleanup.MoveNext())
                    yield return chestFailCleanup.Current;
                yield break;
            }

            bool pasteOk = false;
            string? pasteError = null;
            IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                projection,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    pasteOk = ok;
                    pasteError = err;
                });
            while (paste.MoveNext())
                yield return paste.Current;

            if (!pasteOk)
            {
                reporter.Fail(CaseId, pasteError ?? "Cut paste execution failed.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator pasteFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (pasteFailCleanup.MoveNext())
                    yield return pasteFailCleanup.Current;
                yield break;
            }

            bool matchOk = false;
            string? matchError = null;
            IEnumerator waitMatch = MpCoordinator.WaitForTargetMatch(
                projection.TargetArea,
                expected,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    matchOk = ok;
                    matchError = err;
                });
            while (waitMatch.MoveNext())
                yield return waitMatch.Current;

            if (!matchOk)
            {
                Payload actual = Payload.FromWorld(projection.TargetArea);
                PayloadAssert.TryMatch(CaseId, reporter, expected, actual, projection.TargetArea);
                reporter.Fail(CaseId, matchError ?? "Cut paste target mismatch.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator matchFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (matchFailCleanup.MoveNext())
                    yield return matchFailCleanup.Current;
                yield break;
            }

            bool sourceEmptyOk = false;
            string? sourceEmptyError = null;
            IEnumerator waitSource = MpCoordinator.WaitForTileEmpty(
                source,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    sourceEmptyOk = ok;
                    sourceEmptyError = err;
                });
            while (waitSource.MoveNext())
                yield return waitSource.Current;

            if (!sourceEmptyOk)
            {
                reporter.Fail(CaseId, sourceEmptyError ?? $"Cut paste left source tile at ({source.X},{source.Y}).");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator sourceFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (sourceFailCleanup.MoveNext())
                    yield return sourceFailCleanup.Current;
                yield break;
            }

            StonePasteFixture.Cleanup(player, projection);

            bool cleanupOk = false;
            string? cleanupError = null;
            IEnumerator cleanup = MpCoordinator.RequestCleanup(
                player,
                source,
                target,
                chestOrigin,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    cleanupOk = ok;
                    cleanupError = err;
                });
            while (cleanup.MoveNext())
                yield return cleanup.Current;

            if (!cleanupOk)
            {
                reporter.Error(CaseId, cleanupError ?? "Cleanup failed.");
                yield break;
            }

            reporter.Pass(CaseId, "Multiplayer cut paste matched the target and cleared the source.");
        }
    }

    /// <summary>Topology-neutral MP paste with an empty material chest; target stays air and projection unlocks.</summary>
    [TestSubject]
    internal sealed class TestRejectsEmptyChest
    {
        private const string CaseId = "paste-mp_N03";

        [Negative]
        [CaseTag("paste-mp_N03")]
        [Scenario("Multiplayer paste with empty material chest: no place, unlock")]
        public IEnumerator test_empty_chest_leaves_target(Player player, ITestCaseReporter reporter)
        {
            if (!TestCaseGuards.RequireMultiplayerClient(CaseId, reporter))
                yield break;

            IEnumerator chain = FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true, chest: true), reporter, CaseId));
            try
            {
                while (chain.MoveNext())
                    yield return chain.Current;
            }
            finally
            {
                (chain as System.IDisposable)?.Dispose();
            }
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            MpCoordinator.GetStoneCells(out Point source, out Point target);
            Point chestOrigin = MpCoordinator.GetMaterialChestOrigin();

            bool setupOk = false;
            string? setupError = null;
            IEnumerator worldSetup = MpCoordinator.RequestWorldSetup(
                player,
                source,
                target,
                placeStoneAtSource: true,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    setupOk = ok;
                    setupError = err;
                });
            while (worldSetup.MoveNext())
                yield return worldSetup.Current;

            if (!setupOk)
            {
                reporter.Fail(CaseId, setupError ?? "World setup failed.");
                yield break;
            }

            if (!MpCoordinator.TryCreateMovedStoneProjection(
                    player,
                    source,
                    target,
                    out Core.Projection? projection,
                    out _,
                    out string? projectionError)
                || projection is null)
            {
                reporter.Fail(CaseId, projectionError ?? "Projection setup failed.");
                IEnumerator failCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (failCleanup.MoveNext())
                    yield return failCleanup.Current;
                yield break;
            }

            bool chestOk = false;
            string? chestError = null;
            IEnumerator chestPrepare = MpCoordinator.RequestChestPrepare(
                player,
                chestOrigin,
                projection,
                MpChestMode.Empty,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    chestOk = ok;
                    chestError = err;
                });
            while (chestPrepare.MoveNext())
                yield return chestPrepare.Current;

            if (!chestOk)
            {
                reporter.Fail(CaseId, chestError ?? "Empty chest prepare failed.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator chestFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (chestFailCleanup.MoveNext())
                    yield return chestFailCleanup.Current;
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
                maxSteps: 180);
            while (paste.MoveNext())
                yield return paste.Current;

            for (int i = 0; i < 30; i++)
                yield return null;

            Tile targetTile = Main.tile[target.X, target.Y];
            if (targetTile.HasTile)
            {
                reporter.Fail(
                    CaseId,
                    $"Paste placed tile type {targetTile.TileType} at ({target.X},{target.Y}) without chest materials.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator placedFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (placedFailCleanup.MoveNext())
                    yield return placedFailCleanup.Current;
                yield break;
            }

            if (projection.IsLocked)
            {
                reporter.Fail(CaseId, "Projection remained locked after no-materials paste.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator lockFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (lockFailCleanup.MoveNext())
                    yield return lockFailCleanup.Current;
                yield break;
            }

            reporter.Info(
                pasteFinished
                    ? $"{CaseId}: paste finished without placing (missing materials dropped place tasks)."
                    : $"{CaseId}: paste did not finish ({pasteError}); target stayed air and unlocked.");

            StonePasteFixture.Cleanup(player, projection);

            bool cleanupOk = false;
            string? cleanupError = null;
            IEnumerator cleanup = MpCoordinator.RequestCleanup(
                player,
                source,
                target,
                chestOrigin,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    cleanupOk = ok;
                    cleanupError = err;
                });
            while (cleanup.MoveNext())
                yield return cleanup.Current;

            if (!cleanupOk)
            {
                reporter.Error(CaseId, cleanupError ?? "Cleanup failed.");
                yield break;
            }

            reporter.Pass(CaseId, "Multiplayer paste left the target empty without chest materials.");
        }
    }

    /// <summary>
    /// Topology-neutral MP lifecycle: second paste hits PlayerOperationLimit, first paste cancels, both unlock, no writes.
    /// </summary>
    [TestSubject]
    internal sealed class TestOperationLimitRejects
    {
        private const string CaseId = "paste-mp_B04";

        [Boundary]
        [CaseTag("paste-mp_B04")]
        [Scenario("Multiplayer paste lifecycle: operation-limit reject, cancel, unlock, no tile writes")]
        public IEnumerator test_operation_limit_rejects(Player player, ITestCaseReporter reporter)
        {
            // --- RetryOnMissing config → two projections, empty chest, reject B, cancel A.

            if (!TestCaseGuards.RequireMultiplayerClient(CaseId, reporter))
                yield break;

            IEnumerator chain = FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.RetryOnMissing,
                    StonePasteFixture.RunChamber(
                        player,
                        RunBody(player, reporter),
                        reporter,
                        CaseId,
                        inRange: true,
                        chest: true,
                        secondTarget: true),
                    reporter,
                    CaseId));
            try
            {
                while (chain.MoveNext())
                    yield return chain.Current;
            }
            finally
            {
                (chain as System.IDisposable)?.Dispose();
            }
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Nested enumerator keeps yields out of the config restore try/finally.

            MpCoordinator.GetStoneCells(out Point source, out Point target);
            Point targetB = MpCoordinator.GetNamedOrigin("targetB");
            Point chestOrigin = MpCoordinator.GetMaterialChestOrigin();

            bool setupOk = false;
            string? setupError = null;
            IEnumerator worldSetup = MpCoordinator.RequestWorldSetup(
                player,
                source,
                target,
                placeStoneAtSource: true,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    setupOk = ok;
                    setupError = err;
                });
            while (worldSetup.MoveNext())
                yield return worldSetup.Current;

            if (!setupOk)
            {
                reporter.Fail(CaseId, setupError ?? "World setup failed.");
                yield break;
            }

            bool setupBOk = false;
            string? setupBError = null;
            IEnumerator worldSetupB = MpCoordinator.RequestWorldSetup(
                player,
                source,
                targetB,
                placeStoneAtSource: true,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    setupBOk = ok;
                    setupBError = err;
                });
            while (worldSetupB.MoveNext())
                yield return worldSetupB.Current;

            if (!setupBOk)
            {
                reporter.Fail(CaseId, setupBError ?? "Secondary world setup failed.");
                IEnumerator setupBFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (setupBFailCleanup.MoveNext())
                    yield return setupBFailCleanup.Current;
                yield break;
            }

            if (!MpCoordinator.TryCreateMovedStoneProjection(
                    player,
                    source,
                    target,
                    out Core.Projection? projectionA,
                    out _,
                    out string? projectionAError)
                || projectionA is null)
            {
                reporter.Fail(CaseId, projectionAError ?? "Projection A setup failed.");
                IEnumerator failCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (failCleanup.MoveNext())
                    yield return failCleanup.Current;
                yield break;
            }

            if (!StonePasteFixture.TryCreateProjection(
                    player,
                    new Rectangle(source.X, source.Y, 1, 1),
                    copyWorldPayload: true,
                    out Core.Projection? projectionB,
                    out string? projectionBError)
                || projectionB is null
                || !projectionB.HasPayload)
            {
                reporter.Fail(CaseId, projectionBError ?? "Projection B setup failed.");
                StonePasteFixture.Cleanup(player, projectionA);
                IEnumerator failBCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (failBCleanup.MoveNext())
                    yield return failBCleanup.Current;
                yield break;
            }

            projectionB.MoveTo(targetB);

            bool chestOk = false;
            string? chestError = null;
            IEnumerator chestPrepare = MpCoordinator.RequestChestPrepare(
                player,
                chestOrigin,
                projectionA,
                MpChestMode.Empty,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    chestOk = ok;
                    chestError = err;
                });
            while (chestPrepare.MoveNext())
                yield return chestPrepare.Current;

            if (!chestOk)
            {
                reporter.Fail(CaseId, chestError ?? "Empty chest prepare failed.");
                StonePasteFixture.Cleanup(player, projectionA);
                StonePasteFixture.Cleanup(player, projectionB);
                IEnumerator chestFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (chestFailCleanup.MoveNext())
                    yield return chestFailCleanup.Current;
                yield break;
            }

            PastingSystem pastingSystem = ModContent.GetInstance<PastingSystem>();
            bool remote = MpCoordinator.UsesRemotePasteRequestPath();
            if (remote)
                PasteNetworking.ClearClientAckObservations();

            if (!pastingSystem.StartPaste(projectionA, out PasteRejectReason startAReason))
            {
                reporter.Fail(CaseId, $"Paste A rejected unexpectedly: {startAReason}.");
                StonePasteFixture.Cleanup(player, projectionA);
                StonePasteFixture.Cleanup(player, projectionB);
                IEnumerator startAFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (startAFailCleanup.MoveNext())
                    yield return startAFailCleanup.Current;
                yield break;
            }

            int requestA = projectionA.Id;

            if (remote)
            {
                bool accepted = false;
                for (int i = 0; i < 180; i++)
                {
                    if (requestA > 0
                        && PasteNetworking.TryGetLatestAck(requestA, PasteAckKind.Accepted, out _))
                    {
                        accepted = true;
                        break;
                    }

                    if (!projectionA.IsLocked)
                        break;

                    yield return null;
                }

                if (!accepted)
                {
                    reporter.Fail(CaseId, "Paste A never received Accepted ACK before starting B.");
                    pastingSystem.StopPaste(projectionA);
                    StonePasteFixture.Cleanup(player, projectionA);
                    StonePasteFixture.Cleanup(player, projectionB);
                    IEnumerator acceptFailCleanup = MpCoordinator.RequestCleanup(
                        player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                    while (acceptFailCleanup.MoveNext())
                        yield return acceptFailCleanup.Current;
                    yield break;
                }
            }
            else if (!pastingSystem.HasActiveOperationFor(projectionA))
            {
                reporter.Fail(CaseId, "Paste A was not active before starting B.");
                StonePasteFixture.Cleanup(player, projectionA);
                StonePasteFixture.Cleanup(player, projectionB);
                IEnumerator activeFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (activeFailCleanup.MoveNext())
                    yield return activeFailCleanup.Current;
                yield break;
            }

            bool rejectOk = false;
            string? rejectError = null;
            IEnumerator expectReject = PasteHelpers.RunPasteExpectReject(
                projectionB,
                PasteRejectReason.PlayerOperationLimit,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    rejectOk = ok;
                    rejectError = err;
                });
            while (expectReject.MoveNext())
                yield return expectReject.Current;

            if (!rejectOk)
            {
                reporter.Fail(CaseId, rejectError ?? "Second paste did not hit PlayerOperationLimit.");
                pastingSystem.StopPaste(projectionA);
                StonePasteFixture.Cleanup(player, projectionA);
                StonePasteFixture.Cleanup(player, projectionB);
                IEnumerator rejectFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (rejectFailCleanup.MoveNext())
                    yield return rejectFailCleanup.Current;
                yield break;
            }

            pastingSystem.StopPaste(projectionA);

            for (int i = 0; i < 180; i++)
            {
                if (!projectionA.IsLocked && !projectionB.IsLocked)
                    break;

                yield return null;
            }

            if (projectionA.IsLocked || projectionB.IsLocked)
            {
                reporter.Fail(
                    CaseId,
                    $"Projection unlock failed (A locked={projectionA.IsLocked}, B locked={projectionB.IsLocked}).");
                StonePasteFixture.Cleanup(player, projectionA);
                StonePasteFixture.Cleanup(player, projectionB);
                IEnumerator unlockFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (unlockFailCleanup.MoveNext())
                    yield return unlockFailCleanup.Current;
                yield break;
            }

            if (remote && requestA > 0)
            {
                bool sawCancelOrFinish =
                    PasteNetworking.TryGetLatestAck(requestA, PasteAckKind.Cancelled, out _)
                    || PasteNetworking.TryGetLatestAck(requestA, PasteAckKind.Finished, out _);
                reporter.Info(
                    sawCancelOrFinish
                        ? $"{CaseId}: paste A observed Cancelled or Finished ACK."
                        : $"{CaseId}: paste A unlocked without Cancelled/Finished ACK (local teardown race).");
            }

            if (Main.tile[target.X, target.Y].HasTile || Main.tile[targetB.X, targetB.Y].HasTile)
            {
                reporter.Fail(CaseId, "Lifecycle paste wrote tiles unexpectedly.");
                StonePasteFixture.Cleanup(player, projectionA);
                StonePasteFixture.Cleanup(player, projectionB);
                IEnumerator writeFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (writeFailCleanup.MoveNext())
                    yield return writeFailCleanup.Current;
                yield break;
            }

            StonePasteFixture.Cleanup(player, projectionA);
            StonePasteFixture.Cleanup(player, projectionB);

            bool cleanupOk = false;
            string? cleanupError = null;
            IEnumerator cleanup = MpCoordinator.RequestCleanup(
                player,
                source,
                target,
                chestOrigin,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    cleanupOk = ok;
                    cleanupError = err;
                });
            while (cleanup.MoveNext())
                yield return cleanup.Current;

            bool cleanupBOk = false;
            IEnumerator cleanupB = MpCoordinator.RequestCleanup(
                player,
                source,
                targetB,
                chestOrigin,
                reporter,
                CaseId,
                (ok, _) => cleanupBOk = ok);
            while (cleanupB.MoveNext())
                yield return cleanupB.Current;

            if (!cleanupOk || !cleanupBOk)
            {
                reporter.Error(CaseId, cleanupError ?? "Cleanup failed.");
                yield break;
            }

            reporter.Pass(CaseId, "Multiplayer lifecycle rejected the second paste, cancelled the first, and left no writes.");
        }
    }

    /// <summary>Pasting the same stone twice under MP leaves a single matching cell.</summary>
    [TestSubject]
    internal sealed class TestSecondPasteKeepsCell
    {
        private const string CaseId = "paste-mp_O05";

        [Other]
        [CaseTag("paste-mp_O05")]
        [Scenario("Multiplayer: a second paste of the same cell does not duplicate it")]
        public IEnumerator test_second_paste_keeps_cell(Player player, ITestCaseReporter reporter)
        {
            if (!TestCaseGuards.RequireMultiplayerClient(CaseId, reporter))
                yield break;

            IEnumerator chain = FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunBody(player, reporter), reporter, CaseId, inRange: true, chest: true),
                    reporter,
                    CaseId));
            try
            {
                while (chain.MoveNext())
                    yield return chain.Current;
            }
            finally
            {
                (chain as System.IDisposable)?.Dispose();
            }
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Stock once, paste twice, wait for match each time, then authority cleanup.

            MpCoordinator.GetStoneCells(out Point source, out Point target);
            Point chestOrigin = MpCoordinator.GetMaterialChestOrigin();

            bool setupOk = false;
            string? setupError = null;
            IEnumerator worldSetup = MpCoordinator.RequestWorldSetup(
                player,
                source,
                target,
                placeStoneAtSource: true,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    setupOk = ok;
                    setupError = err;
                });
            while (worldSetup.MoveNext())
                yield return worldSetup.Current;

            if (!setupOk)
            {
                reporter.Fail(CaseId, setupError ?? "World setup failed.");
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
                reporter.Fail(CaseId, projectionError ?? "Projection setup failed.");
                IEnumerator failCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (failCleanup.MoveNext())
                    yield return failCleanup.Current;
                yield break;
            }

            bool chestOk = false;
            string? chestError = null;
            IEnumerator chestPrepare = MpCoordinator.RequestChestPrepare(
                player,
                chestOrigin,
                projection,
                MpChestMode.Stock,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    chestOk = ok;
                    chestError = err;
                });
            while (chestPrepare.MoveNext())
                yield return chestPrepare.Current;

            if (!chestOk)
            {
                reporter.Fail(CaseId, chestError ?? "Chest prepare failed.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator chestFailCleanup = MpCoordinator.RequestCleanup(
                    player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                while (chestFailCleanup.MoveNext())
                    yield return chestFailCleanup.Current;
                yield break;
            }

            for (int pass = 0; pass < 2; pass++)
            {
                bool pasteOk = false;
                string? pasteError = null;
                IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                    projection,
                    reporter,
                    CaseId,
                    (ok, err) =>
                    {
                        pasteOk = ok;
                        pasteError = err;
                    });
                while (paste.MoveNext())
                    yield return paste.Current;

                if (!pasteOk)
                {
                    reporter.Fail(CaseId, pasteError ?? $"Paste pass {pass + 1} failed.");
                    StonePasteFixture.Cleanup(player, projection);
                    IEnumerator pasteFailCleanup = MpCoordinator.RequestCleanup(
                        player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                    while (pasteFailCleanup.MoveNext())
                        yield return pasteFailCleanup.Current;
                    yield break;
                }

                bool matchOk = false;
                string? matchError = null;
                IEnumerator waitMatch = MpCoordinator.WaitForTargetMatch(
                    projection.TargetArea,
                    expected,
                    reporter,
                    CaseId,
                    (ok, err) =>
                    {
                        matchOk = ok;
                        matchError = err;
                    });
                while (waitMatch.MoveNext())
                    yield return waitMatch.Current;

                if (!matchOk)
                {
                    Payload actual = Payload.FromWorld(projection.TargetArea);
                    PayloadAssert.TryMatch(CaseId, reporter, expected, actual, projection.TargetArea);
                    if (matchError is not null)
                        reporter.Fail(CaseId, matchError);
                    StonePasteFixture.Cleanup(player, projection);
                    IEnumerator matchFailCleanup = MpCoordinator.RequestCleanup(
                        player, source, target, chestOrigin, reporter, CaseId, (_, _) => { });
                    while (matchFailCleanup.MoveNext())
                        yield return matchFailCleanup.Current;
                    yield break;
                }
            }

            StonePasteFixture.Cleanup(player, projection);

            bool cleanupOk = false;
            string? cleanupError = null;
            IEnumerator cleanup = MpCoordinator.RequestCleanup(
                player,
                source,
                target,
                chestOrigin,
                reporter,
                CaseId,
                (ok, err) =>
                {
                    cleanupOk = ok;
                    cleanupError = err;
                });
            while (cleanup.MoveNext())
                yield return cleanup.Current;

            if (!cleanupOk)
            {
                reporter.Error(CaseId, cleanupError ?? "Cleanup failed.");
                yield break;
            }

            reporter.Pass(CaseId, "Multiplayer second paste left a single matching cell.");
        }
    }
}
#endif