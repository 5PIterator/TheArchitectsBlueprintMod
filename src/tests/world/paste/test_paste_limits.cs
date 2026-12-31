#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteTests
{
    /// <summary>Client paste limits refuse a paste before the target changes.</summary>
    [TestSubject]
    internal sealed class TestPasteLimits
    {
        /// <summary>A paste wider than MaxPasteWidth is refused.</summary>
        [Negative]
        [CaseTag("paste_N19")]
        [Scenario("A paste wider than MaxPasteWidth is refused and the target stays unchanged")]
        public IEnumerator test_width_limit_refuses_paste(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste pins width to 200; this case tightens it below the projection.

            const string caseId = "paste_N19";
            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunSizedChamber(
                        player,
                        RunReject(player, reporter, caseId, PasteRejectReason.AreaLimit, volume: false),
                        reporter,
                        caseId,
                        width: 2,
                        height: 1),
                    reporter,
                    caseId));
        }

        /// <summary>A paste whose volume exceeds VolumeLimit is refused.</summary>
        [Negative]
        [CaseTag("paste_N20")]
        [Scenario("A paste whose volume exceeds VolumeLimit is refused and the target stays unchanged")]
        public IEnumerator test_volume_limit_refuses_paste(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste pins volume to 5000; this case tightens it below two included cells.

            const string caseId = "paste_N20";
            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    StonePasteFixture.RunSizedChamber(
                        player,
                        RunReject(player, reporter, caseId, PasteRejectReason.VolumeLimit, volume: true),
                        reporter,
                        caseId,
                        width: 2,
                        height: 1),
                    reporter,
                    caseId));
        }

        /// <summary>Snapshots the target, starts a rejected paste, and requires the snapshot to hold.</summary>
        private static IEnumerator RunReject(
            Player player,
            ITestCaseReporter reporter,
            string caseId,
            PasteRejectReason expected,
            bool volume)
        {
            // --- The chamber target is air. A refused paste must leave that air in place.

            MpCoordinator.GetStoneCells(out Point source, out Point target);
            var area = new Rectangle(target.X, target.Y, 2, 1);
            if (!StonePasteFixture.TryCreateProjection(player, area, copyWorldPayload: false, out Core.Projection? projection, out string? setupError)
                || projection is null)
            {
                reporter.Fail(caseId, setupError ?? "Projection setup failed.");
                yield break;
            }

            projection.SetPayload(PasteHelpers.CreateEmptyPayload(2, 1));
            bool beforeHasTile = Main.tile[target.X, target.Y].HasTile;
            ushort beforeType = Main.tile[target.X, target.Y].TileType;
            PastingConfig server = ModContent.GetInstance<PastingConfig>();
            if (volume)
                server.Limits.Client.VolumeLimit = 1;
            else
                server.Limits.Client.MaxPasteWidth = 1;

            bool rejected = false;
            string? rejectError = null;
            IEnumerator paste = PasteHelpers.RunPasteExpectReject(
                projection,
                expected,
                reporter,
                caseId,
                (ok, err) =>
                {
                    rejected = ok;
                    rejectError = err;
                });
            while (paste.MoveNext())
                yield return paste.Current;

            bool unchanged = Main.tile[target.X, target.Y].HasTile == beforeHasTile
                && Main.tile[target.X, target.Y].TileType == beforeType;
            StonePasteFixture.Cleanup(player, projection);
            IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, caseId);
            while (clear.MoveNext())
                yield return clear.Current;

            if (!rejected)
            {
                reporter.Fail(caseId, rejectError ?? $"Paste was not rejected with {expected}.");
                yield break;
            }

            if (!unchanged)
            {
                reporter.Fail(caseId, "Rejected paste changed the target.");
                yield break;
            }

            reporter.Pass(caseId, $"Paste was refused with {expected} and the target stayed unchanged.");
        }
    }
}
#endif
