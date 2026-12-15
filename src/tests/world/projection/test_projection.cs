#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.ProjectionTests
{
    /// <summary>NewProjection from a selection produces a matching payload size.</summary>
    [TestSubject("src/tests/world/projection/test_projection.cs")]
    internal sealed class TestCreateFromSelection
    {
        private const string CaseId = "projection_P01";

        [Positive]
        [CaseTag("projection_P01")]
        [Scenario("NewProjection copies a selection into a matching payload size")]
        public IEnumerator test_payload_size_matches(Player player, ITestCaseReporter reporter)
        {
            // --- Build a 2x2 selection, NewProjection with copy, assert payload size, then remove.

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
                selectionSystem.ClearSelection(player);
                yield break;
            }

            if (!projection.HasPayload || projection.Payload.Width != 2 || projection.Payload.Height != 2)
            {
                reporter.Fail(
                    CaseId,
                    $"Expected payload 2x2, got {(projection.HasPayload ? $"{projection.Payload.Width}x{projection.Payload.Height}" : "none")}.");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projectionSystem.RemoveProjection(projection);
            selectionSystem.ClearSelection(player);
            reporter.Pass(CaseId, "NewProjection copied a 2x2 payload.");
            yield break;
        }
    }

    /// <summary>SetCut toggles CutSource; clearing the payload forces it off.</summary>
    [TestSubject("src/tests/world/projection/test_projection.cs")]
    internal sealed class TestCutSource
    {
        private const string CaseId = "projection_P02";

        [Positive]
        [CaseTag("projection_P02")]
        [Scenario("SetCut toggles CutSource; empty payload forces it off")]
        public IEnumerator test_cut_toggles(Player player, ITestCaseReporter reporter)
        {
            // --- Create a projection with payload, toggle cut on/off, clear payload, assert cut off.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);

            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(CaseId, "Selection was not defined.");
                yield break;
            }

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload stone, out _, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone cell build failed.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            Core.Projection? projection = projectionSystem.NewProjection(player, selection, copyWorldPayload: false);
            if (projection is null)
            {
                reporter.Fail(CaseId, "NewProjection failed.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projection.SetPayload(stone);
            projection.SetCut(true);
            if (!projection.CutSource)
            {
                reporter.Fail(CaseId, "SetCut(true) did not enable CutSource.");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projection.SetCut(false);
            if (projection.CutSource)
            {
                reporter.Fail(CaseId, "SetCut(false) did not disable CutSource.");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projection.SetCut(true);
            projection.SetPayload(Payload.Empty);
            if (projection.CutSource)
            {
                reporter.Fail(CaseId, "Empty payload left CutSource enabled.");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projectionSystem.RemoveProjection(projection);
            selectionSystem.ClearSelection(player);
            reporter.Pass(CaseId, "SetCut toggled and empty payload forced CutSource off.");
            yield break;
        }
    }

    /// <summary>MoveTo changes the target origin and leaves relative payload cells unchanged.</summary>
    [TestSubject("src/tests/world/projection/test_projection.cs")]
    internal sealed class TestMoveOrigin
    {
        private const string CaseId = "projection_P03";

        [Positive]
        [CaseTag("projection_P03")]
        [Scenario("MoveTo changes target origin; relative payload cells stay")]
        public IEnumerator test_target_moves(Player player, ITestCaseReporter reporter)
        {
            // --- Set a stone payload, MoveTo a new origin, assert target moved and relative cell remains.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);

            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(CaseId, "Selection was not defined.");
                yield break;
            }

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload stone, out _, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone cell build failed.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            Core.Projection? projection = projectionSystem.NewProjection(player, selection, copyWorldPayload: false);
            if (projection is null)
            {
                reporter.Fail(CaseId, "NewProjection failed.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projection.SetPayload(stone);
            Payload before = Payload.FromClone(projection.Payload);
            Point newOrigin = new(origin.X + 5, origin.Y + 2);
            projection.MoveTo(newOrigin);

            if (projection.TargetArea.X != newOrigin.X || projection.TargetArea.Y != newOrigin.Y)
            {
                reporter.Fail(
                    CaseId,
                    $"Expected target ({newOrigin.X},{newOrigin.Y}), got ({projection.TargetArea.X},{projection.TargetArea.Y}).");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            if (!PayloadAssert.TryMatch(CaseId, reporter, before, projection.Payload, projection.TargetArea))
            {
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projectionSystem.RemoveProjection(projection);
            selectionSystem.ClearSelection(player);
            reporter.Pass(CaseId, "MoveTo relocated the target and preserved relative payload cells.");
            yield break;
        }
    }

    /// <summary>MoveTo the origin the projection already occupies.</summary>
    [TestSubject("src/tests/world/projection/test_projection.cs")]
    internal sealed class TestMoveToSameOrigin
    {
        /// <summary>MoveTo the current origin leaves the target and payload unchanged.</summary>
        [Boundary]
        [CaseTag("projection_B04")]
        [Scenario("MoveTo the current origin leaves the projection in place")]
        public IEnumerator test_same_origin_is_unchanged(Player player, ITestCaseReporter reporter)
        {
            // --- A zero move is the edge of MoveTo.

            if (!TryStone(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail("projection_B04", error ?? "Projection setup failed.");
                yield break;
            }

            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            Point origin = new(projection.TargetArea.X, projection.TargetArea.Y);
            Payload before = Payload.FromClone(projection.Payload);
            projection.MoveTo(origin);
            if (projection.TargetArea.X != origin.X || projection.TargetArea.Y != origin.Y)
            {
                reporter.Fail("projection_B04", "MoveTo the current origin changed the target.");
                projectionSystem.RemoveProjection(projection);
                ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
                yield break;
            }

            if (!PayloadAssert.TryMatch("projection_B04", reporter, before, projection.Payload, projection.TargetArea))
            {
                projectionSystem.RemoveProjection(projection);
                ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
                yield break;
            }

            projectionSystem.RemoveProjection(projection);
            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
            reporter.Pass("projection_B04", "MoveTo the current origin kept the payload.");
            yield break;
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
    }

    /// <summary>Copy refuses when nothing is selected.</summary>
    [TestSubject("src/tests/world/projection/test_projection.cs")]
    internal sealed class TestCopyWithoutSelection
    {
        /// <summary>NewProjection at a cursor with no selection returns no projection.</summary>
        [Negative]
        [CaseTag("projection_N05")]
        [Scenario("Copy with no selection does not create a projection")]
        public IEnumerator test_no_selection_refuses(Player player, ITestCaseReporter reporter)
        {
            // --- Clear first so a leftover selection cannot satisfy the copy.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            selectionSystem.ClearSelection(player);
            Core.Projection? created = ModContent.GetInstance<ProjectionSystem>().NewProjection(
                player,
                TestChamberSystem.Instance.SubjectOrigin(1, 1));
            if (created is not null)
            {
                reporter.Fail("projection_N05", "NewProjection created a projection without a selection.");
                ModContent.GetInstance<ProjectionSystem>().RemoveProjection(created);
                yield break;
            }

            reporter.Pass("projection_N05", "Copy without a selection was refused.");
            yield break;
        }
    }

    /// <summary>Cut and remove leave a stable projection state when repeated.</summary>
    [TestSubject("src/tests/world/projection/test_projection.cs")]
    internal sealed class TestProjectionInvariants
    {
        /// <summary>Two cut toggles return CutSource to its starting value.</summary>
        [Other]
        [CaseTag("projection_O06")]
        [Scenario("Toggling cut twice returns to the start")]
        public IEnumerator test_cut_toggled_twice(Player player, ITestCaseReporter reporter)
        {
            // --- Start from cut off, which is how NewProjection is created.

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
                Cleanup(player, projection);
                yield break;
            }

            Cleanup(player, projection);
            reporter.Pass("projection_O06", "Cut toggled twice returned to the start.");
            yield break;
        }

        /// <summary>Removing a projection twice leaves it absent.</summary>
        [Other]
        [CaseTag("projection_O07")]
        [Scenario("Removing a projection twice leaves it absent")]
        public IEnumerator test_remove_twice_stays_absent(Player player, ITestCaseReporter reporter)
        {
            // --- The second remove must not bring the projection back.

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

            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
            reporter.Pass("projection_O07", "Projection stayed absent after two removes.");
            yield break;
        }

        /// <summary>Removes the projection and clears the selection.</summary>
        private static void Cleanup(Player player, Core.Projection projection)
        {
            // --- Both objects are created together by the stone helper.
            ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection);
            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
        }
    }
}
#endif
