#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Layers;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteTests
{
    /// <summary>
    /// Times PastePlanningLookup.Build and a full Identify sweep on the modular layer fixture.
    /// </summary>
    [TestSubject("src/tests/world/paste/test_planning_lookup.cs")]
    internal sealed class TestPlanningLookupBudget
    {
        private const string FixtureFileName = "TABModularTest.tab";
        private const string CaseId = "paste_F05";

        /// <summary>Generous tripwire so only catastrophic Build regressions fail the Case.</summary>
        private const long BuildTripwireMs = 2000;

        [Other]
        [CaseTag("paste_F05")]
        [Scenario("Times PastePlanningLookup.Build and Identify on TABModularTest.tab")]
        public IEnumerator test_build_within_tripwire(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste config → in-range stone Build sample → modular Build + Identify.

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

            if (!PayloadFixturePaths.TryResolve(FixtureFileName, out string fixturePath, out string? pathError))
            {
                reporter.Fail(CaseId, pathError ?? "Fixture path resolve failed.");
                yield break;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out Payload source,
                    out PayloadDocumentInfo info,
                    out string? readError))
            {
                reporter.Fail(CaseId, readError ?? "Fixture payload read failed.");
                yield break;
            }

            if (!source.IsDefined)
            {
                reporter.Fail(CaseId, "Fixture payload is not defined.");
                yield break;
            }

            Point origin = TestChamberSystem.Instance.SubjectOrigin(source.Width, source.Height);
            var area = new Rectangle(origin.X, origin.Y, source.Width, source.Height);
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

            try
            {
                projection.SetPayload(source, info.ModsLoaded);
                if (!projection.HasPayload)
                {
                    reporter.Fail(CaseId, "Projection payload is not defined after fixture load.");
                    yield break;
                }

                PasteExecutionContext execution = PasteExecutionContext.FromProjection(projection);

                var buildWatch = Stopwatch.StartNew();
                PasteTileLookup lookup = PastePlanningLookup.Build(execution);
                buildWatch.Stop();
                long buildMs = buildWatch.ElapsedMilliseconds;

                LayerPipeline pipeline = LayerSystem.ComposePipeline();
                PastingConfig config = ModContent.GetInstance<PastingConfig>();
                EffectivePastePolicy policy = EffectivePastePolicy.Resolve(config, PasteClientHints.FromClientConfig());
                var identifyContext = new PasteContext(
                    playerIndex: execution.Owner,
                    inventoryLookup: null,
                    policy: policy,
                    lookup: lookup,
                    effectSession: null,
                    interactionBudget: null,
                    payload: execution.Payload);

                int identifiedCells = 0;
                var identifyWatch = Stopwatch.StartNew();
                Point size = execution.PayloadSize;
                for (int x = 0; x < size.X; x++)
                {
                    for (int y = 0; y < size.Y; y++)
                    {
                        Point rel = new(x, y);
                        if (!execution.IsIncluded(rel) || !lookup.TryGetPasteTile(rel, out PasteTile pasteTile))
                            continue;

                        _ = LayerSystem.Identify(
                            in pasteTile,
                            in lookup,
                            pipeline,
                            in identifyContext,
                            config,
                            PasteSubject.Payload);
                        identifiedCells++;
                    }
                }

                identifyWatch.Stop();
                long identifyMs = identifyWatch.ElapsedMilliseconds;

                reporter.Info(
                    $"{CaseId}: modular {source.Width}x{source.Height} sparse={source.Entries.Count} "
                    + $"Build={buildMs}ms Identify={identifyMs}ms cells={identifiedCells}"
                    + (stoneBuildMs >= 0 ? $" stoneBuild={stoneBuildMs}ms" : string.Empty)
                    + ".");

                if (buildMs > BuildTripwireMs)
                {
                    reporter.Fail(
                        CaseId,
                        $"PastePlanningLookup.Build took {buildMs}ms (tripwire {BuildTripwireMs}ms) "
                        + $"on {source.Width}x{source.Height}; Identify={identifyMs}ms.");
                    yield break;
                }

                reporter.Pass(
                    CaseId,
                    $"Build={buildMs}ms Identify={identifyMs}ms on {source.Width}x{source.Height} "
                    + $"(tripwire {BuildTripwireMs}ms).");
            }
            finally
            {
                StonePasteFixture.Cleanup(player, projection);
            }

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
            var stoneWatch = Stopwatch.StartNew();
            _ = PastePlanningLookup.Build(stoneExecution);
            stoneWatch.Stop();
            recordMs(stoneWatch.ElapsedMilliseconds);
            reporter.Info($"paste_F05: stone 1x1 PastePlanningLookup.Build={stoneWatch.ElapsedMilliseconds}ms.");

            StonePasteFixture.Cleanup(player, stoneProjection);
            IEnumerator stoneClear = StonePasteFixture.ClearWorldCells(
                player, stoneSource, stoneTarget, reporter, "paste_F05");
            while (stoneClear.MoveNext())
                yield return stoneClear.Current;
        }
    }
}
#endif
