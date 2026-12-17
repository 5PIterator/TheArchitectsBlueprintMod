using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace TheArchitectsBlueprintMod.Core.Architect
{
    /// <summary>Tracks Architect Mode access and reapplies the Hand of Creation effects that access grants.</summary>
    public sealed class ArchitectModePlayer : ModPlayer
    {
        /// <summary>Permanent unlock from using Architect's Blueprint.</summary>
        public bool ArchitectGuiUnlocked { get; private set; }

        /// <summary>Set each frame by <see cref="Content.Items.ArchitectsHand"/> via <see cref="UpdateAccessory"/>.</summary>
        public bool HandEquipped { get; private set; }

        /// <summary>Pixel lift of the Hand of Creation step stool, applied to every stool stat.</summary>
        internal const int StepStoolLift = 26;

        /// <summary>True when the Hand is equipped or the Blueprint has been used.</summary>
        public bool CanAccessArchitectGui => ArchitectGuiUnlocked || HandEquipped;

        /// <summary>Marks Architect Mode as permanently unlocked for this character.</summary>
        public void UnlockArchitectGuiPermanently() => ArchitectGuiUnlocked = true;

        /// <summary>Clears the permanent Architect Mode unlock for this character (config panic button).</summary>
        public void ClearPermanentUnlock() => ArchitectGuiUnlocked = false;

        /// <summary>Called from Architect's Hand while the accessory is equipped.</summary>
        internal void NotifyHandEquipped() => HandEquipped = true;

        /// <summary>Previous frame's camera key, so a press can close this session before Camera Mode's own edge runs.</summary>
        private bool _cameraKeyWasDown;

        /// <summary>Previous frame's hotbar keys, so each press activates one Architect toolbar slot.</summary>
        private readonly bool[] _hotbarWasDown = new bool[10];

        /// <summary>Hotbar index frozen while Architect Mode owns the number keys.</summary>
        private int _frozenSelectedItem;

        /// <summary>Previous frame's Architect session ownership, used to pin the hotbar when the session opens.</summary>
        private bool _wasSessionOwningHotbar;

        /// <summary>Reapplies the Hand of Creation effects while the Hand is worn or the Blueprint has been used.</summary>
        public override void UpdateEquips()
        {
            // --- Set the same flags the Hand of Creation sets, and let vanilla turn them into numbers.

            if (!CanAccessArchitectGui)
                return;

            // Placement speed, wall speed, mining speed, and auto-paint stay on.
            Player.equippedAnyTileSpeedAcc = true;
            Player.equippedAnyWallSpeedAcc = true;
            Player.chiselSpeed = true;
            Player.autoPaint = true;

            // Reach, pickup, and the step stool follow this player's switches. Zero is on.
            if (Player.builderAccStatus[ModContent.GetInstance<HandReachBuilderToggle>().Type] == 0)
                Player.equippedAnyTileRangeAcc = true;

            if (Player.builderAccStatus[ModContent.GetInstance<HandMagnetBuilderToggle>().Type] == 0)
                Player.treasureMagnet = true;

            if (Player.builderAccStatus[ModContent.GetInstance<HandStoolBuilderToggle>().Type] == 0)
                Player.portableStoolInfo.SetStats(StepStoolLift, StepStoolLift, StepStoolLift);
        }

        public override void ResetEffects() => HandEquipped = false;

        public override void PreUpdate() => HoldSelectedItem();

        public override void PostUpdate() => HoldSelectedItem();

        /// <summary>Freezes and restores the hotbar index while Architect Mode owns the number keys.</summary>
        private void HoldSelectedItem()
        {
            // --- Capture on the first owning frame, then keep writing that slot back after vanilla input.

            if (Player.whoAmI != Main.myPlayer)
                return;

            bool ownsHotbar = ModContent.GetInstance<ArchitectSystem>().Active && !Main.inFancyUI;
            if (ownsHotbar && !_wasSessionOwningHotbar)
                _frozenSelectedItem = Player.selectedItem;

            _wasSessionOwningHotbar = ownsHotbar;
            if (ownsHotbar)
                Player.selectedItem = _frozenSelectedItem;
        }

        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            // --- Camera key leaves the session so Camera Mode can open. F5 toggles. Esc leaves the session only.

            if (Player.whoAmI != Main.myPlayer)
                return;

            var architect = ModContent.GetInstance<ArchitectSystem>();
            bool cameraKey = triggersSet.ToggleCameraMode;
            bool cameraPressed = cameraKey && !_cameraKeyWasDown;
            _cameraKeyWasDown = cameraKey;

            // Same draw reaches CaptureManager.Update, which opens Camera Mode. Do not also handle F5.
            if (cameraPressed && architect.Active)
            {
                architect.Toggle(false);
                return;
            }

            if (ArchitectSystem.ToggleKeybind?.JustPressed == true)
                architect.Toggle(!architect.Active);

            // The config screen needs Esc and the hotbar. Leave those triggers alone while it is open.
            if (!architect.Active || Main.inFancyUI)
            {
                ClearHotbarEdgeState();
                return;
            }

            // Esc / inventory key leaves the session. Player.ToggleInv then sees the trigger already cleared.
            if (triggersSet.Inventory)
                architect.Toggle(false);

            triggersSet.Inventory = false;

            // Number keys select Architect toolbar slots instead of the inventory hotbar.
            RouteHotbarToToolbar(architect, triggersSet);
        }

        /// <summary>Maps rising hotbar presses to toolbar slots, then clears the hotbar triggers.</summary>
        private void RouteHotbarToToolbar(ArchitectSystem architect, TriggersSet triggersSet)
        {
            // --- Edge-detect each hotbar key, activate the matching toolbar slot, then eat every hotbar trigger.

            bool[] down =
            [
                triggersSet.Hotbar1,
                triggersSet.Hotbar2,
                triggersSet.Hotbar3,
                triggersSet.Hotbar4,
                triggersSet.Hotbar5,
                triggersSet.Hotbar6,
                triggersSet.Hotbar7,
                triggersSet.Hotbar8,
                triggersSet.Hotbar9,
                triggersSet.Hotbar10,
            ];

            for (int i = 0; i < down.Length; i++)
            {
                if (down[i] && !_hotbarWasDown[i])
                    architect.TryActivateToolbarHotkey(i);

                _hotbarWasDown[i] = down[i];
            }

            triggersSet.Hotbar1 = false;
            triggersSet.Hotbar2 = false;
            triggersSet.Hotbar3 = false;
            triggersSet.Hotbar4 = false;
            triggersSet.Hotbar5 = false;
            triggersSet.Hotbar6 = false;
            triggersSet.Hotbar7 = false;
            triggersSet.Hotbar8 = false;
            triggersSet.Hotbar9 = false;
            triggersSet.Hotbar10 = false;
        }

        /// <summary>Clears hotbar edge memory so a held key does not fire when Architect Mode reopens.</summary>
        private void ClearHotbarEdgeState()
        {
            // --- Mark every hotbar slot as not held for the next rising-edge check.

            for (int i = 0; i < _hotbarWasDown.Length; i++)
                _hotbarWasDown[i] = false;
        }

        public override void SaveData(TagCompound tag) => tag["architectGuiUnlocked"] = ArchitectGuiUnlocked;

        public override void LoadData(TagCompound tag)
        {
            // --- Prefer the current key; fall back to the legacy blueprint unlock flag.

            if (tag.ContainsKey("architectGuiUnlocked"))
                ArchitectGuiUnlocked = tag.GetBool("architectGuiUnlocked");
            else if (tag.ContainsKey("blueprintGuiUnlocked"))
                ArchitectGuiUnlocked = tag.GetBool("blueprintGuiUnlocked");
        }
    }
}
