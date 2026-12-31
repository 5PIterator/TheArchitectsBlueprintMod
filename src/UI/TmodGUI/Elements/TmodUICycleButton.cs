using System;
using Microsoft.Xna.Framework;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;
using TheArchitectsBlueprintMod.UI.Style;

namespace TheArchitectsBlueprintMod.UI.TmodGUI.Elements
{
    /// <summary>Wide Bestiary icon button with left-aligned value text.</summary>
    public sealed class TmodUICycleButton : TmodButtonChrome
    {
        private readonly UIText _label;

        public TmodUICycleButton(
            string value,
            string? hoverText,
            Action? onClick,
            string iconTexturePath,
            float? widthOverride = null,
            float? heightOverride = null)
            : base(
                widthOverride ?? Theme.BrowserToolbarDropdownWidth,
                heightOverride ?? Theme.BrowserToolbarHeight,
                TmodFrameStyle.ButtonBorder(wide: true),
                hoverText,
                onClick)
        {
            // --- Draw the wide Bestiary frame, then the icon and value text.
            var icon = new UIImage(TmodUIAssets.RequestTexture(iconTexturePath))
            {
                IgnoresMouseInteraction = true,
                Left = new StyleDimension(6f, 0f),
                VAlign = 0.5f
            };
            ContentHost.Append(icon);

            _label = new UIText(value, 0.8f)
            {
                TextColor = Theme.PrimaryText,
                Left = new StyleDimension(34f, 0f),
                Top = new StyleDimension(2f, 0f),
                VAlign = 0.5f,
                TextOriginX = 0f,
                TextOriginY = 0.5f,
                IgnoresMouseInteraction = true
            };
            ContentHost.Append(_label);
        }

        /// <summary>Legacy constructor for non-icon cycle buttons using wide border chrome.</summary>
        public TmodUICycleButton(
            string value,
            string? hoverText,
            Action? onClick,
            float width,
            float height = Theme.BrowserToolbarButtonSize)
            : base(
                width,
                height,
                TmodFrameStyle.ButtonBorder(wide: true),
                hoverText,
                onClick)
        {
            _label = new UIText(value, 0.8f)
            {
                TextColor = Theme.PrimaryText,
                Left = new StyleDimension(8f, 0f),
                Top = new StyleDimension(2f, 0f),
                VAlign = 0.5f,
                TextOriginX = 0f,
                TextOriginY = 0.5f,
                IgnoresMouseInteraction = true
            };
            ContentHost.Append(_label);
        }

        /// <summary>Updates the visible cycle value text.</summary>
        public void SetValue(string value) => _label.SetText(value);
    }
}
