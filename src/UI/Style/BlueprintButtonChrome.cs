using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using TheArchitectsBlueprintMod.Utils;

namespace TheArchitectsBlueprintMod.UI.Style
{
    /// <summary>Draws a blueprint control plate in screen pixels.</summary>
    internal static class BlueprintButtonChrome
    {
        /// <summary>Fills a button with blueprint blue and strokes a white highlight inside its edges.</summary>
        public static void Draw(Rectangle rect, bool hovered, bool selected, bool enabled)
        {
            // --- Pick the plate and the line, then fill and stroke inside the hit rectangle.

            Color fill = Theme.BlueprintFill;
            if (hovered && enabled)
                fill = Theme.BlueprintFillHover;
            if (selected && enabled)
                fill = Theme.BlueprintFillSelected;
            if (!enabled)
                fill *= 0.5f;

            Color line = Theme.BlueprintHighlight;
            if (!enabled)
                line *= 0.35f;
            else if (!selected && !hovered)
                line *= 0.55f;

            int thickness = selected && enabled ? 2 : 1;
            Texture2D pixel = ModUtils.DummyTexture;
            Main.spriteBatch.Draw(pixel, rect, fill);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), line);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), line);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), line);
            Main.spriteBatch.Draw(pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), line);
        }
    }
}
