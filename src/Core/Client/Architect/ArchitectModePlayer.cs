using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.UI.TmodGUI;

namespace TheArchitectsBlueprintMod.Core.Architect
{
    /// <summary>Tracks Architect Mode access and reapplies the Hand of Creation effects that access grants.</summary>
    public sealed class ArchitectModePlayer : ModPlayer
    {
        /// <summary>Set each frame by <see cref="Content.Items.ArchitectsBlueprint"/> via <c>UpdateInventory</c>.</summary>
        public bool BlueprintPossessed { get; private set; }

        /// <summary>Set each frame by <see cref="ArchitectsHand"/> via <see cref="UpdateAccessory"/>.</summary>
        public bool HandEquipped { get; private set; }

        /// <summary>Pixel lift of the Hand of Creation step stool, applied to every stool stat.</summary>
        internal const int StepStoolLift = 26;

        /// <summary>True when the Hand is equipped or Architect's Blueprint is carried.</summary>
        public bool CanAccessArchitectGui => BlueprintPossessed || HandEquipped;

        /// <summary>Marks Architect's Blueprint as carried for this frame.</summary>
        internal void NotifyBlueprintPossessed() => BlueprintPossessed = true;

        /// <summary>Called from Architect's Hand while the accessory is equipped.</summary>
        internal void NotifyHandEquipped() => HandEquipped = true;

        /// <summary>Previous frame's camera key, so a press can close this session before Camera Mode's own edge runs.</summary>
        private bool _cameraKeyWasDown;

        /// <summary>Previous frame's hotbar keys, so each press activates one Architect toolbar slot.</summary>
        private readonly bool[] _hotbarWasDown = new bool[10];

        /// <summary>Previous frame's hotbar-cycle keys, so each press moves the toolbar once.</summary>
        private bool _hotbarPlusWasDown;

        /// <summary>Previous frame's hotbar-cycle keys, so each press moves the toolbar once.</summary>
        private bool _hotbarMinusWasDown;

        /// <summary>Hotbar index frozen while Architect Mode owns the number keys.</summary>
        private int _frozenSelectedItem;

        /// <summary>Previous frame's Architect session ownership, used to pin the hotbar when the session opens.</summary>
        private bool _wasSessionOwningHotbar;

        public override void PreUpdate() => HoldSelectedItem();

        /// <summary>Reapplies the Hand of Creation effects while the Hand is worn or Architect's Blueprint is carried.</summary>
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

        public override void ResetEffects()
        {
            // --- Hand and Blueprint flags last one frame. The next accessory and inventory update set them again.
            HandEquipped = false;
            BlueprintPossessed = false;
        }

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
            RouteCycleToToolbar(architect, triggersSet);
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

        /// <summary>Sends scroll wheel and hotbar-cycle keys to the Architect toolbar.</summary>
        private void RouteCycleToToolbar(ArchitectSystem architect, TriggersSet triggersSet)
        {
            // --- Convert vanilla hotbar cycle input into a toolbar step, then consume it.

            bool plusDown = triggersSet.HotbarPlus;
            bool minusDown = triggersSet.HotbarMinus;
            int offset = 0;
            if (plusDown && !_hotbarPlusWasDown)
                offset++;
            if (minusDown && !_hotbarMinusWasDown)
                offset--;

            _hotbarPlusWasDown = plusDown;
            _hotbarMinusWasDown = minusDown;

            if (!Main.inFancyUI && !Main.ingameOptionsWindow)
                offset += PlayerInput.ScrollWheelDelta / -120;

            triggersSet.HotbarPlus = false;
            triggersSet.HotbarMinus = false;

            // An open TmodGUI window keeps the wheel for its own lists.
            if (TmodGUI.IsOpen)
                return;

            if (offset == 0)
                return;

            architect.CycleToolbarTool(offset);
            PlayerInput.ScrollWheelDelta = 0;
            PlayerInput.LockVanillaMouseScroll(nameof(ArchitectModePlayer));
        }

        /// <summary>Clears hotbar edge memory so a held key does not fire when Architect Mode reopens.</summary>
        private void ClearHotbarEdgeState()
        {
            // --- Mark every hotbar slot as not held for the next rising-edge check.

            for (int i = 0; i < _hotbarWasDown.Length; i++)
                _hotbarWasDown[i] = false;

            _hotbarPlusWasDown = false;
            _hotbarMinusWasDown = false;
        }
    }
}
