#if DEBUG
#nullable enable

using System;
using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Graphics.Capture;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.Architect;
using TheArchitectsBlueprintMod.Core.TestCases.ToolTests;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>
    /// Opens or denies an Architect Mode session, optionally arms the fullscreen map, then restores unlock, map, mouse, and Capture.
    /// </summary>
    internal static class ArchitectSessionFixture
    {
        /// <summary>Toolbar COPY slot index.</summary>
        public const int ToolbarCopy = 0;

        /// <summary>Toolbar PIN/SET slot index.</summary>
        public const int ToolbarPinSet = 3;

        /// <summary>Toolbar map toggle slot index.</summary>
        public const int ToolbarMap = 5;

        /// <summary>Toolbar EXIT slot index.</summary>
        public const int ToolbarExit = 7;

        /// <summary>Session open modes for Case setup.</summary>
        public enum OpenMode
        {
            /// <summary>Unlock, open, and clear JustActivated so toolbar and world input are live.</summary>
            Ready,

            /// <summary>Unlock and open, but leave JustActivated set.</summary>
            JustActivated,

            /// <summary>Clear access and leave the session closed.</summary>
            Denied,
        }

        /// <summary>Runs <paramref name="body"/> inside a session fixture with the given open mode and optional map arming.</summary>
        public static IEnumerator Run(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            IEnumerator body,
            OpenMode openMode = OpenMode.Ready,
            bool enableMap = false,
            bool requireChamberOrigin = false)
        {
            // --- Snapshot session/map/mouse, apply the open mode, pump the body, then restore everything.

            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            SessionSnapshot previous = Snapshot(architect, mode);

            return Workflow.Run(
                reporter,
                caseTag,
                body,
                precondition: () =>
                    requireChamberOrigin && !TestChamberSystem.Instance.HasOrigin
                        ? "Test chamber origin is not set."
                        : null,
                forward: () => Forward(architect, mode, openMode, enableMap),
                setupPostcondition: () => DescribeSetupMismatch(architect, mode, openMode, enableMap),
                teardown: () =>
                {
                    ClearBlueprints(player);
                    Restore(architect, mode, previous);
                },
                restorationPostcondition: () => DescribeRestoreMismatch(architect, previous));
        }

        /// <summary>Pumps one ArchitectSystem.UpdateUI frame with a fresh GameTime.</summary>
        public static void PumpUpdateUi()
        {
            // --- Cases drive session input through the real UpdateUI path.
            ModContent.GetInstance<ArchitectSystem>().UpdateUI(new GameTime());
        }

        /// <summary>Clears JustActivated by consuming the suppressed first click, then settles mouse-up.</summary>
        public static void ClearJustActivated()
        {
            // --- Product clears on the first left-click edge, not while the mouse is idle.

            Main.mouseRight = false;
            Main.mouseRightRelease = true;

            // Sync _uiPrevLeftDown to up so the next down is a real edge.
            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            PumpUpdateUi();

            Main.mouseLeft = true;
            Main.mouseLeftRelease = false;
            PumpUpdateUi();

            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            PumpUpdateUi();
        }

        /// <summary>Aims the UI mouse at the center of a world tile on the fullscreen map.</summary>
        public static void AimMapMouseAtTile(Point tile)
        {
            // --- UI zoom owns map hit-tests. Cache the aimed mouse so SetZoom_UI keeps it.

            PlayerInput.SetZoom_UI();
            Vector2 screen = ArchitectMapTransform.TileToScreen(new Vector2(tile.X + 0.5f, tile.Y + 0.5f));
            Main.mouseX = (int)screen.X;
            Main.mouseY = (int)screen.Y;
            PlayerInput.CacheMousePositionForZoom();
        }

        /// <summary>Click, hold, and release the left mouse through UpdateUI at the current cursor.</summary>
        public static void GestureLeftThroughUpdateUi()
        {
            // --- Edge-detect click, hold while down, then release to commit.

            Main.mouseLeft = true;
            Main.mouseLeftRelease = false;
            PumpUpdateUi();

            Main.mouseLeft = true;
            Main.mouseLeftRelease = false;
            PumpUpdateUi();

            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            PumpUpdateUi();
        }

        /// <summary>Centers the fullscreen map on the chamber origin when one is pinned.</summary>
        public static void CenterMapOnChamber()
        {
            // --- Positive scale and a chamber-centered map position keep TileToScreen on-screen.

            Main.mapEnabled = true;
            Main.mapFullscreen = true;
            if (Main.mapFullscreenScale <= 0f)
                Main.mapFullscreenScale = 1f;

            if (TestChamberSystem.Instance.HasOrigin)
            {
                Point origin = TestChamberSystem.Instance.Origin;
                Main.mapFullscreenPos = new Vector2(origin.X, origin.Y);
            }
        }

        private static void Forward(
            ArchitectSystem architect,
            ArchitectModePlayer mode,
            OpenMode openMode,
            bool enableMap)
        {
            // --- Close any prior session, apply access, open when allowed, then optionally arm the map.

            if (architect.Active)
                architect.Toggle(false);

            CaptureManager.Instance.Active = false;
            mode.ResetEffects();
            architect.ResetToolbarPairMemory();
            architect.SelectedAction = ToolActionManager.ToolAction.PIN;

            if (openMode == OpenMode.Denied)
            {
                mode.ClearPermanentUnlock();
                architect.Toggle(true);
                return;
            }

            mode.UnlockArchitectGuiPermanently();
            architect.Toggle(true);

            if (openMode == OpenMode.Ready)
                ClearJustActivated();

            if (enableMap)
                CenterMapOnChamber();
        }

        private static string? DescribeSetupMismatch(
            ArchitectSystem architect,
            ArchitectModePlayer mode,
            OpenMode openMode,
            bool enableMap)
        {
            // --- Fail setup when the open mode did not leave the expected session/map state.

            return openMode switch
            {
                OpenMode.Denied when architect.Active => "Denied open left Architect Mode active.",
                OpenMode.Denied when mode.CanAccessArchitectGui => "Denied open left Architect Mode accessible.",
                OpenMode.Ready when !architect.Active => "Ready open did not activate Architect Mode.",
                OpenMode.Ready when architect.JustActivated => "Ready open left JustActivated set.",
                OpenMode.JustActivated when !architect.Active => "JustActivated open did not activate Architect Mode.",
                OpenMode.JustActivated when !architect.JustActivated => "JustActivated open cleared JustActivated.",
                _ when enableMap && !Main.mapFullscreen => "Map arming did not open the fullscreen map.",
                _ => null,
            };
        }

        private static string? DescribeRestoreMismatch(ArchitectSystem architect, SessionSnapshot previous)
        {
            // --- Session must be closed and the map fullscreen flag must match the snapshot.

            if (architect.Active)
                return "Architect Mode remained active after teardown.";

            if (Main.mapFullscreen != previous.MapFullscreen)
                return "Fullscreen map state was not restored.";

            return null;
        }

        private static SessionSnapshot Snapshot(ArchitectSystem architect, ArchitectModePlayer mode) =>
            new(
                mode.ArchitectGuiUnlocked,
                architect.Active,
                architect.SelectedAction,
                architect.JustActivated,
                Main.mapFullscreen,
                Main.mapEnabled,
                Main.mapFullscreenPos,
                Main.mapFullscreenScale,
                Main.mouseLeft,
                Main.mouseLeftRelease,
                Main.mouseRight,
                Main.mouseRightRelease,
                Main.mouseX,
                Main.mouseY,
                CaptureManager.Instance.Active);

        private static void Restore(
            ArchitectSystem architect,
            ArchitectModePlayer mode,
            SessionSnapshot previous)
        {
            // --- Close first, then put unlock, tool, map, mouse, and Capture back.

            if (architect.Active)
                architect.Toggle(false);

            mode.ResetEffects();
            if (previous.Unlock)
                mode.UnlockArchitectGuiPermanently();
            else
                mode.ClearPermanentUnlock();

            architect.SelectedAction = previous.SelectedAction;
            Main.mapFullscreen = previous.MapFullscreen;
            Main.mapEnabled = previous.MapEnabled;
            Main.mapFullscreenPos = previous.MapFullscreenPos;
            Main.mapFullscreenScale = previous.MapFullscreenScale;
            Main.mouseLeft = previous.MouseLeft;
            Main.mouseLeftRelease = previous.MouseLeftRelease;
            Main.mouseRight = previous.MouseRight;
            Main.mouseRightRelease = previous.MouseRightRelease;
            Main.mouseX = previous.MouseX;
            Main.mouseY = previous.MouseY;
            CaptureManager.Instance.Active = previous.CaptureActive;
        }

        private static void ClearBlueprints(Player player)
        {
            // --- Map PIN cases can leave a selection; drop it with any projections.
            TestPinGesture.Clear(player);
        }

        private readonly record struct SessionSnapshot(
            bool Unlock,
            bool Active,
            ToolActionManager.ToolAction SelectedAction,
            bool JustActivated,
            bool MapFullscreen,
            bool MapEnabled,
            Vector2 MapFullscreenPos,
            float MapFullscreenScale,
            bool MouseLeft,
            bool MouseLeftRelease,
            bool MouseRight,
            bool MouseRightRelease,
            int MouseX,
            int MouseY,
            bool CaptureActive);
    }
}
#endif
