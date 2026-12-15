#if DEBUG
#nullable enable

using System;

namespace TheArchitectsBlueprintMod.Debug
{
    /// <summary>Sides of a chamber subject that receive a one-cell support strip. Default is none.</summary>
    [Flags]
    internal enum SupportSide
    {
        None = 0,
        Left = 1,
        Right = 2,
        Top = 4,
        Bottom = 8,
    }
}
#endif
