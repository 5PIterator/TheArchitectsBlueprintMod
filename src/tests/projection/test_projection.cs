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
    internal sealed class TestCreateFromSelection : ITestCase
    {
        public string Id => "projection_P01";
        public string Description => "NewProjection copies a selection into a matching payload size";

        public TestCaseType Type => TestCaseType.Positive;

        public IEnumerator Run(Player player, ITestCaseReporter reporter)
        {
            // --- Build a 2x2 selection, NewProjection with copy, assert payload size, then remove.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            Point origin = TestChamberSystem.Instance.ProjectionOrigin;

            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 1, origin.Y + 1));
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(Id, "Selection was not defined.");
                yield break;
            }

            Core.Projection? projection = projectionSystem.NewProjection(player, selection, copyWorldPayload: true);
            if (projection is null || !projection.IsDefined)
            {
                reporter.Fail(Id, "NewProjection failed.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            if (!projection.HasPayload || projection.Payload.Width != 2 || projection.Payload.Height != 2)
            {
                reporter.Fail(
                    Id,
                    $"Expected payload 2x2, got {(projection.HasPayload ? $"{projection.Payload.Width}x{projection.Payload.Height}" : "none")}.");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projectionSystem.RemoveProjection(projection);
            selectionSystem.ClearSelection(player);
            reporter.Pass(Id, "NewProjection copied a 2x2 payload.");
            yield break;
        }
    }

    /// <summary>SetCut toggles CutSource; clearing the payload forces it off.</summary>
    internal sealed class TestCutSource : ITestCase
    {
        public string Id => "projection_P02";
        public string Description => "SetCut toggles CutSource; empty payload forces it off";

        public TestCaseType Type => TestCaseType.Positive;

        public IEnumerator Run(Player player, ITestCaseReporter reporter)
        {
            // --- Create a projection with payload, toggle cut on/off, clear payload, assert cut off.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            Point origin = TestChamberSystem.Instance.ProjectionOrigin;

            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(Id, "Selection was not defined.");
                yield break;
            }

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload stone, out _, out string? cellError))
            {
                reporter.Fail(Id, cellError ?? "Stone cell build failed.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            Core.Projection? projection = projectionSystem.NewProjection(player, selection, copyWorldPayload: false);
            if (projection is null)
            {
                reporter.Fail(Id, "NewProjection failed.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projection.SetPayload(stone);
            projection.SetCut(true);
            if (!projection.CutSource)
            {
                reporter.Fail(Id, "SetCut(true) did not enable CutSource.");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projection.SetCut(false);
            if (projection.CutSource)
            {
                reporter.Fail(Id, "SetCut(false) did not disable CutSource.");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projection.SetCut(true);
            projection.SetPayload(Payload.Empty);
            if (projection.CutSource)
            {
                reporter.Fail(Id, "Empty payload left CutSource enabled.");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projectionSystem.RemoveProjection(projection);
            selectionSystem.ClearSelection(player);
            reporter.Pass(Id, "SetCut toggled and empty payload forced CutSource off.");
            yield break;
        }
    }

    /// <summary>MoveTo changes the target origin and leaves relative payload cells unchanged.</summary>
    internal sealed class TestMoveOrigin : ITestCase
    {
        public string Id => "projection_P03";
        public string Description => "MoveTo changes target origin; relative payload cells stay";

        public TestCaseType Type => TestCaseType.Positive;

        public IEnumerator Run(Player player, ITestCaseReporter reporter)
        {
            // --- Set a stone payload, MoveTo a new origin, assert target moved and relative cell remains.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            Point origin = TestChamberSystem.Instance.ProjectionOrigin;

            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(Id, "Selection was not defined.");
                yield break;
            }

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload stone, out _, out string? cellError))
            {
                reporter.Fail(Id, cellError ?? "Stone cell build failed.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            Core.Projection? projection = projectionSystem.NewProjection(player, selection, copyWorldPayload: false);
            if (projection is null)
            {
                reporter.Fail(Id, "NewProjection failed.");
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
                    Id,
                    $"Expected target ({newOrigin.X},{newOrigin.Y}), got ({projection.TargetArea.X},{projection.TargetArea.Y}).");
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            if (!PayloadAssert.TryMatch(Id, reporter, before, projection.Payload, projection.TargetArea))
            {
                projectionSystem.RemoveProjection(projection);
                selectionSystem.ClearSelection(player);
                yield break;
            }

            projectionSystem.RemoveProjection(projection);
            selectionSystem.ClearSelection(player);
            reporter.Pass(Id, "MoveTo relocated the target and preserved relative payload cells.");
            yield break;
        }
    }
}
#endif
