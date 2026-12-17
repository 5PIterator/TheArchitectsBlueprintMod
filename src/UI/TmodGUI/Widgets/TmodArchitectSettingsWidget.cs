using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using TheArchitectsBlueprintMod.Core.Architect;
using TheArchitectsBlueprintMod.UI.Style;
using TheArchitectsBlueprintMod.UI.TmodGUI.Elements;

namespace TheArchitectsBlueprintMod.UI.TmodGUI.Widgets
{
    /// <summary>Architect Mode preferences window; Hand of Creation effect toggles first, paste prefs later.</summary>
    public sealed class TmodArchitectSettingsWidget : TmodWidgetBase
    {
        private enum HandEffect
        {
            Reach,
            Magnet,
            Stool
        }

        private const float SectionIconSize = 18f;

        private TmodWindowPanel _window = null!;
        private TmodUIOnOffRow _reachRow = null!;
        private TmodUIOnOffRow _magnetRow = null!;
        private TmodUIOnOffRow _stoolRow = null!;
        private bool _syncingToggles;

        /// <summary>Opens the settings window, or closes it when it is already the active widget.</summary>
        public static void Open()
        {
            // --- Toggle closed when already open; otherwise show a fresh settings panel.

            if (Main.dedServ)
                return;

            if (TmodGUI.GetActiveWidget() is TmodArchitectSettingsWidget)
            {
                TmodGUI.Close();
                return;
            }

            TmodGUI.Show(new TmodArchitectSettingsWidget());
        }

        protected override void Build()
        {
            // --- Title bar, left-aligned Hand section, then Capture-style On/Off rows with icons.

            _window = new TmodWindowPanel
            {
                PaddingLeft = Theme.Padding,
                PaddingRight = Theme.Padding,
                PaddingTop = Theme.Padding,
                PaddingBottom = Theme.Padding
            };
            TmodLayout.CenterInParent(_window, Theme.SettingsWindowWidth, Theme.SettingsWindowHeight);
            Append(_window);

            var toolbar = TmodLayout.CreateHorizontalStack();
            toolbar.OverflowHidden = true;
            TmodLayout.FillWidth(toolbar, Theme.TitleHeight, 0f);
            _window.Append(toolbar);

            float closeSize = TmodUIAssets.RequestTexture(TmodUIAssets.Shared.SearchCancelPath).Value?.Width
                ?? Theme.BrowserToolbarIconSize;

            var title = new UIText(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Settings.Title"),
                0.9f)
            {
                TextColor = Theme.PrimaryText,
                VAlign = 0.5f,
                TextOriginY = 0.5f,
                IgnoresMouseInteraction = true
            };
            title.Width.Set(Theme.SettingsWindowWidth - Theme.Padding * 2f - closeSize - Theme.Spacing, 0f);
            title.Height.Set(Theme.TitleHeight, 0f);
            toolbar.Append(title);
            toolbar.AppendGrow();

            var closeButton = new TmodUIImageButton(
                closeSize,
                closeSize,
                TmodFrameStyle.Icon(
                    TmodUIAssets.Shared.SearchCancelPath,
                    TmodUIAssets.Bestiary.ButtonBorderPath,
                    inactiveAlpha: 1f),
                "X",
                RequestClose);
            toolbar.Append(closeButton);

            float bodyTop = Theme.TitleHeight + Theme.Spacing;
            float bodyWidth = Theme.SettingsWindowWidth - Theme.Padding * 2f;
            float bodyHeight = Theme.SettingsWindowHeight - Theme.Padding * 2f - bodyTop;

            var body = TmodLayout.CreateVerticalStack(Theme.Spacing);
            TmodLayout.AnchorTopLeft(body, 0f, bodyTop, bodyWidth, bodyHeight);
            _window.Append(body);

            body.Append(BuildSectionHeader(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Settings.HandEffects"),
                TextureAssets.Item[ItemID.HandOfCreation]));

            body.Append(new TmodUISeparator());

            _reachRow = AppendEffectRow(
                body,
                "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Settings.HandReach",
                TextureAssets.Item[ItemID.ExtendoGrip],
                HandEffect.Reach);

            _magnetRow = AppendEffectRow(
                body,
                "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Settings.HandMagnet",
                TextureAssets.Item[ItemID.TreasureMagnet],
                HandEffect.Magnet);

            _stoolRow = AppendEffectRow(
                body,
                "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Settings.HandStool",
                TextureAssets.Item[ItemID.PortableStool],
                HandEffect.Stool);

            SyncTogglesFromPlayer();
        }

        public override void Update(GameTime gameTime)
        {
            // --- Keep On/Off rows aligned with builderAccStatus while the window stays open.

            base.Update(gameTime);
            SyncTogglesFromPlayer();
        }

        /// <summary>Adds one Capture-style Hand effect row and binds it to builderAccStatus.</summary>
        private TmodUIOnOffRow AppendEffectRow(
            TmodStackPanel body,
            string labelKey,
            Asset<Texture2D> icon,
            HandEffect effect)
        {
            // --- Create the row, append it, and write back when the player flips On/Off.

            var row = new TmodUIOnOffRow(Language.GetTextValue(labelKey), IsEffectOn(effect), icon);
            row.Changed += (_, _) => WriteEffect(effect, row.On);
            body.Append(row);
            return row;
        }

        /// <summary>Builds a left-aligned section header with a small item icon.</summary>
        private static UIElement BuildSectionHeader(string text, Asset<Texture2D> icon)
        {
            // --- Icon + secondary label in one row, matching categorized toggle lists.

            var row = new UIElement();
            row.Width.Set(0f, 1f);
            row.Height.Set(Theme.BrowserStatusHeight + 2f, 0f);

            Texture2D iconTexture = icon.Value;
            var iconElement = new UIImage(icon)
            {
                ImageScale = SectionIconSize / Math.Max(iconTexture.Width, iconTexture.Height),
                VAlign = 0.5f,
                IgnoresMouseInteraction = true
            };
            iconElement.Width.Set(SectionIconSize, 0f);
            iconElement.Height.Set(SectionIconSize, 0f);
            row.Append(iconElement);

            var label = new UIText(text, 0.85f)
            {
                TextColor = Theme.SecondaryText,
                Left = new StyleDimension(SectionIconSize + Theme.Spacing, 0f),
                VAlign = 0.5f,
                TextOriginY = 0.5f,
                IgnoresMouseInteraction = true
            };
            row.Append(label);
            return row;
        }

        /// <summary>Copies builderAccStatus into the On/Off rows without rewriting the player.</summary>
        private void SyncTogglesFromPlayer()
        {
            // --- Skip while a click is writing, then mirror 0-as-on into each row.

            if (_syncingToggles)
                return;

            _syncingToggles = true;
            try
            {
                _reachRow.On = IsEffectOn(HandEffect.Reach);
                _magnetRow.On = IsEffectOn(HandEffect.Magnet);
                _stoolRow.On = IsEffectOn(HandEffect.Stool);
            }
            finally
            {
                _syncingToggles = false;
            }
        }

        /// <summary>Writes one Hand effect switch into builderAccStatus (0 on, 1 off).</summary>
        private void WriteEffect(HandEffect effect, bool enabled)
        {
            // --- Ignore echo from Sync, then store the matching builder toggle slot.

            if (_syncingToggles)
                return;

            Player player = Main.LocalPlayer;
            if (player is null)
                return;

            player.builderAccStatus[ToggleType(effect)] = enabled ? 0 : 1;
        }

        /// <summary>True when the matching Hand effect builder toggle is on.</summary>
        private static bool IsEffectOn(HandEffect effect)
        {
            // --- State 0 is on, matching vanilla builder toggles.

            Player player = Main.LocalPlayer;
            if (player is null)
                return true;

            return player.builderAccStatus[ToggleType(effect)] == 0;
        }

        /// <summary>Returns the ModContent type index for a Hand effect switch.</summary>
        private static int ToggleType(HandEffect effect) => effect switch
        {
            HandEffect.Reach => ModContent.GetInstance<HandReachBuilderToggle>().Type,
            HandEffect.Magnet => ModContent.GetInstance<HandMagnetBuilderToggle>().Type,
            HandEffect.Stool => ModContent.GetInstance<HandStoolBuilderToggle>().Type,
            _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, null)
        };
    }
}
