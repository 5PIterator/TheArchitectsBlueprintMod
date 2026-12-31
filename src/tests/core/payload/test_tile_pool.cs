#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.TileMapping;
using TheArchitectsBlueprintMod.UI.Preview;

namespace TheArchitectsBlueprintMod.Core.TestCases.PayloadTests
{
    /// <summary>ToTile writes detached scratch and leaves world (0,0) unchanged.</summary>
    [TestSubject]
    internal sealed class TestScratchMaterialize
    {
        private const string CaseId = "payload_P22";

        [Positive]
        [CaseTag("payload_P22")]
        [Scenario("ToTile writes scratch without changing world (0,0)")]
        public IEnumerator test_scratch_leaves_world_origin_unchanged(Player player, ITestCaseReporter reporter)
        {
            // --- Snapshot world (0,0), materialize stone then air, and compare scratch plus origin.

            if (!PayloadCellFixture.TryCreateStone(out PayloadCell stone, out string? stoneError))
            {
                reporter.Fail(CaseId, stoneError ?? "Stone cell build failed.");
                yield break;
            }

            Tile origin = Main.tile[0, 0];
            bool originHasTile = origin.HasTile;
            ushort originType = origin.TileType;
            ushort originWall = origin.WallType;
            byte originLiquid = origin.LiquidAmount;

            Tile stoneView = stone.ToTile();
            if (!stoneView.HasTile || stoneView.TileType != TileID.Stone)
            {
                reporter.Fail(CaseId, $"Stone ToTile wrote HasTile={stoneView.HasTile} type={stoneView.TileType}.");
                yield break;
            }

            if (origin.HasTile != originHasTile
                || origin.TileType != originType
                || origin.WallType != originWall
                || origin.LiquidAmount != originLiquid)
            {
                reporter.Fail(
                    CaseId,
                    "Stone ToTile changed world (0,0). "
                    + $"before HasTile={originHasTile} type={originType} wall={originWall} liquid={originLiquid}; "
                    + $"after HasTile={origin.HasTile} type={origin.TileType} wall={origin.WallType} liquid={origin.LiquidAmount}.");
                yield break;
            }

            Tile emptyView = default(PayloadCell).ToTile();
            if (emptyView.HasTile || emptyView.WallType != WallID.None || emptyView.LiquidAmount != 0)
            {
                reporter.Fail(
                    CaseId,
                    $"Later empty ToTile did not replace scratch. HasTile={emptyView.HasTile} wall={emptyView.WallType} liquid={emptyView.LiquidAmount}.");
                yield break;
            }

            reporter.Pass(CaseId, "ToTile wrote scratch and left world (0,0) unchanged.");
            yield break;
        }
    }

    /// <summary>Cached payload tiles stay stable after a later scratch write.</summary>
    [TestSubject]
    internal sealed class TestCachedMaterialize
    {
        private const string CaseId = "payload_P23";

        [Positive]
        [CaseTag("payload_P23")]
        [Scenario("Cached payload tiles stay stable after a later ToTile")]
        public IEnumerator test_cached_tile_survives_later_scratch_write(Player player, ITestCaseReporter reporter)
        {
            // --- Materialize empty and stone caches, then overwrite scratch and reread the caches.

            if (!PayloadCellFixture.TryCreateStone(out PayloadCell stone, out string? stoneError))
            {
                reporter.Fail(CaseId, stoneError ?? "Stone cell build failed.");
                yield break;
            }

            TilePool.ResetPersistent();
            Tile emptyCached = TilePool.MaterializeCached(default);
            Tile stoneCached = TilePool.MaterializeCached(stone);
            InteractionEntry interaction = PastePlanningLookup.ResolveInteraction(stone);
            var pasteTile = new PasteTile(
                payloadCell: stone,
                interaction: interaction,
                source: default,
                target: default,
                relative: new Point(0, 0),
                world: default);

            stone.ToTile();
            default(PayloadCell).ToTile();

            if (emptyCached.HasTile || emptyCached.WallType != WallID.None || emptyCached.LiquidAmount != 0)
            {
                reporter.Fail(
                    CaseId,
                    $"Empty cached tile changed after ToTile. HasTile={emptyCached.HasTile} wall={emptyCached.WallType} liquid={emptyCached.LiquidAmount}.");
                yield break;
            }

            if (!stoneCached.HasTile || stoneCached.TileType != TileID.Stone
                || !pasteTile.PayloadTile.HasTile || pasteTile.PayloadTile.TileType != TileID.Stone)
            {
                reporter.Fail(
                    CaseId,
                    "Stone cached tile did not stay stone after later ToTile. "
                    + $"cached HasTile={stoneCached.HasTile} type={stoneCached.TileType}; "
                    + $"PayloadTile HasTile={pasteTile.PayloadTile.HasTile} type={pasteTile.PayloadTile.TileType}.");
                yield break;
            }

            reporter.Pass(CaseId, "Empty cache stayed air and stone cache stayed stone after later ToTile.");
            yield break;
        }
    }

    /// <summary>Preview backup restores the live cell without writing world (0,0).</summary>
    [TestSubject]
    internal sealed class TestPreviewBackup
    {
        private const string CaseId = "payload_P24";

        [Positive]
        [CaseTag("payload_P24")]
        [Scenario("Preview backup restores the live cell and leaves world (0,0) unchanged")]
        public IEnumerator test_backup_restores_preview_cell(Player player, ITestCaseReporter reporter)
        {
            // --- Copy the live preview cell onto TilePool.Backup, write stone, then restore.

            if (!PayloadCellFixture.TryCreateStone(out PayloadCell stone, out string? stoneError))
            {
                reporter.Fail(CaseId, stoneError ?? "Stone cell build failed.");
                yield break;
            }

            PreviewTileDraw.GetSafePreviewCoords(out int scratchX, out int scratchY);
            if (!WorldGen.InWorld(scratchX, scratchY))
            {
                reporter.Fail(CaseId, $"Preview coords ({scratchX},{scratchY}) are out of world.");
                yield break;
            }

            Tile origin = Main.tile[0, 0];
            bool originHasTile = origin.HasTile;
            ushort originType = origin.TileType;
            ushort originWall = origin.WallType;
            byte originLiquid = origin.LiquidAmount;

            Tile live = Main.tile[scratchX, scratchY];
            bool liveHasTile = live.HasTile;
            ushort liveType = live.TileType;
            ushort liveWall = live.WallType;
            byte liveLiquid = live.LiquidAmount;

            Tile backup = TilePool.Backup;
            backup.CopyFrom(live);
            stone.CopyToWorldTile(scratchX, scratchY);
            live.CopyFrom(backup);

            if (origin.HasTile != originHasTile
                || origin.TileType != originType
                || origin.WallType != originWall
                || origin.LiquidAmount != originLiquid)
            {
                reporter.Fail(
                    CaseId,
                    "Preview backup changed world (0,0). "
                    + $"before HasTile={originHasTile} type={originType} wall={originWall} liquid={originLiquid}; "
                    + $"after HasTile={origin.HasTile} type={origin.TileType} wall={origin.WallType} liquid={origin.LiquidAmount}.");
                yield break;
            }

            if (live.HasTile != liveHasTile
                || live.TileType != liveType
                || live.WallType != liveWall
                || live.LiquidAmount != liveLiquid)
            {
                reporter.Fail(
                    CaseId,
                    $"Preview backup did not restore ({scratchX},{scratchY}). "
                    + $"before HasTile={liveHasTile} type={liveType} wall={liveWall} liquid={liveLiquid}; "
                    + $"after HasTile={live.HasTile} type={live.TileType} wall={live.WallType} liquid={live.LiquidAmount}.");
                yield break;
            }

            reporter.Pass(CaseId, "Preview backup restored the live cell and left world (0,0) unchanged.");
            yield break;
        }
    }

    /// <summary>Reserved TilePool handles sit past the live world indexes.</summary>
    [TestSubject]
    internal sealed class TestReservedTileIds
    {
        private const string CaseId = "payload_B25";

        [Boundary]
        [CaseTag("payload_B25")]
        [Scenario("Scratch, empty, and backup TileIds sit past the live world")]
        public IEnumerator test_reserved_ids_are_out_of_world(Player player, ITestCaseReporter reporter)
        {
            // --- Read reserved handles and compare their TileIds to Width*Height and the next two indexes.

            int worldLength = Main.tile.Width * Main.tile.Height;
            int scratchId = TilePool.Scratch.GetHashCode();
            int emptyId = TilePool.EmptyAir.GetHashCode();
            int backupId = TilePool.Backup.GetHashCode();

            if (scratchId != worldLength || emptyId != worldLength + 1 || backupId != worldLength + 2)
            {
                reporter.Fail(
                    CaseId,
                    $"Reserved TileIds were scratch={scratchId} empty={emptyId} backup={backupId}; expected {worldLength}, {worldLength + 1}, {worldLength + 2}.");
                yield break;
            }

            if (WorldGen.InWorld(Main.tile.Width, 0)
                || WorldGen.InWorld(Main.tile.Width, 1)
                || WorldGen.InWorld(Main.tile.Width, 2))
            {
                reporter.Fail(CaseId, "Decoded reserved coordinates were still inside WorldGen.InWorld.");
                yield break;
            }

            reporter.Pass(CaseId, "Scratch, empty, and backup TileIds sit past the live world.");
            yield break;
        }
    }
}
#endif
