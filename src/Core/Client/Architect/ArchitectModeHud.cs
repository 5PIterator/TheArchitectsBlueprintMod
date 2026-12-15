using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.UI;

namespace TheArchitectsBlueprintMod.Core.Architect
{
    /// <summary>Suppresses vanilla HUD layers during Architect Mode and anchors the equip-page entry tab.</summary>
    internal static class ArchitectModeHud
    {
        // DrawInventory / DrawPageIcons. Capture's top-left is screenWidth - 162 + 82 - 48 - 48.
        private const int VanillaPageIconStride = 48;
        private const int VanillaCaptureIconOffsetFromRight = 176;
        private const int VanillaPageIconSize = 32;
        private const int VanillaEquipmentRowTop = 174;
        private const int VanillaPageIconRowLift = 32;
        private const int VanillaMapOverlayPush = 256;
        private const int VanillaShortScreenHeight = 950;
        private const int VanillaShownAccessoryBase = 8;
        private const int VanillaAccessorySlotsBeforeSqueeze = 9;
        private const float VanillaAccessorySlotPitch = 56f;

        /// <summary>Vanilla interface layers skipped after Camera Mode draws (same HUD elements hidden).</summary>
        private static readonly string[] SuppressedLayerNames =
        [
            "Vanilla: Resource Bars",
            "Vanilla: Inventory",
            "Vanilla: Info Accessories Bar",
            "Vanilla: Settings Button",
            "Vanilla: Hotbar",
            "Vanilla: Builder Accessories Bar",
            "Vanilla: Radial Hotbars",
            "Vanilla: Map / Minimap",
            "Vanilla: Entity Health Bars",
            "Vanilla: Invasion Progress Bars",
            "Vanilla: NPC / Sign Dialog",
            "Vanilla: Player Chat",
            "Vanilla: Cursor",
            "Vanilla: Mouse Item / NPC Head",
            "Vanilla: Interact Item Icon",
            "Vanilla: Mouse Over",
        ];

        /// <summary>Disables vanilla HUD layers that Camera Mode skips while Architect Mode is active.</summary>
        public static void ApplyLayerSuppression(List<GameInterfaceLayer> layers, bool active)
        {
            // --- Match Camera Mode: hide hotbar, resource bars, minimap, etc.; keep mod overlays at Mouse Text.

            if (!active)
                return;

            for (int i = 0; i < layers.Count; i++)
            {
                if (!ShouldSuppressLayer(layers[i].Name))
                    continue;

                layers[i].Active = false;
            }
        }

        /// <summary>Returns the fourth inventory page slot, one stride left of Capture.</summary>
        public static Rectangle GetEntryTabRect()
        {
            // --- Copy DrawPageIcons' row, then step one stride left of Capture.

            PlayerInput.SetZoom_UI();

            // Overlay minimap pushes the equipment column down, then clamps so that column still fits.
            int mapPush = 0;
            if (Main.mapEnabled && !Main.mapFullscreen && Main.mapStyle == 1)
            {
                mapPush = VanillaMapOverlayPush;
                int pushLimit = Main.instance.RecommendedEquipmentAreaPushUp;
                if (mapPush + pushLimit > Main.screenHeight)
                    mapPush = Main.screenHeight - pushLimit;
            }

            // Eight slots, plus demon heart and master-mode extras. Short screens then drop one pitch per slot past nine.
            int rowTop = VanillaEquipmentRowTop + mapPush;
            int shownSlots = VanillaShownAccessoryBase + Main.LocalPlayer.GetAmountOfExtraAccessorySlotsToShow();
            if (Main.screenHeight < VanillaShortScreenHeight && shownSlots > VanillaAccessorySlotsBeforeSqueeze)
                rowTop -= (int)(VanillaAccessorySlotPitch * Main.inventoryScale * (shownSlots - VanillaAccessorySlotsBeforeSqueeze));

            int x = Main.screenWidth - VanillaCaptureIconOffsetFromRight - VanillaPageIconStride;
            int y = rowTop - VanillaPageIconRowLift;
            return new Rectangle(x, y, VanillaPageIconSize, VanillaPageIconSize);
        }

        private static bool ShouldSuppressLayer(string layerName)
        {
            foreach (string suppressed in SuppressedLayerNames)
            {
                if (layerName.Equals(suppressed, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
    }
}
