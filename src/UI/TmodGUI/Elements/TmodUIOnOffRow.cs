using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.Localization;
using Terraria.UI;
using TheArchitectsBlueprintMod.UI.Style;

namespace TheArchitectsBlueprintMod.UI.TmodGUI.Elements
{
    /// <summary>Capture-style settings row: optional icon, left label, right On/Off, click to flip.</summary>
    public sealed class TmodUIOnOffRow : UIElement
    {
        private const float RowHeight = 20f;
        private const float IconSize = 16f;

        private readonly UIText _label;
        private readonly UIText _value;
        private readonly Asset<Texture2D>? _icon;
        private bool _on;
        private bool _hovered;

        public TmodUIOnOffRow(string label, bool initialOn, Asset<Texture2D>? icon = null)
        {
            // --- Build a full-width Capture row with optional icon and On/Off value text.

            _on = initialOn;
            _icon = icon;

            Width.Set(0f, 1f);
            Height.Set(RowHeight, 0f);

            float labelLeft = icon != null ? IconSize + Theme.Spacing : 0f;
            _label = new UIText(label, 0.9f)
            {
                TextColor = Theme.PrimaryText,
                Left = new StyleDimension(labelLeft, 0f),
                VAlign = 0.5f,
                TextOriginX = 0f,
                TextOriginY = 0.5f,
                IgnoresMouseInteraction = true
            };
            Append(_label);

            _value = new UIText(FormatValue(initialOn), 0.9f)
            {
                TextColor = Theme.PrimaryText,
                HAlign = 1f,
                VAlign = 0.5f,
                TextOriginX = 1f,
                TextOriginY = 0.5f,
                IgnoresMouseInteraction = true
            };
            Append(_value);

            OnLeftClick += (_, _) =>
            {
                On = !On;
                SoundEngine.PlaySound(SoundID.MenuTick);
                Changed?.Invoke(this, EventArgs.Empty);
            };
        }

        /// <summary>True when the row is On (builderAccStatus 0).</summary>
        public bool On
        {
            get => _on;
            set
            {
                if (_on == value)
                    return;

                _on = value;
                _value.SetText(FormatValue(value));
                ApplyVisualState();
            }
        }

        public event EventHandler? Changed;

        public override void Update(GameTime gameTime)
        {
            // --- Track hover so DrawSelf can gold the Capture-style text.

            base.Update(gameTime);
            _hovered = ContainsPoint(Main.MouseScreen);
            ApplyVisualState();
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            // --- Draw the optional item icon, dimmed while the row is Off.

            base.DrawSelf(spriteBatch);
            if (_icon?.Value is not Texture2D texture)
                return;

            CalculatedStyle dims = GetDimensions();
            float scale = IconSize / Math.Max(texture.Width, texture.Height);
            Vector2 position = new(
                dims.X + (IconSize - texture.Width * scale) * 0.5f,
                dims.Y + (dims.Height - texture.Height * scale) * 0.5f);
            Color tint = _on ? Color.White : new Color(127, 127, 127);
            if (_hovered)
                tint = Color.Lerp(tint, Color.Gold, 0.35f);

            spriteBatch.Draw(texture, position, null, tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        /// <summary>Applies Capture gold hover and dimmed Off-state text.</summary>
        private void ApplyVisualState()
        {
            // --- Gold while hovered; otherwise white when On and gray when Off.

            Color color = _hovered
                ? Color.Gold
                : _on ? Theme.PrimaryText : Theme.DisabledText;
            _label.TextColor = color;
            _value.TextColor = color;
        }

        /// <summary>Returns localized On or Off for the value column.</summary>
        private static string FormatValue(bool on) =>
            Language.GetTextValue(on
                ? "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Settings.On"
                : "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Settings.Off");
    }
}
