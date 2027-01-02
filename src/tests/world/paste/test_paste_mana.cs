#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteTests
{
    /// <summary>Place mana is spent when the owner can pay, and the paste waits when the owner cannot.</summary>
    [TestSubject]
    internal sealed class TestPlaceMana
    {
        /// <summary>One stone place with ManaPerTile 1 spends one mana.</summary>
        [Boundary]
        [CaseTag("paste_B16")]
        [Scenario("Place with enough mana places the stone and spends mana")]
        public IEnumerator test_place_spends_mana(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste pins mana to 0; this case raises Place mana for one stone.

            const string caseId = "paste_B16";
            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunSpend(player, reporter, caseId), reporter, caseId, inRange: true),
                    reporter,
                    caseId));
        }

        /// <summary>Zero mana holds the paste, then restored mana places the stone.</summary>
        [Negative]
        [CaseTag("paste_N17")]
        [Scenario("Zero mana leaves the target air and the paste waiting, then places after mana is restored")]
        public IEnumerator test_place_waits_for_mana(Player player, ITestCaseReporter reporter)
        {
            // --- Hold mana at zero across frames, then refill and let the same paste finish.

            const string caseId = "paste_N17";
            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunChamber(player, RunWait(player, reporter, caseId), reporter, caseId, inRange: true),
                    reporter,
                    caseId));
        }

        /// <summary>Places one stone and requires the owner's mana to drop by one.</summary>
        private static IEnumerator RunSpend(Player player, ITestCaseReporter reporter, string caseId)
        {
            // --- Pin Place mana, stock the paste, then compare mana around the completed place.

            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;
            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                caseId,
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

            PolicyConfig server = ModContent.GetInstance<PolicyConfig>();
            server.Phases.Place.Required.ManaPerTile = 1;
            const int manaBefore = 20;
            player.statManaMax = manaBefore;
            player.statManaMax2 = manaBefore;
            player.statMana = manaBefore;
            player.manaRegen = 0;
            player.manaRegenDelay = 1000;
            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, caseId))
            {
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            PastingSystem pastingSystem = ModContent.GetInstance<PastingSystem>();
            if (!pastingSystem.StartPaste(projection, out PasteRejectReason rejectReason))
            {
                reporter.Fail(caseId, $"Paste rejected: {rejectReason}.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            int steps = 0;
            while (pastingSystem.HasActiveOperationFor(projection) && steps < 200)
            {
                player.statManaMax = manaBefore;
                player.statManaMax2 = manaBefore;
                player.manaRegen = 0;
                player.manaRegenDelay = 1000;
                steps++;
                yield return null;
            }

            player.statManaMax = manaBefore;
            player.statManaMax2 = manaBefore;
            string? placementError = null;
            bool pasted = !pastingSystem.HasActiveOperationFor(projection)
                && pastingSystem.TryConsumePasteEnded(projection, out bool completed, out placementError)
                && completed
                && string.IsNullOrEmpty(placementError);
            string? pasteError = pasted ? null : (placementError ?? "Mana place did not complete.");

            int manaAfter = player.statMana;
            bool stone = Main.tile[target.X, target.Y].HasTile && Main.tile[target.X, target.Y].TileType == TileID.Stone;
            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, caseId);
            while (clear.MoveNext())
                yield return clear.Current;

            if (!pasted)
            {
                reporter.Fail(caseId, pasteError ?? "Mana place did not complete.");
                yield break;
            }

            if (!stone)
            {
                reporter.Fail(caseId, "Place with mana did not leave stone.");
                yield break;
            }

            if (manaAfter != manaBefore - 1)
            {
                reporter.Fail(caseId, $"Expected mana {manaBefore - 1} after one tile, got {manaAfter}.");
                yield break;
            }

            reporter.Pass(caseId, "Place spent one mana and left stone.");
        }

        /// <summary>Starts the paste with no mana, then restores mana and requires the stone.</summary>
        private static IEnumerator RunWait(Player player, ITestCaseReporter reporter, string caseId)
        {
            // --- Keep mana at zero while the operation stays active, then pay and finish.

            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;
            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                caseId,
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

            PolicyConfig server = ModContent.GetInstance<PolicyConfig>();
            server.Phases.Place.Required.ManaPerTile = 1;
            player.statManaMax2 = 20;
            player.statMana = 0;
            player.manaRegen = 0;
            player.manaRegenDelay = 1000;
            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, caseId))
            {
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            PastingSystem pastingSystem = ModContent.GetInstance<PastingSystem>();
            if (!pastingSystem.StartPaste(projection, out PasteRejectReason rejectReason))
            {
                reporter.Fail(caseId, $"Paste rejected: {rejectReason}.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            for (int i = 0; i < 8; i++)
            {
                player.statMana = 0;
                player.manaRegen = 0;
                player.manaRegenDelay = 1000;
                yield return null;
            }

            bool waiting = pastingSystem.HasActiveOperationFor(projection);
            bool stillAir = !Main.tile[target.X, target.Y].HasTile;
            player.statMana = 20;
            int steps = 0;
            while (pastingSystem.HasActiveOperationFor(projection) && steps < 200)
            {
                steps++;
                player.manaRegenDelay = 1000;
                yield return null;
            }

            bool pasted = !pastingSystem.HasActiveOperationFor(projection)
                && pastingSystem.TryConsumePasteEnded(projection, out bool completed, out _)
                && completed;
            bool stone = Main.tile[target.X, target.Y].HasTile && Main.tile[target.X, target.Y].TileType == TileID.Stone;
            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, caseId);
            while (clear.MoveNext())
                yield return clear.Current;

            if (!waiting)
            {
                reporter.Fail(caseId, "Paste with zero mana did not stay waiting.");
                yield break;
            }

            if (!stillAir)
            {
                reporter.Fail(caseId, "Paste with zero mana changed the target.");
                yield break;
            }

            if (!pasted || !stone)
            {
                reporter.Fail(caseId, "Paste did not place the stone after mana was restored.");
                yield break;
            }

            reporter.Pass(caseId, "Zero mana held the paste, then restored mana placed the stone.");
        }
    }
}
#endif
