#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.SelectionTests
{
    /// <summary>SetPoints defines expected bounds; ClearSelection leaves the selection undefined.</summary>
    [TestSubject]
    internal sealed class TestDefineBounds
    {
        private const string CaseId = "selection_P01";

        [Positive]
        [CaseTag("selection_P01")]
        [Scenario("SetPoints defines width/height; ClearSelection clears bounds")]
        public IEnumerator test_bounds_define_and_clear(Player player, ITestCaseReporter reporter)
        {
            // --- NewSelection, SetPoints to a 4x3 rect, assert size, then ClearSelection.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, CaseId, Body(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(4, 3);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 3, origin.Y + 2));

            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(CaseId, "Selection was not defined after SetPoints.");
                yield break;
            }

            if (selection.Area.Width != 4 || selection.Area.Height != 3)
            {
                reporter.Fail(CaseId, $"Expected 4x3, got {selection.Area.Width}x{selection.Area.Height}.");
                yield break;
            }

            selectionSystem.ClearSelection(player);
            Core.Selection afterClear = selectionSystem.GetSelection();
            if (afterClear is not null && afterClear.IsDefined)
            {
                reporter.Fail(CaseId, "Selection remained defined after ClearSelection.");
                yield break;
            }

            reporter.Pass(CaseId, "SetPoints defined 4x3 and ClearSelection cleared it.");
            yield break;
        }
    }

    /// <summary>IncludeTiles and ExcludeTiles update the inclusion mask.</summary>
    [TestSubject]
    internal sealed class TestTileMask
    {
        private const string CaseId = "selection_P02";

        [Positive]
        [CaseTag("selection_P02")]
        [Scenario("IncludeTiles / ExcludeTiles update the selection mask")]
        public IEnumerator test_mask_updates(Player player, ITestCaseReporter reporter)
        {
            // --- Define 3x3, exclude one cell, re-include it, assert Included flags each step.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, CaseId, Body(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(3, 3);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 2, origin.Y + 2));

            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(CaseId, "Selection was not defined.");
                yield break;
            }

            var excludeCell = new Point(origin.X + 1, origin.Y + 1);
            selection.ExcludeTiles(new Rectangle(excludeCell.X, excludeCell.Y, 1, 1));
            if (!selection.TryGetTile(excludeCell, out Blueprint.BlueprintCell excluded) || excluded.Included)
            {
                reporter.Fail(CaseId, "ExcludeTiles did not clear the center cell.");
                yield break;
            }

            selection.IncludeTiles(new Rectangle(excludeCell.X, excludeCell.Y, 1, 1));
            if (!selection.TryGetTile(excludeCell, out Blueprint.BlueprintCell included) || !included.Included)
            {
                reporter.Fail(CaseId, "IncludeTiles did not restore the center cell.");
                yield break;
            }

            reporter.Pass(CaseId, "ExcludeTiles and IncludeTiles toggled the center cell.");
            yield break;
        }
    }

    /// <summary>TranslateSelection shifts the origin and keeps size.</summary>
    [TestSubject]
    internal sealed class TestTranslate
    {
        private const string CaseId = "selection_P03";

        [Positive]
        [CaseTag("selection_P03")]
        [Scenario("TranslateSelection shifts origin and keeps size")]
        public IEnumerator test_origin_shifts_size_stays(Player player, ITestCaseReporter reporter)
        {
            // --- Define 2x2, translate by (+3,-1), assert new origin and unchanged size.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, CaseId, Body(player, reporter));
        }

        /// <summary>A zero delta leaves origin and size unchanged.</summary>
        [Boundary]
        [CaseTag("selection_B09")]
        [Scenario("TranslateSelection by (0,0) keeps origin and size")]
        public IEnumerator test_zero_delta_keeps_origin(Player player, ITestCaseReporter reporter)
        {
            // --- Zero is the edge of a valid translate.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, "selection_B09", ZeroBody(player, reporter));
        }

        /// <summary>Translate while undefined refuses and leaves no selection.</summary>
        [Negative]
        [CaseTag("selection_N10")]
        [Scenario("TranslateSelection while undefined refuses")]
        public IEnumerator test_undefined_refuses(Player player, ITestCaseReporter reporter)
        {
            // --- Clear first so a leftover selection cannot satisfy the translate.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, "selection_N10", UndefinedBody(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(2, 2);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 1, origin.Y + 1));

            Core.Selection before = selectionSystem.GetSelection();
            if (before is null || !before.IsDefined)
            {
                reporter.Fail(CaseId, "Selection was not defined.");
                yield break;
            }

            int width = before.Area.Width;
            int height = before.Area.Height;
            var delta = new Point(3, -1);
            selectionSystem.TranslateSelection(player, delta);

            Core.Selection after = selectionSystem.GetSelection();
            if (after is null || !after.IsDefined)
            {
                reporter.Fail(CaseId, "Selection undefined after TranslateSelection.");
                yield break;
            }

            if (after.Area.X != origin.X + delta.X || after.Area.Y != origin.Y + delta.Y)
            {
                reporter.Fail(
                    CaseId,
                    $"Expected origin ({origin.X + delta.X},{origin.Y + delta.Y}), got ({after.Area.X},{after.Area.Y}).");
                yield break;
            }

            if (after.Area.Width != width || after.Area.Height != height)
            {
                reporter.Fail(CaseId, $"Size changed after translate: {after.Area.Width}x{after.Area.Height}.");
                yield break;
            }

            reporter.Pass(CaseId, "TranslateSelection moved origin and preserved size.");
            yield break;
        }

        private static IEnumerator ZeroBody(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(2, 2);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 1, origin.Y + 1));
            Core.Selection before = selectionSystem.GetSelection();
            if (before is not { IsDefined: true })
            {
                reporter.Fail("selection_B09", "Selection was not defined.");
                yield break;
            }

            selectionSystem.TranslateSelection(player, Point.Zero);
            Core.Selection after = selectionSystem.GetSelection();
            if (after is not { IsDefined: true }
                || after.Area.X != origin.X
                || after.Area.Y != origin.Y
                || after.Area.Width != before.Area.Width
                || after.Area.Height != before.Area.Height)
            {
                reporter.Fail("selection_B09", "Zero TranslateSelection changed the selection.");
                yield break;
            }

            reporter.Pass("selection_B09", "Zero TranslateSelection kept origin and size.");
            yield break;
        }

        private static IEnumerator UndefinedBody(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            selectionSystem.ClearSelection(player);
            selectionSystem.TranslateSelection(player, new Point(1, 0));
            Core.Selection after = selectionSystem.GetSelection();
            if (after is { IsDefined: true })
            {
                reporter.Fail("selection_N10", "TranslateSelection defined a selection from nothing.");
                yield break;
            }

            reporter.Pass("selection_N10", "TranslateSelection while undefined was refused.");
            yield break;
        }
    }

    /// <summary>1×1 bounds are a defined selection.</summary>
    [TestSubject]
    internal sealed class TestOneCellBounds
    {
        /// <summary>SetPoints on one tile defines a 1×1 selection.</summary>
        [Boundary]
        [CaseTag("selection_B04")]
        [Scenario("A single tile SetPoints defines a 1x1 selection")]
        public IEnumerator test_one_by_one_bounds(Player player, ITestCaseReporter reporter)
        {
            // --- The two corners are the same tile.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, "selection_B04", Body(player, reporter));
        }

        /// <summary>IncludeTiles on one cell of a cleared mask marks that cell included.</summary>
        [Boundary]
        [CaseTag("selection_B05")]
        [Scenario("IncludeTiles on a single cell marks that cell")]
        public IEnumerator test_single_included_tile(Player player, ITestCaseReporter reporter)
        {
            // --- Exclude the only cell, then include it again.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, "selection_B05", IncludeBody(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is not { IsDefined: true } || selection.Area.Width != 1 || selection.Area.Height != 1)
            {
                reporter.Fail("selection_B04", "Same-point SetPoints did not define 1x1.");
                yield break;
            }

            reporter.Pass("selection_B04", "Same-point SetPoints defined 1x1.");
            yield break;
        }

        private static IEnumerator IncludeBody(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
            {
                reporter.Fail("selection_B05", "Selection was not defined.");
                yield break;
            }

            selection.ExcludeTiles(new Rectangle(origin.X, origin.Y, 1, 1));
            selection.IncludeTiles(new Rectangle(origin.X, origin.Y, 1, 1));
            if (!selection.TryGetTile(origin, out Blueprint.BlueprintCell cell) || !cell.Included)
            {
                reporter.Fail("selection_B05", "Single-cell IncludeTiles did not mark the tile.");
                yield break;
            }

            reporter.Pass("selection_B05", "IncludeTiles marked the single cell.");
            yield break;
        }
    }

    /// <summary>Empty bounds do not leave a defined selection.</summary>
    [TestSubject]
    internal sealed class TestRejectsEmptyBounds
    {
        /// <summary>SetBounds of an empty rectangle clears any selection.</summary>
        [Negative]
        [CaseTag("selection_N06")]
        [Scenario("SetBounds of an empty rectangle does not leave a selection")]
        public IEnumerator test_empty_bounds_clear(Player player, ITestCaseReporter reporter)
        {
            // --- Start from a real selection so the empty bounds have something to reject.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, "selection_N06", Body(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(2, 2);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 1, origin.Y + 1));
            selectionSystem.SetBounds(player, Rectangle.Empty);
            Core.Selection after = selectionSystem.GetSelection();
            if (after is { IsDefined: true })
            {
                reporter.Fail("selection_N06", "Empty SetBounds left a defined selection.");
                yield break;
            }

            reporter.Pass("selection_N06", "Empty SetBounds cleared the selection.");
            yield break;
        }
    }

    /// <summary>Mask and clear operations that should leave prior state unchanged.</summary>
    [TestSubject]
    internal sealed class TestSelectionInvariants
    {
        /// <summary>Include then exclude of the same cell restores the excluded mask.</summary>
        [Other]
        [CaseTag("selection_O07")]
        [Scenario("Include then exclude of the same cell restores the mask")]
        public IEnumerator test_include_exclude_round_trip(Player player, ITestCaseReporter reporter)
        {
            // --- Exclude first so the following include/exclude pair has a known start.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, "selection_O07", Body(player, reporter));
        }

        /// <summary>ClearSelection on an already clear selection stays clear.</summary>
        [Other]
        [CaseTag("selection_O08")]
        [Scenario("ClearSelection twice leaves the selection undefined")]
        public IEnumerator test_clear_twice_stays_clear(Player player, ITestCaseReporter reporter)
        {
            // --- The second clear is the idempotent step.

            return SelectionCaseWorkflow.WithClearedSelection(player, reporter, "selection_O08", ClearBody(player, reporter));
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(3, 3);
            var cell = new Point(origin.X + 1, origin.Y + 1);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 2, origin.Y + 2));
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
            {
                reporter.Fail("selection_O07", "Selection was not defined.");
                yield break;
            }

            var rect = new Rectangle(cell.X, cell.Y, 1, 1);
            selection.ExcludeTiles(rect);
            selection.IncludeTiles(rect);
            selection.ExcludeTiles(rect);
            if (!selection.TryGetTile(cell, out Blueprint.BlueprintCell after) || after.Included)
            {
                reporter.Fail("selection_O07", "Include then exclude did not restore the excluded cell.");
                yield break;
            }

            reporter.Pass("selection_O07", "Include then exclude restored the excluded cell.");
            yield break;
        }

        private static IEnumerator ClearBody(Player player, ITestCaseReporter reporter)
        {
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            selectionSystem.ClearSelection(player);
            selectionSystem.ClearSelection(player);
            Core.Selection after = selectionSystem.GetSelection();
            if (after is { IsDefined: true })
            {
                reporter.Fail("selection_O08", "Second ClearSelection left a defined selection.");
                yield break;
            }

            reporter.Pass("selection_O08", "ClearSelection twice stayed undefined.");
            yield break;
        }
    }

    /// <summary>Clears selection around a body so Fail paths cannot leak a defined selection.</summary>
    file static class SelectionCaseWorkflow
    {
        public static IEnumerator WithClearedSelection(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            IEnumerator body)
        {
            // --- Forward and teardown both clear. The body may clear earlier for its own asserts.

            return Workflow.Run(
                reporter,
                caseTag,
                body,
                forward: () => ModContent.GetInstance<SelectionSystem>().ClearSelection(player),
                teardown: () => ModContent.GetInstance<SelectionSystem>().ClearSelection(player));
        }
    }
}
#endif
