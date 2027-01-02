#if DEBUG
#nullable enable

using System;
using System.Collections;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core.Phases;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>
    /// Test Fixture node that pins every paste-related ModConfig field for Case runs, then restores.
    /// Covers PreferencesConfig, PolicyConfig, and LimitsConfig.
    /// </summary>
    internal static class PasteConfigFixture
    {
        /// <summary>
        /// Applies <paramref name="profile"/> for the duration of <paramref name="body"/>, then restores.
        /// </summary>
        public static IEnumerator RunWith(
            PasteConfigProfile profile,
            IEnumerator body,
            ITestCaseReporter reporter,
            string caseTag)
        {
            // --- Snapshot, apply, assert the profile stuck, pump the body, then assert the snapshot returned.

            PreferencesConfig client = ModContent.GetInstance<PreferencesConfig>();
            PolicyConfig policy = ModContent.GetInstance<PolicyConfig>();
            LimitsConfig limits = ModContent.GetInstance<LimitsConfig>();
            ConfigSnapshot previous = Snapshot(client, policy, limits);

            return Workflow.Run(
                reporter,
                caseTag,
                body,
                precondition: () => null,
                forward: () => Apply(profile, client, policy, limits),
                setupPostcondition: () => DescribeProfileMismatch(profile, client, policy, limits),
                teardown: () => Restore(client, policy, limits, previous),
                restorationPostcondition: () =>
                    Snapshot(client, policy, limits).Equals(previous) ? null : "Paste ModConfig was not restored.");
        }

        private static ConfigSnapshot Snapshot(
            PreferencesConfig client,
            PolicyConfig policy,
            LimitsConfig limits) =>
            new(
                SnapshotClient(client),
                SnapshotPolicy(policy),
                SnapshotLimits(limits));

        private static void Apply(
            PasteConfigProfile profile,
            PreferencesConfig client,
            PolicyConfig policy,
            LimitsConfig limits)
        {
            // --- Every field is assigned; no ModConfig value is left at the player's prior setting.

            bool retry = profile == PasteConfigProfile.RetryOnMissing;
            bool reach = profile == PasteConfigProfile.ReachClamped;
            ApplyLimitsDefaults(limits, reach);
            ApplyPolicyDefaults(policy, retry);
            ApplyClientDefaults(client, retry);
        }

        /// <summary>Returns why the live config does not match the profile, or null when it does.</summary>
        private static string? DescribeProfileMismatch(
            PasteConfigProfile profile,
            PreferencesConfig client,
            PolicyConfig policy,
            LimitsConfig limits)
        {
            // --- Check the fields each profile exists to pin.

            if (limits.Operation.PlayerOperationLimit != 1)
                return "PlayerOperationLimit was not pinned to 1.";

            bool expectRetry = profile == PasteConfigProfile.RetryOnMissing;
            if (client.Phases.Place.Required.RetryOnMissingItems != expectRetry)
                return $"Place retries expected {expectRetry}.";

            if (policy.Phases.Clear.Required.ManaPerTile != 0)
                return "Clear mana per tile was not pinned to 0.";
            if (policy.Phases.Place.Required.ManaPerTile != 0)
                return "Place mana per tile was not pinned to 0.";

            if (profile == PasteConfigProfile.ReachClamped)
            {
                if (limits.Reach.PasteReach != 16)
                    return "Paste Reach was not 16.";
                if (limits.Paste.VolumeLimit != 1)
                    return "Volume limit was not tightened to 1.";
            }
            else if (limits.Reach.PasteReach != 0)
            {
                return "Paste Reach was not unlimited.";
            }

            return null;
        }

        private static void ApplyLimitsDefaults(LimitsConfig limits, bool reachClamped)
        {
            limits.Paste.MaxPasteWidth = 200;
            limits.Paste.MaxPasteHeight = 200;
            limits.Paste.VolumeLimit = reachClamped ? 1 : 5000;
            limits.Operation.PlayerOperationLimit = 1;
            limits.Operation.ServerOperationLimit = 8;
            limits.Operation.MaxPhaseTickSize = 512;
            limits.Operation.MaxTilesPerCategory = 4096;
            limits.Operation.MaxConcurrentArrows = 64;
            limits.Reach.PasteReach = reachClamped ? 16 : 0;
            limits.Reach.ExploredTilesOnly = false;
        }

        private static void ApplyPolicyDefaults(PolicyConfig policy, bool retryOnMissingItems)
        {
            PlanPhasePolicyConfig plan = policy.Phases.Plan;
            plan.Operation.Enabled = true;
            plan.Operation.TickSize = 50;
            plan.Operation.TickSpeed = 0;
            plan.Operation.AllowPreferences = true;
            plan.Strategy.Style = ClearStyle.Transparent;
            plan.Strategy.AllowPreferences = true;
            plan.Required.AllowPreferences = true;

            ClearPhasePolicyConfig clear = policy.Phases.Clear;
            clear.Operation.Enabled = true;
            clear.Operation.TickSize = 100;
            clear.Operation.TickSpeed = 0;
            clear.Operation.AllowPreferences = true;
            clear.Strategy.ItemDrop = ClearItemDropStyle.Void;
            clear.Strategy.EntityItems = true;
            clear.Strategy.AllowPreferences = true;
            clear.Required.ManaPerTile = 0;
            clear.Required.AllowPreferences = true;

            CutPhasePolicyConfig cut = policy.Phases.Cut;
            cut.Operation.Enabled = true;
            cut.Operation.TickSize = 100;
            cut.Operation.TickSpeed = 0;
            cut.Operation.AllowPreferences = true;
            cut.Strategy.EnableCutPasteProcess = false;
            cut.Strategy.AllowPreferences = true;
            cut.Required.AllowPreferences = true;

            PlacePhasePolicyConfig place = policy.Phases.Place;
            place.Operation.Enabled = true;
            place.Operation.TickSize = 100;
            place.Operation.TickSpeed = 0;
            place.Operation.AllowPreferences = true;
            place.Strategy.Style = PlaceStyle.Place;
            place.Strategy.EntityItems = true;
            place.Strategy.AllowPreferences = true;
            place.Required.RequireItems = true;
            place.Required.RetryOnMissingItems = retryOnMissingItems;
            place.Required.RetryOnInvalidPlacement = false;
            place.Required.ManaPerTile = 0;
            place.Required.AllowPreferences = true;

            SweepPhasePolicyConfig sweep = policy.Phases.Sweep;
            sweep.Operation.Enabled = false;
            sweep.Operation.TickSize = 512;
            sweep.Operation.TickSpeed = 0;
            sweep.Operation.AllowPreferences = true;
            sweep.Strategy.AllowPreferences = true;
            sweep.Required.AllowPreferences = true;

            LayerPolicySettings main = policy.LayerPolicy.MainLayers;
            main.Wall = true;
            main.Block = true;
            main.Falling = true;
            main.Frame = true;
            main.Entity = true;
            main.Custom = true;
            main.Paint = true;
            main.Wiring = true;
            main.Detail = true;
            main.Fluid = true;
            main.Unknown = true;

            CustomLayerPolicySettings custom = policy.LayerPolicy.CustomLayers;
            custom.Plant = true;
            custom.Vine = true;
            custom.Tree = true;
        }

        private static void ApplyClientDefaults(PreferencesConfig client, bool retryOnMissingItems)
        {
            // --- Chamber Cases must not depend on a tight copy/paste reach radius.

            client.Phases.Plan.Strategy.Style = ClearStyle.Transparent;
            client.Phases.Clear.Strategy.ItemDrop = ClearItemDropStyle.Void;
            client.Phases.Place.Required.RetryOnMissingItems = retryOnMissingItems;
            client.Phases.Place.Required.RetryOnInvalidPlacement = false;
            client.Arrow.Speed = 48;
            client.Arrow.MinSpeed = 2.5f;
            client.Arrow.MaxSpeed = 24f;
            client.Debug.Overlay.RectBorders = false;
        }

        private static void Restore(
            PreferencesConfig client,
            PolicyConfig policy,
            LimitsConfig limits,
            ConfigSnapshot previous)
        {
            RestoreClient(client, previous.Client);
            RestorePolicy(policy, previous.Policy);
            RestoreLimits(limits, previous.Limits);
        }

        private static ClientSnapshot SnapshotClient(PreferencesConfig client) =>
            new(
                client.Phases.Plan.Strategy.Style,
                client.Phases.Clear.Strategy.ItemDrop,
                client.Phases.Place.Required.RetryOnMissingItems,
                client.Phases.Place.Required.RetryOnInvalidPlacement,
                client.Arrow.Speed,
                client.Arrow.MinSpeed,
                client.Arrow.MaxSpeed,
                client.Debug.Overlay.RectBorders);

        private static void RestoreClient(PreferencesConfig client, ClientSnapshot s)
        {
            client.Phases.Plan.Strategy.Style = s.PlanStyle;
            client.Phases.Clear.Strategy.ItemDrop = s.ClearItemDrop;
            client.Phases.Place.Required.RetryOnMissingItems = s.RetryOnMissingItems;
            client.Phases.Place.Required.RetryOnInvalidPlacement = s.RetryOnInvalidPlacement;
            client.Arrow.Speed = s.ArrowSpeed;
            client.Arrow.MinSpeed = s.ArrowMinSpeed;
            client.Arrow.MaxSpeed = s.ArrowMaxSpeed;
            client.Debug.Overlay.RectBorders = s.OverlayRectBorders;
        }

        private static LimitsSnapshot SnapshotLimits(LimitsConfig limits) =>
            new(
                limits.Paste.MaxPasteWidth,
                limits.Paste.MaxPasteHeight,
                limits.Paste.VolumeLimit,
                limits.Operation.PlayerOperationLimit,
                limits.Reach.ExploredTilesOnly,
                limits.Reach.PasteReach,
                limits.Operation.ServerOperationLimit,
                limits.Operation.MaxPhaseTickSize,
                limits.Operation.MaxTilesPerCategory,
                limits.Operation.MaxConcurrentArrows);

        private static void RestoreLimits(LimitsConfig limits, LimitsSnapshot s)
        {
            limits.Paste.MaxPasteWidth = s.MaxPasteWidth;
            limits.Paste.MaxPasteHeight = s.MaxPasteHeight;
            limits.Paste.VolumeLimit = s.VolumeLimit;
            limits.Operation.PlayerOperationLimit = s.PlayerOperationLimit;
            limits.Reach.ExploredTilesOnly = s.ExploredTilesOnly;
            limits.Reach.PasteReach = s.PasteReach;
            limits.Operation.ServerOperationLimit = s.ServerOperationLimit;
            limits.Operation.MaxPhaseTickSize = s.MaxPhaseTickSize;
            limits.Operation.MaxTilesPerCategory = s.MaxTilesPerCategory;
            limits.Operation.MaxConcurrentArrows = s.MaxConcurrentArrows;
        }

        private static PolicySnapshot SnapshotPolicy(PolicyConfig policy) =>
            new(
                policy.Phases.Plan.Operation.Enabled,
                policy.Phases.Plan.Operation.TickSize,
                policy.Phases.Plan.Operation.TickSpeed,
                policy.Phases.Plan.Strategy.Style,
                policy.Phases.Plan.Strategy.AllowPreferences,
                policy.Phases.Clear.Operation.Enabled,
                policy.Phases.Clear.Operation.TickSize,
                policy.Phases.Clear.Operation.TickSpeed,
                policy.Phases.Clear.Strategy.ItemDrop,
                policy.Phases.Clear.Strategy.EntityItems,
                policy.Phases.Clear.Strategy.AllowPreferences,
                policy.Phases.Clear.Required.ManaPerTile,
                policy.Phases.Cut.Operation.Enabled,
                policy.Phases.Cut.Operation.TickSize,
                policy.Phases.Cut.Operation.TickSpeed,
                policy.Phases.Cut.Strategy.EnableCutPasteProcess,
                policy.Phases.Place.Operation.Enabled,
                policy.Phases.Place.Operation.TickSize,
                policy.Phases.Place.Operation.TickSpeed,
                policy.Phases.Place.Required.RequireItems,
                policy.Phases.Place.Required.RetryOnMissingItems,
                policy.Phases.Place.Required.RetryOnInvalidPlacement,
                policy.Phases.Place.Strategy.Style,
                policy.Phases.Place.Strategy.EntityItems,
                policy.Phases.Place.Required.AllowPreferences,
                policy.Phases.Place.Required.ManaPerTile,
                policy.Phases.Sweep.Operation.Enabled,
                policy.Phases.Sweep.Operation.TickSize,
                policy.Phases.Sweep.Operation.TickSpeed,
                policy.LayerPolicy.MainLayers.Wall,
                policy.LayerPolicy.MainLayers.Block,
                policy.LayerPolicy.MainLayers.Falling,
                policy.LayerPolicy.MainLayers.Frame,
                policy.LayerPolicy.MainLayers.Entity,
                policy.LayerPolicy.MainLayers.Custom,
                policy.LayerPolicy.MainLayers.Paint,
                policy.LayerPolicy.MainLayers.Wiring,
                policy.LayerPolicy.MainLayers.Detail,
                policy.LayerPolicy.MainLayers.Fluid,
                policy.LayerPolicy.MainLayers.Unknown,
                policy.LayerPolicy.CustomLayers.Plant,
                policy.LayerPolicy.CustomLayers.Vine,
                policy.LayerPolicy.CustomLayers.Tree);

        private static void RestorePolicy(PolicyConfig policy, PolicySnapshot s)
        {
            policy.Phases.Plan.Operation.Enabled = s.PlanEnabled;
            policy.Phases.Plan.Operation.TickSize = s.PlanTickSize;
            policy.Phases.Plan.Operation.TickSpeed = s.PlanTickSpeed;
            policy.Phases.Plan.Strategy.Style = s.PlanStyle;
            policy.Phases.Plan.Strategy.AllowPreferences = s.PlanAllowStrategyPreferences;

            policy.Phases.Clear.Operation.Enabled = s.ClearEnabled;
            policy.Phases.Clear.Operation.TickSize = s.ClearTickSize;
            policy.Phases.Clear.Operation.TickSpeed = s.ClearTickSpeed;
            policy.Phases.Clear.Strategy.ItemDrop = s.ClearItemDrop;
            policy.Phases.Clear.Strategy.EntityItems = s.ClearEntityItems;
            policy.Phases.Clear.Strategy.AllowPreferences = s.ClearAllowStrategyPreferences;
            policy.Phases.Clear.Required.ManaPerTile = s.ClearManaPerTile;

            policy.Phases.Cut.Operation.Enabled = s.CutEnabled;
            policy.Phases.Cut.Operation.TickSize = s.CutTickSize;
            policy.Phases.Cut.Operation.TickSpeed = s.CutTickSpeed;
            policy.Phases.Cut.Strategy.EnableCutPasteProcess = s.CutEnableCutPasteProcess;

            policy.Phases.Place.Operation.Enabled = s.PlaceEnabled;
            policy.Phases.Place.Operation.TickSize = s.PlaceTickSize;
            policy.Phases.Place.Operation.TickSpeed = s.PlaceTickSpeed;
            policy.Phases.Place.Required.RequireItems = s.PlaceRequireItems;
            policy.Phases.Place.Required.RetryOnMissingItems = s.PlaceRetryOnMissingItems;
            policy.Phases.Place.Required.RetryOnInvalidPlacement = s.PlaceRetryOnInvalidPlacement;
            policy.Phases.Place.Strategy.Style = s.PlaceStyle;
            policy.Phases.Place.Strategy.EntityItems = s.PlaceEntityItems;
            policy.Phases.Place.Required.AllowPreferences = s.PlaceAllowRequiredPreferences;
            policy.Phases.Place.Required.ManaPerTile = s.PlaceManaPerTile;

            policy.Phases.Sweep.Operation.Enabled = s.SweepEnabled;
            policy.Phases.Sweep.Operation.TickSize = s.SweepTickSize;
            policy.Phases.Sweep.Operation.TickSpeed = s.SweepTickSpeed;

            policy.LayerPolicy.MainLayers.Wall = s.LayerWall;
            policy.LayerPolicy.MainLayers.Block = s.LayerBlock;
            policy.LayerPolicy.MainLayers.Falling = s.LayerFalling;
            policy.LayerPolicy.MainLayers.Frame = s.LayerFrame;
            policy.LayerPolicy.MainLayers.Entity = s.LayerEntity;
            policy.LayerPolicy.MainLayers.Custom = s.LayerCustom;
            policy.LayerPolicy.MainLayers.Paint = s.LayerPaint;
            policy.LayerPolicy.MainLayers.Wiring = s.LayerWiring;
            policy.LayerPolicy.MainLayers.Detail = s.LayerDetail;
            policy.LayerPolicy.MainLayers.Fluid = s.LayerFluid;
            policy.LayerPolicy.MainLayers.Unknown = s.LayerUnknown;
            policy.LayerPolicy.CustomLayers.Plant = s.LayerPlant;
            policy.LayerPolicy.CustomLayers.Vine = s.LayerVine;
            policy.LayerPolicy.CustomLayers.Tree = s.LayerTree;
        }

        private readonly record struct ConfigSnapshot(
            ClientSnapshot Client,
            PolicySnapshot Policy,
            LimitsSnapshot Limits);

        private readonly record struct ClientSnapshot(
            ClearStyle PlanStyle,
            ClearItemDropStyle ClearItemDrop,
            bool RetryOnMissingItems,
            bool RetryOnInvalidPlacement,
            int ArrowSpeed,
            float ArrowMinSpeed,
            float ArrowMaxSpeed,
            bool OverlayRectBorders);

        private readonly record struct LimitsSnapshot(
            int MaxPasteWidth,
            int MaxPasteHeight,
            int VolumeLimit,
            int PlayerOperationLimit,
            bool ExploredTilesOnly,
            int PasteReach,
            int ServerOperationLimit,
            int MaxPhaseTickSize,
            int MaxTilesPerCategory,
            int MaxConcurrentArrows);

        private readonly record struct PolicySnapshot(
            bool PlanEnabled,
            int PlanTickSize,
            int PlanTickSpeed,
            ClearStyle PlanStyle,
            bool PlanAllowStrategyPreferences,
            bool ClearEnabled,
            int ClearTickSize,
            int ClearTickSpeed,
            ClearItemDropStyle ClearItemDrop,
            bool ClearEntityItems,
            bool ClearAllowStrategyPreferences,
            int ClearManaPerTile,
            bool CutEnabled,
            int CutTickSize,
            int CutTickSpeed,
            bool CutEnableCutPasteProcess,
            bool PlaceEnabled,
            int PlaceTickSize,
            int PlaceTickSpeed,
            bool PlaceRequireItems,
            bool PlaceRetryOnMissingItems,
            bool PlaceRetryOnInvalidPlacement,
            PlaceStyle PlaceStyle,
            bool PlaceEntityItems,
            bool PlaceAllowRequiredPreferences,
            int PlaceManaPerTile,
            bool SweepEnabled,
            int SweepTickSize,
            int SweepTickSpeed,
            bool LayerWall,
            bool LayerBlock,
            bool LayerFalling,
            bool LayerFrame,
            bool LayerEntity,
            bool LayerCustom,
            bool LayerPaint,
            bool LayerWiring,
            bool LayerDetail,
            bool LayerFluid,
            bool LayerUnknown,
            bool LayerPlant,
            bool LayerVine,
            bool LayerTree);
    }

    /// <summary>Named paste ModConfig join points for paste / paste-mp Cases.</summary>
    internal enum PasteConfigProfile
    {
        /// <summary>
        /// Full deterministic paste config: Paste Reach 0, map limit off, all layers on, RequireItems,
        /// transparent/void strategies, no place retries, PlayerOperationLimit=1.
        /// </summary>
        DefaultPaste,

        /// <summary>
        /// Same as DefaultPaste, but RetryOnMissingItems=true (client + server place Required)
        /// so the first paste stays alive for lifecycle / op-limit Cases.
        /// </summary>
        RetryOnMissing,

        /// <summary>
        /// Paste Reach 16 and volume limit 1, so a 1×1 paste is the volume edge.
        /// </summary>
        ReachClamped,
    }
}
#endif
