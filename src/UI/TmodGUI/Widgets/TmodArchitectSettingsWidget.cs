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
        private const float SectionIconSize = 18f;

        private TmodWindowPanel _window = null!;
        private TmodUIOnOffRow _reachRow = null!;
        private TmodUIOnOffRow _magnetRow = null!;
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

            _reachRow = new TmodUIOnOffRow(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Settings.HandReach"),
                IsEffectOn(reach: true),
                TextureAssets.Item[ItemID.BrickLayer]);
            _reachRow.Changed += (_, _) => WriteEffect(reach: true, _reachRow.On);
            body.Append(_reachRow);

            _magnetRow = new TmodUIOnOffRow(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Settings.HandMagnet"),
                IsEffectOn(reach: false),
                TextureAssets.Item[ItemID.TreasureMagnet]);
            _magnetRow.Changed += (_, _) => WriteEffect(reach: false, _magnetRow.On);
            body.Append(_magnetRow);

            SyncTogglesFromPlayer();
        }

        public override void Update(GameTime gameTime)
        {
            // --- Keep On/Off rows aligned with builderAccStatus while the window stays open.

            base.Update(gameTime);
            SyncTogglesFromPlayer();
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
                _reachRow.On = IsEffectOn(reach: true);
                _magnetRow.On = IsEffectOn(reach: false);
            }
            finally
            {
                _syncingToggles = false;
            }
        }

        /// <summary>Writes one Hand effect switch into builderAccStatus (0 on, 1 off).</summary>
        private void WriteEffect(bool reach, bool enabled)
        {
            // --- Ignore echo from Sync, then store the matching builder toggle slot.

            if (_syncingToggles)
                return;

            Player player = Main.LocalPlayer;
            if (player is null)
                return;

            player.builderAccStatus[ToggleType(reach)] = enabled ? 0 : 1;
        }

        /// <summary>True when the matching Hand effect builder toggle is on.</summary>
        private static bool IsEffectOn(bool reach)
        {
            // --- State 0 is on, matching vanilla builder toggles.

            Player player = Main.LocalPlayer;
            if (player is null)
                return true;

            return player.builderAccStatus[ToggleType(reach)] == 0;
        }

        /// <summary>Returns the ModContent type index for reach or magnet.</summary>
        private static int ToggleType(bool reach) =>
            reach
                ? ModContent.GetInstance<HandReachBuilderToggle>().Type
                : ModContent.GetInstance<HandMagnetBuilderToggle>().Type;
    }
}
