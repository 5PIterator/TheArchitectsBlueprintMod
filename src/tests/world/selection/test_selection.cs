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
    [TestSubject("src/tests/world/selection/test_selection.cs")]
    internal sealed class TestDefineBounds
    {
        private const string CaseId = "selection_P01";

        [Positive]
        [CaseTag("selection_P01")]
        [Scenario("SetPoints defines width/height; ClearSelection clears bounds")]
        public IEnumerator test_bounds_define_and_clear(Player player, ITestCaseReporter reporter)
        {
            // --- NewSelection, SetPoints to a 4x3 rect, assert size, then ClearSelection.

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
                selectionSystem.ClearSelection(player);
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
    [TestSubject("src/tests/world/selection/test_selection.cs")]
    internal sealed class TestTileMask
    {
        private const string CaseId = "selection_P02";

        [Positive]
        [CaseTag("selection_P02")]
        [Scenario("IncludeTiles / ExcludeTiles update the selection mask")]
        public IEnumerator test_mask_updates(Player player, ITestCaseReporter reporter)
        {
            // --- Define 3x3, exclude one cell, re-include it, assert Included flags each step.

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
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selection.IncludeTiles(new Rectangle(excludeCell.X, excludeCell.Y, 1, 1));
            if (!selection.TryGetTile(excludeCell, out Blueprint.BlueprintCell included) || !included.Included)
            {
                reporter.Fail(CaseId, "IncludeTiles did not restore the center cell.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selectionSystem.ClearSelection(player);
            reporter.Pass(CaseId, "ExcludeTiles and IncludeTiles toggled the center cell.");
            yield break;
        }
    }

    /// <summary>TranslateSelection shifts the origin and keeps size.</summary>
    [TestSubject("src/tests/world/selection/test_selection.cs")]
    internal sealed class TestTranslate
    {
        private const string CaseId = "selection_P03";

        [Positive]
        [CaseTag("selection_P03")]
        [Scenario("TranslateSelection shifts origin and keeps size")]
        public IEnumerator test_origin_shifts_size_stays(Player player, ITestCaseReporter reporter)
        {
            // --- Define 2x2, translate by (+3,-1), assert new origin and unchanged size.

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
                selectionSystem.ClearSelection(player);
                yield break;
            }

            if (after.Area.Width != width || after.Area.Height != height)
            {
                reporter.Fail(CaseId, $"Size changed after translate: {after.Area.Width}x{after.Area.Height}.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selectionSystem.ClearSelection(player);
            reporter.Pass(CaseId, "TranslateSelection moved origin and preserved size.");
            yield break;
        }
    }

    /// <summary>1×1 bounds are a defined selection.</summary>
    [TestSubject("src/tests/world/selection/test_selection.cs")]
    internal sealed class TestOneCellBounds
    {
        /// <summary>SetPoints on one tile defines a 1×1 selection.</summary>
        [Boundary]
        [CaseTag("selection_B04")]
        [Scenario("A single tile SetPoints defines a 1x1 selection")]
        public IEnumerator test_one_by_one_bounds(Player player, ITestCaseReporter reporter)
        {
            // --- The two corners are the same tile.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is not { IsDefined: true } || selection.Area.Width != 1 || selection.Area.Height != 1)
            {
                reporter.Fail("selection_B04", "Same-point SetPoints did not define 1x1.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selectionSystem.ClearSelection(player);
            reporter.Pass("selection_B04", "Same-point SetPoints defined 1x1.");
            yield break;
        }

        /// <summary>IncludeTiles on one cell of a cleared mask marks that cell included.</summary>
        [Boundary]
        [CaseTag("selection_B05")]
        [Scenario("IncludeTiles on a single cell marks that cell")]
        public IEnumerator test_single_included_tile(Player player, ITestCaseReporter reporter)
        {
            // --- Exclude the only cell, then include it again.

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
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selectionSystem.ClearSelection(player);
            reporter.Pass("selection_B05", "IncludeTiles marked the single cell.");
            yield break;
        }
    }

    /// <summary>Empty bounds do not leave a defined selection.</summary>
    [TestSubject("src/tests/world/selection/test_selection.cs")]
    internal sealed class TestRejectsEmptyBounds
    {
        /// <summary>SetBounds of an empty rectangle clears any selection.</summary>
        [Negative]
        [CaseTag("selection_N06")]
        [Scenario("SetBounds of an empty rectangle does not leave a selection")]
        public IEnumerator test_empty_bounds_clear(Player player, ITestCaseReporter reporter)
        {
            // --- Start from a real selection so the empty bounds have something to reject.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(2, 2);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 1, origin.Y + 1));
            selectionSystem.SetBounds(player, Rectangle.Empty);
            Core.Selection after = selectionSystem.GetSelection();
            if (after is { IsDefined: true })
            {
                reporter.Fail("selection_N06", "Empty SetBounds left a defined selection.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            reporter.Pass("selection_N06", "Empty SetBounds cleared the selection.");
            yield break;
        }
    }

    /// <summary>Mask and clear operations that should leave prior state unchanged.</summary>
    [TestSubject("src/tests/world/selection/test_selection.cs")]
    internal sealed class TestSelectionInvariants
    {
        /// <summary>Include then exclude of the same cell restores the excluded mask.</summary>
        [Other]
        [CaseTag("selection_O07")]
        [Scenario("Include then exclude of the same cell restores the mask")]
        public IEnumerator test_include_exclude_round_trip(Player player, ITestCaseReporter reporter)
        {
            // --- Exclude first so the following include/exclude pair has a known start.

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
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selectionSystem.ClearSelection(player);
            reporter.Pass("selection_O07", "Include then exclude restored the excluded cell.");
            yield break;
        }

        /// <summary>ClearSelection on an already clear selection stays clear.</summary>
        [Other]
        [CaseTag("selection_O08")]
        [Scenario("ClearSelection twice leaves the selection undefined")]
        public IEnumerator test_clear_twice_stays_clear(Player player, ITestCaseReporter reporter)
        {
            // --- The second clear is the idempotent step.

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
}
#endif
