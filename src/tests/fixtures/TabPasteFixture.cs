#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>
    /// Test Fixture chain for .tab paste:
    /// FixtureLoaded → ModularInRange chamber → ProjectionCopied → MaterialsGiven → PasteExecuted → Teardown.
    /// Layer-module pastes stock nearby chests and leave player inventory empty.
    /// </summary>
    internal static class TabPasteFixture
    {
        /// <summary>Join at FixtureLoaded: resolve .tab, place a payload chamber, paste, diff, teardown.</summary>
        public static IEnumerator Run(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            string fixtureFileName,
            string passMessage,
            bool compareFrames = true,
            bool compareEntities = false,
            bool stockFromChest = false,
            bool requireWorldMatch = true)
        {
            // --- Resolve fixture, create a payload chamber, seat the player on its platform.

            if (!PayloadFixturePaths.TryResolve(fixtureFileName, out string fixturePath, out string? pathError))
            {
                reporter.Fail(caseTag, pathError ?? "Fixture path resolve failed.");
                yield break;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out Payload source,
                    out PayloadDocumentInfo info,
                    out string? readError))
            {
                reporter.Fail(caseTag, readError ?? "Fixture payload read failed.");
                yield break;
            }

            IEnumerator runFile = RunWithPayload(
                player,
                reporter,
                caseTag,
                source,
                info.ModsLoaded,
                passMessage,
                sourceLabel: fixturePath,
                compareFrames: compareFrames,
                compareEntities: compareEntities,
                stockFromChest: stockFromChest,
                requireWorldMatch: requireWorldMatch);
            while (runFile.MoveNext())
                yield return runFile.Current;
        }

        /// <summary>Join with an in-memory payload: chamber, materials (restored), paste, diff, teardown.</summary>
        public static IEnumerator RunWithPayload(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            Payload source,
            IReadOnlyList<string>? modsLoaded,
            string passMessage,
            string? sourceLabel = null,
            bool compareFrames = true,
            bool compareEntities = false,
            bool stockFromChest = false,
            bool requireWorldMatch = true)
        {
            // --- Validate the payload, pack a chamber, then stock/paste with inventory restore.

            if (!source.IsDefined)
            {
                reporter.Fail(caseTag, "Fixture payload is not defined.");
                yield break;
            }

            TestChamberSystem chamberSystem = TestChamberSystem.Instance;
            if (!chamberSystem.HasOrigin)
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.", TestPhase.Setup);
                yield break;
            }

            ChamberStack stack = chamberSystem.BeginStack();
            Chamber payload = stack.Push(source.Width, source.Height, SupportSide.Bottom, supportTile: TileID.ObsidianBrick);
            Rectangle area = payload.Subject;
            Point leftChest = default;
            Point rightChest = default;
            if (stockFromChest)
                ChestPasteFixture.PushMaterialChests(stack, payload, out leftChest, out rightChest);

            IEnumerator body = RunWithProjection(
                player,
                reporter,
                caseTag,
                source,
                modsLoaded,
                area,
                passMessage,
                sourceLabel ?? $"{source.Width}x{source.Height}",
                compareFrames,
                compareEntities,
                stockFromChest,
                requireWorldMatch,
                leftChest,
                rightChest);
            IEnumerator? run = null;
            try
            {
                run = stack.Run(player, reporter, caseTag, body, seatInRange: true, reach: area);
                while (run.MoveNext())
                    yield return run.Current;
            }
            finally
            {
                if (stockFromChest)
                    ChestPasteFixture.TearDownMaterialChests(leftChest, rightChest);
                if (run is null)
                    stack.Dispose();
                (run as IDisposable)?.Dispose();
            }
        }

        /// <summary>Creates the projection, gives materials, pastes, diffs, and tears down inside the modular pen.</summary>
        private static IEnumerator RunWithProjection(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            Payload source,
            IReadOnlyList<string>? modsLoaded,
            Rectangle area,
            string passMessage,
            string sourceLabel,
            bool compareFrames,
            bool compareEntities,
            bool stockFromChest,
            bool requireWorldMatch,
            Point leftChest,
            Point rightChest)
        {
            // --- Projection on the payload chamber → SetPayload → materials → paste+diff+teardown.

            if (!StonePasteFixture.TryCreateProjection(
                    player,
                    area,
                    copyWorldPayload: false,
                    out Core.Projection? projection,
                    out string? setupError)
                || projection is null)
            {
                reporter.Fail(caseTag, setupError ?? "Projection setup failed.");
                yield break;
            }

            projection.SetPayload(source, modsLoaded);
            if (!projection.HasPayload)
            {
                reporter.Fail(caseTag, "Projection payload is not defined after fixture load.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            Payload expected = Payload.FromClone(projection.Payload);
            reporter.Info(
                $"{caseTag}: fixture loaded from {sourceLabel} ({expected.Width}x{expected.Height}, sparse={expected.Entries.Count}).");

            IEnumerator materials = InventoryHelpers.RunWithInventoryRestore(
                player,
                GivePasteAndTeardown(
                    player,
                    projection,
                    expected,
                    caseTag,
                    reporter,
                    passMessage,
                    compareFrames,
                    compareEntities,
                    stockFromChest,
                    requireWorldMatch,
                    leftChest,
                    rightChest,
                    area));
            while (materials.MoveNext())
                yield return materials.Current;
        }

        /// <summary>Stocks materials, pastes, diffs, and tears down; inventory restore wraps the caller.</summary>
        private static IEnumerator GivePasteAndTeardown(
            Player player,
            Core.Projection projection,
            Payload expected,
            string caseTag,
            ITestCaseReporter reporter,
            string passMessage,
            bool compareFrames,
            bool compareEntities,
            bool stockFromChest,
            bool requireWorldMatch,
            Point leftChest,
            Point rightChest,
            Rectangle area)
        {
            // --- Chest path clears the player and fills nearby chests; inventory path gives player stacks.

            if (stockFromChest)
            {
                InventoryHelpers.ClearMainInventory(player);
                if (!ChestPasteFixture.TryPlaceMaterialChests(leftChest, rightChest, area, out string? placeError))
                {
                    reporter.Fail(caseTag, placeError ?? "Material chest placement failed.");
                    StonePasteFixture.Cleanup(player, projection);
                    yield break;
                }

                if (!ChestPasteFixture.TryStockRequiredItems(leftChest, rightChest, projection, out string? stockError))
                {
                    reporter.Fail(caseTag, stockError ?? "Material chest stocking failed.");
                    StonePasteFixture.Cleanup(player, projection);
                    yield break;
                }

                reporter.Info($"{caseTag}: stocked material chests for the paste demand.");
            }
            else if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, caseTag))
            {
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            IEnumerator run = StonePasteFixture.PasteDiffAndTeardown(
                player,
                projection,
                expected,
                caseTag,
                reporter,
                passMessage,
                compareFrames: compareFrames,
                compareEntities: compareEntities,
                requireWorldMatch: requireWorldMatch);
            while (run.MoveNext())
                yield return run.Current;
        }
    }
}
#endif
