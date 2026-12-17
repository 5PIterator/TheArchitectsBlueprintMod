#if DEBUG
#nullable enable

using System.Collections;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.Architect;

namespace TheArchitectsBlueprintMod.Core.TestCases.ArchitectTests
{
    /// <summary>Who may open Architect Mode, and the map cursor while it is closed.</summary>
    [TestSubject]
    internal sealed class TestArchitectAccess
    {
        /// <summary>Hand or a permanent unlock allows the GUI.</summary>
        [Positive]
        [CaseTag("architect_P01")]
        [TestPartition("hand-equipped")]
        [TestPartition("permanent-unlock")]
        [Scenario("Hand or a permanent unlock allows Architect Mode")]
        public IEnumerator test_access_allowed(Player player, ITestCaseReporter reporter, string partitionId)
        {
            // --- Each partition turns on one of the two access paths.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool saved = mode.ArchitectGuiUnlocked;
            try
            {
                mode.ClearPermanentUnlock();
                mode.ResetEffects();
                if (partitionId == "hand-equipped")
                    mode.NotifyHandEquipped();
                else
                    mode.UnlockArchitectGuiPermanently();

                if (!mode.CanAccessArchitectGui)
                {
                    reporter.Fail($"architect_P01[{partitionId}]", "Architect Mode access was denied.");
                    yield break;
                }

                reporter.Pass($"architect_P01[{partitionId}]", "Architect Mode access was allowed.");
            }
            finally
            {
                Restore(player, saved);
            }

            yield break;
        }

        /// <summary>Calling unlock when it is already set keeps access.</summary>
        [Boundary]
        [CaseTag("architect_B02")]
        [Scenario("Unlocking an already unlocked player keeps access")]
        public IEnumerator test_unlock_when_already_unlocked(Player player, ITestCaseReporter reporter)
        {
            // --- The second unlock is the edge. Access must stay on.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool saved = mode.ArchitectGuiUnlocked;
            try
            {
                mode.ResetEffects();
                mode.UnlockArchitectGuiPermanently();
                mode.UnlockArchitectGuiPermanently();
                if (!mode.CanAccessArchitectGui)
                {
                    reporter.Fail("architect_B02", "Second unlock removed access.");
                    yield break;
                }

                reporter.Pass("architect_B02", "Second unlock kept access.");
            }
            finally
            {
                Restore(player, saved);
            }

            yield break;
        }

        /// <summary>No hand and no unlock denies access.</summary>
        [Negative]
        [CaseTag("architect_N03")]
        [Scenario("No hand and no unlock denies Architect Mode")]
        public IEnumerator test_access_denied(Player player, ITestCaseReporter reporter)
        {
            // --- Both paths are cleared before the check.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool saved = mode.ArchitectGuiUnlocked;
            try
            {
                mode.ClearPermanentUnlock();
                mode.ResetEffects();
                if (mode.CanAccessArchitectGui)
                {
                    reporter.Fail("architect_N03", "Architect Mode access was allowed with neither path.");
                    yield break;
                }

                reporter.Pass("architect_N03", "Architect Mode access was denied.");
            }
            finally
            {
                Restore(player, saved);
            }

            yield break;
        }

        /// <summary>The fullscreen map cursor is not used while Architect Mode is off.</summary>
        [Negative]
        [CaseTag("architect_N04")]
        [Scenario("Map cursor is unavailable while Architect Mode is off")]
        public IEnumerator test_map_cursor_off_while_mode_inactive(Player player, ITestCaseReporter reporter)
        {
            // --- UsingMap requires the session. A closed session cannot own the map cursor.

            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            bool wasActive = architect.Active;
            if (wasActive)
                architect.Toggle(on: false);

            try
            {
                if (architect.UsingMap)
                {
                    reporter.Fail("architect_N04", "Map cursor stayed active while Architect Mode was off.");
                    yield break;
                }

                if (Main.mapFullscreen && architect.TryGetCursorTile(player, out _))
                {
                    reporter.Fail("architect_N04", "Fullscreen map returned a cursor tile while Architect Mode was off.");
                    yield break;
                }

                reporter.Pass("architect_N04", "Map cursor was unavailable while Architect Mode was off.");
            }
            finally
            {
                if (wasActive && !architect.Active)
                    architect.Toggle(on: true);
            }

            yield break;
        }

        /// <summary>Clearing the unlock denies access, and a second clear stays denied.</summary>
        [Other]
        [CaseTag("architect_O05")]
        [Scenario("Clearing the unlock twice stays denied")]
        public IEnumerator test_clear_twice_stays_locked(Player player, ITestCaseReporter reporter)
        {
            // --- The first clear removes access. The second must not grant it.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool saved = mode.ArchitectGuiUnlocked;
            try
            {
                mode.ResetEffects();
                mode.UnlockArchitectGuiPermanently();
                mode.ClearPermanentUnlock();
                if (mode.CanAccessArchitectGui)
                {
                    reporter.Fail("architect_O05", "Clear did not remove access.");
                    yield break;
                }

                mode.ClearPermanentUnlock();
                if (mode.CanAccessArchitectGui)
                {
                    reporter.Fail("architect_O05", "Second clear granted access.");
                    yield break;
                }

                reporter.Pass("architect_O05", "Clear twice stayed denied.");
            }
            finally
            {
                Restore(player, saved);
            }

            yield break;
        }

        /// <summary>Puts the permanent unlock and the hand flag back.</summary>
        private static void Restore(Player player, bool savedUnlock)
        {
            // --- Hand is a per-frame flag. Unlock is saved with the player.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            mode.ResetEffects();
            if (savedUnlock)
                mode.UnlockArchitectGuiPermanently();
            else
                mode.ClearPermanentUnlock();
        }
    }
}
#endif
