using Microsoft.Xna.Framework;

namespace TheArchitectsBlueprintMod.UI.Style
{
    /// <summary>
    /// Single source of truth for overlay colors across all Architect's Blueprint systems.
    /// Colors map to the gem/material theme (PIN=diamond, SET=sapphire,
    /// CPY=aquamarine, INC=topaz, EXC=amber, CUT=ruby, PST=emerald, RST=obsidian).
    /// </summary>
    public static class Palette
    {
        /// <summary>White — pin point A, drawn as that corner of the selection.</summary>
        public static readonly Color PinAColor = Color.White;

        /// <summary>Sapphire blue — pin point B marker (SET action).</summary>
        public static readonly Color PinBColor = new(15, 82, 186);

        /// <summary>Aquamarine sky blue — projection/copy target border (CPY action).</summary>
        public static readonly Color ProjectionCopyColor = new(64, 156, 255);

        /// <summary>Ruby red — CUT toggle accent. The projection target keeps <see cref="ProjectionCopyColor"/>.</summary>
        public static readonly Color ProjectionCutColor = new(200, 20, 60);

        /// <summary>Red — source area border when cut-from-source is active.</summary>
        public static readonly Color ProjectionSourceCutColor = new(220, 50, 50);

        /// <summary>Light brown — inventory container outline.</summary>
        public static readonly Color InventoryOutlineColor = new(139, 69, 19);

        /// <summary>Emerald green — paste / PST action tint.</summary>
        public static readonly Color PasteColor = new(80, 200, 120);

        /// <summary>Light red — clear phase overlay tint.</summary>
        public static readonly Color ClearPhaseColor = new(255, 100, 100);

        /// <summary>Light blue — place phase overlay tint.</summary>
        public static readonly Color PlacePhaseColor = new(100, 180, 255);

        /// <summary>Topaz yellow — INCLUDE rectangle gesture preview.</summary>
        public static readonly Color IncludePreviewColor = new(255, 200, 0);

        /// <summary>Amber orange — EXCLUDE rectangle gesture preview.</summary>
        public static readonly Color ExcludePreviewColor = new(255, 140, 0);

        /// <summary>Obsidian gray — RESET action tint.</summary>
        public static readonly Color ResetColor = new(80, 80, 80);

        /// <summary>Bright cyan — projection targeted by payload import/export UI.</summary>
        public static readonly Color PayloadIoHighlightColor = new(0, 220, 255);

        /// <summary>Capture-style idle selection frame (Camera Mode silver).</summary>
        public static readonly Color CaptureFrameIdle = Color.Silver;

        /// <summary>Capture-style hovered selection edge. SET only.</summary>
        public static readonly Color CaptureFrameHover = Color.White;

        /// <summary>Dark outline for corner grips.</summary>
        public static readonly Color HandleOutlineColor = new(0, 0, 0, 160);
    }
}
