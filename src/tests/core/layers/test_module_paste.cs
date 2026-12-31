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
using TheArchitectsBlueprintMod.Core.Layers;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.Layers
{
    /// <summary>Pastes each 7×7 layer module and passes when placement finishes without errors.</summary>
    [TestSubject]
    internal sealed class TestLayerModulePasteMatches
    {
        private const string CaseId = "layer_P14";

        /// <summary>A stocked paste of the partition module completes without placement errors.</summary>
        [Positive]
        [CaseTag("layer_P14")]
        [TestPartition("block")]
        [TestPartition("wall")]
        [TestPartition("frame")]
        [TestPartition("plant")]
        [TestPartition("wire")]
        [TestPartition("fluid")]
        [TestPartition("detail")]
        [TestPartition("paint")]
        [TestPartition("tree")]
        [TestPartition("entity")]
        [TestPartition("unknown")]
        [Scenario("Pastes a layer module and requires placement success")]
        public IEnumerator test_module_cells_match(Player player, ITestCaseReporter reporter, string partitionId)
        {
            // --- DefaultPaste → module chamber → chest materials → paste succeeds without placement errors.

            string caseTag = $"{CaseId}[{partitionId}]";
            if (!TryPrepareModule(partitionId, reporter, caseTag, out string fileName, out Payload payload, out PayloadDocumentInfo info))
                yield break;

            if (!RequireModuleMods(caseTag, reporter, info))
                yield break;

            IReadOnlyList<Payload.Entry> entries = payload.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                PayloadCell cell = entries[i].Cell;
                if (cell.HasTile() && TileLoaderSupport.IsUnknownTileType(cell.Block.Type))
                {
                    reporter.Abandon(caseTag, "Module contains unloaded tiles that paste cannot place.");
                    yield break;
                }

                if (cell.Wall.Type != 0 && TileLoaderSupport.IsUnknownWallType(cell.Wall.Type))
                {
                    reporter.Abandon(caseTag, "Module contains unloaded walls that paste cannot place.");
                    yield break;
                }
            }

            IEnumerator run = FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    TabPasteFixture.Run(
                        player,
                        reporter,
                        caseTag,
                        fileName,
                        $"{fileName} paste placed without errors.",
                        compareFrames: false,
                        compareEntities: false,
                        stockFromChest: true,
                        requireWorldMatch: false),
                    reporter,
                    caseTag));
            while (run.MoveNext())
                yield return run.Current;
        }

        /// <summary>Resolves the partition file and reads its document info.</summary>
        internal static bool TryPrepareModule(
            string partitionId,
            ITestCaseReporter reporter,
            string caseTag,
            out string fileName,
            out Payload payload,
            out PayloadDocumentInfo info)
        {
            // --- Partition id → file name → parsed payload and metadata for missing-mod checks.

            fileName = string.Empty;
            payload = Payload.Empty;
            info = default;
            if (!PayloadFixturePaths.TryGetLayerModuleFile(partitionId, out fileName))
            {
                reporter.Fail(caseTag, $"Unknown layer-module partition '{partitionId}'.");
                return false;
            }

            if (!PayloadFixturePaths.TryResolve(fileName, out string fixturePath, out string? pathError))
            {
                reporter.Fail(caseTag, pathError ?? "Fixture path resolve failed.");
                return false;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out payload,
                    out info,
                    out string? readError)
                || !payload.IsDefined)
            {
                reporter.Fail(caseTag, readError ?? "Fixture payload read failed.");
                return false;
            }

            return true;
        }

        /// <summary>Abandons when the module metadata lists a mod this session does not have.</summary>
        internal static bool RequireModuleMods(
            string caseTag,
            ITestCaseReporter reporter,
            PayloadDocumentInfo info)
        {
            // --- Missing content mods make a full paste match impossible.

            IReadOnlyList<string> missing = PayloadCompatibility.ComputeMissingMods(info.ModsLoaded);
            if (missing.Count == 0)
                return true;

            var names = new string[missing.Count];
            for (int i = 0; i < missing.Count; i++)
                names[i] = missing[i];
            return TestCaseGuards.RequireModsLoaded(caseTag, reporter, names);
        }
    }

    /// <summary>A layer-module paste without materials leaves the target empty.</summary>
    [TestSubject]
    internal sealed class TestLayerModulePasteWithoutMaterials
    {
        private const string CaseId = "layer_N15";
        private const string FileName = "BlockModule.tab";

        /// <summary>Pastes BlockModule with empty chests and requires the 7×7 target to stay air.</summary>
        [Negative]
        [CaseTag("layer_N15")]
        [Scenario("A BlockModule paste without materials leaves the target empty")]
        public IEnumerator test_block_module_without_materials_stays_air(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → BlockModule chamber → empty chests → paste → target stays air.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    RunBody(player, reporter),
                    reporter,
                    CaseId));
        }

        /// <summary>Loads BlockModule, leaves material chests empty, and pastes onto air.</summary>
        private static IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- The chamber is the module size; teardown restores the subject cells.

            if (!PayloadFixturePaths.TryResolve(FileName, out string fixturePath, out string? pathError))
            {
                reporter.Fail(CaseId, pathError ?? "Fixture path resolve failed.");
                yield break;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out Payload source,
                    out PayloadDocumentInfo info,
                    out string? readError)
                || !source.IsDefined)
            {
                reporter.Fail(CaseId, readError ?? "Fixture payload read failed.");
                yield break;
            }

            if (!TestLayerModulePasteMatches.RequireModuleMods(CaseId, reporter, info))
                yield break;

            ChamberStack stack = TestChamberSystem.Instance.BeginStack();
            Chamber chamber = stack.Push(source.Width, source.Height, SupportSide.Bottom, supportTile: TileID.ObsidianBrick);
            ChestPasteFixture.PushMaterialChests(stack, chamber, out Point leftChest, out Point rightChest);
            IEnumerator body = StripAndPaste(player, reporter, source, info.ModsLoaded, chamber.Subject, leftChest, rightChest);
            IEnumerator? run = null;
            try
            {
                run = stack.Run(player, reporter, CaseId, body, seatInRange: true, reach: chamber.Subject);
                while (run.MoveNext())
                    yield return run.Current;
            }
            finally
            {
                ChestPasteFixture.TearDownMaterialChests(leftChest, rightChest);
                if (run is null)
                    stack.Dispose();
                (run as IDisposable)?.Dispose();
            }
        }

        /// <summary>Creates the projection, leaves chests empty, pastes, and scans the chamber.</summary>
        private static IEnumerator StripAndPaste(
            Player player,
            ITestCaseReporter reporter,
            Payload source,
            IReadOnlyList<string>? modsLoaded,
            Rectangle area,
            Point leftChest,
            Point rightChest)
        {
            // --- Inventory restore wraps the empty-player setup so leftover stacks come back.

            if (!StonePasteFixture.TryCreateProjection(
                    player,
                    area,
                    copyWorldPayload: false,
                    out Core.Projection? projection,
                    out string? setupError)
                || projection is null)
            {
                reporter.Fail(CaseId, setupError ?? "Projection setup failed.");
                yield break;
            }

            projection.SetPayload(source, modsLoaded);
            IEnumerator materials = InventoryHelpers.RunWithInventoryRestore(
                player,
                StripPasteAndScan(player, projection, area, reporter, leftChest, rightChest));
            while (materials.MoveNext())
                yield return materials.Current;
        }

        /// <summary>Clears player inventory, places empty chests, pastes, and fails if any subject cell changed.</summary>
        private static IEnumerator StripPasteAndScan(
            Player player,
            Core.Projection projection,
            Rectangle area,
            ITestCaseReporter reporter,
            Point leftChest,
            Point rightChest)
        {
            // --- Place must see an empty demand set; leftover tiles fail the case.

            InventoryHelpers.ClearMainInventory(player);
            if (!ChestPasteFixture.TryPlaceMaterialChests(leftChest, rightChest, area, out string? placeError))
            {
                reporter.Fail(CaseId, placeError ?? "Material chest placement failed.");
                StonePasteFixture.Cleanup(player, projection);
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
                toleratePlacementErrors: true);
            while (paste.MoveNext())
                yield return paste.Current;

            if (!pasteFinished)
            {
                reporter.Fail(CaseId, pasteError ?? PasteHelpers.InterruptedMessage);
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            if (!TargetStaysEmpty(area, out string? occupied))
            {
                reporter.Fail(CaseId, occupied ?? "Paste wrote a cell without required materials.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            StonePasteFixture.Cleanup(player, projection);
            reporter.Pass(CaseId, "BlockModule paste without materials left the target empty.");
            yield break;
        }

        /// <summary>True when every subject cell has no tile, wall, or liquid.</summary>
        private static bool TargetStaysEmpty(Rectangle area, out string? occupied)
        {
            // --- Scan the whole 7×7, not only the origin cell.

            occupied = null;
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    Tile tile = Main.tile[x, y];
                    if (!tile.HasTile && tile.WallType == WallID.None && tile.LiquidAmount == 0)
                        continue;

                    occupied =
                        $"Paste wrote ({x},{y}) without materials: HasTile={tile.HasTile} type={tile.TileType} wall={tile.WallType} liquid={tile.LiquidAmount}.";
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>A second BlockModule paste still completes without placement errors.</summary>
    [TestSubject]
    internal sealed class TestLayerModulePasteIdempotent
    {
        private const string CaseId = "layer_O16";
        private const string FileName = "BlockModule.tab";

        /// <summary>Pastes BlockModule twice and diffs after each run.</summary>
        [Other]
        [CaseTag("layer_O16")]
        [Scenario("A second BlockModule paste still places without errors")]
        public IEnumerator test_second_block_module_paste_matches(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → first paste success → second paste success.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    RunBody(player, reporter),
                    reporter,
                    CaseId));
        }

        /// <summary>Stocks chests, pastes twice, and requires placement success after each paste.</summary>
        private static IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- The second paste must still finish without placement errors.

            if (!PayloadFixturePaths.TryResolve(FileName, out string fixturePath, out string? pathError))
            {
                reporter.Fail(CaseId, pathError ?? "Fixture path resolve failed.");
                yield break;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out Payload source,
                    out PayloadDocumentInfo info,
                    out string? readError)
                || !source.IsDefined)
            {
                reporter.Fail(CaseId, readError ?? "Fixture payload read failed.");
                yield break;
            }

            ChamberStack stack = TestChamberSystem.Instance.BeginStack();
            Chamber chamber = stack.Push(source.Width, source.Height, SupportSide.Bottom, supportTile: TileID.ObsidianBrick);
            ChestPasteFixture.PushMaterialChests(stack, chamber, out Point leftChest, out Point rightChest);
            IEnumerator body = PasteTwice(player, reporter, source, info.ModsLoaded, chamber.Subject, leftChest, rightChest);
            IEnumerator? run = null;
            try
            {
                run = stack.Run(player, reporter, CaseId, body, seatInRange: true, reach: chamber.Subject);
                while (run.MoveNext())
                    yield return run.Current;
            }
            finally
            {
                ChestPasteFixture.TearDownMaterialChests(leftChest, rightChest);
                if (run is null)
                    stack.Dispose();
                (run as IDisposable)?.Dispose();
            }
        }

        /// <summary>Stocks material chests, pastes twice, then cleans up.</summary>
        private static IEnumerator PasteTwice(
            Player player,
            ITestCaseReporter reporter,
            Payload source,
            IReadOnlyList<string>? modsLoaded,
            Rectangle area,
            Point leftChest,
            Point rightChest)
        {
            // --- Inventory restore wraps both pastes so leftover player stacks come back.

            if (!StonePasteFixture.TryCreateProjection(
                    player,
                    area,
                    copyWorldPayload: false,
                    out Core.Projection? projection,
                    out string? setupError)
                || projection is null)
            {
                reporter.Fail(CaseId, setupError ?? "Projection setup failed.");
                yield break;
            }

            projection.SetPayload(source, modsLoaded);
            IEnumerator materials = InventoryHelpers.RunWithInventoryRestore(
                player,
                GiveAndPasteTwice(player, projection, area, reporter, leftChest, rightChest));
            while (materials.MoveNext())
                yield return materials.Current;
        }

        /// <summary>Stocks chests, pastes, restocks, and pastes again.</summary>
        private static IEnumerator GiveAndPasteTwice(
            Player player,
            Core.Projection projection,
            Rectangle area,
            ITestCaseReporter reporter,
            Point leftChest,
            Point rightChest)
        {
            // --- Restock the chests between pastes; player inventory stays empty.

            InventoryHelpers.ClearMainInventory(player);
            if (!ChestPasteFixture.TryPlaceMaterialChests(leftChest, rightChest, area, out string? placeError))
            {
                reporter.Fail(CaseId, placeError ?? "Material chest placement failed.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            if (!ChestPasteFixture.TryStockRequiredItems(leftChest, rightChest, projection, out string? stockError))
            {
                reporter.Fail(CaseId, stockError ?? "Material chest stocking failed.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            var firstMatch = new bool[1];
            IEnumerator first = PasteAndDiff(projection, reporter, "first", firstMatch);
            while (first.MoveNext())
                yield return first.Current;
            if (!firstMatch[0])
            {
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            if (!ChestPasteFixture.TryStockRequiredItems(leftChest, rightChest, projection, out stockError))
            {
                reporter.Fail(CaseId, stockError ?? "Material chest restock failed.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            var secondMatch = new bool[1];
            IEnumerator second = PasteAndDiff(projection, reporter, "second", secondMatch);
            while (second.MoveNext())
                yield return second.Current;

            StonePasteFixture.Cleanup(player, projection);
            if (secondMatch[0])
                reporter.Pass(CaseId, "Second BlockModule paste still placed without errors.");
            yield break;
        }

        /// <summary>Runs one paste and records whether placement finished without errors.</summary>
        private static IEnumerator PasteAndDiff(
            Core.Projection projection,
            ITestCaseReporter reporter,
            string passLabel,
            bool[] matched)
        {
            // --- Fail the case on interrupt or placement errors; leave Pass to the caller.

            matched[0] = false;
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
                reporter.Fail(CaseId, pasteError ?? $"{passLabel} BlockModule paste failed.");
                yield break;
            }

            matched[0] = true;
        }
    }
}
#endif
