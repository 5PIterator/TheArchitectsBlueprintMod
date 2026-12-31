using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.TileMapping;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.Server
{
    /// <summary>
    /// Client requests a paste manifest; the authoritative side builds it and replies with structured GUI entries.
    /// </summary>
    internal static class PasteManifestNetworking
    {
        private const int ManifestRequestPacketCapacity = 1_048_576;

        /// <summary>Requests a structured manifest for the browser GUI.</summary>
        public static void RequestGui(Mod mod, Projection projection)
        {
            // --- SP builds in-process; MP clients only ship planning bytes and wait for ManifestResponse.

            if (Main.dedServ)
                return;

            if (projection is not { IsDefined: true })
            {
                ManifestPrinter.EmitLocal(
                    Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.NoProjection"),
                    ManifestPrinter.WarningColor);
                TABLog.Flush();
                return;
            }

            if (!projection.HasPayload)
            {
                ManifestPrinter.EmitLocal(
                    Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.NoPayload"),
                    ManifestPrinter.WarningColor);
                TABLog.Flush();
                return;
            }

            if (Main.netMode == NetmodeID.SinglePlayer
                || (Main.netMode == NetmodeID.MultiplayerClient && TileMappingAuthority.IsLocalHostClient()))
            {
                DeliverBuiltManifest(mod, toClient: -1, PasteExecutionContext.FromProjection(projection));
                return;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
                return;

            if (!PasteRequest.TryCreate(projection, requestId: 0, out PasteRequest request, out PasteRejectReason reason))
            {
                ManifestPrinter.EmitLocal(
                    Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.NoPayload"),
                    ManifestPrinter.WarningColor);
                TABLog.Warn($"ManifestRequest create failed reason={reason}", TABLog.ManifestCategory);
                TABLog.Flush();
                return;
            }

            ModPacket packet = mod.GetPacket(ManifestRequestPacketCapacity);
            packet.Write((byte)PasteNetPacketType.ManifestRequest);
            request.Write(packet);
            packet.Send();
        }

        /// <summary>Handles ManifestRequest on the dedicated or listen server.</summary>
        public static void HandlePacket(Mod mod, BinaryReader reader, int whoAmI)
        {
            // --- Rebuild execution from the request, build demand, then send one ManifestResponse.

            if (Main.netMode != NetmodeID.Server)
                return;

            PasteRequest request;
            try
            {
                request = PasteRequest.Read(reader);
            }
            catch (IOException ex)
            {
                TABLog.Warn($"ManifestRequest read failed whoAmI={whoAmI}: {ex.Message}", TABLog.ManifestCategory);
                return;
            }

            if (!request.TryBuildExecutionContext(whoAmI, out PasteExecutionContext execution, out PasteRejectReason reason))
            {
                PasteNetworking.SendOwnerChatLine(
                    mod,
                    whoAmI,
                    Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.NoPayload"),
                    category: string.Empty,
                    ManifestPrinter.WarningColor);
                TABLog.Warn($"ManifestRequest build failed whoAmI={whoAmI} reason={reason}", TABLog.ManifestCategory);
                return;
            }

            DeliverBuiltManifest(mod, whoAmI, execution);
        }

        /// <summary>Handles ManifestResponse on a multiplayer client.</summary>
        public static void HandleResponse(BinaryReader reader)
        {
            // --- Deserialize structured entries into the Manifest tab cache.

            if (Main.netMode != NetmodeID.MultiplayerClient)
                return;

            try
            {
                BrowserManifestSession.Read(reader);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                TABLog.Warn($"ManifestResponse read failed: {ex.Message}", TABLog.ManifestCategory);
            }
        }

        /// <summary>Builds the manifest and delivers formatted lines to the owner client or local chat.</summary>
        private static void DeliverBuiltManifest(Mod mod, int toClient, PasteExecutionContext execution)
        {
            // --- Authoritative map + inventory snapshot, then one response (SP local or MP packet).

            Manifest manifest = ManifestBuilder.Build(execution);
            string playerName = ResolveOwnerName(execution.Owner);

            if (Main.netMode == NetmodeID.Server)
            {
                SendManifestResponse(mod, toClient, manifest, playerName);
                return;
            }

            BrowserManifestSession.Receive(manifest, playerName);
        }

        /// <summary>Sends a structured manifest to one client in a single packet.</summary>
        private static void SendManifestResponse(Mod mod, int toClient, Manifest manifest, string playerName)
        {
            // --- One ManifestResponse carries every GUI entry and source.

            if (Main.netMode != NetmodeID.Server || toClient < 0 || toClient >= Main.maxPlayers)
                return;

            ModPacket packet = mod.GetPacket();
            packet.Write((byte)PasteNetPacketType.ManifestResponse);
            BrowserManifestSession.Write(packet, manifest, playerName);
            packet.Send(toClient);
        }

        private static string ResolveOwnerName(int owner)
        {
            if (owner >= 0 && owner < Main.player.Length)
            {
                Player player = Main.player[owner];
                if (player is { active: true } && !string.IsNullOrWhiteSpace(player.name))
                    return player.name;
            }

            return Main.LocalPlayer?.name ?? string.Empty;
        }
    }
}
