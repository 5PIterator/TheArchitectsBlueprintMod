#if DEBUG
#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.TileMapping;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>DEBUG-only multiplayer Test Case packet types for authoritative world/chest setup and cleanup.</summary>
    internal enum MpMessageType : byte
    {
        WorldSetupRequest = 1,
        WorldSetupAck = 2,
        CleanupRequest = 3,
        CleanupAck = 4,
        ChestPrepareRequest = 5,
        ChestPrepareAck = 6,
        TeleportRequest = 7,
        TeleportAck = 8,
        StampRequest = 9,
        StampAck = 10,
        RestoreRequest = 11,
        RestoreAck = 12,
    }

    /// <summary>Chest prepare mode for multiplayer Test Case material control.</summary>
    internal enum MpChestMode : byte
    {
        Stock = 1,
        Empty = 2,
    }

    /// <summary>
    /// DEBUG-only packet protocol that applies world/chest setup and teardown on the paste authority.
    /// </summary>
    internal static class MpNetworking
    {
        /// <summary>Top-level Mod.HandlePacket discriminator; keeps paste packet bytes unchanged.</summary>
        internal const byte PacketDiscriminator = 250;

        /// <summary>Max Chebyshev distance from the owner player tile for setup/cleanup cells.</summary>
        internal const int MaxPlayerTileDistance = 8;

        /// <summary>Wood chest multitile width/height used by Test Case chambers.</summary>
        internal const int ChestFootprintSize = 2;

        /// <summary>Max stock lines accepted in one chest-prepare request.</summary>
        private const int MaxChestStockLines = 64;

        private sealed class PendingClientRequest
        {
            public bool Completed;
            public bool Ok;
            public string Error = string.Empty;
        }

        private static readonly Dictionary<int, PendingClientRequest> ClientPending = new();
        private static readonly Dictionary<int, List<(int X, int Y, TestChamberSystem.CellSnapshot Snapshot)>> StampSessions = new();
        private static int _nextCorrelationId = 1;

        /// <summary>Allocates a new client-side correlation id for a Test Case request.</summary>
        internal static int NextCorrelationId()
        {
            // --- Bump a process-local counter; wrap to keep ids positive.
            int id = _nextCorrelationId++;
            if (_nextCorrelationId <= 0)
                _nextCorrelationId = 1;
            return id;
        }

        /// <summary>True when this process may mutate world tiles for Test Case packets or local host setup.</summary>
        internal static bool IsAuthoritySide()
        {
            // --- Dedicated/listen server packet side, or in-process Host & Play listen host.
            return Main.netMode == NetmodeID.Server || TileMappingAuthority.IsLocalHostClient();
        }

        /// <summary>Registers a pending client request and returns false when the id collides.</summary>
        internal static bool TryBeginClientPending(int correlationId)
        {
            // --- One in-flight result slot per correlation id.
            if (correlationId <= 0 || ClientPending.ContainsKey(correlationId))
                return false;

            ClientPending[correlationId] = new PendingClientRequest();
            return true;
        }

        /// <summary>Reads a completed pending result and removes it from the client table.</summary>
        internal static bool TryTakeClientPending(int correlationId, out bool ok, out string error)
        {
            // --- Pop completed entries only so the Case waiter can poll.
            ok = false;
            error = string.Empty;
            if (!ClientPending.TryGetValue(correlationId, out PendingClientRequest? pending) || !pending.Completed)
                return false;

            ClientPending.Remove(correlationId);
            ok = pending.Ok;
            error = pending.Error;
            return true;
        }

        /// <summary>Drops a pending client request without waiting for an ACK.</summary>
        internal static void CancelClientPending(int correlationId)
        {
            ClientPending.Remove(correlationId);
        }

        /// <summary>Dispatches a Test Case packet after the top-level discriminator has been consumed.</summary>
        internal static void HandlePacket(Mod mod, BinaryReader reader, int whoAmI)
        {
            // --- Branch on message type; authority handlers ignore non-authoritative processes.
            var messageType = (MpMessageType)reader.ReadByte();
            switch (messageType)
            {
                case MpMessageType.WorldSetupRequest:
                    HandleWorldSetupRequest(mod, reader, whoAmI);
                    return;
                case MpMessageType.WorldSetupAck:
                    HandleClientAck(reader);
                    return;
                case MpMessageType.CleanupRequest:
                    HandleCleanupRequest(mod, reader, whoAmI);
                    return;
                case MpMessageType.CleanupAck:
                    HandleClientAck(reader);
                    return;
                case MpMessageType.ChestPrepareRequest:
                    HandleChestPrepareRequest(mod, reader, whoAmI);
                    return;
                case MpMessageType.ChestPrepareAck:
                    HandleClientAck(reader);
                    return;
                case MpMessageType.TeleportRequest:
                    HandleTeleportRequest(mod, reader, whoAmI);
                    return;
                case MpMessageType.TeleportAck:
                    HandleClientAck(reader);
                    return;
                case MpMessageType.StampRequest:
                    HandleStampRequest(mod, reader, whoAmI);
                    return;
                case MpMessageType.StampAck:
                    HandleClientAck(reader);
                    return;
                case MpMessageType.RestoreRequest:
                    HandleRestoreRequest(mod, reader, whoAmI);
                    return;
                case MpMessageType.RestoreAck:
                    HandleClientAck(reader);
                    return;
                default:
                    throw new InvalidDataException($"Unknown MP Test Case message type: {messageType}");
            }
        }

        /// <summary>Sends an authoritative world setup request for the source/target cells.</summary>
        internal static void SendWorldSetupRequest(
            Mod mod,
            int correlationId,
            Point anchor,
            int seatOffsetY,
            Point source,
            Point target,
            bool placeStoneAtSource)
        {
            // --- Client → authority: snap the owner to the stand, clear target, optionally place stone at source.
            ModPacket packet = mod.GetPacket();
            packet.Write(PacketDiscriminator);
            packet.Write((byte)MpMessageType.WorldSetupRequest);
            packet.Write(correlationId);
            packet.Write(anchor.X);
            packet.Write(anchor.Y);
            packet.Write(seatOffsetY);
            packet.Write(source.X);
            packet.Write(source.Y);
            packet.Write(target.X);
            packet.Write(target.Y);
            packet.Write(placeStoneAtSource);
            packet.Send();
        }

        /// <summary>Asks the authority to move this player so their center tile is <paramref name="anchor"/>.</summary>
        internal static void SendTeleportRequest(Mod mod, int correlationId, Point anchor, int seatOffsetY)
        {
            // --- Client → authority: dedicated-server copies ignore client-side Player.Teleport.
            ModPacket packet = mod.GetPacket();
            packet.Write(PacketDiscriminator);
            packet.Write((byte)MpMessageType.TeleportRequest);
            packet.Write(correlationId);
            packet.Write(anchor.X);
            packet.Write(anchor.Y);
            packet.Write(seatOffsetY);
            packet.Send();
        }

        /// <summary>Sends an authoritative chest prepare request (stock or empty).</summary>
        internal static void SendChestPrepareRequest(
            Mod mod,
            int correlationId,
            Point anchor,
            int seatOffsetY,
            Point chestOrigin,
            MpChestMode mode,
            IReadOnlyList<(int ItemId, int Count)> stockLines)
        {
            // --- Client → authority: snap the owner, place wood chest, and optionally fill demand lines.
            ModPacket packet = mod.GetPacket();
            packet.Write(PacketDiscriminator);
            packet.Write((byte)MpMessageType.ChestPrepareRequest);
            packet.Write(correlationId);
            packet.Write(anchor.X);
            packet.Write(anchor.Y);
            packet.Write(seatOffsetY);
            packet.Write(chestOrigin.X);
            packet.Write(chestOrigin.Y);
            packet.Write((byte)mode);
            packet.Write(stockLines.Count);
            for (int i = 0; i < stockLines.Count; i++)
            {
                packet.Write(stockLines[i].ItemId);
                packet.Write(stockLines[i].Count);
            }

            packet.Send();
        }

        /// <summary>Sends a cleanup request that clears Case tiles and tears down the material chest.</summary>
        internal static void SendCleanupRequest(
            Mod mod,
            int correlationId,
            Point anchor,
            int seatOffsetY,
            Point source,
            Point target,
            Point chestOrigin,
            bool clearChest)
        {
            // --- Client → authority: snap the owner, clear cells, and optionally remove the temporary chest footprint.
            ModPacket packet = mod.GetPacket();
            packet.Write(PacketDiscriminator);
            packet.Write((byte)MpMessageType.CleanupRequest);
            packet.Write(correlationId);
            packet.Write(anchor.X);
            packet.Write(anchor.Y);
            packet.Write(seatOffsetY);
            packet.Write(source.X);
            packet.Write(source.Y);
            packet.Write(target.X);
            packet.Write(target.Y);
            packet.Write(clearChest);
            packet.Write(chestOrigin.X);
            packet.Write(chestOrigin.Y);
            packet.Send();
        }

        /// <summary>Sends chamber support and subject tiles for the authority to snapshot and write.</summary>
        internal static void SendStampRequest(
            Mod mod,
            int correlationId,
            Point anchor,
            int seatOffsetY,
            IReadOnlyList<StampCell> cells)
        {
            // --- Client → authority: snap onto the stand, then snapshot and overwrite each cell.

            ModPacket packet = mod.GetPacket();
            packet.Write(PacketDiscriminator);
            packet.Write((byte)MpMessageType.StampRequest);
            packet.Write(correlationId);
            packet.Write(anchor.X);
            packet.Write(anchor.Y);
            packet.Write(seatOffsetY);
            packet.Write(cells.Count);
            for (int i = 0; i < cells.Count; i++)
            {
                StampCell cell = cells[i];
                packet.Write(cell.X);
                packet.Write(cell.Y);
                packet.Write(cell.TileType);
                packet.Write(cell.FrameX);
                packet.Write(cell.FrameY);
            }

            packet.Send();
        }

        /// <summary>Asks the authority to put the stamped cells back.</summary>
        internal static void SendRestoreRequest(Mod mod, int correlationId)
        {
            // --- Client → authority: restore the session captured by the matching stamp.

            ModPacket packet = mod.GetPacket();
            packet.Write(PacketDiscriminator);
            packet.Write((byte)MpMessageType.RestoreRequest);
            packet.Write(correlationId);
            packet.Send();
        }

        /// <summary>Applies world setup locally on the listen host without sending a packet.</summary>
        internal static bool TryApplyWorldSetupLocal(Player player, Point source, Point target, bool placeStoneAtSource, out string error)
        {
            // --- Chamber fixtures own reach. The 8-tile guard stays on the remote request path.
            return TryApplyWorldSetup(player, source, target, placeStoneAtSource, checkPlayerRange: false, out error);
        }

        /// <summary>Applies chest prepare locally on the listen host without sending a packet.</summary>
        internal static bool TryApplyChestPrepareLocal(
            Player player,
            Point chestOrigin,
            MpChestMode mode,
            IReadOnlyList<(int ItemId, int Count)> stockLines,
            out string error)
        {
            // --- Same mutation path as the authority chest-prepare handler.
            return TryApplyChestPrepare(player, chestOrigin, mode, stockLines, out error);
        }

        /// <summary>Applies tile/chest cleanup locally on the listen host without sending a packet.</summary>
        internal static bool TryApplyCleanupLocal(
            Player player,
            Point source,
            Point target,
            Point chestOrigin,
            bool clearChest,
            out string error)
        {
            // --- Clear paste cells and, when this case placed one, tear down the temporary material chest.
            return TryApplyCleanup(player, source, target, chestOrigin, clearChest, out error);
        }

        private static void HandleWorldSetupRequest(Mod mod, BinaryReader reader, int whoAmI)
        {
            // --- Authority only: snap owner onto the stand, validate range, mutate tiles, sync, ACK.
            int correlationId = reader.ReadInt32();
            var anchor = new Point(reader.ReadInt32(), reader.ReadInt32());
            int seatOffsetY = reader.ReadInt32();
            var source = new Point(reader.ReadInt32(), reader.ReadInt32());
            var target = new Point(reader.ReadInt32(), reader.ReadInt32());
            bool placeStoneAtSource = reader.ReadBoolean();

            if (!IsAuthoritySide())
                return;

            if (!TryGetOwnerPlayer(whoAmI, out Player player))
            {
                SendAck(mod, whoAmI, MpMessageType.WorldSetupAck, correlationId, false, "Invalid owner player.");
                return;
            }

            if (!TrySnapOwnerToTile(player, anchor, seatOffsetY, out string snapError))
            {
                SendAck(mod, whoAmI, MpMessageType.WorldSetupAck, correlationId, false, snapError);
                return;
            }

            if (!TryApplyWorldSetup(player, source, target, placeStoneAtSource, checkPlayerRange: true, out string error))
            {
                SendAck(mod, whoAmI, MpMessageType.WorldSetupAck, correlationId, false, error);
                return;
            }

            SendAck(mod, whoAmI, MpMessageType.WorldSetupAck, correlationId, true, string.Empty);
        }

        private static void HandleTeleportRequest(Mod mod, BinaryReader reader, int whoAmI)
        {
            // --- Authority only: move the owner onto the chamber stand and ACK the landed tile.
            int correlationId = reader.ReadInt32();
            var anchor = new Point(reader.ReadInt32(), reader.ReadInt32());
            int seatOffsetY = reader.ReadInt32();

            if (!IsAuthoritySide())
                return;

            if (!TryGetOwnerPlayer(whoAmI, out Player player))
            {
                SendAck(mod, whoAmI, MpMessageType.TeleportAck, correlationId, false, "Invalid owner player.");
                return;
            }

            if (!TrySnapOwnerToTile(player, anchor, seatOffsetY, out string error))
            {
                SendAck(mod, whoAmI, MpMessageType.TeleportAck, correlationId, false, error);
                return;
            }

            SendAck(mod, whoAmI, MpMessageType.TeleportAck, correlationId, true, string.Empty);
        }

        private static void HandleChestPrepareRequest(Mod mod, BinaryReader reader, int whoAmI)
        {
            // --- Authority only: place/stock or empty the Case chest, then ACK.
            int correlationId = reader.ReadInt32();
            var anchor = new Point(reader.ReadInt32(), reader.ReadInt32());
            int seatOffsetY = reader.ReadInt32();
            var chestOrigin = new Point(reader.ReadInt32(), reader.ReadInt32());
            var mode = (MpChestMode)reader.ReadByte();
            int lineCount = reader.ReadInt32();

            if (!IsAuthoritySide())
                return;

            if (lineCount < 0 || lineCount > MaxChestStockLines)
            {
                SendAck(mod, whoAmI, MpMessageType.ChestPrepareAck, correlationId, false, "Invalid chest stock line count.");
                return;
            }

            var lines = new List<(int ItemId, int Count)>(lineCount);
            for (int i = 0; i < lineCount; i++)
                lines.Add((reader.ReadInt32(), reader.ReadInt32()));

            if (!TryGetOwnerPlayer(whoAmI, out Player player))
            {
                SendAck(mod, whoAmI, MpMessageType.ChestPrepareAck, correlationId, false, "Invalid owner player.");
                return;
            }

            if (!TrySnapOwnerToTile(player, anchor, seatOffsetY, out string snapError))
            {
                SendAck(mod, whoAmI, MpMessageType.ChestPrepareAck, correlationId, false, snapError);
                return;
            }

            if (!TryApplyChestPrepare(player, chestOrigin, mode, lines, out string error))
            {
                SendAck(mod, whoAmI, MpMessageType.ChestPrepareAck, correlationId, false, error);
                return;
            }

            SendAck(mod, whoAmI, MpMessageType.ChestPrepareAck, correlationId, true, string.Empty);
        }

        private static void HandleCleanupRequest(Mod mod, BinaryReader reader, int whoAmI)
        {
            // --- Authority only: clear cells, tear down chest, ACK.
            int correlationId = reader.ReadInt32();
            var anchor = new Point(reader.ReadInt32(), reader.ReadInt32());
            int seatOffsetY = reader.ReadInt32();
            var source = new Point(reader.ReadInt32(), reader.ReadInt32());
            var target = new Point(reader.ReadInt32(), reader.ReadInt32());
            bool clearChest = reader.ReadBoolean();
            var chestOrigin = new Point(reader.ReadInt32(), reader.ReadInt32());

            if (!IsAuthoritySide())
                return;

            if (!TryGetOwnerPlayer(whoAmI, out Player player))
            {
                SendAck(mod, whoAmI, MpMessageType.CleanupAck, correlationId, false, "Invalid owner player.");
                return;
            }

            if (!TrySnapOwnerToTile(player, anchor, seatOffsetY, out string snapError))
            {
                SendAck(mod, whoAmI, MpMessageType.CleanupAck, correlationId, false, snapError);
                return;
            }

            if (!TryApplyCleanup(player, source, target, chestOrigin, clearChest, out string error))
            {
                SendAck(mod, whoAmI, MpMessageType.CleanupAck, correlationId, false, error);
                return;
            }

            SendAck(mod, whoAmI, MpMessageType.CleanupAck, correlationId, true, string.Empty);
        }

        private static void HandleClientAck(BinaryReader reader)
        {
            // --- Client only: complete the matching pending correlation slot.
            if (Main.netMode != NetmodeID.MultiplayerClient)
                return;

            int correlationId = reader.ReadInt32();
            bool ok = reader.ReadBoolean();
            string error = reader.ReadString();

            if (!ClientPending.TryGetValue(correlationId, out PendingClientRequest? pending))
                return;

            pending.Completed = true;
            pending.Ok = ok;
            pending.Error = error ?? string.Empty;
        }

        private static void SendAck(Mod mod, int toClient, MpMessageType ackType, int correlationId, bool ok, string error)
        {
            // --- Dedicated server replies to one client; listen-host may complete locally.
            if (Main.netMode == NetmodeID.Server)
            {
                ModPacket packet = mod.GetPacket();
                packet.Write(PacketDiscriminator);
                packet.Write((byte)ackType);
                packet.Write(correlationId);
                packet.Write(ok);
                packet.Write(error ?? string.Empty);
                packet.Send(toClient);
                return;
            }

            if (TileMappingAuthority.IsLocalHostClient())
            {
                if (toClient == Main.myPlayer)
                {
                    if (ClientPending.TryGetValue(correlationId, out PendingClientRequest? pending))
                    {
                        pending.Completed = true;
                        pending.Ok = ok;
                        pending.Error = error ?? string.Empty;
                    }

                    return;
                }

                ModPacket packet = mod.GetPacket();
                packet.Write(PacketDiscriminator);
                packet.Write((byte)ackType);
                packet.Write(correlationId);
                packet.Write(ok);
                packet.Write(error ?? string.Empty);
                packet.Send(toClient);
            }
        }

        /// <summary>Teleports <paramref name="player"/> so their center tile is <paramref name="anchor"/>, then drops them by <paramref name="seatOffsetY"/>.</summary>
        private static bool TrySnapOwnerToTile(Player player, Point anchor, int seatOffsetY, out string error)
        {
            // --- Dedicated servers keep the pre-join tile until the authority teleports. Client Teleport does not stick.
            error = string.Empty;
            if (!WorldGen.InWorld(anchor.X, anchor.Y))
            {
                error = $"Anchor tile out of world: ({anchor.X},{anchor.Y}).";
                return false;
            }

            Vector2 dest = new Vector2(anchor.X * 16f + 8f, anchor.Y * 16f + 8f) - player.Size / 2f;
            dest.Y += seatOffsetY;
            player.Teleport(dest, Style: 0);
            player.velocity = Vector2.Zero;

            Point landed = player.Center.ToTileCoordinates();
            if (landed != anchor)
            {
                error = $"Teleport landed on ({landed.X},{landed.Y}) instead of ({anchor.X},{anchor.Y}).";
                return false;
            }

            return true;
        }

        private static bool TryGetOwnerPlayer(int whoAmI, out Player player)
        {
            // --- Require an active player slot that matches the packet sender.
            player = null!;
            if ((uint)whoAmI >= (uint)Main.maxPlayers)
                return false;

            player = Main.player[whoAmI];
            return player is not null && player.active;
        }

        private static bool TryApplyWorldSetup(
            Player player,
            Point source,
            Point target,
            bool placeStoneAtSource,
            bool checkPlayerRange,
            out string error)
        {
            // --- Remote requests stay near the owner. Local chamber edits skip that guard.
            error = string.Empty;
            if (checkPlayerRange
                && (!IsCellAllowedForPlayer(player, source, out error) || !IsCellAllowedForPlayer(player, target, out error)))
                return false;

            TestChamberSystem.Instance.ClearCell(source.X, source.Y);
            TestChamberSystem.Instance.ClearCell(target.X, target.Y);

            if (placeStoneAtSource)
            {
                bool placed = WorldGen.PlaceTile(source.X, source.Y, TileID.Stone, mute: true, forced: true, plr: -1, style: 0);
                if (!placed || !Main.tile[source.X, source.Y].HasTile || Main.tile[source.X, source.Y].TileType != TileID.Stone)
                {
                    error = $"Failed to place stone at ({source.X},{source.Y}).";
                    return false;
                }
            }

            SyncTile(source);
            SyncTile(target);
            return true;
        }

        private static bool TryApplyChestPrepare(
            Player player,
            Point chestOrigin,
            MpChestMode mode,
            IReadOnlyList<(int ItemId, int Count)> stockLines,
            out string error)
        {
            // --- Validate, tear down any prior chest, place wood chest, stock or leave empty, sync.
            error = string.Empty;
            if (mode is not (MpChestMode.Stock or MpChestMode.Empty))
            {
                error = $"Unsupported chest mode: {mode}.";
                return false;
            }

            if (!IsChestFootprintAllowedForPlayer(player, chestOrigin, out error))
                return false;

            for (int i = 0; i < stockLines.Count; i++)
            {
                if (stockLines[i].ItemId <= 0 || stockLines[i].Count <= 0)
                {
                    error = $"Invalid chest stock line item={stockLines[i].ItemId} count={stockLines[i].Count}.";
                    return false;
                }
            }

            TearDownChestAt(chestOrigin);

            // CreateChest writes the table slot without requiring a solid floor under floating test cells.
            int chestIndex = Chest.CreateChest(chestOrigin.X, chestOrigin.Y);
            if (chestIndex < 0)
            {
                error = $"Failed to CreateChest at origin ({chestOrigin.X},{chestOrigin.Y}).";
                return false;
            }

            Chest chest = Main.chest[chestIndex];
            if (chest is null)
            {
                error = $"CreateChest returned index {chestIndex} but Main.chest slot is null.";
                return false;
            }

            if (chest.x != chestOrigin.X || chest.y != chestOrigin.Y)
            {
                error =
                    $"Chest origin mismatch: expected ({chestOrigin.X},{chestOrigin.Y}) got ({chest.x},{chest.y}).";
                TearDownChestAt(new Point(chest.x, chest.y));
                return false;
            }

            ClearChestItems(chestIndex);

            if (mode == MpChestMode.Stock
                && !TryStockChest(chestIndex, stockLines, out error))
            {
                TearDownChestAt(chestOrigin);
                return false;
            }

            // Broadcast table registration before slot contents so remotes can bind SyncChestItem.
            BroadcastChestRegistration(chestIndex, chestOrigin);
            SyncChestFootprint(chestOrigin);
            SyncAllChestSlots(chestIndex);
            return true;
        }

        private static bool TryApplyCleanup(
            Player player,
            Point source,
            Point target,
            Point chestOrigin,
            bool clearChest,
            out string error)
        {
            // --- Clear paste cells and, when requested, tear down the temporary material chest.
            error = string.Empty;
            if (!IsCellAllowedForPlayer(player, source, out error) || !IsCellAllowedForPlayer(player, target, out error))
                return false;

            if (clearChest && !IsChestFootprintAllowedForPlayer(player, chestOrigin, out error))
                return false;

            TestChamberSystem.Instance.ClearCell(source.X, source.Y);
            TestChamberSystem.Instance.ClearCell(target.X, target.Y);
            SyncTile(source);
            SyncTile(target);

            if (!clearChest)
                return true;

            TearDownChestAt(chestOrigin);
            SyncChestFootprint(chestOrigin);
            return true;
        }

        /// <summary>Snapshots and writes stamp cells for one player, rejecting any cell outside the setup radius.</summary>
        private static void HandleStampRequest(Mod mod, BinaryReader reader, int whoAmI)
        {
            // --- Authority only: remember the prior cell, write the stamp, sync, ACK.

            int correlationId = reader.ReadInt32();
            int anchorX = reader.ReadInt32();
            int anchorY = reader.ReadInt32();
            int seatOffsetY = reader.ReadInt32();
            int count = reader.ReadInt32();
            if (!IsAuthoritySide())
            {
                for (int i = 0; i < count; i++)
                {
                    reader.ReadInt32();
                    reader.ReadInt32();
                    reader.ReadUInt16();
                    reader.ReadInt16();
                    reader.ReadInt16();
                }

                return;
            }

            if (count < 0 || count > 2048)
            {
                SendAck(mod, whoAmI, MpMessageType.StampAck, correlationId, false, "Invalid chamber stamp size.");
                return;
            }

            var cells = new List<StampCell>(count);
            for (int i = 0; i < count; i++)
            {
                cells.Add(new StampCell(
                    reader.ReadInt32(),
                    reader.ReadInt32(),
                    reader.ReadUInt16(),
                    reader.ReadInt16(),
                    reader.ReadInt16()));
            }

            if (!TryGetOwnerPlayer(whoAmI, out Player player))
            {
                SendAck(mod, whoAmI, MpMessageType.StampAck, correlationId, false, "Invalid owner player.");
                return;
            }

            if (!TrySnapOwnerToTile(player, new Point(anchorX, anchorY), seatOffsetY, out string snapError))
            {
                SendAck(mod, whoAmI, MpMessageType.StampAck, correlationId, false, snapError);
                return;
            }

            TestChamberSystem chamber = TestChamberSystem.Instance;
            if (!StampSessions.TryGetValue(whoAmI, out List<(int X, int Y, TestChamberSystem.CellSnapshot Snapshot)>? session))
            {
                session = [];
                StampSessions[whoAmI] = session;
            }

            for (int i = 0; i < cells.Count; i++)
            {
                StampCell cell = cells[i];
                if (!IsCellAllowedForPlayer(player, new Point(cell.X, cell.Y), out string error))
                {
                    SendAck(mod, whoAmI, MpMessageType.StampAck, correlationId, false, error);
                    return;
                }

                bool seen = false;
                for (int s = 0; s < session.Count; s++)
                {
                    if (session[s].X == cell.X && session[s].Y == cell.Y)
                    {
                        seen = true;
                        break;
                    }
                }

                if (!seen)
                    session.Add((cell.X, cell.Y, chamber.SaveCell(cell.X, cell.Y)));

                chamber.WriteStampedCell(cell.X, cell.Y, cell.TileType, cell.FrameX, cell.FrameY);
                SyncTile(new Point(cell.X, cell.Y));
            }

            SendAck(mod, whoAmI, MpMessageType.StampAck, correlationId, true, string.Empty);
        }

        /// <summary>Restores the stamp session for one player and drops it.</summary>
        private static void HandleRestoreRequest(Mod mod, BinaryReader reader, int whoAmI)
        {
            // --- Authority only: write the captured cells back and sync them.

            int correlationId = reader.ReadInt32();
            if (!IsAuthoritySide())
                return;

            if (!StampSessions.TryGetValue(whoAmI, out List<(int X, int Y, TestChamberSystem.CellSnapshot Snapshot)>? session))
            {
                SendAck(mod, whoAmI, MpMessageType.RestoreAck, correlationId, true, string.Empty);
                return;
            }

            TestChamberSystem chamber = TestChamberSystem.Instance;
            for (int i = session.Count - 1; i >= 0; i--)
            {
                (int x, int y, TestChamberSystem.CellSnapshot snapshot) = session[i];
                chamber.RestoreCell(x, y, snapshot);
                SyncTile(new Point(x, y));
            }

            StampSessions.Remove(whoAmI);
            SendAck(mod, whoAmI, MpMessageType.RestoreAck, correlationId, true, string.Empty);
        }

        private static bool TryStockChest(int chestIndex, IReadOnlyList<(int ItemId, int Count)> lines, out string error)
        {
            // --- Fill chest slots from merged demand lines without exceeding capacity.
            error = string.Empty;
            Chest chest = Main.chest[chestIndex];
            if (chest?.item is null)
            {
                error = $"Chest {chestIndex} has no item array.";
                return false;
            }

            int nextSlot = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                int itemId = lines[i].ItemId;
                int remaining = lines[i].Count;
                Item probe = new();
                probe.SetDefaults(itemId);
                int maxStack = Math.Max(1, probe.maxStack);

                while (remaining > 0)
                {
                    if (nextSlot >= chest.item.Length)
                    {
                        error = $"Chest ran out of slots stocking item {itemId}.";
                        return false;
                    }

                    int add = Math.Min(maxStack, remaining);
                    chest.item[nextSlot] ??= new Item();
                    chest.item[nextSlot].SetDefaults(itemId);
                    chest.item[nextSlot].stack = add;
                    remaining -= add;
                    nextSlot++;
                }
            }

            return true;
        }

        private static void ClearChestItems(int chestIndex)
        {
            Chest? chest = Main.chest[chestIndex];
            if (chest?.item is null)
                return;

            for (int i = 0; i < chest.item.Length; i++)
            {
                chest.item[i] ??= new Item();
                chest.item[i].TurnToAir();
            }
        }

        private static void TearDownChestAt(Point chestOrigin)
        {
            // --- Remove any chest record whose origin matches, then clear the 2x2 footprint tiles.
            if (TryFindChestIndexAtExact(chestOrigin.X, chestOrigin.Y, out int chestIndex))
            {
                ClearChestItems(chestIndex);
                Main.chest[chestIndex] = null;
                if (Main.netMode == NetmodeID.Server || TileMappingAuthority.IsLocalHostClient())
                    NetMessage.SendData(MessageID.ChestUpdates, -1, -1, null, chestIndex, chestOrigin.X, chestOrigin.Y);
            }

            for (int dy = 0; dy < ChestFootprintSize; dy++)
            {
                for (int dx = 0; dx < ChestFootprintSize; dx++)
                    ClearTileAuthoritative(new Point(chestOrigin.X + dx, chestOrigin.Y + dy));
            }
        }

        private static bool TryFindChestIndexAtExact(int worldX, int worldY, out int chestIndex)
        {
            // --- Linear scan of Main.chest for an exact origin match.
            chestIndex = -1;
            for (int i = 0; i < Main.maxChests; i++)
            {
                Chest? chest = Main.chest[i];
                if (chest is null)
                    continue;

                if (chest.x == worldX && chest.y == worldY)
                {
                    chestIndex = i;
                    return true;
                }
            }

            return false;
        }

        private static bool IsChestFootprintAllowedForPlayer(Player player, Point chestOrigin, out string error)
        {
            // --- Require every cell of the 2x2 footprint to pass the near-player range check.
            for (int dy = 0; dy < ChestFootprintSize; dy++)
            {
                for (int dx = 0; dx < ChestFootprintSize; dx++)
                {
                    if (!IsCellAllowedForPlayer(player, new Point(chestOrigin.X + dx, chestOrigin.Y + dy), out error))
                        return false;
                }
            }

            error = string.Empty;
            return true;
        }

        private static bool IsCellAllowedForPlayer(Player player, Point tile, out string error)
        {
            // --- Keep Case mutations near the owner and inside the world.
            error = string.Empty;
            if (!WorldGen.InWorld(tile.X, tile.Y))
            {
                error = $"Tile out of world: ({tile.X},{tile.Y}).";
                return false;
            }

            Point playerTile = player.Center.ToTileCoordinates();
            int dist = Math.Max(Math.Abs(tile.X - playerTile.X), Math.Abs(tile.Y - playerTile.Y));
            if (dist > MaxPlayerTileDistance)
            {
                error =
                    $"Tile ({tile.X},{tile.Y}) is farther than {MaxPlayerTileDistance} tiles from player ({playerTile.X},{playerTile.Y}).";
                return false;
            }

            return true;
        }

        private static void ClearTileAuthoritative(Point tile)
        {
            TestChamberSystem.Instance.ClearCell(tile.X, tile.Y);
        }

        private static void SyncTile(Point tile)
        {
            // --- Broadcast the mutated cell so remote clients observe setup/cleanup.
            if (Main.netMode == NetmodeID.Server || TileMappingAuthority.IsLocalHostClient())
                NetMessage.SendTileSquare(-1, tile.X, tile.Y, 1);
        }

        private static void SyncChestFootprint(Point chestOrigin)
        {
            // --- Sync the full 2x2 square covering the wood chest multitile.
            if (Main.netMode == NetmodeID.Server || TileMappingAuthority.IsLocalHostClient())
                NetMessage.SendTileSquare(-1, chestOrigin.X, chestOrigin.Y, ChestFootprintSize, ChestFootprintSize);
        }

        /// <summary>Notifies peers that a Main.chest slot was allocated or cleared at the given origin.</summary>
        private static void BroadcastChestRegistration(int chestIndex, Point chestOrigin)
        {
            // --- ChestUpdates creates/clears the remote table entry; SyncChestItem alone is not enough.

            if (Main.netMode != NetmodeID.Server && !TileMappingAuthority.IsLocalHostClient())
                return;

            NetMessage.SendData(MessageID.ChestUpdates, -1, -1, null, chestIndex, chestOrigin.X, chestOrigin.Y);
        }

        private static void SyncAllChestSlots(int chestIndex)
        {
            // --- Mirror every chest slot so remote clients observe stock/empty state.
            if (Main.netMode != NetmodeID.Server && !TileMappingAuthority.IsLocalHostClient())
                return;

            Chest? chest = Main.chest[chestIndex];
            if (chest?.item is null)
                return;

            for (int i = 0; i < chest.item.Length; i++)
                NetMessage.SendData(MessageID.SyncChestItem, -1, -1, null, chestIndex, i);
        }
    }
}
#endif
