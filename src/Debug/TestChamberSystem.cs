using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Utils;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;

namespace TheArchitectsBlueprintMod.Debug
{
    /// <summary>
    /// World-anchored positioning authority for discovery and Test Cases (origin, stacked chambers, scaffold).
    /// </summary>
    public sealed class TestChamberSystem : ModSystem
    {
        public static TestChamberSystem Instance => ModContent.GetInstance<TestChamberSystem>();

        /// <summary>Top-level <see cref="Mod.HandlePacket"/> discriminator for chamber-origin sync.</summary>
        public const byte SyncPacketDiscriminator = 249;

        /// <summary>Neighborhood offsets around the focal tile (excluding the center).</summary>
        public static readonly (int Dx, int Dy)[] RingOffsets =
        [
            (-1, -1), (0, -1), (1, -1),
            (-1, 0), (1, 0),
            (-1, 1), (0, 1), (1, 1),
        ];

        private bool _hasOrigin;
        private int _originX;
        private int _originY;
        private ChamberStack? _activeStack;

        /// <summary>True when a chamber origin has been set for this world.</summary>
        public bool HasOrigin => _hasOrigin;

        /// <summary>Configured chamber origin, or (0,0) when unset.</summary>
        public Point Origin => _hasOrigin ? new Point(_originX, _originY) : Point.Zero;

        /// <summary>The stack a test or discovery run is packing, or null when none is active.</summary>
        internal ChamberStack? ActiveStack => _activeStack;

        public readonly struct CellSnapshot(bool hasTile, int tileType, int wallType)
        {
            public bool HasTile { get; } = hasTile;
            public int TileType { get; } = tileType;
            public int WallType { get; } = wallType;
        }

        /// <summary>Tile, wall, and liquid state saved for one scaffold cell.</summary>
        public readonly struct ScaffoldCellSnapshot(CellSnapshot cell, byte liquidAmount, int liquidType)
        {
            public CellSnapshot Cell { get; } = cell;
            public byte LiquidAmount { get; } = liquidAmount;
            public int LiquidType { get; } = liquidType;
        }

        /// <summary>Saved scaffold cells for <see cref="RestoreAnchorScaffold"/>.</summary>
        public sealed class ScaffoldSavedState : List<(int X, int Y, ScaffoldCellSnapshot Snapshot)>
        {
        }

        /// <summary>Neighbor action the discovery scaffold applies on one side of a footprint.</summary>
        public enum ScaffoldSideAction
        {
            None,
            Clear,
            Place,
        }

        /// <summary>Resolved clear-or-place instruction for one scaffold side.</summary>
        public readonly struct ScaffoldSide : IEquatable<ScaffoldSide>
        {
            public ScaffoldSideAction Action { get; }
            public int TileType { get; }

            public static ScaffoldSide None { get; } = new(ScaffoldSideAction.None, 0);
            public static ScaffoldSide Clear { get; } = new(ScaffoldSideAction.Clear, 0);

            public ScaffoldSide(ScaffoldSideAction action, int tileType)
            {
                Action = action;
                TileType = tileType;
            }

            /// <summary>Places <paramref name="tileType"/> on this side of the footprint.</summary>
            public static ScaffoldSide Place(int tileType) => new(ScaffoldSideAction.Place, tileType);

            public bool Equals(ScaffoldSide other) => Action == other.Action && TileType == other.TileType;

            public override bool Equals(object? obj) => obj is ScaffoldSide other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(Action, TileType);
        }

        /// <summary>Layout signature so similar TileObjectData footprints can share one installed scaffold.</summary>
        public readonly struct ScaffoldKey : IEquatable<ScaffoldKey>
        {
            public int Width { get; }
            public int Height { get; }
            public int OriginX { get; }
            public int OriginY { get; }
            public bool NeedsWall { get; }
            public bool NeedsFullWater { get; }
            public ScaffoldSide Bottom { get; }
            public ScaffoldSide Top { get; }
            public ScaffoldSide Left { get; }
            public ScaffoldSide Right { get; }

            public ScaffoldKey(
                int width,
                int height,
                int originX,
                int originY,
                bool needsWall,
                bool needsFullWater,
                ScaffoldSide bottom,
                ScaffoldSide top,
                ScaffoldSide left,
                ScaffoldSide right)
            {
                Width = width;
                Height = height;
                OriginX = originX;
                OriginY = originY;
                NeedsWall = needsWall;
                NeedsFullWater = needsFullWater;
                Bottom = bottom;
                Top = top;
                Left = left;
                Right = right;
            }

            /// <summary>Builds a scaffold key from TileObjectData for <paramref name="tileType"/>/<paramref name="style"/>.</summary>
            public static ScaffoldKey FromTile(int tileType, int style)
            {
                // --- Encode footprint, per-side neighbor actions, wall, and full-water requirements.

                TileObjectData? data = TileObjectData.GetTileData(tileType, style)
                    ?? TileObjectData.GetTileData(tileType, 0);

                int width = data?.Width ?? 1;
                int height = data?.Height ?? 1;
                int originX = data?.Origin.X ?? 0;
                int originY = data?.Origin.Y ?? 0;
                bool needsWall = data is not null && data.AnchorWall;
                bool needsFullWater = data is not null
                    && data.WaterPlacement == LiquidPlacement.OnlyInFullLiquid;

                ScaffoldSide bottom = ResolveSideSupport(data?.AnchorBottom ?? default, data);
                ScaffoldSide top = ResolveSideSupport(data?.AnchorTop ?? default, data);
                ScaffoldSide left = ResolveSideSupport(data?.AnchorLeft ?? default, data);
                ScaffoldSide right = ResolveSideSupport(data?.AnchorRight ?? default, data);

                // AnchorValidTiles-only objects still need a neighbor below the footprint.
                if (data is { AnchorValidTiles: { Length: > 0 } valid }
                    && bottom.Action == ScaffoldSideAction.None
                    && top.Action == ScaffoldSideAction.None
                    && left.Action == ScaffoldSideAction.None
                    && right.Action == ScaffoldSideAction.None
                    && !needsWall)
                {
                    int candidate = valid[0];
                    if (candidate > 0 && candidate < TileLoader.TileCount)
                        bottom = ScaffoldSide.Place(candidate);
                }

                return new ScaffoldKey(
                    width,
                    height,
                    originX,
                    originY,
                    needsWall,
                    needsFullWater,
                    bottom,
                    top,
                    left,
                    right);
            }

            /// <summary>Chooses clear, platform, alternate, valid-tile, or solid support for one anchor side.</summary>
            public static ScaffoldSide ResolveSideSupport(AnchorData anchor, TileObjectData? data)
            {
                // --- Honor EmptyTile, Table, AlternateTile, and AnchorValidTiles before generic solid brick.

                if (anchor.type == AnchorType.None)
                    return ScaffoldSide.None;

                // Empty-only sides must stay vacant so CanPlace EmptyTile checks succeed.
                AnchorType placeFlags = anchor.type & ~AnchorType.EmptyTile;
                if ((anchor.type & AnchorType.EmptyTile) != AnchorType.None && placeFlags == AnchorType.None)
                    return ScaffoldSide.Clear;

                // Restricted valid tiles (grass, cactus) win on sides that must hold a tile.
                if (data?.AnchorValidTiles is { Length: > 0 } valid)
                {
                    int candidate = valid[0];
                    if (candidate > 0 && candidate < TileLoader.TileCount)
                        return ScaffoldSide.Place(candidate);
                }

                bool allowsSolidTile = (anchor.type & AnchorType.SolidTile) != AnchorType.None;

                // Alternate-only bottoms, such as logic lamps, need a listed host tile.
                if (!allowsSolidTile
                    && (anchor.type & AnchorType.AlternateTile) != AnchorType.None
                    && data?.AnchorAlternateTiles is { Length: > 0 } alternates)
                {
                    int alternate = alternates[0];
                    if (alternate > 0 && alternate < TileLoader.TileCount)
                        return ScaffoldSide.Place(alternate);
                }

                // Table anchors accept platforms; DemoniteBrick is neither table nor solid-top.
                if (!allowsSolidTile && (anchor.type & AnchorType.Table) != AnchorType.None)
                    return ScaffoldSide.Place(TileID.Platforms);

                return ScaffoldSide.Place(TileID.DemoniteBrick);
            }

            public bool Equals(ScaffoldKey other) =>
                Width == other.Width
                && Height == other.Height
                && OriginX == other.OriginX
                && OriginY == other.OriginY
                && NeedsWall == other.NeedsWall
                && NeedsFullWater == other.NeedsFullWater
                && Bottom.Equals(other.Bottom)
                && Top.Equals(other.Top)
                && Left.Equals(other.Left)
                && Right.Equals(other.Right);

            public override bool Equals(object? obj) => obj is ScaffoldKey other && Equals(other);

            public override int GetHashCode() =>
                HashCode.Combine(
                    HashCode.Combine(Width, Height, OriginX, OriginY, NeedsWall, NeedsFullWater),
                    Bottom,
                    Top,
                    Left,
                    Right);
        }

        /// <summary>
        /// Keeps one installed scaffold alive across CanPlace checks that share the same layout key.
        /// </summary>
        public sealed class FrameScaffoldCache
        {
            private readonly TestChamberSystem _chamber;
            private readonly int _originX;
            private readonly int _originY;
            private ScaffoldKey? _activeKey;
            private ScaffoldSavedState? _activeSaved;

            public FrameScaffoldCache(TestChamberSystem chamber, int originX, int originY)
            {
                _chamber = chamber;
                _originX = originX;
                _originY = originY;
            }

            /// <summary>Ensures a scaffold matching <paramref name="tileType"/>/<paramref name="style"/> is installed.</summary>
            public void Ensure(int tileType, int style)
            {
                // --- Rebuild only when the footprint/anchor layout changes.

                ScaffoldKey key = ScaffoldKey.FromTile(tileType, style);
                if (_activeKey is ScaffoldKey active && active.Equals(key) && _activeSaved is not null)
                    return;

                Clear();
                _activeSaved = _chamber.SetupAnchorScaffold(_originX, _originY, tileType, style);
                _activeKey = key;
            }

            /// <summary>Restores any active scaffold back to the pre-scaffold world.</summary>
            public void Clear()
            {
                // --- Drop the cached install so the next Ensure builds fresh.

                if (_activeSaved is not null)
                    _chamber.RestoreAnchorScaffold(_activeSaved);

                _activeSaved = null;
                _activeKey = null;
            }
        }

        /// <summary>Persists chamber origin into world save data.</summary>
        public override void SaveWorldData(TagCompound tag)
        {
            // --- Write HasOrigin and optional X/Y so joined peers reload the same anchor.

            tag["chamberHasOrigin"] = _hasOrigin;
            if (!_hasOrigin)
                return;

            tag["chamberOriginX"] = _originX;
            tag["chamberOriginY"] = _originY;
        }

        /// <summary>Restores chamber origin from world save data.</summary>
        public override void LoadWorldData(TagCompound tag)
        {
            // --- Read HasOrigin first; coordinates are required only when set.

            _hasOrigin = tag.ContainsKey("chamberHasOrigin") && tag.GetBool("chamberHasOrigin");
            if (!_hasOrigin)
            {
                _originX = 0;
                _originY = 0;
                return;
            }

            _originX = tag.ContainsKey("chamberOriginX") ? tag.GetInt("chamberOriginX") : 0;
            _originY = tag.ContainsKey("chamberOriginY") ? tag.GetInt("chamberOriginY") : 0;
        }

        /// <summary>Clears chamber origin when leaving the world.</summary>
        public override void ClearWorld()
        {
            // --- Drop in-memory origin so the next world starts unset.

            ClearOrigin();
        }

        /// <summary>Sets the chamber origin to the given tile coordinate.</summary>
        public void SetOrigin(Point origin)
        {
            // --- Store the tile point and mark the chamber as configured.

            _originX = origin.X;
            _originY = origin.Y;
            _hasOrigin = true;
        }

        /// <summary>Clears the configured chamber origin.</summary>
        public void ClearOrigin()
        {
            // --- Unset HasOrigin and zero the stored coordinates.

            _hasOrigin = false;
            _originX = 0;
            _originY = 0;
        }

        /// <summary>Returns the configured origin when set.</summary>
        public bool TryGetOrigin(out Point origin)
        {
            // --- Expose Origin only when HasOrigin is true.

            if (!_hasOrigin)
            {
                origin = Point.Zero;
                return false;
            }

            origin = new Point(_originX, _originY);
            return true;
        }

        /// <summary>
        /// Resolves the chamber origin when configured; otherwise falls back to (player tile X, player tile Y - 5).
        /// </summary>
        public bool TryResolveOrigin(Player fallbackPlayer, out Point origin)
        {
            // --- Prefer the pinned chamber; else use the historical discovery offset above the player.

            if (TryGetOrigin(out origin))
                return true;

            if (fallbackPlayer is null)
            {
                origin = Point.Zero;
                return false;
            }

            Point playerTile = fallbackPlayer.Center.ToTileCoordinates();
            origin = new Point(playerTile.X, playerTile.Y - 5);
            return WorldGen.InWorld(origin.X, origin.Y);
        }

        /// <summary>Pins a CHM origin for discovery, defaulting to the tile above the player when unset.</summary>
        public bool EnsureOrigin(Player player, Mod mod, out Point origin)
        {
            // --- Keep an existing pin; otherwise store the historical above-player tile and sync it.

            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(mod);

            if (TryGetOrigin(out origin))
                return true;

            Point playerTile = player.Center.ToTileCoordinates();
            origin = new Point(playerTile.X, playerTile.Y - 5);
            if (!WorldGen.InWorld(origin.X, origin.Y))
                return false;

            SetOrigin(origin);
            BroadcastOriginSync(mod);
            return true;
        }

        /// <summary>Fails when the chamber origin is unset; used to gate scenario runs.</summary>
        public bool RequireConfigured(out string? error)
        {
            // --- Scenario runners must pin CHM before a stack can be packed.

            if (_hasOrigin)
            {
                error = null;
                return true;
            }

            error = "Test chamber origin is not set. Use Debug Stick CHM on a flat area first.";
            return false;
        }

        /// <summary>Opens the one stack tests and discovery pack chambers into.</summary>
        internal ChamberStack BeginStack()
        {
            // --- One active stack. The caller disposes it, which clears this reference.

            if (!_hasOrigin)
                throw new InvalidOperationException("Test chamber origin is not set.");
            if (_activeStack is not null)
                throw new InvalidOperationException("A chamber stack is already active.");

            _activeStack = new ChamberStack(this, _originX, _originY);
            return _activeStack;
        }

#if DEBUG
        /// <summary>Packs a chamber at the CHM origin and returns its top-left tile.</summary>
        internal Point SubjectOrigin(int width, int height)
        {
            // --- Tests that only need a rectangle do not keep the stack open.

            using ChamberStack stack = BeginStack();
            return stack.Push(width, height).Origin;
        }
#endif

        /// <summary>Clears the active stack when <paramref name="stack"/> is the one BeginStack returned.</summary>
        internal void ReleaseActiveStack(ChamberStack stack)
        {
            // --- A disposed stack must not keep answering name lookups.

            if (ReferenceEquals(_activeStack, stack))
                _activeStack = null;
        }

        /// <summary>Writes one chamber cell directly, without going through PlaceTile.</summary>
        internal void WriteStampedCell(int x, int y, ushort tileType, short frameX, short frameY)
        {
            // --- Support strips are single cells. PlaceTile would reject a lone platform.

            if (!WorldGen.InWorld(x, y))
                return;

            // Clear in place. KillTile would frame neighbors and drop furniture already stamped.
            SuppressTileSound.Run(() =>
            {
                SuppressTileDrop.KillWall(x, y);
                Main.tile[x, y].Clear(TileDataType.All);
            });
            if (tileType == 0)
                return;

            Tile tile = Main.tile[x, y];
            tile.HasTile = true;
            tile.TileType = tileType;
            tile.IsHalfBlock = false;
            tile.BlockType = BlockType.Solid;
            tile.TileFrameX = frameX;
            tile.TileFrameY = frameY;
        }

        /// <summary>True when a chest footprint sits in the paste inventory reach ring around the target.</summary>
        public bool ValidateReachRingChest(Point chestOrigin, Rectangle targetArea)
        {
            // --- Delegate to InventoryManager so MP and SP share one reach rule.

            var footprint = new Rectangle(chestOrigin.X, chestOrigin.Y, 2, 2);
            return InventoryManager.IsChestInInventoryReachRing(footprint, targetArea);
        }

        /// <summary>Applies a synced origin from the network without re-broadcasting.</summary>
        public void ApplySyncedOrigin(bool hasOrigin, int originX, int originY)
        {
            // --- Remote clients mirror host/peer origin without echoing another packet.

            _hasOrigin = hasOrigin;
            _originX = originX;
            _originY = originY;
        }

        /// <summary>Broadcasts the current chamber origin to peers (no-op in single-player).</summary>
        public void BroadcastOriginSync(Mod mod)
        {
            // --- Host & Play / dedicated: send HasOrigin + X/Y so joiners share the anchor without reload.

            ArgumentNullException.ThrowIfNull(mod);
            if (Main.netMode == NetmodeID.SinglePlayer)
                return;

            ModPacket packet = mod.GetPacket();
            packet.Write(SyncPacketDiscriminator);
            packet.Write(_hasOrigin);
            packet.Write(_originX);
            packet.Write(_originY);

            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                // Clients send to the server; the server rebroadcasts.
                packet.Send();
                return;
            }

            // Server / listen host: fan out to every client.
            packet.Send(toClient: -1, ignoreClient: -1);
        }

        /// <summary>Handles an inbound chamber-origin sync packet and rebroadcasts from the server.</summary>
        public static void HandleSyncPacket(Mod mod, BinaryReader reader, int whoAmI)
        {
            // --- Apply payload locally; when received on the server, forward to all other clients.

            ArgumentNullException.ThrowIfNull(mod);
            ArgumentNullException.ThrowIfNull(reader);

            bool hasOrigin = reader.ReadBoolean();
            int originX = reader.ReadInt32();
            int originY = reader.ReadInt32();

            Instance.ApplySyncedOrigin(hasOrigin, originX, originY);

            if (Main.netMode != NetmodeID.Server)
                return;

            ModPacket packet = mod.GetPacket();
            packet.Write(SyncPacketDiscriminator);
            packet.Write(hasOrigin);
            packet.Write(originX);
            packet.Write(originY);
            packet.Send(toClient: -1, ignoreClient: whoAmI);
        }

        /// <summary>Empties one cell of tile, wall, frames, liquid, wires, and paint.</summary>
        public void ClearCell(int x, int y)
        {
            // --- Kill multi-tiles and walls first, then wipe leftover frame and wire state.

            if (!WorldGen.InWorld(x, y))
                return;

            SuppressTileSound.Run(() =>
            {
                SuppressTileDrop.KillTile(x, y);
                SuppressTileDrop.KillWall(x, y);
                Main.tile[x, y].Clear(TileDataType.All);
            });
        }

        /// <summary>Snapshot one cell (tile presence, types, wall).</summary>
        public CellSnapshot SaveCell(int x, int y)
        {
            var t = Main.tile[x, y];
            return new CellSnapshot(t.HasTile, t.TileType, t.WallType);
        }

        /// <summary>Clear tile and wall, then place <paramref name="tileType"/> with style 0.</summary>
        public void ClearAndSetTile(int x, int y, int tileType, int style = 0)
        {
            ClearCell(x, y);
            SuppressTileSound.Run(() =>
            {
                WorldGen.PlaceTile(x, y, tileType, mute: true, forced: true, plr: -1, style: style);
            });
        }

        /// <summary>Restore a cell from <see cref="SaveCell"/>.</summary>
        public void RestoreCell(int x, int y, CellSnapshot saved)
        {
            // --- Write the snapshot in place. PlaceTile style 0 fails on platforms, hives, and framed leftovers.

            if (!WorldGen.InWorld(x, y))
                return;

            SuppressTileSound.Run(() =>
            {
                Main.tile[x, y].Clear(TileDataType.All);
                if (saved.WallType != WallID.None)
                    Main.tile[x, y].WallType = (ushort)saved.WallType;
                if (!saved.HasTile)
                    return;

                Tile tile = Main.tile[x, y];
                tile.HasTile = true;
                tile.TileType = (ushort)saved.TileType;
                tile.IsHalfBlock = false;
                tile.BlockType = BlockType.Solid;
                tile.TileFrameX = 0;
                tile.TileFrameY = 0;
            });
        }

        /// <summary>Removes NPCs and projectiles whose hitboxes overlap the chamber tile rectangle.</summary>
        internal void ClearChamberActors(Rectangle tileArea)
        {
            // --- Bees and other spawned actors occupy paste cells after a hive or critter break.

            if (tileArea.Width <= 0 || tileArea.Height <= 0)
                return;

            var worldArea = new Rectangle(
                tileArea.X * 16,
                tileArea.Y * 16,
                tileArea.Width * 16,
                tileArea.Height * 16);
            worldArea.Inflate(32, 32);

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (npc is null || !npc.active)
                    continue;
                if (!npc.Hitbox.Intersects(worldArea))
                    continue;

                npc.active = false;
            }

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile projectile = Main.projectile[i];
                if (projectile is null || !projectile.active)
                    continue;
                if (!projectile.Hitbox.Intersects(worldArea))
                    continue;

                projectile.active = false;
            }
        }

        /// <summary>
        /// Clears the PlaceObject footprint at <paramref name="originX"/>/<paramref name="originY"/> and
        /// installs the wall, neighbor, and liquid state TileObject.CanPlace requires.
        /// </summary>
        public ScaffoldSavedState SetupAnchorScaffold(int originX, int originY, int tileType, int style)
        {
            // --- Snapshot touched cells, clear the footprint, then apply per-side, wall, and water rules.

            var saved = new ScaffoldSavedState();
            ScaffoldKey key = ScaffoldKey.FromTile(tileType, style);
            int left = originX - key.OriginX;
            int top = originY - key.OriginY;

            SuppressTileSound.Run(() =>
            {
                // Clear every footprint cell so CanPlace sees an empty object area.
                for (int dx = 0; dx < key.Width; dx++)
                {
                    for (int dy = 0; dy < key.Height; dy++)
                        SnapshotClear(left + dx, top + dy, saved);
                }

                // Wall-anchored objects need a backing wall on the footprint.
                if (key.NeedsWall)
                {
                    for (int dx = 0; dx < key.Width; dx++)
                    {
                        for (int dy = 0; dy < key.Height; dy++)
                        {
                            int x = left + dx;
                            int y = top + dy;
                            if (!WorldGen.InWorld(x, y))
                                continue;
                            EnsureSnapshotted(x, y, saved);
                            if (Main.tile[x, y].WallType == WallID.None)
                                WorldGen.PlaceWall(x, y, WallID.Wood, mute: true);
                        }
                    }
                }

                // Apply each side independently so EmptyTile, Table, and AlternateTile can differ.
                ApplyScaffoldSide(key.Bottom, left, top + key.Height, key.Width, horizontal: true, saved);
                ApplyScaffoldSide(key.Top, left, top - 1, key.Width, horizontal: true, saved);
                ApplyScaffoldSide(key.Left, left - 1, top, key.Height, horizontal: false, saved);
                ApplyScaffoldSide(key.Right, left + key.Width, top, key.Height, horizontal: false, saved);

                // OnlyInFullLiquid styles such as seaweed reject a dry footprint.
                if (key.NeedsFullWater)
                {
                    for (int dx = 0; dx < key.Width; dx++)
                    {
                        for (int dy = 0; dy < key.Height; dy++)
                        {
                            int x = left + dx;
                            int y = top + dy;
                            if (!WorldGen.InWorld(x, y))
                                continue;

                            Tile tile = Main.tile[x, y];
                            tile.LiquidAmount = byte.MaxValue;
                            tile.LiquidType = LiquidID.Water;
                        }
                    }
                }
            });

            return saved;
        }

        /// <summary>Restores cells touched by <see cref="SetupAnchorScaffold"/> (reverse order).</summary>
        public void RestoreAnchorScaffold(ScaffoldSavedState? saved)
        {
            // --- Restore last-touched first so nested support cells unwind cleanly, including liquid.

            if (saved is null)
                return;

            SuppressTileSound.Run(() =>
            {
                for (int i = saved.Count - 1; i >= 0; i--)
                {
                    (int x, int y, ScaffoldCellSnapshot snapshot) = saved[i];
                    if (!WorldGen.InWorld(x, y))
                        continue;

                    SuppressTileDrop.KillTile(x, y);
                    SuppressTileDrop.KillWall(x, y);
                    SuppressTileDrop.EmptyLiquid(x, y);
                    if (snapshot.Cell.WallType != WallID.None)
                        WorldGen.PlaceWall(x, y, (ushort)snapshot.Cell.WallType, mute: true);
                    if (snapshot.Cell.HasTile)
                        WorldGen.PlaceTile(x, y, snapshot.Cell.TileType, mute: true, forced: true, plr: -1, style: 0);

                    // Put the pre-scaffold liquid back so later CanPlace checks do not inherit seaweed water.
                    Tile tile = Main.tile[x, y];
                    tile.LiquidAmount = snapshot.LiquidAmount;
                    tile.LiquidType = snapshot.LiquidType;
                }
            });
        }

        /// <summary>Snapshots a cell once, then clears tile, wall, and liquid.</summary>
        private void SnapshotClear(int x, int y, ScaffoldSavedState saved)
        {
            // --- Record prior state before emptying the cell for CanPlace.

            if (!WorldGen.InWorld(x, y))
                return;

            EnsureSnapshotted(x, y, saved);
            SuppressTileDrop.KillTile(x, y);
            SuppressTileDrop.KillWall(x, y);
            SuppressTileDrop.EmptyLiquid(x, y);
        }

        /// <summary>Applies one side action across a footprint edge of <paramref name="length"/> cells.</summary>
        private void ApplyScaffoldSide(
            ScaffoldSide side,
            int startX,
            int startY,
            int length,
            bool horizontal,
            ScaffoldSavedState saved)
        {
            // --- Walk the edge and either leave, clear, or stub the resolved support tile.

            if (side.Action == ScaffoldSideAction.None)
                return;

            for (int i = 0; i < length; i++)
            {
                int x = horizontal ? startX + i : startX;
                int y = horizontal ? startY : startY + i;
                if (side.Action == ScaffoldSideAction.Clear)
                    SnapshotClear(x, y, saved);
                else
                    EnsureSupportTile(x, y, side.TileType, saved);
            }
        }

        /// <summary>Snapshots a cell once, then forces a single-cell support tile of <paramref name="supportTileType"/>.</summary>
        private void EnsureSupportTile(int x, int y, int supportTileType, ScaffoldSavedState saved)
        {
            // --- Write one cell of the anchor-legal type (avoids multi-tile PlaceTile for tables/platforms).

            if (!WorldGen.InWorld(x, y))
                return;

            EnsureSnapshotted(x, y, saved);
            SuppressTileDrop.KillTile(x, y);
            SuppressTileDrop.KillWall(x, y);
            SuppressTileDrop.EmptyLiquid(x, y);

            // CanPlace only checks neighbor TileType against AnchorValidTiles; a one-cell stub is enough.
            Tile tile = Main.tile[x, y];
            tile.ResetToType((ushort)supportTileType);
        }

        /// <summary>Records the cell snapshot if this scaffold has not touched it yet.</summary>
        private void EnsureSnapshotted(int x, int y, ScaffoldSavedState saved)
        {
            // --- First write wins so RestoreAnchorScaffold returns to the pre-scaffold world.

            for (int i = 0; i < saved.Count; i++)
            {
                if (saved[i].X == x && saved[i].Y == y)
                    return;
            }

            Tile tile = Main.tile[x, y];
            saved.Add((x, y, new ScaffoldCellSnapshot(SaveCell(x, y), tile.LiquidAmount, tile.LiquidType)));
        }
    }
}
