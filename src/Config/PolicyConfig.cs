using System.ComponentModel;
using Terraria;
using Terraria.ModLoader.Config;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Phases;

namespace TheArchitectsBlueprintMod.Config
{
    /// <summary>Host Operation defaults and the Allow Preferences gate for one paste phase.</summary>
    public sealed class PhasePolicyOperation
    {
        [DefaultValue(true)]
        public bool Enabled = true;

        [DefaultValue(100)]
        [Range(1, 512)]
        public int TickSize = 100;

        [DefaultValue(100)]
        [Range(0, 5000)]
        public int TickSpeed = 100;

        [DefaultValue(true)]
        public bool AllowPreferences = true;
    }

    /// <summary>Empty Strategy policy group reserved for later host behavior settings.</summary>
    public sealed class EmptyPhasePolicyStrategy
    {
        [DefaultValue(true)]
        public bool AllowPreferences = true;
    }

    /// <summary>Empty Required policy group reserved for later host requirement settings.</summary>
    public sealed class EmptyPhasePolicyRequired
    {
        [DefaultValue(true)]
        public bool AllowPreferences = true;
    }

    /// <summary>Plan strategy defaults that control how clear and place task queues are built.</summary>
    public sealed class PlanPolicyStrategy
    {
        [DefaultValue(ClearStyle.Transparent)]
        public ClearStyle Style = ClearStyle.Transparent;

        [DefaultValue(true)]
        public bool AllowPreferences = true;
    }

    /// <summary>Clear strategy defaults that control item handling while tiles are destroyed.</summary>
    public sealed class ClearPolicyStrategy
    {
        [DefaultValue(ClearItemDropStyle.Void)]
        public ClearItemDropStyle ItemDrop = ClearItemDropStyle.Void;

        [DefaultValue(true)]
        public bool EntityItems = true;

        [DefaultValue(true)]
        public bool AllowPreferences = true;
    }

    /// <summary>Cut strategy defaults.</summary>
    public sealed class CutPolicyStrategy
    {
        [DefaultValue(false)]
        public bool EnableCutPasteProcess;

        [DefaultValue(true)]
        public bool AllowPreferences = true;
    }

    /// <summary>Place strategy defaults that modify how placement runs.</summary>
    public sealed class PlacePolicyStrategy
    {
        [DefaultValue(PlaceStyle.Place)]
        public PlaceStyle Style = PlaceStyle.Place;

        [DefaultValue(true)]
        public bool EntityItems = true;

        [DefaultValue(true)]
        public bool AllowPreferences = true;
    }

    /// <summary>Clear requirement defaults for mana spent per successful tile.</summary>
    public sealed class ClearPolicyRequired
    {
        [DefaultValue(1)]
        [Range(0, 100)]
        public int ManaPerTile = 1;

        [DefaultValue(true)]
        public bool AllowPreferences = true;
    }

    /// <summary>Place requirement defaults for items, retries, and mana.</summary>
    public sealed class PlacePolicyRequired
    {
        [DefaultValue(true)]
        public bool RequireItems = true;

        [DefaultValue(false)]
        public bool RetryOnMissingItems;

        [DefaultValue(false)]
        public bool RetryOnInvalidPlacement;

        [DefaultValue(1)]
        [Range(0, 100)]
        public int ManaPerTile = 1;

        [DefaultValue(true)]
        public bool AllowPreferences = true;
    }

    /// <summary>Plan-phase execution policy.</summary>
    public sealed class PlanPhasePolicyConfig
    {
        [Expand(true)]
        public PhasePolicyOperation Operation = new()
        {
            Enabled = true,
            TickSize = 50,
            TickSpeed = 0,
        };

        [Expand(true)]
        public PlanPolicyStrategy Strategy = new();

        [Expand(false)]
        public EmptyPhasePolicyRequired Required = new();

        /// <summary>Builds the runtime Plan policy from host Operation defaults and the resolved strategy.</summary>
        public PastePhasePolicy<PlanPhaseStrategy> ToPolicy(in PlanPhaseStrategy strategy) => new()
        {
            Active = Operation.Enabled,
            TickSize = Operation.TickSize,
            TickSpeed = Operation.TickSpeed,
            Strategy = strategy,
        };
    }

    /// <summary>Clear-phase execution policy.</summary>
    public sealed class ClearPhasePolicyConfig
    {
        [Expand(true)]
        public PhasePolicyOperation Operation = new();

        [Expand(true)]
        public ClearPolicyStrategy Strategy = new();

        [Expand(true)]
        public ClearPolicyRequired Required = new();

        /// <summary>Builds the runtime Clear policy from host Operation defaults and the resolved strategy.</summary>
        public PastePhasePolicy<ClearPhaseStrategy> ToPolicy(in ClearPhaseStrategy strategy) => new()
        {
            Active = Operation.Enabled,
            TickSize = Operation.TickSize,
            TickSpeed = Operation.TickSpeed,
            Strategy = strategy,
        };
    }

    /// <summary>Cut-phase execution policy.</summary>
    public sealed class CutPhasePolicyConfig
    {
        [Expand(true)]
        public PhasePolicyOperation Operation = new();

        [Expand(true)]
        public CutPolicyStrategy Strategy = new();

        [Expand(false)]
        public EmptyPhasePolicyRequired Required = new();

        /// <summary>Builds the runtime Cut policy from host Operation defaults and the resolved strategy.</summary>
        public PastePhasePolicy<CutPhaseStrategy> ToPolicy(in CutPhaseStrategy strategy) => new()
        {
            Active = Operation.Enabled,
            TickSize = Operation.TickSize,
            TickSpeed = Operation.TickSpeed,
            Strategy = strategy,
        };
    }

    /// <summary>Place-phase execution policy.</summary>
    public sealed class PlacePhasePolicyConfig
    {
        [Expand(true)]
        public PhasePolicyOperation Operation = new();

        [Expand(true)]
        public PlacePolicyStrategy Strategy = new();

        [Expand(true)]
        public PlacePolicyRequired Required = new();

        /// <summary>Builds the runtime Place policy from host Operation defaults and the resolved strategy.</summary>
        public PastePhasePolicy<PlacePhaseStrategy> ToPolicy(in PlacePhaseStrategy strategy) => new()
        {
            Active = Operation.Enabled,
            TickSize = Operation.TickSize,
            TickSpeed = Operation.TickSpeed,
            Strategy = strategy,
        };
    }

    /// <summary>Sweep-phase execution policy. Host-only footprint blit that skips Place when active.</summary>
    public sealed class SweepPhasePolicyConfig
    {
        [Expand(true)]
        public PhasePolicyOperation Operation = new()
        {
            Enabled = false,
            TickSize = 512,
            TickSpeed = 0,
        };

        [Expand(false)]
        public EmptyPhasePolicyStrategy Strategy = new();

        [Expand(false)]
        public EmptyPhasePolicyRequired Required = new();

        /// <summary>Builds the runtime Sweep policy from host Operation defaults.</summary>
        public PastePhasePolicy<SweepPhaseStrategy> ToPolicy() => new()
        {
            Active = Operation.Enabled,
            TickSize = Operation.TickSize,
            TickSpeed = Operation.TickSpeed,
            Strategy = default,
        };
    }

    /// <summary>Per-phase paste policy: plan, clear, cut, place, and sweep.</summary>
    public sealed class PhasePolicyConfig
    {
        [Expand(false)]
        public PlanPhasePolicyConfig Plan = new();

        [Expand(false)]
        public ClearPhasePolicyConfig Clear = new();

        [Expand(false)]
        public CutPhasePolicyConfig Cut = new();

        [Expand(false)]
        public PlacePhasePolicyConfig Place = new();

        [Expand(false)]
        public SweepPhasePolicyConfig Sweep = new();
    }

    /// <summary>Per-layer toggles for paste task building. When false, that layer is not identified and generates no clear/place tasks.</summary>
    public sealed class LayerPolicySettings
    {
        [DefaultValue(true)] public bool Wall = true;
        [DefaultValue(true)] public bool Block = true;
        [DefaultValue(true)] public bool Falling = true;
        [DefaultValue(true)] public bool Frame = true;
        [DefaultValue(true)] public bool Entity = true;
        [DefaultValue(true)] public bool Custom = true;
        [DefaultValue(true)] public bool Paint = true;
        [DefaultValue(true)] public bool Wiring = true;
        [DefaultValue(true)] public bool Detail = true;
        [DefaultValue(true)] public bool Fluid = true;
        [DefaultValue(true)] public bool Unknown = true;
    }

    /// <summary>Per-handler toggles for attributed custom sub-layers.</summary>
    public sealed class CustomLayerPolicySettings
    {
        [DefaultValue(true)] public bool Plant = true;
        [DefaultValue(true)] public bool Vine = true;
        [DefaultValue(true)] public bool Tree = true;
    }

    /// <summary>Main pipeline layer toggles and attributed custom sub-layer toggles.</summary>
    public sealed class LayerPolicyConfig
    {
        [Expand(false)]
        public LayerPolicySettings MainLayers = new();

        [Expand(false)]
        public CustomLayerPolicySettings CustomLayers = new();
    }

    /// <summary>Authoritative server paste policy: phase defaults, Allow Preferences gates, and layer toggles.</summary>
    public sealed class PolicyConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ServerSide;

        [Header("PhasePolicy")]
        public PhasePolicyConfig Phases = new();

        [Header("LayerPolicy")]
        public LayerPolicyConfig LayerPolicy = new();

        public override void OnChanged()
        {
            // --- After host sync, refresh local guard overlays against the new server gates.

            if (Main.dedServ || Main.gameMenu || Main.LocalPlayer is not { active: true } player)
                return;

            BlueprintGuard.RefreshOrClearForLocalPlayer(player);
        }

        /// <summary>Whether task building should run identification for the paste layer with the given <c>Layer.Id</c>.</summary>
        public bool IsLayerIdentificationEnabled(string layerId)
        {
            // --- Map each layer id onto the matching Main or Custom toggle.

            var mainLayers = LayerPolicy.MainLayers;
            var customLayers = LayerPolicy.CustomLayers;
            return layerId switch
            {
                "Wall" => mainLayers.Wall,
                "Block" => mainLayers.Block,
                "Falling" => mainLayers.Falling,
                "Frame" => mainLayers.Frame,
                "Entity" => mainLayers.Entity,
                "Custom" => mainLayers.Custom,
                "Plant" => customLayers.Plant,
                "Vine" => customLayers.Vine,
                "Tree" => customLayers.Tree,
                "Paint" => mainLayers.Paint,
                "Wiring" => mainLayers.Wiring,
                "Detail" => mainLayers.Detail,
                "Fluid" => mainLayers.Fluid,
                "Unknown" => mainLayers.Unknown,
                _ => true,
            };
        }
    }
}
