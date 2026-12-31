using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.Client;
using TheArchitectsBlueprintMod.Core.TileMapping;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>Active-browser paste state for one projection.</summary>
    internal enum BrowserPasteState
    {
        Idle = 0,
        Pasting = 1,
        Interrupted = 2,
        Error = 3
    }

    /// <summary>Paste state, percent, and optional error text for one Active row.</summary>
    internal readonly record struct BrowserPasteStatus(
        BrowserPasteState State,
        int Percent,
        string? Error);

    /// <summary>Resolves Active-tab paste state from local operations, remote snapshots, and the last ended outcome.</summary>
    internal static class BrowserPasteStatusQuery
    {
        private static readonly Dictionary<int, BrowserPasteStatus> LastEndedByOverlayKey = [];

        /// <summary>Stores the last interrupted or failed paste outcome for a projection.</summary>
        public static void RememberEnded(Projection projection, BrowserPasteStatus status)
        {
            // --- Keep interrupted and error outcomes; a completed paste returns the row to idle.
            if (projection is null)
                return;

            if (status.State is BrowserPasteState.Interrupted or BrowserPasteState.Error)
                LastEndedByOverlayKey[projection.OverlayInstanceKey] = status;
            else
                LastEndedByOverlayKey.Remove(projection.OverlayInstanceKey);
        }

        /// <summary>Clears remembered paste outcomes when leaving a world.</summary>
        public static void Clear()
        {
            // --- Drop every cached outcome so a new world starts idle.
            LastEndedByOverlayKey.Clear();
        }

        /// <summary>Returns the current Active-tab paste status for one projection.</summary>
        public static BrowserPasteStatus ForProjection(Projection projection)
        {
            // --- Prefer a live local operation, then a remote snapshot, then the last ended outcome.

            if (projection is null)
                return new BrowserPasteStatus(BrowserPasteState.Idle, 0, null);

            if (TryGetLocalStatus(projection, out BrowserPasteStatus local))
                return local;

            if (TryGetRemoteStatus(projection, out BrowserPasteStatus remote))
                return remote;

            if (LastEndedByOverlayKey.TryGetValue(projection.OverlayInstanceKey, out BrowserPasteStatus ended))
                return ended;

            if (projection.IsLocked)
                return new BrowserPasteStatus(BrowserPasteState.Pasting, 0, null);

            return new BrowserPasteStatus(BrowserPasteState.Idle, 0, null);
        }

        /// <summary>Reads a live single-player or host paste bound to this projection.</summary>
        private static bool TryGetLocalStatus(Projection projection, out BrowserPasteStatus status)
        {
            // --- Match the live operation to the client ghost.
            status = default;
            if (Main.netMode == NetmodeID.MultiplayerClient && !TileMappingAuthority.IsLocalHostClient())
                return false;

            PastingSystem pasting = ModContent.GetInstance<PastingSystem>();
            foreach (PastingOperation op in pasting.ActiveOperations)
            {
                if (!op.Execution.IsBoundTo(projection))
                    continue;

                status = FromTerminal(op.ProgressPercent, op.TerminalState, op.PlacementFailureSummary);
                return true;
            }

            return false;
        }

        /// <summary>Reads a multiplayer overlay snapshot whose correlation id matches the projection.</summary>
        private static bool TryGetRemoteStatus(Projection projection, out BrowserPasteStatus status)
        {
            // --- Remote clients only see snapshots for their own locked projection ids.
            status = default;
            if (Main.netMode != NetmodeID.MultiplayerClient || TileMappingAuthority.IsLocalHostClient())
                return false;

            PasteOverlayMonitor monitor = ModContent.GetInstance<PasteOverlayMonitor>();
            foreach (PasteOverlaySnapshot snapshot in monitor.CurrentSnapshots)
            {
                if (projection.Id == 0 || snapshot.CorrelationId != projection.Id)
                    continue;

                status = FromTerminal(snapshot.Percent, (PasteTerminalState)snapshot.TerminalState, snapshot.Error);
                return true;
            }

            return false;
        }

        /// <summary>Maps paste percent, terminal state, and error text onto an Active-row status.</summary>
        private static BrowserPasteStatus FromTerminal(int percent, PasteTerminalState terminal, string? error)
        {
            // --- Failures become Error; an interrupt keeps the yellow bar; otherwise the row is Pasting.
            if (!string.IsNullOrWhiteSpace(error) && terminal != PasteTerminalState.Running)
                return new BrowserPasteStatus(BrowserPasteState.Error, percent, error);

            if (terminal == PasteTerminalState.Interrupted)
                return new BrowserPasteStatus(BrowserPasteState.Interrupted, percent, null);

            return new BrowserPasteStatus(BrowserPasteState.Pasting, percent, null);
        }
    }
}
