using System;
using System.Collections.Generic;
using Terraria.ModLoader.IO;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Compat;

namespace TheArchitectsBlueprintMod.Core.Layers
{
    /// <summary>Draws one payload entity overlay using preview context and origin-cell frames.</summary>
    internal delegate bool TryDrawEntityPreview(in PreviewEntityDrawArgs args);

    /// <summary>Named TileEntity preview handler, typically wrapping a shared draw strategy.</summary>
    internal readonly struct EntityPreviewHandler
    {
        public TryDrawEntityPreview? TryDraw { get; init; }
    }

    /// <summary>Inputs for drawing a payload entity at its captured origin cell.</summary>
    internal readonly struct PreviewEntityDrawArgs
    {
        public PreviewDrawContext Ctx { get; init; }
        public PayloadEntity Entity { get; init; }
        public PayloadCell OriginCell { get; init; }
        public int RelX { get; init; }
        public int RelY { get; init; }
    }

    /// <summary>Resolves payload TileEntity overlays from FullName, tag shape, or a generic Draw fallback.</summary>
    internal static class EntityPreviewResolver
    {
        private static readonly Dictionary<string, EntityPreviewHandler> ByName = new(StringComparer.Ordinal)
        {
            [PayloadEntityNames.ItemFrame] = new() { TryDraw = EntityPreviewStrategies.TryDrawItemOverlay },
            [PayloadEntityNames.WeaponsRack] = new() { TryDraw = EntityPreviewStrategies.TryDrawItemOverlay },
            [PayloadEntityNames.FoodPlatter] = new() { TryDraw = EntityPreviewStrategies.TryDrawItemOverlay },
            [PayloadEntityNames.DisplayDoll] = new() { TryDraw = EntityPreviewStrategies.TryDrawPlayerDoll },
            [PayloadEntityNames.HatRack] = new() { TryDraw = EntityPreviewStrategies.TryDrawPlayerDoll },
        };

        /// <summary>Draws rich content when possible, otherwise a type marker; rich draws get a companion type marker.</summary>
        public static bool TryDraw(in PreviewEntityDrawArgs args)
        {
            // --- Content first; type marker labels rich overlays and stands alone when content is absent.

            string fullName = args.Entity.FullName;
            if (string.IsNullOrEmpty(fullName))
                return false;

            if (TryDrawContentOverlay(in args))
                return EntityPreviewStrategies.TryDrawTypeMarker(in args, soleMarker: false);

            return EntityPreviewStrategies.TryDrawTypeMarker(in args, soleMarker: true);
        }

        /// <summary>Attempts named, tag-shape, or generic TE content drawing without origin markers.</summary>
        private static bool TryDrawContentOverlay(in PreviewEntityDrawArgs args)
        {
            // --- Chests/signs have no content overlay; dolls use ByName only (not a bare items tag).

            string fullName = args.Entity.FullName;
            if (fullName == PayloadEntityNames.Chest || fullName == PayloadEntityNames.Sign)
                return false;

            if (ByName.TryGetValue(fullName, out EntityPreviewHandler handler) && handler.TryDraw is not null)
                return handler.TryDraw(in args);

            TagCompound? data = args.Entity.Data;
            if (data is { Count: > 0 }
                && data.ContainsKey("item")
                && EntityPreviewStrategies.TryDrawItemOverlay(in args))
            {
                return true;
            }

            // Only claimed Terraria (or future adapter) FullNames may ConstructFromBase and LoadData.
            if (!CompatibilityRegistry.Claims(fullName))
                return false;

            return EntityPreviewStrategies.TryDrawGenericTileEntity(in args);
        }
    }
}
