using System.ComponentModel;
using Terraria;
using Terraria.ModLoader.Config;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Phases;

namespace TheArchitectsBlueprintMod.Config
{
    /// <summary>Empty Operation preference group reserved for later client pacing settings.</summary>
    public sealed class PhasePreferenceOperation
    {
    }

    /// <summary>Empty Strategy preference group reserved for later client behavior settings.</summary>
    public sealed class PhasePreferenceStrategy
    {
    }

    /// <summary>Empty Required preference group reserved for later client requirement settings.</summary>
    public sealed class PhasePreferenceRequired
    {
    }

    /// <summary>Client Plan strategy preference sent with paste requests when Policy allows it.</summary>
    public sealed class PlanPreferenceStrategy
    {
        [DefaultValue(ClearStyle.Transparent)]
        public ClearStyle Style = ClearStyle.Transparent;
    }

    /// <summary>Client Clear strategy preference sent with paste requests when Policy allows it.</summary>
    public sealed class ClearPreferenceStrategy
    {
        [DefaultValue(ClearItemDropStyle.Void)]
        public ClearItemDropStyle ItemDrop = ClearItemDropStyle.Void;
    }

    /// <summary>Client Place requirement preference sent with paste requests when Policy allows it.</summary>
    public sealed class PlacePreferenceRequired
    {
        [DefaultValue(false)]
        public bool RetryOnMissingItems;

        [DefaultValue(false)]
        public bool RetryOnInvalidPlacement;
    }

    /// <summary>Client Plan preferences grouped by Operation, Strategy, and Required.</summary>
    public sealed class PlanPhasePreference
    {
        [Expand(false)]
        public PhasePreferenceOperation Operation = new();

        [Expand(true)]
        public PlanPreferenceStrategy Strategy = new();

        [Expand(false)]
        public PhasePreferenceRequired Required = new();
    }

    /// <summary>Client Clear preferences grouped by Operation, Strategy, and Required.</summary>
    public sealed class ClearPhasePreference
    {
        [Expand(false)]
        public PhasePreferenceOperation Operation = new();

        [Expand(true)]
        public ClearPreferenceStrategy Strategy = new();

        [Expand(false)]
        public PhasePreferenceRequired Required = new();
    }

    /// <summary>Client Cut preferences grouped by Operation, Strategy, and Required.</summary>
    public sealed class CutPhasePreference
    {
        [Expand(false)]
        public PhasePreferenceOperation Operation = new();

        [Expand(false)]
        public PhasePreferenceStrategy Strategy = new();

        [Expand(false)]
        public PhasePreferenceRequired Required = new();
    }

    /// <summary>Client Place preferences grouped by Operation, Strategy, and Required.</summary>
    public sealed class PlacePhasePreference
    {
        [Expand(false)]
        public PhasePreferenceOperation Operation = new();

        [Expand(false)]
        public PhasePreferenceStrategy Strategy = new();

        [Expand(true)]
        public PlacePreferenceRequired Required = new();
    }

    /// <summary>Client Sweep preferences grouped by Operation, Strategy, and Required.</summary>
    public sealed class SweepPhasePreference
    {
        [Expand(false)]
        public PhasePreferenceOperation Operation = new();

        [Expand(false)]
        public PhasePreferenceStrategy Strategy = new();

        [Expand(false)]
        public PhasePreferenceRequired Required = new();
    }

    /// <summary>Client phase preferences for Plan, Clear, Cut, Place, and Sweep.</summary>
    public sealed class PhasePreferencesConfig
    {
        [Expand(false)]
        public PlanPhasePreference Plan = new();

        [Expand(false)]
        public ClearPhasePreference Clear = new();

        [Expand(false)]
        public CutPhasePreference Cut = new();

        [Expand(false)]
        public PlacePhasePreference Place = new();

        [Expand(false)]
        public SweepPhasePreference Sweep = new();
    }

    /// <summary>Client arrow flight preferences for paste projectiles.</summary>
    public sealed class ArrowPreferences
    {
        [DefaultValue(48)]
        [Range(10, 600)]
        public int Speed = 48;

        [DefaultValue(2.5f)]
        [Range(0.5f, 48f)]
        public float MinSpeed = 2.5f;

        [DefaultValue(24f)]
        [Range(1f, 96f)]
        public float MaxSpeed = 24f;
    }

    /// <summary>Client-only paste overlay debug visuals.</summary>
    public sealed class OverlayDebugPreferences
    {
        [DefaultValue(false)]
        public bool RectBorders;
    }

    /// <summary>Client-only projection world-preview quality preferences.</summary>
    public sealed class PreviewDebugPreferences
    {
        [DefaultValue(true)]
        public bool UseCachedBlit = true;

        [DefaultValue(false)]
        public bool NearbyOnly;

        [DefaultValue(48)]
        [Range(8, 200)]
        public int NearbyRadiusTiles = 48;
    }

    /// <summary>Client-only debug and preview preferences.</summary>
    public sealed class DebugPreferencesConfig
    {
        [Expand(false)]
        public OverlayDebugPreferences Overlay = new();

        [Expand(false)]
        public PreviewDebugPreferences Preview = new();
    }

    /// <summary>Client-side paste preferences carried with each paste request. Policy decides which are honored.</summary>
    public sealed class PreferencesConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        [Header("PhasePreferences")]
        public PhasePreferencesConfig Phases = new();

        [Header("ArrowPreferences")]
        public ArrowPreferences Arrow = new();

        [Header("DebugPreferences")]
        public DebugPreferencesConfig Debug = new();

        public override void OnChanged()
        {
            // --- Refresh or clear guard overlays when local preference changes can affect later paste checks.

            if (Main.gameMenu || Main.LocalPlayer is not { active: true } player)
                return;

            BlueprintGuard.RefreshOrClearForLocalPlayer(player);
        }
    }
}
