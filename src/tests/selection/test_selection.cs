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
    internal sealed class TestDefineBounds : ITestCase
    {
        public string Id => "selection_P01";
        public string Description => "SetPoints defines width/height; ClearSelection clears bounds";

        public TestCaseType Type => TestCaseType.Positive;

        public IEnumerator Run(Player player, ITestCaseReporter reporter)
        {
            // --- NewSelection, SetPoints to a 4x3 rect, assert size, then ClearSelection.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SelectionOrigin;
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 3, origin.Y + 2));

            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(Id, "Selection was not defined after SetPoints.");
                yield break;
            }

            if (selection.Area.Width != 4 || selection.Area.Height != 3)
            {
                reporter.Fail(Id, $"Expected 4x3, got {selection.Area.Width}x{selection.Area.Height}.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selectionSystem.ClearSelection(player);
            Core.Selection afterClear = selectionSystem.GetSelection();
            if (afterClear is not null && afterClear.IsDefined)
            {
                reporter.Fail(Id, "Selection remained defined after ClearSelection.");
                yield break;
            }

            reporter.Pass(Id, "SetPoints defined 4x3 and ClearSelection cleared it.");
            yield break;
        }
    }

    /// <summary>IncludeTiles and ExcludeTiles update the inclusion mask.</summary>
    internal sealed class TestTileMask : ITestCase
    {
        public string Id => "selection_P02";
        public string Description => "IncludeTiles / ExcludeTiles update the selection mask";

        public TestCaseType Type => TestCaseType.Positive;

        public IEnumerator Run(Player player, ITestCaseReporter reporter)
        {
            // --- Define 3x3, exclude one cell, re-include it, assert Included flags each step.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SelectionOrigin;
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 2, origin.Y + 2));

            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail(Id, "Selection was not defined.");
                yield break;
            }

            var excludeCell = new Point(origin.X + 1, origin.Y + 1);
            selection.ExcludeTiles(new Rectangle(excludeCell.X, excludeCell.Y, 1, 1));
            if (!selection.TryGetTile(excludeCell, out Blueprint.BlueprintCell excluded) || excluded.Included)
            {
                reporter.Fail(Id, "ExcludeTiles did not clear the center cell.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selection.IncludeTiles(new Rectangle(excludeCell.X, excludeCell.Y, 1, 1));
            if (!selection.TryGetTile(excludeCell, out Blueprint.BlueprintCell included) || !included.Included)
            {
                reporter.Fail(Id, "IncludeTiles did not restore the center cell.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selectionSystem.ClearSelection(player);
            reporter.Pass(Id, "ExcludeTiles and IncludeTiles toggled the center cell.");
            yield break;
        }
    }

    /// <summary>TranslateSelection shifts the origin and keeps size.</summary>
    internal sealed class TestTranslate : ITestCase
    {
        public string Id => "selection_P03";
        public string Description => "TranslateSelection shifts origin and keeps size";

        public TestCaseType Type => TestCaseType.Positive;

        public IEnumerator Run(Player player, ITestCaseReporter reporter)
        {
            // --- Define 2x2, translate by (+3,-1), assert new origin and unchanged size.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SelectionOrigin;
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, new Point(origin.X + 1, origin.Y + 1));

            Core.Selection before = selectionSystem.GetSelection();
            if (before is null || !before.IsDefined)
            {
                reporter.Fail(Id, "Selection was not defined.");
                yield break;
            }

            int width = before.Area.Width;
            int height = before.Area.Height;
            var delta = new Point(3, -1);
            selectionSystem.TranslateSelection(player, delta);

            Core.Selection after = selectionSystem.GetSelection();
            if (after is null || !after.IsDefined)
            {
                reporter.Fail(Id, "Selection undefined after TranslateSelection.");
                yield break;
            }

            if (after.Area.X != origin.X + delta.X || after.Area.Y != origin.Y + delta.Y)
            {
                reporter.Fail(
                    Id,
                    $"Expected origin ({origin.X + delta.X},{origin.Y + delta.Y}), got ({after.Area.X},{after.Area.Y}).");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            if (after.Area.Width != width || after.Area.Height != height)
            {
                reporter.Fail(Id, $"Size changed after translate: {after.Area.Width}x{after.Area.Height}.");
                selectionSystem.ClearSelection(player);
                yield break;
            }

            selectionSystem.ClearSelection(player);
            reporter.Pass(Id, "TranslateSelection moved origin and preserved size.");
            yield break;
        }
    }
}
#endif
