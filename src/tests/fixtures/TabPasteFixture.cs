#if DEBUG
#nullable enable

using System;
using System.Collections;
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
    /// </summary>
    internal static class TabPasteFixture
    {
        /// <summary>Join at FixtureLoaded: resolve .tab, place a payload chamber, paste, diff, teardown.</summary>
        public static IEnumerator Run(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            string fixtureFileName,
            string passMessage)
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

            IEnumerator body = RunWithProjection(player, reporter, caseTag, fixturePath, source, info, area, passMessage);
            IEnumerator? run = null;
            try
            {
                run = stack.Run(player, reporter, caseTag, body, seatInRange: true, reach: area);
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

        /// <summary>Creates the projection, gives materials, pastes, diffs, and tears down inside the modular pen.</summary>
        private static IEnumerator RunWithProjection(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            string fixturePath,
            Payload source,
            PayloadDocumentInfo info,
            Rectangle area,
            string passMessage)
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

            projection.SetPayload(source, info.ModsLoaded);
            if (!projection.HasPayload)
            {
                reporter.Fail(caseTag, "Projection payload is not defined after fixture load.");
                StonePasteFixture.Cleanup(player, projection);
                yield break;
            }

            Payload expected = Payload.FromClone(projection.Payload);
            reporter.Info(
                $"{caseTag}: fixture loaded from {fixturePath} ({expected.Width}x{expected.Height}, sparse={expected.Entries.Count}).");

            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, caseTag))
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
                passMessage);
            while (run.MoveNext())
                yield return run.Current;
        }
    }
}
#endif
