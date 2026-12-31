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
    /// <summary>Copies a stocked chest onto an empty chest host and requires the item to arrive.</summary>
    [TestSubject]
    internal sealed class TestChestFillPaste
    {
        private const string CaseId = "paste_P13";

        [Positive]
        [CaseTag("paste_P13")]
        [Scenario("A stocked chest paste fills the destination chest")]
        public IEnumerator test_stocked_chest_fills_destination(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → 2x2 chest chambers → stock source → paste → destination slot holds dirt.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    ChestPasteFixture.Run(player, RunBody(player, reporter, CaseId, giveDirt: true, requireFilled: true), reporter, CaseId),
                    reporter,
                    CaseId));
        }

        /// <summary>Stocks the source chest, pastes onto an empty host, and checks the destination slot.</summary>
        internal static IEnumerator RunBody(
            Player player,
            ITestCaseReporter reporter,
            string caseId,
            bool giveDirt,
            bool requireFilled)
        {
            // --- Shared chest paste path for fill, missing-item, and override cases.

            MpCoordinator.GetStoneCells(out Point source, out Point target);
            Core.Projection? projection = null;
            try
            {
                if (!ChestPasteFixture.TryPlaceChest(source, out string? sourceError))
                {
                    reporter.Fail(caseId, sourceError ?? "Chest place failed.");
                    yield break;
                }

                if (!ChestPasteFixture.TryPlaceChest(target, out string? targetError))
                {
                    reporter.Fail(caseId, targetError ?? "Chest place failed.");
                    yield break;
                }

                if (!ChestPasteFixture.TryStockSlot0(source, ItemID.DirtBlock, 1, out string? stockError))
                {
                    reporter.Fail(caseId, stockError ?? "Failed to stock the source chest.");
                    yield break;
                }

                var area = new Rectangle(target.X, target.Y, ChestPasteFixture.Size, ChestPasteFixture.Size);
                if (!StonePasteFixture.TryCreateProjection(
                        player,
                        area,
                        copyWorldPayload: false,
                        out projection,
                        out string? setupError)
                    || projection is null)
                {
                    reporter.Fail(caseId, setupError ?? "Projection setup failed.");
                    yield break;
                }

                Payload payload = Payload.FromWorld(new Rectangle(source.X, source.Y, ChestPasteFixture.Size, ChestPasteFixture.Size));
                projection.SetPayload(payload);
                if (!projection.HasPayload)
                {
                    reporter.Fail(caseId, "Chest payload was not defined after copy.");
                    yield break;
                }

                InventoryHelpers.InventorySnapshot before = InventoryHelpers.SnapshotInventory(player);
                if (giveDirt)
                    InventoryHelpers.GiveItem(player, ItemID.DirtBlock, 1);
                else
                {
                    InventoryHelpers.RemoveItem(player, ItemID.DirtBlock, 9999);
                    // Source chest sits in the destination reach ring and would otherwise supply Dirt Block.
                    ChestPasteFixture.ClearChestItems(source);
                }

                bool pasted = false;
                string? pasteError = null;
                IEnumerator paste = PasteHelpers.RunPasteAndAwait(
                    projection,
                    reporter,
                    caseId,
                    (ok, err) =>
                    {
                        pasted = ok;
                        pasteError = err;
                    },
                    toleratePlacementErrors: !requireFilled);
                while (paste.MoveNext())
                    yield return paste.Current;

                ChestPasteFixture.TryReadSlot0(target, out int itemType, out int stack);
                InventoryHelpers.RestoreInventory(player, before);

                if (!pasted)
                {
                    reporter.Fail(caseId, pasteError ?? "Chest paste did not complete.");
                    yield break;
                }

                if (requireFilled)
                {
                    if (itemType != ItemID.DirtBlock || stack < 1)
                    {
                        reporter.Fail(caseId, $"Destination chest slot 0 is item {itemType} x{stack}; expected Dirt Block.");
                        yield break;
                    }

                    reporter.Pass(caseId, "Stocked chest paste filled the destination chest.");
                    yield break;
                }

                if (itemType == ItemID.DirtBlock && stack > 0)
                {
                    reporter.Fail(caseId, "Destination chest received Dirt Block without the item in inventory.");
                    yield break;
                }

                reporter.Pass(caseId, "Chest fill did not invent Dirt Block when inventory had none.");
            }
            finally
            {
                StonePasteFixture.Cleanup(player, projection);
                ChestPasteFixture.TearDown(source);
                ChestPasteFixture.TearDown(target);
            }
        }
    }

    /// <summary>Pasting an empty chest over a stocked chest clears the destination items.</summary>
    [TestSubject]
    internal sealed class TestChestClearPaste
    {
        private const string CaseId = "paste_P14";

        [Positive]
        [CaseTag("paste_P14")]
        [Scenario("An empty chest paste clears destination chest items")]
        public IEnumerator test_empty_chest_clears_destination_items(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste Void + EntityItems → stock destination → paste empty chest → items gone.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    ChestPasteFixture.Run(player, RunBody(player, reporter), reporter, CaseId),
                    reporter,
                    CaseId));
        }

        /// <summary>Stocks the destination, pastes an empty chest payload, and requires empty slots.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Source chest stays empty so the sidecar writes air into the destination slots.

            MpCoordinator.GetStoneCells(out Point source, out Point target);
            Core.Projection? projection = null;
            try
            {
                if (!ChestPasteFixture.TryPlaceChest(source, out string? sourceError))
                {
                    reporter.Fail(CaseId, sourceError ?? "Chest place failed.");
                    yield break;
                }

                if (!ChestPasteFixture.TryPlaceChest(target, out string? targetError))
                {
                    reporter.Fail(CaseId, targetError ?? "Chest place failed.");
                    yield break;
                }

                if (!ChestPasteFixture.TryStockSlot0(target, ItemID.DirtBlock, 1, out string? stockError))
                {
                    reporter.Fail(CaseId, stockError ?? "Failed to stock the destination chest.");
                    yield break;
                }

                var area = new Rectangle(target.X, target.Y, ChestPasteFixture.Size, ChestPasteFixture.Size);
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

                Payload payload = Payload.FromWorld(new Rectangle(source.X, source.Y, ChestPasteFixture.Size, ChestPasteFixture.Size));
                projection.SetPayload(payload);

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

                bool emptied = ChestPasteFixture.ChestItemsEmpty(target);
                if (!pasted)
                {
                    reporter.Fail(CaseId, pasteError ?? "Empty chest paste did not complete.");
                    yield break;
                }

                if (!emptied)
                {
                    reporter.Fail(CaseId, "Destination chest still held items after the empty chest paste.");
                    yield break;
                }

                reporter.Pass(CaseId, "Empty chest paste cleared the destination chest items.");
            }
            finally
            {
                StonePasteFixture.Cleanup(player, projection);
                ChestPasteFixture.TearDown(source);
                ChestPasteFixture.TearDown(target);
            }
        }
    }

    /// <summary>RequireItems fill does not invent chest contents the player does not have.</summary>
    [TestSubject]
    internal sealed class TestChestFillRequiresItems
    {
        private const string CaseId = "paste_N14";

        [Negative]
        [CaseTag("paste_N14")]
        [Scenario("Chest fill does not invent items the player does not have")]
        public IEnumerator test_chest_fill_requires_items(Player player, ITestCaseReporter reporter)
        {
            // --- Same chest paste as P13, without giving Dirt Block.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    ChestPasteFixture.Run(
                        player,
                        TestChestFillPaste.RunBody(player, reporter, CaseId, giveDirt: false, requireFilled: false),
                        reporter,
                        CaseId),
                    reporter,
                    CaseId));
        }
    }

    /// <summary>Place EntityItems off still writes chest contents through the override path.</summary>
    [TestSubject]
    internal sealed class TestChestOverridePaste
    {
        private const string CaseId = "paste_O15";

        [Other]
        [CaseTag("paste_O15")]
        [Scenario("Place EntityItems off still writes chest contents")]
        public IEnumerator test_override_writes_chest_contents(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste, then turn Place EntityItems off so TryPasteEntity writes the sidecar.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    ChestPasteFixture.Run(player, RunBody(player, reporter), reporter, CaseId),
                    reporter,
                    CaseId));
        }

        /// <summary>Disables fill arrows and requires the destination chest to still receive dirt.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Override paste writes payload items without consuming inventory.

            PastingConfig server = ModContent.GetInstance<PastingConfig>();
            server.Phases.Place.Strategy.EntityItems = false;
            IEnumerator body = TestChestFillPaste.RunBody(player, reporter, CaseId, giveDirt: false, requireFilled: true);
            while (body.MoveNext())
                yield return body.Current;
        }
    }
}
#endif
