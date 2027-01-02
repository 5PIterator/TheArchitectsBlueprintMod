using System.ComponentModel;
using Terraria;
using Terraria.ModLoader.Config;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Config
{
    /// <summary>Hard paste footprint caps. Exceeding one rejects the paste.</summary>
    public sealed class PasteLimitsSettings
    {
        [DefaultValue(200)]
        [Range(1, 2000)]
        public int MaxPasteWidth = 200;

        [DefaultValue(200)]
        [Range(1, 2000)]
        public int MaxPasteHeight = 200;

        [DefaultValue(5000)]
        [Range(1, 500000)]
        public int VolumeLimit = 5000;
    }

    /// <summary>Hard paste execution caps shared by operations on this world.</summary>
    public sealed class OperationLimitsSettings
    {
        [DefaultValue(8)]
        [Range(1, 512)]
        public int ServerOperationLimit = 8;

        [DefaultValue(1)]
        [Range(1, 128)]
        public int PlayerOperationLimit = 1;

        [DefaultValue(512)]
        [Range(1, 512)]
        public int MaxPhaseTickSize = 512;

        [DefaultValue(64)]
        [Range(1, 512)]
        public int MaxConcurrentArrows = 64;

        [DefaultValue(4096)]
        [Range(1, 16384)]
        public int MaxTilesPerCategory = 4096;
    }

    /// <summary>Hard copy and paste reach and map-exploration rules.</summary>
    public sealed class ReachLimitsSettings
    {
        [DefaultValue(5000)]
        [Range(0, 99999)]
        public int PasteReach = 5000;

        [DefaultValue(true)]
        public bool ExploredTilesOnly = true;
    }

    /// <summary>Server-side hard paste limits. Exceeding one rejects the paste.</summary>
    public sealed class LimitsConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ServerSide;

        [Header("PasteLimits")]
        public PasteLimitsSettings Paste = new();

        [Header("OperationLimits")]
        public OperationLimitsSettings Operation = new();

        [Header("ReachLimits")]
        public ReachLimitsSettings Reach = new();

        public override void OnChanged()
        {
            // --- After host sync, refresh local guard overlays against the new reach and reveal limits.

            if (Main.dedServ || Main.gameMenu || Main.LocalPlayer is not { active: true } player)
                return;

            BlueprintGuard.RefreshOrClearForLocalPlayer(player);
        }
    }
}
