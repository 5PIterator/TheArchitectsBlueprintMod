using System.Collections.Generic;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core.Layers;
using TheArchitectsBlueprintMod.Core.Phases;
using Terraria;
using Terraria.ModLoader;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>Optional client preference hints attached to a paste request.</summary>
    internal readonly struct PasteClientHints(
        bool retryOnMissingItems,
        bool retryOnInvalidPlacement,
        ClearStyle clearStyle,
        ClearItemDropStyle clearItemDropStyle,
        int arrowSpeed,
        float arrowMinSpeed,
        float arrowMaxSpeed,
        bool restrictToRevealedTiles,
        bool limitToPlayerReach,
        int maxReachDistanceTiles)
    {
        public bool RetryOnMissingItems { get; } = retryOnMissingItems;
        public bool RetryOnInvalidPlacement { get; } = retryOnInvalidPlacement;
        public ClearStyle ClearStyle { get; } = clearStyle;
        public ClearItemDropStyle ClearItemDropStyle { get; } = clearItemDropStyle;
        public int ArrowSpeed { get; } = arrowSpeed;
        public float ArrowMinSpeed { get; } = arrowMinSpeed;
        public float ArrowMaxSpeed { get; } = arrowMaxSpeed;
        public bool RestrictToRevealedTiles { get; } = restrictToRevealedTiles;
        public bool LimitToPlayerReach { get; } = limitToPlayerReach;
        public int MaxReachDistanceTiles { get; } = maxReachDistanceTiles;

        /// <summary>Reads local client ModConfig values for outbound paste requests.</summary>
        public static PasteClientHints FromClientConfig()
        {
            // --- Snapshot paste strategy and safeguard prefs for the wire request.

            var client = ModContent.GetInstance<ClientPasteConfig>();
            return new PasteClientHints(
                client.Place.Strategy.RetryOnMissingItems,
                client.Place.Strategy.RetryOnInvalidPlacement,
                client.Plan.Strategy.Style,
                client.Clear.Strategy.ItemDrop,
                client.Arrow.Speed,
                client.Arrow.MinSpeed,
                client.Arrow.MaxSpeed,
                client.Safeguards.RestrictCopyAndPasteToRevealedTiles,
                client.Safeguards.LimitCopyAndPasteToPlayerReach,
                client.Safeguards.MaxReachDistanceTiles);
        }
    }

    /// <summary>Resolved copy/paste safeguard flags after applying server gates and optional client hints.</summary>
    internal readonly struct EffectiveSafeguardPolicy
    {
        public bool RestrictToRevealedTiles { get; init; }
        public bool LimitToPlayerReach { get; init; }
        public int MaxReachDistanceTiles { get; init; }

        /// <summary>True when either reach or reveal policy can change without blueprint geometry changing.</summary>
        public bool NeedsDynamicRefresh => LimitToPlayerReach || RestrictToRevealedTiles;

        /// <summary>Merges server safeguard gates with optional client hints and clamps reach to the host ceiling.</summary>
        public static EffectiveSafeguardPolicy Resolve(PastingConfig server, in PasteClientHints hints)
        {
            // --- Prefer client toggles when allowed; always clamp reach to the server cap.

            ClientPasteLimitsConfig limits = server.Limits.Client;
            bool allowPrefs = limits.AllowClientSafeguardPreferences;

            bool restrict = allowPrefs
                ? hints.RestrictToRevealedTiles
                : limits.RestrictCopyAndPasteToRevealedTiles;
            bool reach = allowPrefs
                ? hints.LimitToPlayerReach
                : limits.LimitCopyAndPasteToPlayerReach;
            int maxReach = allowPrefs
                ? hints.MaxReachDistanceTiles
                : limits.MaxReachDistanceTiles;

            if (maxReach > limits.MaxReachDistanceTilesCap)
                maxReach = limits.MaxReachDistanceTilesCap;
            if (maxReach < 16)
                maxReach = 16;

            return new EffectiveSafeguardPolicy
            {
                RestrictToRevealedTiles = restrict,
                LimitToPlayerReach = reach,
                MaxReachDistanceTiles = maxReach,
            };
        }

        /// <summary>Resolves safeguards for the local client from ModConfig values.</summary>
        public static EffectiveSafeguardPolicy ResolveLocal()
        {
            // --- Same merge path as paste requests, using the live client config snapshot.

            return Resolve(ModContent.GetInstance<PastingConfig>(), PasteClientHints.FromClientConfig());
        }
    }

    /// <summary>Resolved paste policy after applying authoritative server config and optional client hints.</summary>
    internal readonly struct EffectivePastePolicy
    {
        public PastePhasePolicy<PlanPhaseStrategy> PlanPhase { get; init; }
        public PastePhasePolicy<ClearPhaseStrategy> ClearPhase { get; init; }
        public PastePhasePolicy<CutPhaseStrategy> CutPhase { get; init; }
        public PastePhasePolicy<PlacePhaseStrategy> PlacePhase { get; init; }
        public PastePhasePolicy<SweepPhaseStrategy> SweepPhase { get; init; }
        public int ArrowSpeed { get; init; }
        public float ArrowMinSpeed { get; init; }
        public float ArrowMaxSpeed { get; init; }
        /// <summary>When true, EntityLayer identification is enabled and Sweep may apply sidecar data.</summary>
        public bool EntityLayerEnabled { get; init; }

        /// <summary>
        /// Merges server policy with optional client hints.
        /// Retry flags are permissive: server may force them on, or clients may opt in when allowed.
        /// Strategy values use client choice only when the phase's <c>AllowClientPreferences</c> applies.
        /// </summary>
        public static EffectivePastePolicy Resolve(PastingConfig server, in PasteClientHints hints)
        {
            var placeServer = server.Phases.Place.Strategy;
            bool allowPlacePrefs = server.Phases.Place.AllowClientPreferences;

            var planStrategy = new PlanPhaseStrategy
            {
                Style = server.Phases.Plan.AllowClientPreferences
                    ? hints.ClearStyle
                    : server.Phases.Plan.Strategy.Style,
            };

            var clearStrategy = new ClearPhaseStrategy
            {
                ItemDrop = server.Phases.Clear.AllowClientPreferences
                    ? hints.ClearItemDropStyle
                    : server.Phases.Clear.Strategy.ItemDrop,
                EntityItems = server.Phases.Clear.Strategy.EntityItems,
            };

            var cutStrategy = new CutPhaseStrategy
            {
                EnableCutPasteProcess = server.Phases.Cut.Strategy.EnableCutPasteProcess,
            };

            var placeStrategy = new PlacePhaseStrategy
            {
                RequireItems = placeServer.RequireItems,
                RetryOnMissingItems = placeServer.RetryOnMissingItems
                    || (allowPlacePrefs && hints.RetryOnMissingItems),
                RetryOnInvalidPlacement = placeServer.RetryOnInvalidPlacement
                    || (allowPlacePrefs && hints.RetryOnInvalidPlacement),
                Style = placeServer.Style,
                EntityItems = placeServer.EntityItems,
            };

            return new EffectivePastePolicy
            {
                PlanPhase = server.Phases.Plan.ToPolicy(planStrategy),
                ClearPhase = server.Phases.Clear.ToPolicy(clearStrategy),
                CutPhase = server.Phases.Cut.ToPolicy(cutStrategy),
                PlacePhase = server.Phases.Place.ToPolicy(placeStrategy),
                SweepPhase = server.Phases.Sweep.ToPolicy(),
                ArrowSpeed = hints.ArrowSpeed,
                ArrowMinSpeed = hints.ArrowMinSpeed,
                ArrowMaxSpeed = hints.ArrowMaxSpeed,
                EntityLayerEnabled = server.LayerPolicy.MainLayers.Entity,
            };
        }
    }

    /// <summary>
    /// Arguments for layer execution. Pasting consumes inventory via <see cref="TileExecutor"/> and <see cref="InventoryLookup"/>.
    /// </summary>
    internal readonly struct PasteContext(
        int playerIndex,
        InventoryLookup? inventoryLookup,
        in EffectivePastePolicy policy,
        PasteTileLookup? lookup = null,
        TileEffectSession? effectSession = null,
        IReadOnlyList<FrameOperations.FrameCandidate>? pendingFramePlaceCandidates = null,
        InteractionBudget? interactionBudget = null,
        Payload? payload = null,
        Microsoft.Xna.Framework.Point targetOrigin = default)
    {
        public readonly Player Player = Main.player[playerIndex];
        public readonly bool IsSweep = policy.SweepPhase.Active;
        public readonly bool EntityLayerEnabled = policy.EntityLayerEnabled;
        public readonly bool RetryOnMissingItems = policy.PlacePhase.Strategy.RetryOnMissingItems;
        public readonly bool RetryOnInvalidPlacement = policy.PlacePhase.Strategy.RetryOnInvalidPlacement;
        public readonly bool RequireItems = policy.PlacePhase.Strategy.RequireItems;
        public readonly bool ClearEntityItems = policy.ClearPhase.Strategy.EntityItems;
        public readonly bool FillEntityItems = policy.PlacePhase.Strategy.EntityItems;
        public readonly InventoryLookup? InventoryLookup = inventoryLookup;
        public readonly Item[]? Items = inventoryLookup?.GetContents();
        public readonly IReadOnlyList<Inventory>? Inventories = inventoryLookup?.Inventories;
        public readonly ClearStyle ClearStrategy = policy.PlanPhase.Strategy.Style;
        public readonly ClearItemDropStyle ItemDropStyle = policy.ClearPhase.Strategy.ItemDrop;
        public readonly PlaceStyle PlacementStyle = policy.PlacePhase.Strategy.Style;
        public readonly bool UseReplacePlace = policy.PlacePhase.Strategy.Style == PlaceStyle.Replace;
        public readonly PastePhasePolicy<PlanPhaseStrategy> PlanPhase = policy.PlanPhase;
        public readonly PastePhasePolicy<ClearPhaseStrategy> ClearPhase = policy.ClearPhase;
        public readonly PastePhasePolicy<CutPhaseStrategy> CutPhase = policy.CutPhase;
        public readonly PastePhasePolicy<PlacePhaseStrategy> PlacePhase = policy.PlacePhase;
        public readonly PastePhasePolicy<SweepPhaseStrategy> SweepPhase = policy.SweepPhase;
        public readonly int ArrowSpeed = policy.ArrowSpeed;
        public readonly float ArrowMinSpeed = policy.ArrowMinSpeed;
        public readonly float ArrowMaxSpeed = policy.ArrowMaxSpeed;
        public readonly PasteTileLookup? Lookup = lookup;
        public readonly TileEffectSession? EffectSession = effectSession;
        public readonly IReadOnlyList<FrameOperations.FrameCandidate>? PendingFramePlaceCandidates = pendingFramePlaceCandidates;
        public readonly InteractionBudget? InteractionBudget = interactionBudget;
        public readonly Payload? Payload = payload;
        /// <summary>Paste footprint top-left tile (relative 0,0); cosmetic place arrows spawn from here.</summary>
        public readonly Microsoft.Xna.Framework.Point TargetOrigin = targetOrigin;
    }
}
