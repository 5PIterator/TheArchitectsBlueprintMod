#if DEBUG
#nullable enable

using System.Collections;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.Architect;

namespace TheArchitectsBlueprintMod.Core.TestCases.ArchitectTests
{
    /// <summary>Hand of Creation flags granted by Architect's Hand and Architect's Blueprint.</summary>
    [TestSubject]
    internal sealed class TestHandOfCreation
    {
        /// <summary>Either source turns the Hand of Creation flags on without touching tile range.</summary>
        [Positive]
        [CaseTag("architect_P06")]
        [TestPartition("hand-equipped")]
        [TestPartition("permanent-unlock")]
        [Scenario("Hand or Blueprint grants Hand of Creation effects")]
        public IEnumerator test_effects_granted(Player player, ITestCaseReporter reporter, string partitionId)
        {
            // --- One source, both toggles on. Flags set. Static reach unchanged.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool savedUnlock = mode.ArchitectGuiUnlocked;
            int savedReach = Toggle(player, reach: true);
            int savedMagnet = Toggle(player, reach: false);
            int savedRangeX = Player.tileRangeX;
            int savedRangeY = Player.tileRangeY;
            try
            {
                // Start from neither source and both switches on.
                mode.ClearPermanentUnlock();
                mode.ResetEffects();
                ClearBenefits(player);
                SetToggle(player, reach: true, state: 0);
                SetToggle(player, reach: false, state: 0);
                if (partitionId == "hand-equipped")
                    mode.NotifyHandEquipped();
                else
                    mode.UnlockArchitectGuiPermanently();

                mode.UpdateEquips();

                // The unlock partition must not pretend the accessory is worn.
                if (partitionId == "permanent-unlock" && mode.HandEquipped)
                {
                    reporter.Fail($"architect_P06[{partitionId}]", "Permanent unlock left the Hand equipped.");
                    yield break;
                }

                string? mismatch = Mismatch(player, reach: true, magnet: true);
                if (mismatch != null)
                {
                    reporter.Fail($"architect_P06[{partitionId}]", mismatch);
                    yield break;
                }

                if (Player.tileRangeX != savedRangeX || Player.tileRangeY != savedRangeY)
                {
                    reporter.Fail($"architect_P06[{partitionId}]", "UpdateEquips changed tile range.");
                    yield break;
                }

                reporter.Pass($"architect_P06[{partitionId}]", "Hand of Creation flags were set and tile range was unchanged.");
            }
            finally
            {
                Restore(player, savedUnlock, savedReach, savedMagnet, savedRangeX, savedRangeY);
            }

            yield break;
        }

        /// <summary>Both sources together still only set each flag, and do not change tile range.</summary>
        [Boundary]
        [CaseTag("architect_B07")]
        [Scenario("Hand and Blueprint together set each flag once")]
        public IEnumerator test_both_sources_set_flags_once(Player player, ITestCaseReporter reporter)
        {
            // --- Apply twice with both sources. Bool flags stay on and static reach stays put.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool savedUnlock = mode.ArchitectGuiUnlocked;
            int savedReach = Toggle(player, reach: true);
            int savedMagnet = Toggle(player, reach: false);
            int savedRangeX = Player.tileRangeX;
            int savedRangeY = Player.tileRangeY;
            try
            {
                mode.ResetEffects();
                ClearBenefits(player);
                SetToggle(player, reach: true, state: 0);
                SetToggle(player, reach: false, state: 0);
                mode.UnlockArchitectGuiPermanently();
                mode.NotifyHandEquipped();

                // A second pass would accumulate if the hook added to tile range itself.
                mode.UpdateEquips();
                mode.UpdateEquips();

                string? mismatch = Mismatch(player, reach: true, magnet: true);
                if (mismatch != null)
                {
                    reporter.Fail("architect_B07", mismatch);
                    yield break;
                }

                if (Player.tileRangeX != savedRangeX || Player.tileRangeY != savedRangeY)
                {
                    reporter.Fail("architect_B07", "Both sources changed tile range.");
                    yield break;
                }

                reporter.Pass("architect_B07", "Both sources set the flags once and left tile range unchanged.");
            }
            finally
            {
                Restore(player, savedUnlock, savedReach, savedMagnet, savedRangeX, savedRangeY);
            }

            yield break;
        }

        /// <summary>An off toggle does not clear a bonus a real accessory already applied.</summary>
        [Boundary]
        [CaseTag("architect_B08")]
        [TestPartition("reach")]
        [TestPartition("magnet")]
        [Scenario("An off toggle leaves a bonus that was already on")]
        public IEnumerator test_off_toggle_keeps_existing_bonus(Player player, ITestCaseReporter reporter, string partitionId)
        {
            // --- Pre-set the switched-off flag, then confirm UpdateEquips left it on.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool savedUnlock = mode.ArchitectGuiUnlocked;
            int savedReach = Toggle(player, reach: true);
            int savedMagnet = Toggle(player, reach: false);
            int savedRangeX = Player.tileRangeX;
            int savedRangeY = Player.tileRangeY;
            bool reachPartition = partitionId == "reach";
            try
            {
                mode.ClearPermanentUnlock();
                mode.ResetEffects();
                ClearBenefits(player);
                mode.NotifyHandEquipped();

                // The off switch is the one a real accessory is assumed to have already set.
                if (reachPartition)
                {
                    player.equippedAnyTileRangeAcc = true;
                    SetToggle(player, reach: true, state: 1);
                    SetToggle(player, reach: false, state: 0);
                }
                else
                {
                    player.treasureMagnet = true;
                    SetToggle(player, reach: true, state: 0);
                    SetToggle(player, reach: false, state: 1);
                }

                mode.UpdateEquips();

                string? mismatch = Mismatch(player, reach: true, magnet: true);
                if (mismatch != null)
                {
                    reporter.Fail($"architect_B08[{partitionId}]", mismatch);
                    yield break;
                }

                reporter.Pass($"architect_B08[{partitionId}]", "The off toggle left the existing bonus in place.");
            }
            finally
            {
                Restore(player, savedUnlock, savedReach, savedMagnet, savedRangeX, savedRangeY);
            }

            yield break;
        }

        /// <summary>With neither source, UpdateEquips leaves the Hand of Creation flags clear.</summary>
        [Negative]
        [CaseTag("architect_N09")]
        [Scenario("Neither Hand nor Blueprint grants Hand of Creation effects")]
        public IEnumerator test_no_source_leaves_flags_clear(Player player, ITestCaseReporter reporter)
        {
            // --- Clear both sources and the flags, then confirm the hook does not turn them back on.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool savedUnlock = mode.ArchitectGuiUnlocked;
            int savedReach = Toggle(player, reach: true);
            int savedMagnet = Toggle(player, reach: false);
            int savedRangeX = Player.tileRangeX;
            int savedRangeY = Player.tileRangeY;
            try
            {
                mode.ClearPermanentUnlock();
                mode.ResetEffects();
                ClearBenefits(player);
                SetToggle(player, reach: true, state: 0);
                SetToggle(player, reach: false, state: 0);

                mode.UpdateEquips();

                // Every flag the hook owns must still be clear.
                if (player.equippedAnyTileSpeedAcc)
                {
                    reporter.Fail("architect_N09", "Tile speed flag was on.");
                    yield break;
                }

                if (player.equippedAnyWallSpeedAcc)
                {
                    reporter.Fail("architect_N09", "Wall speed flag was on.");
                    yield break;
                }

                if (player.chiselSpeed)
                {
                    reporter.Fail("architect_N09", "Mining speed flag was on.");
                    yield break;
                }

                if (player.autoPaint)
                {
                    reporter.Fail("architect_N09", "Auto-paint flag was on.");
                    yield break;
                }

                if (player.portableStoolInfo.HasAStool)
                {
                    reporter.Fail("architect_N09", "Step stool was armed.");
                    yield break;
                }

                if (player.equippedAnyTileRangeAcc)
                {
                    reporter.Fail("architect_N09", "Reach flag was on.");
                    yield break;
                }

                if (player.treasureMagnet)
                {
                    reporter.Fail("architect_N09", "Pickup flag was on.");
                    yield break;
                }

                reporter.Pass("architect_N09", "Hand of Creation flags stayed clear.");
            }
            finally
            {
                Restore(player, savedUnlock, savedReach, savedMagnet, savedRangeX, savedRangeY);
            }

            yield break;
        }

        /// <summary>An off toggle skips that bonus and leaves the other Hand of Creation flags on.</summary>
        [Negative]
        [CaseTag("architect_N10")]
        [TestPartition("reach")]
        [TestPartition("magnet")]
        [Scenario("An off toggle skips only that Hand of Creation bonus")]
        public IEnumerator test_off_toggle_skips_its_bonus(Player player, ITestCaseReporter reporter, string partitionId)
        {
            // --- Hand equipped, one switch off. That flag stays clear and the rest turn on.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool savedUnlock = mode.ArchitectGuiUnlocked;
            int savedReach = Toggle(player, reach: true);
            int savedMagnet = Toggle(player, reach: false);
            int savedRangeX = Player.tileRangeX;
            int savedRangeY = Player.tileRangeY;
            bool reachOff = partitionId == "reach";
            try
            {
                mode.ClearPermanentUnlock();
                mode.ResetEffects();
                ClearBenefits(player);
                mode.NotifyHandEquipped();
                SetToggle(player, reach: true, state: reachOff ? 1 : 0);
                SetToggle(player, reach: false, state: reachOff ? 0 : 1);

                mode.UpdateEquips();

                string? mismatch = Mismatch(player, reach: !reachOff, magnet: reachOff);
                if (mismatch != null)
                {
                    reporter.Fail($"architect_N10[{partitionId}]", mismatch);
                    yield break;
                }

                reporter.Pass($"architect_N10[{partitionId}]", "The off toggle skipped only its own bonus.");
            }
            finally
            {
                Restore(player, savedUnlock, savedReach, savedMagnet, savedRangeX, savedRangeY);
            }

            yield break;
        }

        /// <summary>A second UpdateEquips with permanent unlock leaves the flags unchanged.</summary>
        [Other]
        [CaseTag("architect_O23")]
        [Scenario("Second UpdateEquips with permanent unlock keeps Hand of Creation flags")]
        public IEnumerator test_update_equips_twice_keeps_flags(Player player, ITestCaseReporter reporter)
        {
            // --- Idempotent apply: the second call must not clear or double-change flags.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            bool savedUnlock = mode.ArchitectGuiUnlocked;
            int savedReach = Toggle(player, reach: true);
            int savedMagnet = Toggle(player, reach: false);
            int savedRangeX = Player.tileRangeX;
            int savedRangeY = Player.tileRangeY;
            try
            {
                mode.ClearPermanentUnlock();
                mode.ResetEffects();
                ClearBenefits(player);
                SetToggle(player, reach: true, state: 0);
                SetToggle(player, reach: false, state: 0);
                mode.UnlockArchitectGuiPermanently();
                mode.UpdateEquips();
                string? first = Mismatch(player, reach: true, magnet: true);
                if (first is not null)
                {
                    reporter.Fail("architect_O23", first);
                    yield break;
                }

                mode.UpdateEquips();
                string? second = Mismatch(player, reach: true, magnet: true);
                if (second is not null)
                {
                    reporter.Fail("architect_O23", second);
                    yield break;
                }

                if (Player.tileRangeX != savedRangeX || Player.tileRangeY != savedRangeY)
                {
                    reporter.Fail("architect_O23", "Second UpdateEquips changed tile range.");
                    yield break;
                }

                reporter.Pass("architect_O23", "Second UpdateEquips kept Hand of Creation flags.");
            }
            finally
            {
                Restore(player, savedUnlock, savedReach, savedMagnet, savedRangeX, savedRangeY);
            }

            yield break;
        }

        /// <summary>Reads one Hand of Creation toggle state so the test can put it back.</summary>
        private static int Toggle(Player player, bool reach) => player.builderAccStatus[ToggleType(reach)];

        /// <summary>Sets one Hand of Creation toggle. Zero is on.</summary>
        private static void SetToggle(Player player, bool reach, int state) =>
            player.builderAccStatus[ToggleType(reach)] = state;

        /// <summary>Returns the builder-toggle slot for reach or item pickup.</summary>
        private static int ToggleType(bool reach) =>
            reach
                ? ModContent.GetInstance<HandReachBuilderToggle>().Type
                : ModContent.GetInstance<HandMagnetBuilderToggle>().Type;

        /// <summary>Clears the flags UpdateEquips is allowed to turn on.</summary>
        private static void ClearBenefits(Player player)
        {
            // --- Zero each flag so a later assertion can see what this hook wrote.
            player.equippedAnyTileSpeedAcc = false;
            player.equippedAnyWallSpeedAcc = false;
            player.equippedAnyTileRangeAcc = false;
            player.chiselSpeed = false;
            player.autoPaint = false;
            player.treasureMagnet = false;
            player.portableStoolInfo.Reset();
        }

        /// <summary>Returns the first granted flag that does not match, or null when they all match.</summary>
        private static string? Mismatch(Player player, bool reach, bool magnet)
        {
            // --- Speeds, mining, paint, and the stool are always on. Reach and pickup follow the arguments.

            if (!player.equippedAnyTileSpeedAcc)
                return "Tile speed flag was off.";

            if (!player.equippedAnyWallSpeedAcc)
                return "Wall speed flag was off.";

            if (!player.chiselSpeed)
                return "Mining speed flag was off.";

            if (!player.autoPaint)
                return "Auto-paint flag was off.";

            if (!player.portableStoolInfo.HasAStool || player.portableStoolInfo.HeightBoost != ArchitectModePlayer.StepStoolLift)
                return "Step stool was not armed.";

            if (player.equippedAnyTileRangeAcc != reach)
                return reach ? "Reach flag was off." : "Reach flag was on.";

            if (player.treasureMagnet != magnet)
                return magnet ? "Pickup flag was off." : "Pickup flag was on.";

            return null;
        }

        /// <summary>Puts the unlock, the toggles, the flags, and static reach back.</summary>
        private static void Restore(
            Player player,
            bool savedUnlock,
            int savedReach,
            int savedMagnet,
            int savedRangeX,
            int savedRangeY)
        {
            // --- Hand is per frame. Unlock, toggles, and static reach belong to the live player.

            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            mode.ResetEffects();
            ClearBenefits(player);
            SetToggle(player, reach: true, state: savedReach);
            SetToggle(player, reach: false, state: savedMagnet);
            Player.tileRangeX = savedRangeX;
            Player.tileRangeY = savedRangeY;
            if (savedUnlock)
                mode.UnlockArchitectGuiPermanently();
            else
                mode.ClearPermanentUnlock();
        }
    }
}
#endif
