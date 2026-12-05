#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.PasteTests
{
    /// <summary>Places one stone, stocks required items from the manifest, pastes, and diffs.</summary>
    internal sealed class TestCopyOntoAir : ITestCase
    {
        public string Id => "paste_P01";
        public string Description => "1x1 stone copy, give required items, paste onto air, cell diff";

        public TestCaseType Type => TestCaseType.Positive;

        public IEnumerator Run(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste config → ProjectionMoved → GiveRequiredItems → paste+diff+teardown.

            IEnumerator body = RunBody(player, reporter);
            IEnumerator run = PasteConfigFixture.RunWith(PasteConfigProfile.DefaultPaste, body);
            while (run.MoveNext())
                yield return run.Current;
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            Core.Projection? projection = null;
            Payload expected = Payload.Empty;
            Point source = default;
            Point target = default;
            bool joined = false;
            string? setupError = null;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                Id,
                (ok, proj, payload, src, tgt, err) =>
                {
                    joined = ok;
                    projection = proj;
                    expected = payload;
                    source = src;
                    target = tgt;
                    setupError = err;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
            {
                reporter.Fail(Id, setupError ?? "Stone paste setup failed.");
                yield break;
            }

            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, Id))
            {
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, Id);
                while (clear.MoveNext())
                    yield return clear.Current;
                yield break;
            }

            IEnumerator paste = StonePasteFixture.PasteDiffAndTeardown(
                player,
                projection,
                expected,
                Id,
                reporter,
                "1x1 stone paste matched the copied cell.");
            while (paste.MoveNext())
                yield return paste.Current;

            IEnumerator cleanup = StonePasteFixture.ClearWorldCells(player, source, target, reporter, Id);
            while (cleanup.MoveNext())
                yield return cleanup.Current;
        }
    }

    /// <summary>Paste with cut enabled: stocks materials, fills target, clears source.</summary>
    internal sealed class TestCutClearsSource : ITestCase
    {
        public string Id => "paste_P02";
        public string Description => "1x1 cut paste with required items: target matches and source clears";

        public TestCaseType Type => TestCaseType.Positive;

        public IEnumerator Run(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste config → ProjectionMoved → cut → materials → paste+diff.

            IEnumerator body = RunBody(player, reporter);
            IEnumerator run = PasteConfigFixture.RunWith(PasteConfigProfile.DefaultPaste, body);
            while (run.MoveNext())
                yield return run.Current;
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            Core.Projection? projection = null;
            Payload expected = Payload.Empty;
            Point source = default;
            Point target = default;
            bool joined = false;
            string? setupError = null;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                Id,
                (ok, proj, payload, src, tgt, err) =>
                {
                    joined = ok;
                    projection = proj;
                    expected = payload;
                    source = src;
                    target = tgt;
                    setupError = err;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
            {
                reporter.Fail(Id, setupError ?? "Stone paste setup failed.");
                yield break;
            }

            projection.SetCut(true);
            if (!projection.CutSource)
            {
                reporter.Fail(Id, "Failed to enable CutSource.");
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearCut = StonePasteFixture.ClearWorldCells(player, source, target, reporter, Id);
                while (clearCut.MoveNext())
                    yield return clearCut.Current;
                yield break;
            }

            if (!InventoryHelpers.GiveRequiredItems(player, projection, reporter, Id))
            {
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clearMats = StonePasteFixture.ClearWorldCells(player, source, target, reporter, Id);
                while (clearMats.MoveNext())
                    yield return clearMats.Current;
                yield break;
            }

            IEnumerator paste = StonePasteFixture.PasteDiffAndTeardown(
                player,
                projection,
                expected,
                Id,
                reporter,
                "Cut paste matched the target and cleared the source.",
                alsoAssertSourceCleared: true,
                sourceTile: source);
            while (paste.MoveNext())
                yield return paste.Current;

            IEnumerator cleanup = StonePasteFixture.ClearWorldCells(player, source, target, reporter, Id);
            while (cleanup.MoveNext())
                yield return cleanup.Current;
        }
    }

    /// <summary>Strips required paste materials and asserts place does not write tiles.</summary>
    internal sealed class TestRejectsWithoutMaterials : ITestCase
    {
        public string Id => "paste_N03";
        public string Description => "Removes required items then expects paste to leave the target empty";

        public TestCaseType Type => TestCaseType.Negative;

        public IEnumerator Run(Player player, ITestCaseReporter reporter)
        {
            // --- DefaultPaste (no retry) → strip materials → paste → target stays air.

            IEnumerator body = RunBody(player, reporter);
            IEnumerator run = PasteConfigFixture.RunWith(PasteConfigProfile.DefaultPaste, body);
            while (run.MoveNext())
                yield return run.Current;
        }

        private IEnumerator RunBody(Player player, ITestCaseReporter reporter)
        {
            Core.Projection? projection = null;
            Point source = default;
            Point target = default;
            bool joined = false;
            string? setupError = null;

            IEnumerator join = StonePasteFixture.JoinProjectionMoved(
                player,
                reporter,
                Id,
                (ok, proj, _, src, tgt, err) =>
                {
                    joined = ok;
                    projection = proj;
                    source = src;
                    target = tgt;
                    setupError = err;
                });
            while (join.MoveNext())
                yield return join.Current;

            if (!joined || projection is null)
            {
                reporter.Fail(Id, setupError ?? "Stone paste setup failed.");
                yield break;
            }

            // Ensure something is present to strip, then remove required lines.
            InventoryHelpers.GiveRequiredItems(player, projection, reporter: null, caseTag: Id);
            if (!InventoryHelpers.RemoveRequiredItems(player, projection, reporter, Id))
            {
                StonePasteFixture.Cleanup(player, projection);
                IEnumerator clear = StonePasteFixture.ClearWorldCells(player, source, target, reporter, Id);
                while (clear.MoveNext())
                    yield return clear.Current;
                yield break;
            }

            IEnumerator paste = StonePasteFixture.PasteExpectNoPlaceAndCleanup(
                player,
                projection,
                Id,
                reporter,
                "Paste left the target empty without required materials.",
                clearSource: source,
                clearTarget: target);
            while (paste.MoveNext())
                yield return paste.Current;
        }
    }
}
#endif
