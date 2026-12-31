using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.UI.TmodGUI;
using TheArchitectsBlueprintMod.UI.TmodGUI.Widgets;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>Shared payload utilities for the projection toolbox and other UI, outside gesture routing.</summary>
    public static class BlueprintCommands
    {
        /// <summary>Resolves a usable projection from the frontmost blueprint, copying a defined selection when needed.</summary>
        public static bool TryEnsureProjection(out Projection? projection)
        {
            // --- Prefer an existing projection; otherwise copy a defined selection into a new one.

            projection = null;

            // Reuse the frontmost defined projection when one is already available.
            Blueprint? target = ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection();
            if (target is Projection existing && existing.IsDefined)
            {
                projection = existing;
                return true;
            }

            // Only a defined selection can be promoted into a projection.
            if (target is not Selection selection || !selection.IsDefined)
                return false;

            Player player = Main.LocalPlayer;
            if (player is not { active: true } || player.dead)
                return false;

            // Guard the selection tiles before copying them into a projection.
            BlueprintGuard.RefreshClientGuardMasks(player, skipWhenPasteActive: false);

            if (!BlueprintGuard.TryValidateIncludedTiles(player, selection, out var failure))
            {
                BlueprintGuard.NotifyCopyBlocked(failure);
                return false;
            }

            projection = ModContent.GetInstance<ProjectionSystem>().NewProjection(player, selection);
            return projection is not null;
        }

        /// <summary>Opens the browser on the requested tab, or closes it when that tab is already showing.</summary>
        public static void OpenBrowser(BrowserTab tab)
        {
            // --- Toggle the matching tab, switch an open window, or open a new session.

            if (TmodGUI.GetActiveWidget() is TmodPayloadBrowserWidget browser)
            {
                if (browser.CurrentTab == tab)
                {
                    TmodGUI.Close();
                    return;
                }

                SoundEngine.PlaySound(SoundID.MenuTick);
                browser.ShowTab(tab);
                return;
            }

            if (!TryEnsureProjection(out Projection? projection) || projection is null)
            {
                // A selection that failed to copy already reported its own block reason.
                if (ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection() is not Selection)
                {
                    Main.NewText(
                        Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.NoProjectionSelected"),
                        Color.Orange);
                }

                return;
            }

            SoundEngine.PlaySound(SoundID.MenuTick);
            TmodPayloadBrowserWidget.Open(projection, tab);
        }

        /// <summary>True when the payload browser is open on the requested tab.</summary>
        public static bool IsBrowserTabOpen(BrowserTab tab)
        {
            // --- Read the open widget tab when the browser is the active window.
            return TmodGUI.GetActiveWidget() is TmodPayloadBrowserWidget browser && browser.CurrentTab == tab;
        }

        /// <summary>Opens Architect settings, or closes that window when it is already open.</summary>
        public static void OpenArchitectSettings()
        {
            // --- Leave the fullscreen map so the TmodGUI panel can draw, then toggle the widget.

            Main.mapFullscreen = false;
            SoundEngine.PlaySound(SoundID.MenuTick);
            TmodArchitectSettingsWidget.Open();
        }

        /// <summary>Toggles cut-from-source on the frontmost projection, capturing from a selection when needed.</summary>
        public static void ToggleCut()
        {
            // --- Resolve a projection, then flip CutSource when the payload allows it.

            if (!TryEnsureProjection(out Projection? projection) || projection is null)
            {
                // A selection that failed to copy already reported its own block reason.
                if (ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection() is not Selection)
                {
                    Main.NewText(
                        Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.NoProjectionSelected"),
                        Color.Orange);
                }

                return;
            }

            if (!projection.ToggleCut())
            {
                Main.NewText(
                    Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.NoPayload"),
                    Color.Orange);
                return;
            }

            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        /// <summary>True when the frontmost defined projection currently clears its source on paste.</summary>
        public static bool IsFrontmostCutEnabled()
        {
            // --- Read CutSource from the frontmost defined projection when one exists.

            Blueprint? target = ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection();
            return target is Projection { IsDefined: true, CutSource: true };
        }
    }
}
