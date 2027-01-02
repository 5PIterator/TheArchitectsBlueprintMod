#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.Capture;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.Architect;
using TheArchitectsBlueprintMod.Debug;
using static TheArchitectsBlueprintMod.Core.ToolActionManager;

namespace TheArchitectsBlueprintMod.Core.TestCases.ArchitectTests
{
    /// <summary>Opening and closing an Architect Mode session.</summary>
    [TestSubject]
    internal sealed class TestArchitectSession
    {
        /// <summary>Unlock plus Toggle(true) opens the session and closes Capture.</summary>
        [Positive]
        [CaseTag("architect_P11")]
        [Scenario("Unlock and Toggle open Architect Mode")]
        public IEnumerator test_session_opens(Player player, ITestCaseReporter reporter)
        {
            // --- Leave JustActivated set so the open edge is visible.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_P11",
                Body(player, reporter),
                ArchitectSessionFixture.OpenMode.JustActivated);
        }

        private static IEnumerator Body(Player player, ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            if (!architect.Active || !architect.JustActivated)
            {
                reporter.Fail("architect_P11", "Toggle(true) did not open with JustActivated.");
                yield break;
            }

            if (CaptureManager.Instance.Active)
            {
                reporter.Fail("architect_P11", "Opening Architect Mode left Capture Mode active.");
                yield break;
            }

            reporter.Pass("architect_P11", "Architect Mode opened with JustActivated and Capture closed.");
            yield break;
        }

        /// <summary>A second Toggle(true) leaves the session open.</summary>
        [Boundary]
        [CaseTag("architect_B12")]
        [Scenario("Toggle(true) while already open stays open")]
        public IEnumerator test_session_open_is_idempotent(Player player, ITestCaseReporter reporter)
        {
            // --- Ready open, then Toggle(true) again without closing.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_B12",
                BodyIdempotent(reporter),
                ArchitectSessionFixture.OpenMode.Ready);
        }

        private static IEnumerator BodyIdempotent(ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            architect.Toggle(true);
            if (!architect.Active)
            {
                reporter.Fail("architect_B12", "Second Toggle(true) closed Architect Mode.");
                yield break;
            }

            reporter.Pass("architect_B12", "Second Toggle(true) left Architect Mode open.");
            yield break;
        }

        /// <summary>Without access, Toggle(true) leaves the session closed.</summary>
        [Negative]
        [CaseTag("architect_N13")]
        [Scenario("Toggle(true) without access stays closed")]
        public IEnumerator test_session_denied_stays_closed(Player player, ITestCaseReporter reporter)
        {
            // --- Denied mode clears unlock and attempts Toggle(true).

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_N13",
                BodyDenied(reporter),
                ArchitectSessionFixture.OpenMode.Denied);
        }

        private static IEnumerator BodyDenied(ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            if (architect.Active)
            {
                reporter.Fail("architect_N13", "Toggle(true) opened Architect Mode without access.");
                yield break;
            }

            reporter.Pass("architect_N13", "Toggle(true) without access left Architect Mode closed.");
            yield break;
        }

        /// <summary>Toggle(false) clears Active and JustActivated but keeps SelectedAction.</summary>
        [Other]
        [CaseTag("architect_O14")]
        [Scenario("Toggle(false) clears session edges and keeps SelectedAction")]
        public IEnumerator test_session_close_clears_edges(Player player, ITestCaseReporter reporter)
        {
            // --- Ready open, pick COPY, then close and check the action survives.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_O14",
                BodyClose(reporter),
                ArchitectSessionFixture.OpenMode.Ready);
        }

        private static IEnumerator BodyClose(ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            architect.SelectedAction = ToolAction.COPY;
            architect.Toggle(false);

            if (architect.Active || architect.JustActivated)
            {
                reporter.Fail("architect_O14", "Toggle(false) left Active or JustActivated set.");
                yield break;
            }

            if (architect.SelectedAction != ToolAction.COPY)
            {
                reporter.Fail("architect_O14", "Toggle(false) reset SelectedAction.");
                yield break;
            }

            reporter.Pass("architect_O14", "Toggle(false) cleared session edges and kept SelectedAction.");
            yield break;
        }
    }

    /// <summary>ActionBar hotkeys while an Architect Mode session is open.</summary>
    [TestSubject]
    internal sealed class TestArchitectActionBar
    {
        /// <summary>Hotkey 0 selects COPY.</summary>
        [Positive]
        [CaseTag("architect_P15")]
        [Scenario("ActionBar hotkey selects COPY")]
        public IEnumerator test_action_bar_selects_copy(Player player, ITestCaseReporter reporter)
        {
            // --- Ready session, then activate the COPY slot.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_P15",
                BodyCopy(reporter),
                ArchitectSessionFixture.OpenMode.Ready);
        }

        private static IEnumerator BodyCopy(ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            architect.Actions.TryActivateHotkey(ArchitectSessionFixture.ActionBarCopy);
            if (architect.SelectedAction != ToolAction.COPY)
            {
                reporter.Fail("architect_P15", $"Expected COPY, got {architect.SelectedAction}.");
                yield break;
            }

            reporter.Pass("architect_P15", "ActionBar hotkey selected COPY.");
            yield break;
        }

        /// <summary>Hotkey 3 selects PIN, then flips to SET.</summary>
        [Boundary]
        [CaseTag("architect_B16")]
        [Scenario("ActionBar PIN/SET hotkey flips the remembered pair")]
        public IEnumerator test_action_bar_pin_set_flips(Player player, ITestCaseReporter reporter)
        {
            // --- First press restores PIN; second press flips to SET.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_B16",
                BodyPinSet(reporter),
                ArchitectSessionFixture.OpenMode.Ready);
        }

        private static IEnumerator BodyPinSet(ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            architect.SelectedAction = ToolAction.COPY;
            architect.Actions.TryActivateHotkey(ArchitectSessionFixture.ActionBarPinSet);
            if (architect.SelectedAction != ToolAction.PIN)
            {
                reporter.Fail("architect_B16", $"First PIN/SET press expected PIN, got {architect.SelectedAction}.");
                yield break;
            }

            architect.Actions.TryActivateHotkey(ArchitectSessionFixture.ActionBarPinSet);
            if (architect.SelectedAction != ToolAction.SET)
            {
                reporter.Fail("architect_B16", $"Second PIN/SET press expected SET, got {architect.SelectedAction}.");
                yield break;
            }

            reporter.Pass("architect_B16", "ActionBar PIN/SET hotkey flipped PIN to SET.");
            yield break;
        }

        /// <summary>Hotkeys are ignored while JustActivated, and the map slot no-ops when the map is disabled.</summary>
        [Negative]
        [CaseTag("architect_N17")]
        [Scenario("ActionBar hotkeys ignore JustActivated and a disabled map")]
        public IEnumerator test_action_bar_ignored_while_just_activated(Player player, ITestCaseReporter reporter)
        {
            // --- JustActivated blocks COPY; a disabled map blocks the map toggle.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_N17",
                BodyIgnored(reporter),
                ArchitectSessionFixture.OpenMode.JustActivated);
        }

        private static IEnumerator BodyIgnored(ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            architect.SelectedAction = ToolAction.PIN;
            architect.Actions.TryActivateHotkey(ArchitectSessionFixture.ActionBarCopy);
            if (architect.SelectedAction != ToolAction.PIN)
            {
                reporter.Fail("architect_N17", "Hotkey ran while JustActivated.");
                yield break;
            }

            ArchitectSessionFixture.ClearJustActivated();
            bool savedMapEnabled = Main.mapEnabled;
            bool savedFullscreen = Main.mapFullscreen;
            Main.mapEnabled = false;
            Main.mapFullscreen = false;
            architect.Actions.TryActivateHotkey(ArchitectSessionFixture.ActionBarMap);
            bool mapFlipped = Main.mapFullscreen;
            Main.mapEnabled = savedMapEnabled;
            Main.mapFullscreen = savedFullscreen;

            if (mapFlipped)
            {
                reporter.Fail("architect_N17", "Map hotkey toggled fullscreen while the map was disabled.");
                yield break;
            }

            reporter.Pass("architect_N17", "Hotkeys ignored JustActivated and a disabled map.");
            yield break;
        }

        /// <summary>Hotkey 7 exits the session.</summary>
        [Other]
        [CaseTag("architect_O18")]
        [Scenario("ActionBar EXIT hotkey closes Architect Mode")]
        public IEnumerator test_action_bar_exit_closes(Player player, ITestCaseReporter reporter)
        {
            // --- Ready session, then EXIT.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_O18",
                BodyExit(reporter),
                ArchitectSessionFixture.OpenMode.Ready);
        }

        private static IEnumerator BodyExit(ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            architect.Actions.TryActivateHotkey(ArchitectSessionFixture.ActionBarExit);
            if (architect.Active)
            {
                reporter.Fail("architect_O18", "EXIT hotkey left Architect Mode open.");
                yield break;
            }

            reporter.Pass("architect_O18", "EXIT hotkey closed Architect Mode.");
            yield break;
        }
    }

    /// <summary>Fullscreen map cursor and PIN editing while Architect Mode owns the map.</summary>
    [TestSubject]
    internal sealed class TestArchitectMapEdit
    {
        /// <summary>PIN on the map through UpdateUI defines a selection.</summary>
        [Positive]
        [CaseTag("architect_P19")]
        [Scenario("Map PIN gesture defines a selection")]
        public IEnumerator test_map_pin_defines_selection(Player player, ITestCaseReporter reporter)
        {
            // --- Ready session with map, aim at a chamber tile, gesture PIN via UpdateUI.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_P19",
                BodyPin(player, reporter),
                ArchitectSessionFixture.OpenMode.Ready,
                enableMap: true,
                requireChamberOrigin: true);
        }

        private static IEnumerator BodyPin(Player player, ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            Point tile = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            architect.SelectedAction = ToolAction.PIN;
            ArchitectSessionFixture.AimMapMouseAtTile(tile);
            ArchitectSessionFixture.GestureLeftThroughUpdateUi();

            Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
            if (selection is null || !selection.IsDefined)
            {
                reporter.Fail("architect_P19", "Map PIN gesture did not define a selection.");
                yield break;
            }

            reporter.Pass("architect_P19", "Map PIN gesture defined a selection.");
            yield break;
        }

        /// <summary>The map frame margin rejects the cursor; one tile inside accepts it.</summary>
        [Boundary]
        [CaseTag("architect_B20")]
        [Scenario("Map cursor rejects the frame margin and accepts one tile inside")]
        public IEnumerator test_map_cursor_on_frame_edge(Player player, ITestCaseReporter reporter)
        {
            // --- Arm the map, aim outside the 10-tile frame, then one tile inside.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_B20",
                BodyCursor(player, reporter),
                ArchitectSessionFixture.OpenMode.Ready,
                enableMap: true,
                requireChamberOrigin: true);
        }

        private static IEnumerator BodyCursor(Player player, ITestCaseReporter reporter)
        {
            // --- Center the map on the inside tile so both aims stay on-screen.

            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            const int margin = (int)ArchitectMapTransform.FullscreenEdgePaddingTiles;
            Point inside = new(margin + 1, margin + 1);
            Point outside = new(margin - 1, margin - 1);
            Main.mapFullscreenPos = new Vector2(inside.X, inside.Y);
            if (Main.mapFullscreenScale <= 0f)
                Main.mapFullscreenScale = 1f;
            ArchitectSessionFixture.PumpUpdateUi();

            ArchitectSessionFixture.AimMapMouseAtTile(outside);
            if (architect.TryGetCursorTile(player, out _))
            {
                reporter.Fail("architect_B20", "Map cursor accepted a tile inside the frame margin.");
                yield break;
            }

            ArchitectSessionFixture.AimMapMouseAtTile(inside);
            if (!architect.TryGetCursorTile(player, out Point cursor) || cursor != inside)
            {
                reporter.Fail("architect_B20", $"Map cursor rejected a tile inside the pannable frame (got ({cursor.X},{cursor.Y})).");
                yield break;
            }

            reporter.Pass("architect_B20", "Map cursor rejected the frame margin and accepted an inside tile.");
            yield break;
        }

        /// <summary>Fullscreen map without a session refuses the cursor and does not define a selection.</summary>
        [Negative]
        [CaseTag("architect_N21")]
        [Scenario("Map edit without a session does not define a selection")]
        public IEnumerator test_map_edit_without_session(Player player, ITestCaseReporter reporter)
        {
            // --- Denied access keeps the session closed; force the map open and pump a click.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_N21",
                BodyNoSession(player, reporter),
                ArchitectSessionFixture.OpenMode.Denied,
                requireChamberOrigin: true);
        }

        private static IEnumerator BodyNoSession(Player player, ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            ArchitectSessionFixture.CenterMapOnChamber();
            Point tile = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            ArchitectSessionFixture.AimMapMouseAtTile(tile);

            if (architect.TryGetCursorTile(player, out _))
            {
                reporter.Fail("architect_N21", "Map cursor resolved a tile while Architect Mode was off.");
                yield break;
            }

            architect.SelectedAction = ToolAction.PIN;
            ArchitectSessionFixture.GestureLeftThroughUpdateUi();
            Core.Selection selection = ModContent.GetInstance<SelectionSystem>().GetSelection();
            if (selection is { IsDefined: true })
            {
                reporter.Fail("architect_N21", "Map click defined a selection while Architect Mode was off.");
                yield break;
            }

            reporter.Pass("architect_N21", "Map edit without a session left the cursor and selection idle.");
            yield break;
        }

        /// <summary>Map hotkey toggles UsingMap while the session stays open.</summary>
        [Other]
        [CaseTag("architect_O22")]
        [Scenario("ActionBar map hotkey toggles UsingMap")]
        public IEnumerator test_map_button_toggles_using_map(Player player, ITestCaseReporter reporter)
        {
            // --- Ready session with the map enabled, then toggle fullscreen twice.

            return ArchitectSessionFixture.Run(
                player,
                reporter,
                "architect_O22",
                BodyMapToggle(reporter),
                ArchitectSessionFixture.OpenMode.Ready);
        }

        private static IEnumerator BodyMapToggle(ITestCaseReporter reporter)
        {
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            Main.mapEnabled = true;
            Main.mapFullscreen = false;
            if (Main.mapFullscreenScale <= 0f)
                Main.mapFullscreenScale = 1f;

            architect.Actions.TryActivateHotkey(ArchitectSessionFixture.ActionBarMap);
            if (!architect.UsingMap)
            {
                reporter.Fail("architect_O22", "Map hotkey did not set UsingMap.");
                yield break;
            }

            architect.Actions.TryActivateHotkey(ArchitectSessionFixture.ActionBarMap);
            if (architect.UsingMap || !architect.Active || Main.mapFullscreen)
            {
                reporter.Fail("architect_O22", "Second map hotkey did not clear UsingMap while keeping the session.");
                yield break;
            }

            reporter.Pass("architect_O22", "Map hotkey toggled UsingMap while the session stayed open.");
            yield break;
        }
    }
}
#endif
