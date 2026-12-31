#if DEBUG
#nullable enable

using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Layers;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>One timed planning stage: elapsed milliseconds, allocated bytes, and cell count.</summary>
    internal readonly record struct PasteTimingSample(
        string Stage,
        double Milliseconds,
        long AllocatedBytes,
        int Cells);

    /// <summary>DEBUG timer for paste planning stages inside <c>/tab.test</c>.</summary>
    internal static class PasteTiming
    {
        /// <summary>Collects garbage so the next measured stage starts from a quiet heap.</summary>
        public static void Collect()
        {
            // --- Two collections with a finalizer pass match the browser bench warmup.

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        /// <summary>Times one stage and records allocations around the action.</summary>
        public static PasteTimingSample Time(string stage, int cells, Action action)
        {
            // --- Collect, snapshot allocated bytes, run the stage, then subtract.

            ArgumentNullException.ThrowIfNull(action);

            // Quiet the heap so this stage owns the allocation delta.
            Collect();
            long before = GC.GetTotalAllocatedBytes(false);
            var watch = Stopwatch.StartNew();
            action();
            watch.Stop();
            long allocated = GC.GetTotalAllocatedBytes(false) - before;
            return new PasteTimingSample(stage, watch.Elapsed.TotalMilliseconds, allocated, cells);
        }

        /// <summary>Writes one timing sample to the case reporter.</summary>
        public static void Report(ITestCaseReporter reporter, string caseId, in PasteTimingSample sample)
        {
            // --- One info line per stage so a run log can compare Build, Identify, and Manifest.

            reporter.Info(
                $"{caseId}: {sample.Stage} {sample.Milliseconds:0.0}ms "
                + $"alloc={sample.AllocatedBytes}B cells={sample.Cells}");
        }

        /// <summary>Identifies every included lookup cell for one paste subject and returns the cell count.</summary>
        public static int SweepIdentify(
            PasteExecutionContext execution,
            PasteTileLookup lookup,
            PasteSubject subject)
        {
            // --- Compose the live pipeline once, then Identify each included cell.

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
                        subject);
                    identifiedCells++;
                }
            }

            return identifiedCells;
        }
    }
}
#endif
