using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.UI;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.TileMapping;
using TheArchitectsBlueprintMod.UI.Style;

namespace TheArchitectsBlueprintMod.Core.Client
{
    /// <summary>
    /// Client-only: registers paste progress overlays from local <see cref="PastingSystem"/> (single player / host)
    /// or from server-sent snapshots (multiplayer clients).
    /// </summary>
    public sealed class PasteOverlayMonitor : ModSystem
    {
        private const string LocalFamilyPrefix = "pasteLocal";
        private const string RemoteFamilyPrefix = "pasteRemote";

        private readonly List<PasteOverlaySnapshot> _localScratch = [];
        private readonly List<PasteOverlaySnapshot> _remoteFromServer = [];
        private readonly HashSet<int> _lastLocalOverlayIds = [];
        private readonly HashSet<int> _lastRemoteOverlayIds = [];
        private readonly Dictionary<int, PasteOverlaySnapshot> _lastRemoteByCorrelation = [];

        public override void PostUpdateEverything()
        {
            if (Main.dedServ)
                return;

            Refresh();
        }

        public override void OnWorldUnload()
        {
            ClearAllPasteFamilies();
            _remoteFromServer.Clear();
            _lastRemoteByCorrelation.Clear();
        }

        /// <summary>Latest local or remote paste snapshots used by the Active browser.</summary>
        internal IReadOnlyList<PasteOverlaySnapshot> CurrentSnapshots =>
            Main.netMode == NetmodeID.MultiplayerClient && !TileMappingAuthority.IsLocalHostClient()
                ? _remoteFromServer
                : _localScratch;

        /// <summary>Applies snapshots received from the server (multiplayer client).</summary>
        internal void ApplyRemoteSnapshots(ReadOnlySpan<PasteOverlaySnapshot> snapshots)
        {
            RememberEndedRemoteSnapshots(snapshots);
            _remoteFromServer.Clear();
            for (int i = 0; i < snapshots.Length; i++)
            {
                _remoteFromServer.Add(snapshots[i]);
                if (snapshots[i].CorrelationId != 0)
                    _lastRemoteByCorrelation[snapshots[i].CorrelationId] = snapshots[i];
            }
        }

        /// <summary>When a remote paste snapshot disappears, keep interrupted or failed outcomes for the Active list.</summary>
        private void RememberEndedRemoteSnapshots(ReadOnlySpan<PasteOverlaySnapshot> snapshots)
        {
            // --- Compare the previous correlation ids with the incoming set.

            var live = new HashSet<int>();
            for (int i = 0; i < snapshots.Length; i++)
            {
                if (snapshots[i].CorrelationId != 0)
                    live.Add(snapshots[i].CorrelationId);
            }

            foreach (KeyValuePair<int, PasteOverlaySnapshot> pair in _lastRemoteByCorrelation)
            {
                if (live.Contains(pair.Key))
                    continue;

                if (!ModContent.GetInstance<ProjectionSystem>().GetProjectionByCorrelationId(pair.Key, out Projection projection))
                    continue;

                PasteOverlaySnapshot last = pair.Value;
                PasteTerminalState terminal = (PasteTerminalState)last.TerminalState;
                BrowserPasteState state = BrowserPasteState.Idle;
                if (!string.IsNullOrWhiteSpace(last.Error))
                    state = BrowserPasteState.Error;
                else if (terminal == PasteTerminalState.Interrupted)
                    state = BrowserPasteState.Interrupted;
                else if (terminal == PasteTerminalState.Running && last.Percent < 100)
                    state = BrowserPasteState.Interrupted;

                BrowserPasteStatusQuery.RememberEnded(
                    projection,
                    new BrowserPasteStatus(state, last.Percent, last.Error));
            }

            if (snapshots.Length == 0)
                _lastRemoteByCorrelation.Clear();
        }

        private void Refresh()
        {
            UnregisterTrackedFamilies(_lastLocalOverlayIds, LocalFamilyPrefix);
            UnregisterTrackedFamilies(_lastRemoteOverlayIds, RemoteFamilyPrefix);

            switch (Main.netMode)
            {
                case NetmodeID.SinglePlayer:
                    RegisterLocalActiveOperations();
                    break;
                case NetmodeID.MultiplayerClient:
                    // Host & Play host executes paste locally; remote clients use server overlay snapshots.
                    if (TileMappingAuthority.IsLocalHostClient())
                        RegisterLocalActiveOperations();
                    else
                        RegisterSnapshots(_remoteFromServer, RemoteFamilyPrefix, _lastRemoteOverlayIds);
                    break;
                case NetmodeID.Server:
                    return;
            }
        }

        private void RegisterLocalActiveOperations()
        {
            _localScratch.Clear();
            var pasting = ModContent.GetInstance<PastingSystem>();
            foreach (var op in pasting.ActiveOperations)
            {
                if (op.Execution.Owner != Main.myPlayer)
                    continue;
                _localScratch.Add(op.BuildBrowserSnapshot());
            }
            RegisterSnapshots(_localScratch, LocalFamilyPrefix, _lastLocalOverlayIds);
        }

        private static void UnregisterTrackedFamilies(HashSet<int> ids, string prefix)
        {
            foreach (int id in ids)
                OverlaySystem.UnregisterFamily(MakeFamily(prefix, id));
            ids.Clear();
        }

        private static void RegisterSnapshots(List<PasteOverlaySnapshot> snapshots, string prefix, HashSet<int> trackIds)
        {
            for (int i = 0; i < snapshots.Count; i++)
            {
                PasteOverlaySnapshot s = snapshots[i];
                string family = MakeFamily(prefix, s.OverlayId);
                trackIds.Add(s.OverlayId);

                Color placeHue = Palette.PlacePhaseColor;
                Color clearHue = Palette.ClearPhaseColor;
                Color baseHue = s.IsPlacePhase ? placeHue : clearHue;

                if (s.Pending.Length > 0)
                    OverlaySystem.RegPasteTileFill("pending", s.Pending, baseHue * 0.35f, family);
                if (s.Clear.Length > 0)
                    OverlaySystem.RegPasteTileFill("clear", s.Clear, clearHue * 0.6f, family);
                if (s.Place.Length > 0)
                    OverlaySystem.RegPasteTileFill("place", s.Place, placeHue * 0.6f, family);
                if (s.Done.Length > 0)
                    OverlaySystem.RegPasteTileFill("done", s.Done, baseHue * 0.1f, family);
            }
        }

        private static string MakeFamily(string prefix, int overlayId) => $"{prefix}:{overlayId}";

        private void ClearAllPasteFamilies()
        {
            UnregisterTrackedFamilies(_lastLocalOverlayIds, LocalFamilyPrefix);
            UnregisterTrackedFamilies(_lastRemoteOverlayIds, RemoteFamilyPrefix);
        }
    }
}
