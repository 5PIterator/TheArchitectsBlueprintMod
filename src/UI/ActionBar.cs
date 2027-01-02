using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.Capture;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Architect;
using TheArchitectsBlueprintMod.UI.Style;
using static TheArchitectsBlueprintMod.Core.ToolActionManager;

namespace TheArchitectsBlueprintMod.UI
{
    /// <summary>Architect Mode action bar: tool slots, map, settings, and exit.</summary>
    internal sealed class ActionBar
    {
        internal const int ButtonCount = 8;
        internal const int Copy = 0;
        internal const int Paste = 1;
        internal const int Reset = 2;
        internal const int PinSet = 3;
        internal const int IncludeExclude = 4;
        internal const int Map = 5;
        internal const int Settings = 6;
        internal const int Exit = 7;

        private const int ButtonSize = 42;
        private const int ButtonSpacing = 46;
        private const int OriginX = 24;
        private const int OriginY = 24;
        private const string IconsRoot = "Content/Icons/ActionBar";

        private static readonly string[] IconPaths =
        [
            "Content/Icons/ActionBar/Copy",
            "Content/Icons/ActionBar/Paste",
            "Content/Icons/ActionBar/Reset",
            "Content/Icons/ActionBar/PIN",
            "Content/Icons/ActionBar/Include",
            "",
            ArchitectSystem.SettingsIconPath,
            "Content/Icons/ActionBar/EXIT",
        ];

        /// <summary>Action-bar icon paths to preload with the rest of Architect Mode chrome.</summary>
        internal static readonly string[] PreloadIconPaths =
        [
            "Content/Icons/ActionBar/PIN",
            "Content/Icons/ActionBar/SET",
            "Content/Icons/ActionBar/Include",
            "Content/Icons/ActionBar/Exclude",
            "Content/Icons/ActionBar/Copy",
            "Content/Icons/ActionBar/Paste",
            "Content/Icons/ActionBar/Reset",
            ArchitectSystem.SettingsIconPath,
            "Content/Icons/ActionBar/EXIT",
        ];

        private int _hoveredIndex = -1;

        /// <summary>Remembered PIN/SET side. False is pin.</summary>
        private bool _pinSetIsSet;

        /// <summary>Remembered INC/EXC side. False is include.</summary>
        private bool _inclusionIsExclude;

        /// <summary>True when the pointer is over an action-bar slot.</summary>
        internal bool IsHovered => _hoveredIndex >= 0;

        /// <summary>Clears remembered PIN/SET and INCLUDE/EXCLUDE pair sides.</summary>
        internal void ResetPairMemory()
        {
            // --- Session open and tests start from the primary side of each pair.

            _pinSetIsSet = false;
            _inclusionIsExclude = false;
        }

        /// <summary>Clears hover state when the session ends.</summary>
        internal void ResetHover()
        {
            // --- Drop the last hovered slot so a closed session does not keep a stale hit.

            _hoveredIndex = -1;
        }

        /// <summary>Hit-tests action-bar slots and activates the hovered button on a fresh click.</summary>
        internal bool Update(bool uiClicked)
        {
            // --- Walk the slots in UI space, claim the pointer on a hit, and run the click path.

            _hoveredIndex = -1;

            Point mouse = new(Main.mouseX, Main.mouseY);
            for (int i = 0; i < ButtonCount; i++)
            {
                if (!GetButtonRect(i).Contains(mouse))
                    continue;

                _hoveredIndex = i;
                Main.LocalPlayer.mouseInterface = true;
                Main.instance.MouseText(GetTooltip(i));

                if (uiClicked && IsButtonEnabled(i))
                {
                    ActivateButton(i);
                    Main.mouseLeftRelease = false;
                }

                return true;
            }

            return false;
        }

        /// <summary>Draws each action-bar slot in the current UI-scale sprite batch.</summary>
        internal void Draw()
        {
            // --- Draw each slot as a blueprint plate, then the icon and a disabled mark.

            for (int i = 0; i < ButtonCount; i++)
            {
                Rectangle rect = GetButtonRect(i);
                bool hovered = i == _hoveredIndex;
                bool enabled = IsButtonEnabled(i);
                bool selected = IsButtonSelected(i);

                BlueprintButtonChrome.Draw(rect, hovered, selected, enabled);
                DrawButtonIcon(i, rect, hovered && enabled);

                if (!enabled)
                    Main.spriteBatch.Draw(TextureAssets.Cd.Value, rect, Color.White * 0.65f);
            }
        }

        /// <summary>Activates an action-bar slot from a hotbar key when the session owns input.</summary>
        internal void TryActivateHotkey(int index)
        {
            // --- Ignore the opening frame, then run the same path an action-bar click uses.

            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            if (!architect.Active || architect.JustActivated || Main.inFancyUI)
                return;

            if (index < 0 || index >= ButtonCount || !IsButtonEnabled(index))
                return;

            ActivateButton(index);
        }

        /// <summary>Moves the action-bar tool selection by <paramref name="offset"/> slots.</summary>
        internal void CycleTool(int offset)
        {
            // --- Wrap across COPY, PASTE, RESET, PIN/SET, and INCLUDE/EXCLUDE. Utility slots stay click-only.

            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            if (!architect.Active || architect.JustActivated || Main.inFancyUI || offset == 0)
                return;

            const int toolCount = 5;
            int current = architect.SelectedAction switch
            {
                ToolAction.COPY => Copy,
                ToolAction.PASTE => Paste,
                ToolAction.RESET => Reset,
                ToolAction.PIN or ToolAction.SET => PinSet,
                ToolAction.INCLUDE or ToolAction.EXCLUDE => IncludeExclude,
                _ => Copy
            };
            int next = current + offset;
            next %= toolCount;
            if (next < 0)
                next += toolCount;

            // Pair slots restore the stored side. Direct tools write SelectedAction.
            architect.SelectedAction = next switch
            {
                Paste => ToolAction.PASTE,
                Reset => ToolAction.RESET,
                PinSet => _pinSetIsSet ? ToolAction.SET : ToolAction.PIN,
                IncludeExclude => _inclusionIsExclude ? ToolAction.EXCLUDE : ToolAction.INCLUDE,
                _ => ToolAction.COPY
            };
            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        /// <summary>Runs the action assigned to an action-bar slot.</summary>
        private void ActivateButton(int index)
        {
            // --- Map slots to utilities, remembered tool pairs, or session exit.

            SoundEngine.PlaySound(SoundID.MenuTick);
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();

            switch (index)
            {
                case Copy:
                    architect.SelectedAction = ToolAction.COPY;
                    break;
                case Paste:
                    architect.SelectedAction = ToolAction.PASTE;
                    break;
                case Reset:
                    architect.SelectedAction = ToolAction.RESET;
                    break;
                case PinSet:
                    SelectRememberedPair(architect, ref _pinSetIsSet, ToolAction.PIN, ToolAction.SET);
                    break;
                case IncludeExclude:
                    SelectRememberedPair(architect, ref _inclusionIsExclude, ToolAction.INCLUDE, ToolAction.EXCLUDE);
                    break;
                case Map:
                    Main.mapFullscreen = !Main.mapFullscreen;
                    break;
                case Settings:
                    BlueprintCommands.OpenArchitectSettings();
                    break;
                case Exit:
                    architect.Toggle(false);
                    Main.blockMouse = true;
                    Main.mouseLeftRelease = false;
                    break;
            }
        }

        /// <summary>Selects a remembered tool, or flips that memory when the pair is already the active tool.</summary>
        private static void SelectRememberedPair(ArchitectSystem architect, ref bool alternate, ToolAction primary, ToolAction secondary)
        {
            // --- A click on the active pair flips the stored side. Any other click restores the stored side.

            bool pairActive = architect.SelectedAction == primary || architect.SelectedAction == secondary;
            if (pairActive)
                alternate = !alternate;

            architect.SelectedAction = alternate ? secondary : primary;
        }

        /// <summary>Returns whether an action-bar slot can be used this frame.</summary>
        private static bool IsButtonEnabled(int index)
        {
            // --- Camera Mode owns the screen. The map button also follows vanilla's map-disabled rule.

            if (CaptureManager.Instance.Active)
                return false;

            if (index == Map)
                return Main.mapEnabled;

            return true;
        }

        /// <summary>Returns whether an action-bar slot matches the selected tool.</summary>
        private static bool IsButtonSelected(int index)
        {
            // --- Utility slots never show selected chrome. Tool slots follow SelectedAction.

            ToolAction selected = ModContent.GetInstance<ArchitectSystem>().SelectedAction;
            return index switch
            {
                Copy => selected == ToolAction.COPY,
                Paste => selected == ToolAction.PASTE,
                Reset => selected == ToolAction.RESET,
                PinSet => selected is ToolAction.PIN or ToolAction.SET,
                IncludeExclude => selected is ToolAction.INCLUDE or ToolAction.EXCLUDE,
                _ => false
            };
        }

        /// <summary>Returns tooltip text for an action-bar slot.</summary>
        private string GetTooltip(int index)
        {
            // --- Map button uses Camera Mode's vanilla lines, including the disabled reason.

            if (index == Map)
            {
                string text = Main.mapFullscreen ? Lang.inter[109].Value : Lang.inter[108].Value;
                if (!Main.mapEnabled)
                    text += "\n" + Lang.inter[114].Value;

                return text;
            }

            return index switch
            {
                Copy => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.ActionBar.Copy"),
                Paste => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.ActionBar.Paste"),
                Reset => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.ActionBar.Reset"),
                PinSet => Language.GetTextValue(_pinSetIsSet
                    ? "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.ActionBar.Set"
                    : "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.ActionBar.Pin"),
                IncludeExclude => Language.GetTextValue(_inclusionIsExclude
                    ? "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.ActionBar.Exclude"
                    : "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.ActionBar.Include"),
                Settings => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.ActionBar.Settings"),
                Exit => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.ActionBar.Exit"),
                _ => string.Empty
            };
        }

        /// <summary>Draws the icon for one action-bar slot.</summary>
        private void DrawButtonIcon(int index, Rectangle rect, bool hovered)
        {
            // --- Inset the icon inside the slot and brighten it while hovered.

            const int inset = 8;
            Rectangle iconRect = new(rect.X + inset, rect.Y + inset, rect.Width - inset * 2, rect.Height - inset * 2);
            float alpha = hovered ? 1f : 0.85f;

            if (index == Map)
            {
                // Camera Mode shows MapIcon 0 while the fullscreen map is open, and MapIcon 4 while it is closed.
                int iconIndex = Main.mapFullscreen ? 0 : 4;
                Texture2D mapIcon = TextureAssets.MapIcon[iconIndex].Value;
                Vector2 center = new(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f);
                Main.spriteBatch.Draw(
                    mapIcon,
                    center,
                    null,
                    Color.White * alpha,
                    0f,
                    mapIcon.Size() / 2f,
                    1f,
                    SpriteEffects.None,
                    0f);
                return;
            }

            Texture2D? icon = TryGetIconTexture(index);
            if (icon is null)
                return;

            Main.spriteBatch.Draw(icon, iconRect, Color.White * alpha);
        }

        /// <summary>Loads the icon for an action-bar slot, swapping remembered pair sides.</summary>
        private Texture2D? TryGetIconTexture(int index)
        {
            // --- Resolve the slot icon, swapping each combined slot to its remembered side.

            if (index < 0 || index >= IconPaths.Length)
                return null;

            if (IconPaths[index].Length == 0)
                return null;

            string? swapped = index switch
            {
                PinSet when _pinSetIsSet => $"{IconsRoot}/SET",
                IncludeExclude when _inclusionIsExclude => $"{IconsRoot}/Exclude",
                _ => null
            };
            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            if (swapped is not null)
                return architect.TryGetIconTexture(swapped);

            return architect.TryGetIconTexture(IconPaths[index]);
        }

        /// <summary>Returns the UI rectangle for an action-bar slot.</summary>
        private static Rectangle GetButtonRect(int index) =>
            new(OriginX + ButtonSpacing * index, OriginY, ButtonSize, ButtonSize);
    }
}
