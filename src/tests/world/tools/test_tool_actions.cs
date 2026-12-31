#if DEBUG
#nullable enable

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.ToolTests
{
    /// <summary>PIN gestures through <see cref="ToolActionManager"/>.</summary>
    [TestSubject]
    internal sealed class TestPinGesture
    {
        /// <summary>A press, drag, and release defines the dragged rectangle.</summary>
        [Positive]
        [CaseTag("tool_P01")]
        [Scenario("PIN drag defines the selection rectangle")]
        public IEnumerator test_pin_drag_defines_selection(Player player, ITestCaseReporter reporter)
        {
            // --- Three frames: click, hold, release.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(4, 3);
            Point end = new(origin.X + 3, origin.Y + 2);
            return Run(player, reporter, "tool_P01", () =>
            {
                Gesture(player, ToolActionManager.ToolAction.PIN, origin, end);
                Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
                if (selection is not { IsDefined: true } || selection.Area.Width != 4 || selection.Area.Height != 3)
                    return "PIN drag did not define 4x3.";
                return null;
            }, "PIN drag defined 4x3.");
        }

        /// <summary>A press and release on one tile defines 1×1.</summary>
        [Boundary]
        [CaseTag("tool_B02")]
        [Scenario("A 1x1 PIN drag defines one tile")]
        public IEnumerator test_pin_one_tile(Player player, ITestCaseReporter reporter)
        {
            // --- Click and release share the same tile.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return Run(player, reporter, "tool_B02", () =>
            {
                Gesture(player, ToolActionManager.ToolAction.PIN, origin, origin);
                Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
                if (selection is not { IsDefined: true } || selection.Area.Width != 1 || selection.Area.Height != 1)
                    return "1x1 PIN did not define one tile.";
                return null;
            }, "1x1 PIN defined one tile.");
        }

        /// <summary>Right-click during PIN cancels and clears the selection.</summary>
        [Negative]
        [CaseTag("tool_N03")]
        [Scenario("Right-click cancels PIN")]
        public IEnumerator test_pin_right_click_cancels(Player player, ITestCaseReporter reporter)
        {
            // --- The click starts a gesture. Right-click must drop it.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return Run(player, reporter, "tool_N03", () =>
            {
                Tool().Handle(ToolActionManager.ToolAction.PIN, ToolActionManager.ToolActionKey.LeftClick, player, origin);
                Tool().Handle(ToolActionManager.ToolAction.PIN, ToolActionManager.ToolActionKey.RightClick, player, origin);
                Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
                return selection is { IsDefined: true } ? "Right-click left a defined selection." : null;
            }, "Right-click cancelled PIN.");
        }

        /// <summary>PIN followed by RESET leaves no selection.</summary>
        [Other]
        [CaseTag("tool_O04")]
        [Scenario("PIN then RESET returns to no selection")]
        public IEnumerator test_pin_then_reset(Player player, ITestCaseReporter reporter)
        {
            // --- RESET is aimed at the tile the PIN just defined.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return Run(player, reporter, "tool_O04", () =>
            {
                Gesture(player, ToolActionManager.ToolAction.PIN, origin, origin);
                Tool().Handle(ToolActionManager.ToolAction.RESET, ToolActionManager.ToolActionKey.LeftClick, player, origin);
                Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
                return selection is { IsDefined: true } ? "RESET left the PIN selection defined." : null;
            }, "PIN then RESET cleared the selection.");
        }

        /// <summary>Clears selection and projections around one gesture check.</summary>
        internal static IEnumerator Run(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            System.Func<string?> act,
            string passMessage)
        {
            // --- Teardown drops anything the gesture created.

            return Workflow.Run(
                reporter,
                caseTag,
                Act(reporter, caseTag, act, passMessage),
                precondition: () => TestChamberSystem.Instance.HasOrigin ? null : "Test chamber origin is not set.",
                forward: () => Clear(player),
                teardown: () => Clear(player),
                restorationPostcondition: () =>
                    ModContent.GetInstance<SelectionSystem>().GetSelection() is { IsDefined: true }
                        ? "Selection remained after the tool gesture."
                        : null);
        }

        /// <summary>Runs the gesture check and passes when it returns no problem.</summary>
        private static IEnumerator Act(
            ITestCaseReporter reporter,
            string caseTag,
            System.Func<string?> act,
            string passMessage)
        {
            // --- The check is synchronous. The enumerator exists so the workflow can host it.

            string? problem = act();
            if (problem is not null)
            {
                reporter.Fail(caseTag, problem);
                yield break;
            }

            reporter.Pass(caseTag, passMessage);
            yield break;
        }

        /// <summary>Sends click, hold, and release for one drag.</summary>
        internal static void Gesture(Player player, ToolActionManager.ToolAction action, Point start, Point end)
        {
            // --- Hold updates the cursor. Release commits.

            ToolActionManager tools = Tool();
            tools.Handle(action, ToolActionManager.ToolActionKey.LeftClick, player, start);
            tools.Handle(action, ToolActionManager.ToolActionKey.LeftHold, player, end);
            tools.Handle(action, ToolActionManager.ToolActionKey.LeftRelease, player, end);
        }

        /// <summary>Returns the tool router.</summary>
        internal static ToolActionManager Tool() => ModContent.GetInstance<ToolActionManager>();

        /// <summary>Clears the selection and every projection.</summary>
        internal static void Clear(Player player)
        {
            // --- Gestures can create either object.

            ProjectionSystem projectionSystem = ModContent.GetInstance<ProjectionSystem>();
            List<Core.Projection> projections = ModContent.GetInstance<BlueprintSystem>().GetProjections().ToList();
            for (int i = 0; i < projections.Count; i++)
            {
                Core.Projection projection = projections[i];
                if (projection.IsLocked)
                    projection.Unlock();
                projectionSystem.RemoveProjection(projection);
            }

            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
        }
    }

    /// <summary>INCLUDE and EXCLUDE gestures.</summary>
    [TestSubject]
    internal sealed class TestIncludeExcludeGesture
    {
        /// <summary>An exclude drag over the center cell clears that cell.</summary>
        [Positive]
        [CaseTag("tool_P05")]
        [Scenario("EXCLUDE drag clears the covered cell")]
        public IEnumerator test_exclude_clears_cell(Player player, ITestCaseReporter reporter)
        {
            // --- The selection exists before the gesture. The drag covers its center.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(3, 3);
            Point end = new(origin.X + 2, origin.Y + 2);
            Point center = new(origin.X + 1, origin.Y + 1);
            return TestPinGesture.Run(player, reporter, "tool_P05", () =>
            {
                ModContent.GetInstance<SelectionSystem>().NewSelection(player);
                ModContent.GetInstance<SelectionSystem>().SetPoints(player, origin, end);
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.EXCLUDE, center, center);
                Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
                if (selection is null || !selection.TryGetTile(center, out Blueprint.BlueprintCell cell) || cell.Included)
                    return "EXCLUDE did not clear the center cell.";
                return null;
            }, "EXCLUDE cleared the center cell.");
        }

        /// <summary>Include on a single excluded cell restores it.</summary>
        [Boundary]
        [CaseTag("tool_B06")]
        [Scenario("INCLUDE on one excluded cell restores it")]
        public IEnumerator test_include_one_cell(Player player, ITestCaseReporter reporter)
        {
            // --- The cell is excluded first so include has one tile of work.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return TestPinGesture.Run(player, reporter, "tool_B06", () =>
            {
                SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
                selectionSystem.NewSelection(player);
                selectionSystem.SetPoints(player, origin, origin);
                Core.Selection selection = selectionSystem.GetSelection();
                selection?.ExcludeTiles(new Rectangle(origin.X, origin.Y, 1, 1));
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.INCLUDE, origin, origin);
                if (selection is null || !selection.TryGetTile(origin, out Blueprint.BlueprintCell cell) || !cell.Included)
                    return "INCLUDE did not restore the single cell.";
                return null;
            }, "INCLUDE restored the single cell.");
        }

        /// <summary>Right-click cancels an exclude before it changes the mask.</summary>
        [Negative]
        [CaseTag("tool_N07")]
        [Scenario("Right-click cancels EXCLUDE before the mask changes")]
        public IEnumerator test_exclude_cancel_keeps_mask(Player player, ITestCaseReporter reporter)
        {
            // --- Release is never sent, so the rectangle must not commit.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(3, 3);
            return TestPinGesture.Run(player, reporter, "tool_N07", () =>
            {
                SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
                selectionSystem.NewSelection(player);
                selectionSystem.SetPoints(player, origin, new Point(origin.X + 2, origin.Y + 2));
                ToolActionManager tools = TestPinGesture.Tool();
                tools.Handle(ToolActionManager.ToolAction.EXCLUDE, ToolActionManager.ToolActionKey.LeftClick, player, origin);
                tools.Handle(ToolActionManager.ToolAction.EXCLUDE, ToolActionManager.ToolActionKey.RightClick, player, origin);
                Core.Selection selection = selectionSystem.GetSelection();
                if (selection is null || !selection.TryGetTile(origin, out Blueprint.BlueprintCell cell) || !cell.Included)
                    return "Cancelled EXCLUDE changed the mask.";
                return null;
            }, "Cancelled EXCLUDE left the mask unchanged.");
        }

        /// <summary>Exclude then include of one cell returns it to included.</summary>
        [Other]
        [CaseTag("tool_O08")]
        [Scenario("EXCLUDE then INCLUDE restores the cell")]
        public IEnumerator test_exclude_then_include(Player player, ITestCaseReporter reporter)
        {
            // --- The pair is one round trip through the tool router.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return TestPinGesture.Run(player, reporter, "tool_O08", () =>
            {
                ModContent.GetInstance<SelectionSystem>().NewSelection(player);
                ModContent.GetInstance<SelectionSystem>().SetPoints(player, origin, origin);
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.EXCLUDE, origin, origin);
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.INCLUDE, origin, origin);
                Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
                if (selection is null || !selection.TryGetTile(origin, out Blueprint.BlueprintCell cell) || !cell.Included)
                    return "EXCLUDE then INCLUDE did not restore the cell.";
                return null;
            }, "EXCLUDE then INCLUDE restored the cell.");
        }
    }

    /// <summary>COPY and PASTE gestures that must not start a second projection or a paste with nothing under the cursor.</summary>
    [TestSubject]
    internal sealed class TestCopyAndPasteGesture
    {
        /// <summary>COPY on a 1×1 selection creates one projection.</summary>
        [Positive]
        [CaseTag("tool_P09")]
        [Scenario("COPY on a selection creates a projection")]
        public IEnumerator test_copy_creates_projection(Player player, ITestCaseReporter reporter)
        {
            // --- The release commits the copy at the selection origin.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(2, 2);
            return TestPinGesture.Run(player, reporter, "tool_P09", () =>
            {
                ModContent.GetInstance<SelectionSystem>().NewSelection(player);
                ModContent.GetInstance<SelectionSystem>().SetPoints(player, origin, new Point(origin.X + 1, origin.Y + 1));
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.COPY, origin, origin);
                int count = 0;
                foreach (Core.Projection _ in ModContent.GetInstance<BlueprintSystem>().GetProjections())
                    count++;
                return count == 1 ? null : $"Expected 1 projection, got {count}.";
            }, "COPY created one projection.");
        }

        /// <summary>COPY of a one-tile selection creates a 1×1 projection.</summary>
        [Boundary]
        [CaseTag("tool_B10")]
        [Scenario("COPY of a 1x1 selection creates a 1x1 projection")]
        public IEnumerator test_copy_one_tile(Player player, ITestCaseReporter reporter)
        {
            // --- The selection and the copy cursor are the same tile.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return TestPinGesture.Run(player, reporter, "tool_B10", () =>
            {
                ModContent.GetInstance<SelectionSystem>().NewSelection(player);
                ModContent.GetInstance<SelectionSystem>().SetPoints(player, origin, origin);
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.COPY, origin, origin);
                foreach (Core.Projection projection in ModContent.GetInstance<BlueprintSystem>().GetProjections())
                {
                    if (projection.IsDefined && projection.Area.Width == 1 && projection.Area.Height == 1)
                        return null;
                }

                return "1x1 COPY did not create a 1x1 projection.";
            }, "1x1 COPY created a 1x1 projection.");
        }

        /// <summary>PASTE with nothing under the cursor does not create a projection.</summary>
        [Negative]
        [CaseTag("tool_N11")]
        [Scenario("PASTE with nothing under the cursor does nothing")]
        public IEnumerator test_paste_without_projection(Player player, ITestCaseReporter reporter)
        {
            // --- No projection is registered, so the click has no target.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return TestPinGesture.Run(player, reporter, "tool_N11", () =>
            {
                TestPinGesture.Tool().Handle(
                    ToolActionManager.ToolAction.PASTE,
                    ToolActionManager.ToolActionKey.LeftClick,
                    player,
                    origin);
                foreach (Core.Projection _ in ModContent.GetInstance<BlueprintSystem>().GetProjections())
                    return "PASTE created a projection from an empty cursor.";
                return null;
            }, "PASTE on an empty cursor did nothing.");
        }

        /// <summary>COPY twice on the same selection still leaves a single projection.</summary>
        [Other]
        [CaseTag("tool_O12")]
        [Scenario("COPY twice leaves one projection")]
        public IEnumerator test_copy_twice_one_projection(Player player, ITestCaseReporter reporter)
        {
            // --- The second gesture must not accumulate projections.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return TestPinGesture.Run(player, reporter, "tool_O12", () =>
            {
                ModContent.GetInstance<SelectionSystem>().NewSelection(player);
                ModContent.GetInstance<SelectionSystem>().SetPoints(player, origin, origin);
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.COPY, origin, origin);
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.COPY, origin, origin);
                int count = 0;
                foreach (Core.Projection _ in ModContent.GetInstance<BlueprintSystem>().GetProjections())
                    count++;
                return count == 1 ? null : $"Expected 1 projection after two copies, got {count}.";
            }, "COPY twice left one projection.");
        }
    }

    /// <summary>SET writes a selection corner and right-click cancels an unfinished drag.</summary>
    [TestSubject]
    internal sealed class TestSetGesture
    {
        /// <summary>Dragging the bottom-right corner grows the selection.</summary>
        [Positive]
        [CaseTag("tool_P13")]
        [Scenario("SET writes the selection corner")]
        public IEnumerator test_set_writes_corner(Player player, ITestCaseReporter reporter)
        {
            // --- PIN a 2x2, then drag its bottom-right corner one tile out.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(4, 3);
            Point end = new(origin.X + 1, origin.Y + 1);
            Point grown = new(end.X + 1, end.Y + 1);
            return TestPinGesture.Run(player, reporter, "tool_P13", () =>
            {
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.PIN, origin, end);
                Aim(end);
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.SET, end, grown);
                Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
                if (selection is not { IsDefined: true })
                    return "SET left the selection undefined.";
                if (selection.Area.Right != grown.X + 1 || selection.Area.Bottom != grown.Y + 1)
                    return $"SET corner stayed {selection.Area}; expected bottom-right ({grown.X},{grown.Y}).";
                return null;
            }, "SET wrote the selection corner.");
        }

        /// <summary>Right-click during SET restores the selection that existed before the drag.</summary>
        [Negative]
        [CaseTag("tool_N14")]
        [Scenario("Right-click cancels an unfinished SET")]
        public IEnumerator test_set_right_click_cancels(Player player, ITestCaseReporter reporter)
        {
            // --- Start a corner drag, then right-click before release.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(4, 3);
            Point end = new(origin.X + 1, origin.Y + 1);
            return TestPinGesture.Run(player, reporter, "tool_N14", () =>
            {
                TestPinGesture.Gesture(player, ToolActionManager.ToolAction.PIN, origin, end);
                Rectangle before = ModContent.GetInstance<SelectionSystem>().GetSelection().Area;
                Aim(end);
                ToolActionManager tools = TestPinGesture.Tool();
                tools.Handle(ToolActionManager.ToolAction.SET, ToolActionManager.ToolActionKey.LeftClick, player, end);
                tools.Handle(ToolActionManager.ToolAction.SET, ToolActionManager.ToolActionKey.LeftHold, player, new Point(end.X + 1, end.Y + 1));
                tools.Handle(ToolActionManager.ToolAction.SET, ToolActionManager.ToolActionKey.RightClick, player, end);
                Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
                if (selection is not { IsDefined: true } || selection.Area != before)
                    return "Right-click did not keep the SET selection.";
                return null;
            }, "Right-click cancelled the unfinished SET.");
        }

        /// <summary>Aims the UI mouse at the bottom-right corner grip of a tile.</summary>
        private static void Aim(Point tile)
        {
            // --- The grip sits on the tile's outer pixel corner.
            Main.mouseX = tile.X * 16 + 15 - (int)Main.screenPosition.X;
            Main.mouseY = tile.Y * 16 + 15 - (int)Main.screenPosition.Y;
        }
    }
}
#endif
