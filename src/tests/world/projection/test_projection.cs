#if DEBUG
#nullable enable

using System.Collections;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.ProjectionTests
{
    /// <summary>NewProjection from a selection produces a matching payload size.</summary>
    [TestSubject]
    internal sealed class TestCreateFromSelection
    {
        private const string CaseId = "projection_P01";

        [Positive]
        [CaseTag("projection_P01")]
        [Scenario("NewProjection copies a selection into a matching payload size")]
        public IEnumerator test_payload_size_matches(Player player, ITestCaseReporter reporter)
        {
            // --- Build a 2x2 selection, NewProjection with copy, assert payload size, then remove.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, CaseId, Body(player, reporter));
        }

        /// <summary>Copying a 1×1 selection is the smallest successful copy.</summary>
        [Boundary]
        [CaseTag("projection_B08")]
        [Scenario("NewProjection copies a 1x1 selection")]
        public IEnumerator test_one_by_one_copy(Player player, ITestCaseReporter reporter)
        {
            // --- One tile is the edge of a successful world copy.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, "projection_B08", OneBody(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(2, 2);

            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 1, origin.Y + 1));
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(CaseId, "Selection was not defined.");
                yield break;
            }

            Core.Projection? projection = projectionSystem.NewProjection(player, selection, copyWorldPayload: true);
            if (projection is null || !projection.IsDefined)
            {
                reporter.Fail(CaseId, "NewProjection failed.");
                yield break;
            }

            if (!projection.HasPayload || projection.Payload.Width != 2 || projection.Payload.Height != 2)
            {
                reporter.Fail(
                    CaseId,
                    $"Expected payload 2x2, got {(projection.HasPayload ? $"{projection.Payload.Width}x{projection.Payload.Height}" : "none")}.");
                yield break;
            }

            reporter.Pass(CaseId, "NewProjection copied a 2x2 payload.");
            yield break;
        }

        private static IEnumerator OneBody(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
            {
                reporter.Fail("projection_B08", "Selection was not defined.");
                yield break;
            }

            Core.Projection? projection = projectionSystem.NewProjection(player, selection, copyWorldPayload: true);
            if (projection is null || !projection.IsDefined || !projection.HasPayload
                || projection.Payload.Width != 1 || projection.Payload.Height != 1)
            {
                reporter.Fail("projection_B08", "1x1 NewProjection did not produce a 1x1 payload.");
                yield break;
            }

            reporter.Pass("projection_B08", "NewProjection copied a 1x1 payload.");
            yield break;
        }
    }

    /// <summary>SetCut toggles CutSource; clearing the payload forces it off.</summary>
    [TestSubject]
    internal sealed class TestCutSource
    {
        private const string CaseId = "projection_P02";

        [Positive]
        [CaseTag("projection_P02")]
        [Scenario("SetCut toggles CutSource; empty payload forces it off")]
        public IEnumerator test_cut_toggles(Player player, ITestCaseReporter reporter)
        {
            // --- Create a projection with payload, toggle cut on/off, clear payload, assert cut off.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, CaseId, Body(player, reporter));
        }

        /// <summary>ToggleCut with no projection does nothing.</summary>
        [Negative]
        [CaseTag("projection_N09")]
        [Scenario("ToggleCut with no projection refuses")]
        public IEnumerator test_cut_without_projection_refuses(Player player, ITestCaseReporter reporter)
        {
            // --- Clear first so TryEnsureProjection cannot find a frontmost projection.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, "projection_N09", NoProjectionBody(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            if (!TestMoveToSameOrigin.TryStone(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail(CaseId, error ?? "Projection setup failed.");
                yield break;
            }

            projection.SetCut(true);
            if (!projection.CutSource)
            {
                reporter.Fail(CaseId, "SetCut(true) did not enable CutSource.");
                yield break;
            }

            projection.SetCut(false);
            if (projection.CutSource)
            {
                reporter.Fail(CaseId, "SetCut(false) did not disable CutSource.");
                yield break;
            }

            projection.SetCut(true);
            projection.SetPayload(Payload.Empty);
            if (projection.CutSource)
            {
                reporter.Fail(CaseId, "Empty payload left CutSource enabled.");
                yield break;
            }

            reporter.Pass(CaseId, "SetCut toggled and empty payload forced CutSource off.");
            yield break;
        }

        private static IEnumerator NoProjectionBody(Player player, ITestCaseReporter reporter)
        {
            ProjectionCaseWorkflow.Clear(player);
            BlueprintCommands.ToggleCut();
            if (BlueprintCommands.IsFrontmostCutEnabled())
            {
                reporter.Fail("projection_N09", "ToggleCut enabled cut with no projection.");
                yield break;
            }

            foreach (Core.Projection existing in ModContent.GetInstance<BlueprintSystem>().GetProjections())
            {
                if (existing.IsDefined)
                {
                    reporter.Fail("projection_N09", "ToggleCut created a projection.");
                    yield break;
                }
            }

            reporter.Pass("projection_N09", "ToggleCut with no projection was refused.");
            yield break;
        }
    }

    /// <summary>MoveTo changes the target origin and leaves relative payload cells unchanged.</summary>
    [TestSubject]
    internal sealed class TestMoveOrigin
    {
        private const string CaseId = "projection_P03";

        [Positive]
        [CaseTag("projection_P03")]
        [Scenario("MoveTo changes target origin; relative payload cells stay")]
        public IEnumerator test_target_moves(Player player, ITestCaseReporter reporter)
        {
            // --- Set a stone payload, MoveTo a new origin, assert target moved and relative cell remains.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, CaseId, Body(player, reporter));
        }

        /// <summary>MoveTo on a removed projection does not re-register it.</summary>
        [Negative]
        [CaseTag("projection_N10")]
        [Scenario("MoveTo with no projection refuses")]
        public IEnumerator test_move_without_projection_refuses(Player player, ITestCaseReporter reporter)
        {
            // --- Remove first so MoveTo sees !IsDefined and returns without re-adding.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, "projection_N10", RemovedBody(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            if (!TestMoveToSameOrigin.TryStone(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail(CaseId, error ?? "Projection setup failed.");
                yield break;
            }

            Payload before = Payload.FromClone(projection.Payload);
            Point origin = new(projection.TargetArea.X, projection.TargetArea.Y);
            Point newOrigin = new(origin.X + 5, origin.Y + 2);
            projection.MoveTo(newOrigin);

            if (projection.TargetArea.X != newOrigin.X || projection.TargetArea.Y != newOrigin.Y)
            {
                reporter.Fail(
                    CaseId,
                    $"Expected target ({newOrigin.X},{newOrigin.Y}), got ({projection.TargetArea.X},{projection.TargetArea.Y}).");
                yield break;
            }

            if (!PayloadAssert.TryMatch(CaseId, reporter, before, projection.Payload, projection.TargetArea))
                yield break;

            reporter.Pass(CaseId, "MoveTo relocated the target and preserved relative payload cells.");
            yield break;
        }

        private static IEnumerator RemovedBody(Player player, ITestCaseReporter reporter)
        {
            if (!TestMoveToSameOrigin.TryStone(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail("projection_N10", error ?? "Projection setup failed.");
                yield break;
            }

            int id = projection.Id;
            Point elsewhere = new(projection.TargetArea.X + 8, projection.TargetArea.Y + 4);
            ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection);
            projection.MoveTo(elsewhere);
            foreach (Core.Projection existing in ModContent.GetInstance<BlueprintSystem>().GetProjections())
            {
                if (existing.Id == id || (existing.TargetArea.X == elsewhere.X && existing.TargetArea.Y == elsewhere.Y))
                {
                    reporter.Fail("projection_N10", "MoveTo after remove left a registered projection.");
                    yield break;
                }
            }

            reporter.Pass("projection_N10", "MoveTo after remove was refused.");
            yield break;
        }
    }

    /// <summary>MoveTo the origin the projection already occupies.</summary>
    [TestSubject]
    internal sealed class TestMoveToSameOrigin
    {
        /// <summary>MoveTo the current origin leaves the target and payload unchanged.</summary>
        [Boundary]
        [CaseTag("projection_B04")]
        [Scenario("MoveTo the current origin leaves the projection in place")]
        public IEnumerator test_same_origin_is_unchanged(Player player, ITestCaseReporter reporter)
        {
            // --- A zero move is the edge of MoveTo.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, "projection_B04", Body(player, reporter));
        }

        /// <summary>Builds a 1×1 stone projection at the chamber projection origin.</summary>
        internal static bool TryStone(Player player, out Core.Projection? projection, out string? error)
        {
            // --- Selection first, then a stone payload that does not read the world.

            projection = null;
            error = null;
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
            {
                error = "Selection was not defined.";
                return false;
            }

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload stone, out _, out string? cellError))
            {
                error = cellError ?? "Stone cell build failed.";
                selectionSystem.ClearSelection(player);
                return false;
            }

            projection = ModContent.GetInstance<ProjectionSystem>().NewProjection(player, selection, copyWorldPayload: false);
            if (projection is null)
            {
                error = "NewProjection failed.";
                selectionSystem.ClearSelection(player);
                return false;
            }

            projection.SetPayload(stone);
            return true;
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            if (!TryStone(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail("projection_B04", error ?? "Projection setup failed.");
                yield break;
            }

            Point origin = new(projection.TargetArea.X, projection.TargetArea.Y);
            Payload before = Payload.FromClone(projection.Payload);
            projection.MoveTo(origin);
            if (projection.TargetArea.X != origin.X || projection.TargetArea.Y != origin.Y)
            {
                reporter.Fail("projection_B04", "MoveTo the current origin changed the target.");
                yield break;
            }

            if (!PayloadAssert.TryMatch("projection_B04", reporter, before, projection.Payload, projection.TargetArea))
                yield break;

            reporter.Pass("projection_B04", "MoveTo the current origin kept the payload.");
            yield break;
        }
    }

    /// <summary>Copy refuses when nothing is selected.</summary>
    [TestSubject]
    internal sealed class TestCopyWithoutSelection
    {
        /// <summary>NewProjection at a cursor with no selection returns no projection.</summary>
        [Negative]
        [CaseTag("projection_N05")]
        [Scenario("Copy with no selection does not create a projection")]
        public IEnumerator test_no_selection_refuses(Player player, ITestCaseReporter reporter)
        {
            // --- Clear first so a leftover selection cannot satisfy the copy.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, "projection_N05", Body(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
            Core.Projection? created = ModContent.GetInstance<ProjectionSystem>().NewProjection(
                player,
                TestChamberSystem.Instance.SubjectOrigin(1, 1));
            if (created is not null)
            {
                reporter.Fail("projection_N05", "NewProjection created a projection without a selection.");
                yield break;
            }

            reporter.Pass("projection_N05", "Copy without a selection was refused.");
            yield break;
        }
    }

    /// <summary>Cut and remove leave a stable projection state when repeated.</summary>
    [TestSubject]
    internal sealed class TestProjectionInvariants
    {
        /// <summary>Two cut toggles return CutSource to its starting value.</summary>
        [Other]
        [CaseTag("projection_O06")]
        [Scenario("Toggling cut twice returns to the start")]
        public IEnumerator test_cut_toggled_twice(Player player, ITestCaseReporter reporter)
        {
            // --- Start from cut off, which is how NewProjection is created.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, "projection_O06", CutBody(player, reporter));
        }

        /// <summary>Removing a projection twice leaves it absent.</summary>
        [Other]
        [CaseTag("projection_O07")]
        [Scenario("Removing a projection twice leaves it absent")]
        public IEnumerator test_remove_twice_stays_absent(Player player, ITestCaseReporter reporter)
        {
            // --- The second remove must not bring the projection back.

            return ProjectionCaseWorkflow.WithClearedState(player, reporter, "projection_O07", RemoveBody(player, reporter));
        }

        private static IEnumerator CutBody(Player player, ITestCaseReporter reporter)
        {
            if (!TestMoveToSameOrigin.TryStone(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail("projection_O06", error ?? "Projection setup failed.");
                yield break;
            }

            bool start = projection.CutSource;
            projection.SetCut(!start);
            projection.SetCut(start);
            if (projection.CutSource != start)
            {
                reporter.Fail("projection_O06", "Two cut toggles did not return to the start.");
                yield break;
            }

            reporter.Pass("projection_O06", "Cut toggled twice returned to the start.");
            yield break;
        }

        private static IEnumerator RemoveBody(Player player, ITestCaseReporter reporter)
        {
            if (!TestMoveToSameOrigin.TryStone(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail("projection_O07", error ?? "Projection setup failed.");
                yield break;
            }

            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            int id = projection.Id;
            projectionSystem.RemoveProjection(projection);
            projectionSystem.RemoveProjection(projection);
            foreach (Core.Projection existing in ModContent.GetInstance<BlueprintSystem>().GetProjections())
            {
                if (existing.Id == id)
                {
                    reporter.Fail("projection_O07", "Projection was still registered after two removes.");
                    yield break;
                }
            }

            reporter.Pass("projection_O07", "Projection stayed absent after two removes.");
            yield break;
        }
    }

    /// <summary>Clears selection and projections around a body so Fail paths cannot leak state.</summary>
    file static class ProjectionCaseWorkflow
    {
        public static IEnumerator WithClearedState(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            IEnumerator body)
        {
            // --- Forward and teardown both clear. The body may remove earlier for its own asserts.

            return Workflow.Run(
                reporter,
                caseTag,
                body,
                forward: () => Clear(player),
                teardown: () => Clear(player));
        }

        public static void Clear(Player player)
        {
            // --- Drop every projection, then the selection.

            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            foreach (Core.Projection projection in ModContent.GetInstance<BlueprintSystem>().GetProjections().ToList())
            {
                if (projection.IsLocked)
                    projection.Unlock();
                projectionSystem.RemoveProjection(projection);
            }

            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
        }
    }
}
#endif
