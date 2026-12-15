using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.ModLoader;

namespace TheArchitectsBlueprintMod.Core.Architect
{
    /// <summary>Shared inventory switch for one Hand of Creation bonus.</summary>
    public abstract class HandCreationBuilderToggle : BuilderToggle
    {
        /// <summary>Localization key under BuilderToggles, without the On or Off suffix.</summary>
        protected abstract string LocalizationKey { get; }

        /// <summary>Shows the switch while the Hand is worn or the Blueprint has been used.</summary>
        public override bool Active() =>
            Main.LocalPlayer.GetModPlayer<ArchitectModePlayer>().CanAccessArchitectGui;

        /// <summary>Returns the on or off label for this switch.</summary>
        public override string DisplayValue()
        {
            // --- State 0 is on, matching the vanilla builder toggles.
            string state = CurrentState == 0 ? "On" : "Off";
            return Language.GetTextValue($"Mods.TheArchitectsBlueprintMod.BuilderToggles.{LocalizationKey}.{state}");
        }

        /// <summary>Grays the icon while the bonus is switched off.</summary>
        public override bool Draw(SpriteBatch spriteBatch, ref BuilderToggleDrawParams drawParams)
        {
            // --- Tint like the vanilla toggles, and fit the item sprite in the row.

            // Full color while on. Gray while off.
            drawParams.Color = CurrentState == 0 ? Color.White : new Color(127, 127, 127);

            // Shrink the item sprite to the vanilla toggle size.
            int largest = System.Math.Max(drawParams.Texture.Width, drawParams.Texture.Height);
            if (largest > 16)
                drawParams.Scale = 16f / largest;

            return true;
        }
    }

    /// <summary>Inventory switch for the Hand of Creation reach bonus.</summary>
    public sealed class HandReachBuilderToggle : HandCreationBuilderToggle
    {
        public override string Texture => "Terraria/Images/Item_2215";

        protected override string LocalizationKey => "HandReach";

        // Directly under the paint sprayer. Pickup then sits under this one.
        public override Position OrderPosition => new After(BuilderToggle.AutoPaint);
    }

    /// <summary>Inventory switch for the Hand of Creation item-pickup bonus.</summary>
    public sealed class HandMagnetBuilderToggle : HandCreationBuilderToggle
    {
        public override string Texture => "Terraria/Images/Item_5010";

        protected override string LocalizationKey => "HandMagnet";

        // Under reach and above the wire icons, whichever toggle is registered first.
        public override Position OrderPosition => new Before(BuilderToggle.RedWireVisibility);
    }
}
