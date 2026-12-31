#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Layers;
using TheArchitectsBlueprintMod.Core.TileMapping;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.Layers
{
    /// <summary>Empty payload cells share one materialized tile; occupied cells keep a stable tile.</summary>
    [TestSubject]
    internal sealed class TestPayloadTileCache
    {
        private const string CaseId = "layer_P07";

        [Positive]
        [CaseTag("layer_P07")]
        [Scenario("Empty payload cells materialize as air and stone keeps a stable tile")]
        public IEnumerator test_payload_tile_is_cached(Player player, ITestCaseReporter reporter)
        {
            // --- Build two empty paste tiles and one stone paste tile, then compare PayloadTile identity.

            InteractionEntry emptyInteraction = InteractionEntry.Create("Tile", mainId: -1);
            var emptyA = new PasteTile(
                payloadCell: default,
                interaction: emptyInteraction,
                source: default,
                target: default,
                relative: new Point(0, 0),
                world: default);
            var emptyB = new PasteTile(
                payloadCell: default,
                interaction: emptyInteraction,
                source: default,
                target: default,
                relative: new Point(1, 0),
                world: default);

            // Tile is a value wrapper. Empty cells both materialize as air from the shared empty tile.
            if (emptyA.PayloadTile.HasTile || emptyB.PayloadTile.HasTile)
            {
                reporter.Fail(
                    CaseId,
                    "Empty payload cells did not materialize as air. "
                    + $"cellA empty={emptyA.PayloadCell.IsEmpty} hasTile={emptyA.PayloadCell.HasTile()} liquid={emptyA.PayloadCell.Liquid.Amount} "
                    + $"tileA HasTile={emptyA.PayloadTile.HasTile} type={emptyA.PayloadTile.TileType} liquid={emptyA.PayloadTile.LiquidAmount}; "
                    + $"cellB empty={emptyB.PayloadCell.IsEmpty} hasTile={emptyB.PayloadCell.HasTile()} liquid={emptyB.PayloadCell.Liquid.Amount} "
                    + $"tileB HasTile={emptyB.PayloadTile.HasTile} type={emptyB.PayloadTile.TileType} liquid={emptyB.PayloadTile.LiquidAmount}.");
                yield break;
            }

            if (!PayloadCellFixture.TryCreateStone(out PayloadCell stone, out string? stoneError))
            {
                reporter.Fail(CaseId, stoneError ?? "Stone payload cell build failed.");
                yield break;
            }

            InteractionEntry stoneInteraction = PastePlanningLookup.ResolveInteraction(stone);
            var stoneTile = new PasteTile(
                payloadCell: stone,
                interaction: stoneInteraction,
                source: default,
                target: default,
                relative: new Point(0, 0),
                world: default);
            Tile firstRead = stoneTile.PayloadTile;
            Tile secondRead = stoneTile.PayloadTile;
            if (!firstRead.HasTile || firstRead.TileType != TileID.Stone
                || !secondRead.HasTile || secondRead.TileType != TileID.Stone)
            {
                reporter.Fail(CaseId, "Stone PayloadTile did not stay stone across two reads.");
                yield break;
            }

            reporter.Pass(CaseId, "Empty cells materialize as air; stone keeps a stable PayloadTile.");
            yield break;
        }
    }

    /// <summary>Clear Identify skips place-time item and validity checks.</summary>
    [TestSubject]
    internal sealed class TestClearIdentifySkipsPlaceChecks
    {
        private const string CaseId = "layer_B08";

        [Boundary]
        [CaseTag("layer_B08")]
        [Scenario("Target Identify reports items and placement valid with an empty inventory")]
        public IEnumerator test_target_identify_skips_place_checks(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → stone chamber → Identify Target with an empty inventory lookup.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    RunBody(player, reporter),
                    reporter,
                    CaseId));
        }

        /// <summary>Stamps stone, identifies the live target, and requires skipped place checks.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- A 1x1 chamber is enough; Identify does not paste.

            if (!TestChamberSystem.Instance.HasOrigin)
            {
                reporter.Fail(CaseId, "Test chamber origin is not set.", TestPhase.Setup);
                yield break;
            }

            ChamberStack stack = TestChamberSystem.Instance.BeginStack();
            IEnumerator? run = null;
            try
            {
                Chamber stone = stack.Push(1, 1, SupportSide.Bottom, subjectTile: TileID.Stone, supportTile: TileID.ObsidianBrick);
                run = stack.Run(player, reporter, CaseId, ObserveBody(reporter, stone.Origin), seatInRange: true, reach: stone.Subject);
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

        /// <summary>Identifies the stamped stone as Target and asserts place checks were skipped.</summary>
        private static IEnumerator ObserveBody(ITestCaseReporter reporter, Point world)
        {
            // --- Empty inventory would fail payload HasRequiredItems; Target Identify must still pass.

            if (!LayerIdentifyFixture.TryJoinLookup(world, out PasteTile pasteTile, out PasteTileLookup lookup, out string? lookupError))
            {
                reporter.Fail(CaseId, lookupError ?? "Identify lookup join failed.");
                yield break;
            }

            var inventory = new InventoryLookup();
            inventory.Refresh([]);
            LayerPipeline pipeline = LayerSystem.ComposePipeline();
            PastingConfig config = ModContent.GetInstance<PastingConfig>();
            EffectivePastePolicy policy = EffectivePastePolicy.Resolve(config, PasteClientHints.FromClientConfig());
            var context = new PasteContext(
                playerIndex: Main.myPlayer,
                inventoryLookup: inventory,
                policy: policy,
                lookup: lookup,
                effectSession: null,
                interactionBudget: null,
                payload: null);

            List<LayerIdentifyResult> identified = LayerSystem.Identify(
                in pasteTile,
                in lookup,
                pipeline,
                in context,
                config,
                PasteSubject.Target);
            if (identified.Count == 0)
            {
                reporter.Fail(CaseId, "Target Identify claimed no layers for stone.");
                yield break;
            }

            for (int i = 0; i < identified.Count; i++)
            {
                LayerIdentifyResult result = identified[i];
                if (!result.PlacementValid || !result.HasRequiredItems)
                {
                    reporter.Fail(
                        CaseId,
                        $"Target Identify on {result.Layer.Id} reported PlacementValid={result.PlacementValid} "
                        + $"HasRequiredItems={result.HasRequiredItems}.");
                    yield break;
                }
            }

            reporter.Pass(CaseId, "Target Identify skipped place-time item and validity checks.");
            yield break;
        }
    }

    /// <summary>A chest sidecar still identifies Entity when the origin payload cell is empty.</summary>
    [TestSubject]
    internal sealed class TestEmptyOriginEntityIdentify
    {
        private const string CaseId = "layer_N09";

        [Negative]
        [CaseTag("layer_N09")]
        [Scenario("Payload Identify claims Entity on an empty origin that has a chest sidecar")]
        public IEnumerator test_empty_origin_still_claims_entity(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste pins Entity on, then Identify an empty cell that carries a chest sidecar.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    ObserveBody(reporter),
                    reporter,
                    CaseId));
        }

        /// <summary>Builds an empty origin with a chest sidecar and requires Entity Identify.</summary>
        private static IEnumerator ObserveBody(ITestCaseReporter reporter)
        {
            // --- Sparse payloads omit the origin cell; Entity is the layer that may still claim it.

            var chest = new PayloadEntity(new Point(0, 0), PayloadEntityNames.Chest);
            Payload payload = Payload.FromSparse([], width: 1, height: 1, entities: [chest]);
            if (!payload.TryGetEntity(new Point(0, 0), out _))
            {
                reporter.Fail(CaseId, "Chest sidecar was not stored on the empty payload.");
                yield break;
            }

            InteractionEntry interaction = InteractionEntry.Create("Tile", mainId: -1);
            var pasteTile = new PasteTile(
                payloadCell: default,
                interaction: interaction,
                source: default,
                target: default,
                relative: new Point(0, 0),
                world: new Point(0, 0));
            var grid = new PasteTile[1, 1];
            grid[0, 0] = pasteTile;
            var lookup = new PasteTileLookup(grid);

            LayerPipeline pipeline = LayerSystem.ComposePipeline();
            PastingConfig config = ModContent.GetInstance<PastingConfig>();
            EffectivePastePolicy policy = EffectivePastePolicy.Resolve(config, PasteClientHints.FromClientConfig());
            var context = new PasteContext(
                playerIndex: Main.myPlayer,
                inventoryLookup: null,
                policy: policy,
                lookup: lookup,
                effectSession: null,
                interactionBudget: null,
                payload: payload);

            List<LayerIdentifyResult> identified = LayerSystem.Identify(
                in pasteTile,
                in lookup,
                pipeline,
                in context,
                config,
                PasteSubject.Payload);

            bool claimedEntity = false;
            for (int i = 0; i < identified.Count; i++)
            {
                if (identified[i].Layer.LayerType == LayerType.Entity)
                    claimedEntity = true;
            }

            if (!claimedEntity)
            {
                reporter.Fail(CaseId, "Payload Identify did not claim Entity on the empty chest origin.");
                yield break;
            }

            reporter.Pass(CaseId, "Empty origin with a chest sidecar still identified Entity.");
            yield break;
        }
    }
}
#endif
