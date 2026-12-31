#if DEBUG
#nullable enable

using System;
using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteTests
{
    /// <summary>
    /// Times PastePlanningLookup.Build and a full Identify sweep on each layer-module fixture.
    /// </summary>
    [TestSubject]
    internal sealed class TestPlanningLookupBudget
    {
        private const string CaseId = "paste_F05";

        /// <summary>Generous tripwire so only catastrophic Build regressions fail the Case.</summary>
        private const long BuildTripwireMs = 2000;

        [Other]
        [CaseTag("paste_F05")]
        [Scenario("Times PastePlanningLookup.Build and Identify on each layer module")]
        public IEnumerator test_build_within_tripwire(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste config → in-range stone Build sample → modular stage timing.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    RunBody(player, reporter),
                    reporter,
                    CaseId));
        }

        /// <summary>Times the stone baseline inside the in-range chamber, then the modular fixture.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- The stone sample needs the player at the chamber. A failed join stops the outcome.

            long stoneBuildMs = -1;
            bool stoneJoined = false;
            IEnumerator stoneChamber = StonePasteFixture.RunChamber(
                player,
                TimeStoneBaseline(player, reporter, ms => stoneBuildMs = ms, joined => stoneJoined = joined),
                reporter,
                CaseId,
                inRange: true);
            while (stoneChamber.MoveNext())
                yield return stoneChamber.Current;

            if (!stoneJoined)
                yield break;

            for (int i = 0; i < PayloadFixturePaths.LayerModules.Length; i++)
            {
                string fileName = PayloadFixturePaths.LayerModules[i].FileName;
                if (!PlanningLookupTiming.TryLoadFixture(
                        fileName,
                        reporter,
                        CaseId,
                        abandonOnFailure: false,
                        out Payload source,
                        out PayloadDocumentInfo info))
                {
                    yield break;
                }

                if (!PlanningLookupTiming.TryCreateTimedProjection(
                        player,
                        source,
                        info,
                        reporter,
                        CaseId,
                        abandonWhenUnfit: false,
                        out Core.Projection? projection)
                    || projection is null)
                {
                    yield break;
                }

                try
                {
                    if (!PlanningLookupTiming.TryTimeStages(
                            projection,
                            source,
                            reporter,
                            CaseId,
                            BuildTripwireMs,
                            stoneBuildMs,
                            out string? fail))
                    {
                        reporter.Fail(CaseId, $"{fileName}: {fail ?? "Planning stage timing failed."}");
                        yield break;
                    }
                }
                finally
                {
                    StonePasteFixture.Cleanup(player, projection);
                }
            }

            reporter.Pass(
                CaseId,
                $"Planning stages timed on {PayloadFixturePaths.LayerModules.Length} layer modules (Build tripwire {BuildTripwireMs}ms).");
            yield break;
        }

        /// <summary>Builds one stone projection, times PastePlanningLookup, then clears the cells.</summary>
        private static IEnumerator TimeStoneBaseline(
            Player player,
            ITestCaseReporter reporter,
            Action<long> recordMs,
            Action<bool> recordJoined)
        {
            // --- Join the moved stone, time Build, then remove the projection and the cells.

            Core.Projection? stoneProjection = null;
            Point stoneSource = default;
            Point stoneTarget = default;
            bool stoneJoined = false;

            IEnumerator stoneJoin = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                "paste_F05",
                (ok, proj, _, src, tgt, _) =>
                {
                    stoneJoined = ok;
                    stoneProjection = proj;
                    stoneSource = src;
                    stoneTarget = tgt;
                });
            while (stoneJoin.MoveNext())
                yield return stoneJoin.Current;

            recordJoined(stoneJoined);
            if (!stoneJoined || stoneProjection is null)
                yield break;

            PasteExecutionContext stoneExecution = PasteExecutionContext.FromProjection(stoneProjection);
            PasteTimingSample stoneSample = PasteTiming.Time(
                "stoneBuild",
                cells: 1,
                () => _ = PastePlanningLookup.Build(stoneExecution));
            recordMs((long)Math.Round(stoneSample.Milliseconds));
            PasteTiming.Report(reporter, "paste_F05", stoneSample);

            StonePasteFixture.Cleanup(player, stoneProjection);
            IEnumerator stoneClear = StonePasteFixture.ClearWorldCells(
                player, stoneSource, stoneTarget, reporter, "paste_F05");
            while (stoneClear.MoveNext())
                yield return stoneClear.Current;
        }
    }

    /// <summary>Times planning stages on the massive payload fixture without world-pasting it.</summary>
    [TestSubject]
    internal sealed class TestMassivePlanningLookupBudget
    {
        private const string FixtureFileName = "SS_MassiveModded.tab.json";
        private const string CaseId = "paste_O13";

        [Other]
        [CaseTag("paste_O13")]
        [Scenario("Times Build, Identify, and Manifest on SS_MassiveModded.tab.json")]
        public IEnumerator test_massive_planning_stages(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste → load massive fixture → time stages, or Abandon when the world cannot hold it.

            return FixtureEnumerators.Pump(
                PasteConfigFixture.RunWith(
                    PasteConfigProfile.DefaultPaste,
                    RunBody(player, reporter),
                    reporter,
                    CaseId));
        }

        /// <summary>Loads the massive fixture and times the four planning stages.</summary>
        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            // --- Parse failure or an unfit chamber Abandons; a Build over the tripwire still Fails.

            if (!PlanningLookupTiming.TryLoadFixture(
                    FixtureFileName,
                    reporter,
                    CaseId,
                    abandonOnFailure: true,
                    out Payload source,
                    out PayloadDocumentInfo info))
            {
                yield break;
            }

            if (!PlanningLookupTiming.TryCreateTimedProjection(
                    player,
                    source,
                    info,
                    reporter,
                    CaseId,
                    abandonWhenUnfit: true,
                    out Core.Projection? projection)
                || projection is null)
            {
                yield break;
            }

            try
            {
                if (!PlanningLookupTiming.TryTimeStages(
                        projection,
                        source,
                        reporter,
                        CaseId,
                        buildTripwireMs: 2000,
                        stoneBuildMs: -1,
                        out string? fail))
                {
                    reporter.Fail(CaseId, fail ?? "Massive planning stage timing failed.");
                    yield break;
                }

                reporter.Pass(
                    CaseId,
                    $"Massive planning stages timed on {source.Width}x{source.Height}.");
            }
            finally
            {
                StonePasteFixture.Cleanup(player, projection);
            }

            yield break;
        }
    }

    /// <summary>Shared load, projection, and stage timing for paste planning cases.</summary>
    internal static class PlanningLookupTiming
    {
        /// <summary>Loads a .tab fixture payload, failing or abandoning when the file cannot parse.</summary>
        public static bool TryLoadFixture(
            string fixtureFileName,
            ITestCaseReporter reporter,
            string caseId,
            bool abandonOnFailure,
            out Payload source,
            out PayloadDocumentInfo info)
        {
            // --- Resolve the path, then require a defined payload with cells.

            source = Payload.Empty;
            info = default;

            if (!PayloadFixturePaths.TryResolve(fixtureFileName, out string fixturePath, out string? pathError))
            {
                ReportLoadFailure(reporter, caseId, abandonOnFailure, pathError ?? "Fixture path resolve failed.");
                return false;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out source,
                    out info,
                    out string? readError)
                || !source.IsDefined)
            {
                ReportLoadFailure(reporter, caseId, abandonOnFailure, readError ?? "Fixture payload read failed.");
                return false;
            }

            return true;
        }

        /// <summary>Creates a projection the size of the payload, abandoning when the area is outside the world.</summary>
        public static bool TryCreateTimedProjection(
            Player player,
            Payload source,
            PayloadDocumentInfo info,
            ITestCaseReporter reporter,
            string caseId,
            bool abandonWhenUnfit,
            out Core.Projection? projection)
        {
            // --- Pack the origin rectangle, reject an unfit world, then attach the fixture payload.

            projection = null;
            Point origin = TestChamberSystem.Instance.SubjectOrigin(source.Width, source.Height);
            var area = new Rectangle(origin.X, origin.Y, source.Width, source.Height);
            if (!WorldGen.InWorld(area.Left, area.Top)
                || !WorldGen.InWorld(area.Right - 1, area.Bottom - 1))
            {
                ReportLoadFailure(
                    reporter,
                    caseId,
                    abandonWhenUnfit,
                    $"Payload area {source.Width}x{source.Height} at ({area.X},{area.Y}) is outside the world.");
                return false;
            }

            if (!StonePasteFixture.TryCreateProjection(
                    player,
                    area,
                    copyWorldPayload: false,
                    out projection,
                    out string? setupError)
                || projection is null)
            {
                ReportLoadFailure(reporter, caseId, abandonWhenUnfit, setupError ?? "Projection setup failed.");
                return false;
            }

            projection.SetPayload(source, info.ModsLoaded);
            if (!projection.HasPayload)
            {
                StonePasteFixture.Cleanup(player, projection);
                projection = null;
                ReportLoadFailure(reporter, caseId, abandonWhenUnfit, "Projection payload is not defined after fixture load.");
                return false;
            }

            return true;
        }

        /// <summary>Times Build, payload Identify, target Identify, and Manifest, then applies the Build tripwire.</summary>
        public static bool TryTimeStages(
            Core.Projection projection,
            Payload source,
            ITestCaseReporter reporter,
            string caseId,
            long buildTripwireMs,
            long stoneBuildMs,
            out string? fail)
        {
            // --- Build the lookup once, reuse it for both Identify sweeps, then time ManifestBuilder.

            fail = null;
            PasteExecutionContext execution = PasteExecutionContext.FromProjection(projection);
            PasteTileLookup? lookup = null;
            int cells = source.Width * source.Height;

            PasteTimingSample build = PasteTiming.Time(
                "Build",
                cells,
                () => lookup = PastePlanningLookup.Build(execution));
            PasteTiming.Report(reporter, caseId, build);
            if (lookup is null)
            {
                fail = "PastePlanningLookup.Build returned no lookup.";
                return false;
            }

            PasteTileLookup built = lookup;
            int payloadCells = 0;
            PasteTimingSample identifyPayload = PasteTiming.Time(
                "IdentifyPayload",
                cells,
                () => payloadCells = PasteTiming.SweepIdentify(execution, built, PasteSubject.Payload));
            PasteTiming.Report(reporter, caseId, identifyPayload);

            int targetCells = 0;
            PasteTimingSample identifyTarget = PasteTiming.Time(
                "IdentifyTarget",
                cells,
                () => targetCells = PasteTiming.SweepIdentify(execution, built, PasteSubject.Target));
            PasteTiming.Report(reporter, caseId, identifyTarget);

            PasteTimingSample manifest = PasteTiming.Time(
                "Manifest",
                cells,
                () => _ = ManifestBuilder.Build(projection));
            PasteTiming.Report(reporter, caseId, manifest);

            reporter.Info(
                $"{caseId}: {source.Width}x{source.Height} sparse={source.Entries.Count} "
                + $"payloadCells={payloadCells} targetCells={targetCells}"
                + (stoneBuildMs >= 0 ? $" stoneBuild={stoneBuildMs}ms" : string.Empty)
                + ".");

            if (build.Milliseconds > buildTripwireMs)
            {
                fail =
                    $"PastePlanningLookup.Build took {build.Milliseconds:0.0}ms (tripwire {buildTripwireMs}ms) "
                    + $"on {source.Width}x{source.Height}.";
                return false;
            }

            return true;
        }

        /// <summary>Fails or abandons a fixture load according to the calling case.</summary>
        private static void ReportLoadFailure(
            ITestCaseReporter reporter,
            string caseId,
            bool abandon,
            string message)
        {
            // --- Massive timing Abandons environment gaps; the modular tripwire still Fails.

            if (abandon)
                reporter.Abandon(caseId, message);
            else
                reporter.Fail(caseId, message);
        }
    }
}
#endif
