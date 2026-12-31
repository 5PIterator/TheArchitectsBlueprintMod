#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.TileMapping;
#if DEBUG
using TheArchitectsBlueprintMod.Core.TestCases;
#endif

namespace TheArchitectsBlueprintMod.Debug
{
    /// <summary>
    /// Packs chambers from the CHM origin along +X and applies their tiles on the paste authority.
    /// </summary>
    internal sealed class ChamberStack : IDisposable
    {
        private const int MaxShift = 64;

        private const int SyncTimeoutFrames = 600;

        private readonly TestChamberSystem _chamber;

        private readonly int _originX;

        private readonly int _originY;

        private readonly List<Chamber> _chambers = [];

        private readonly List<(int X, int Y, TestChamberSystem.CellSnapshot Snapshot)> _snapshots = [];

        private Point? _seatPad;

        private int _cursorX;

        private bool _disposed;

        /// <summary>Starts an empty stack whose first subject sits on the CHM origin.</summary>
        internal ChamberStack(TestChamberSystem chamber, int originX, int originY)
        {
            // --- The cursor walks +X from the pinned origin. Nothing is written until Run or Apply.

            _chamber = chamber;
            _originX = originX;
            _originY = originY;
            _cursorX = originX;
        }

        /// <summary>Places a chamber on the +X cursor and returns it.</summary>
        public Chamber Push(
            int width,
            int height,
            SupportSide support = SupportSide.None,
            ushort? subjectTile = null,
            short subjectFrameX = 0,
            short subjectFrameY = 0,
            ushort supportTile = TileID.ObsidianBrick,
            bool chest = false,
            string? name = null)
        {
            // --- Slide the subject right until its support strip misses every earlier subject.

            if (width <= 0 || height <= 0)
                throw new ArgumentOutOfRangeException(nameof(width), "Chamber subject size must be positive.");

            var placed = new Chamber(
                width,
                height,
                support,
                subjectTile,
                subjectFrameX,
                subjectFrameY,
                supportTile,
                chest,
                name);

            int x = _cursorX;
            Rectangle subject = new(x, _originY, width, height);
            List<Point> supports = BuildSupport(subject, support);
            int shifts = 0;
            while (HitsSubject(subject, supports) && shifts < MaxShift)
            {
                x++;
                shifts++;
                subject = new Rectangle(x, _originY, width, height);
                supports = BuildSupport(subject, support);
            }

            if (HitsSubject(subject, supports))
                throw new InvalidOperationException($"Chamber '{name ?? "subject"}' could not be placed without covering another subject.");

            Commit(placed, subject, supports);
            int gap = 0;
            if ((support & SupportSide.Left) != 0)
                gap++;
            if ((support & SupportSide.Right) != 0)
                gap++;
            _cursorX = subject.X + subject.Width + gap;
            return placed;
        }

        /// <summary>Places a chamber so <paramref name="edge"/> of <paramref name="anchors"/> is shared with this subject.</summary>
        public Chamber PushAgainst(
            IReadOnlyList<Chamber> anchors,
            SupportSide edge,
            int width,
            int height,
            SupportSide support = SupportSide.None,
            ushort? subjectTile = null,
            short subjectFrameX = 0,
            short subjectFrameY = 0,
            ushort supportTile = TileID.ObsidianBrick,
            bool chest = false,
            string? name = null)
        {
            // --- Keep the shared edge. Drop support cells that would cover a subject instead of leaving that edge.

            if (anchors is null || anchors.Count == 0)
                throw new ArgumentException("PushAgainst requires an anchor chamber.", nameof(anchors));
            if (width <= 0 || height <= 0)
                throw new ArgumentOutOfRangeException(nameof(width), "Chamber subject size must be positive.");
            if (edge is not (SupportSide.Left or SupportSide.Right or SupportSide.Top or SupportSide.Bottom))
                throw new ArgumentOutOfRangeException(nameof(edge), "PushAgainst takes one side.");

            Rectangle union = Union(anchors);
            var placed = new Chamber(
                width,
                height,
                support,
                subjectTile,
                subjectFrameX,
                subjectFrameY,
                supportTile,
                chest,
                name);

            Rectangle subject = Against(union, edge, width, height);
            int shifts = 0;
            while (OverlapsSubject(subject) && shifts < MaxShift)
            {
                shifts++;
                if (edge is SupportSide.Top or SupportSide.Bottom)
                    subject.X++;
                else
                    subject.Y++;
            }

            if (OverlapsSubject(subject))
                throw new InvalidOperationException($"Chamber '{name ?? "subject"}' overlaps another subject.");

            List<Point> supports = BuildSupport(subject, support);
            for (int i = supports.Count - 1; i >= 0; i--)
            {
                if (PointInSubject(supports[i]))
                    supports.RemoveAt(i);
            }

            Commit(placed, subject, supports);
            if (subject.Right > _cursorX)
                _cursorX = subject.Right;
            return placed;
        }

        /// <summary>Returns the named chamber.</summary>
        public Chamber Require(string name)
        {
            // --- Names are how fixtures find source, target, and chest after packing.

            if (!TryGet(name, out Chamber? chamber) || chamber is null)
                throw new InvalidOperationException($"Chamber stack has no chamber named '{name}'.");

            return chamber;
        }

        /// <summary>Finds a chamber by the name the test passed to Push.</summary>
        public bool TryGet(string name, out Chamber? chamber)
        {
            // --- Linear scan; a stack holds a handful of chambers.

            for (int i = 0; i < _chambers.Count; i++)
            {
                if (_chambers[i].Name == name)
                {
                    chamber = _chambers[i];
                    return true;
                }
            }

            chamber = null;
            return false;
        }

#if DEBUG
        /// <summary>Seats the player when a bottom support exists, applies tiles, runs <paramref name="body"/>, then restores.</summary>
        public IEnumerator Run(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            IEnumerator body,
            bool? seatInRange,
            Rectangle? reach)
        {
            // --- Seat first so authority range checks see the player beside the cells, then restore on the way out.

            Vector2 savedPosition = player.position;
            Vector2 savedVelocity = player.velocity;
            bool seated = false;
            bool restored = false;
            Point? seatPoint = null;
            try
            {
                if (seatInRange is bool inRange)
                {
                    if (!TryPickSeat(reach, inRange, out Point seat, out string? seatError))
                    {
                        LogPlacement(reporter, caseTag, null, "planned");
                        reporter.Fail(caseTag, seatError ?? "Chamber seat failed.", TestPhase.Setup);
                        yield break;
                    }

                    seatPoint = seat;
                    Teleport(player, seat, inRange, reach);
                    MpCoordinator.SetAuthorityAnchor(seat);
                    seated = true;

                    bool teleported = false;
                    string? teleportError = null;
                    IEnumerator teleport = MpCoordinator.RequestAuthorityTeleport(
                        player,
                        seat,
                        reporter,
                        caseTag,
                        (ok, err) =>
                        {
                            teleported = ok;
                            teleportError = err;
                        });
                    while (teleport.MoveNext())
                        yield return teleport.Current;

                    if (!teleported)
                    {
                        LogPlacement(reporter, caseTag, seatPoint, "planned");
                        reporter.Fail(caseTag, teleportError ?? "Authority teleport failed.", TestPhase.Setup);
                        yield break;
                    }

                    Teleport(player, seat, inRange, reach);
                    if (!SeatMatches(player, reach, inRange, seat, out string? seatMismatch))
                    {
                        LogPlacement(reporter, caseTag, seatPoint, "planned");
                        reporter.Fail(caseTag, seatMismatch ?? "Chamber seat contract failed.", TestPhase.Setup);
                        yield break;
                    }
                }

                LogPlacement(reporter, caseTag, seatPoint, "before stamp");

                bool applied = false;
                string? applyError = null;
                IEnumerator apply = Apply(reporter, caseTag, (ok, err) =>
                {
                    applied = ok;
                    applyError = err;
                });
                while (apply.MoveNext())
                    yield return apply.Current;

                if (!applied)
                {
                    reporter.Fail(caseTag, applyError ?? "Chamber apply failed.", TestPhase.Setup);
                    yield break;
                }

                LogPlacement(reporter, caseTag, seatPoint, "after stamp");

                if (body is not null)
                {
                    while (body.MoveNext())
                        yield return body.Current;
                }

                bool restoreOk = false;
                string? restoreError = null;
                IEnumerator restore = RestoreAwait(reporter, caseTag, (ok, err) =>
                {
                    restoreOk = ok;
                    restoreError = err;
                });
                while (restore.MoveNext())
                    yield return restore.Current;

                restored = true;
                if (!restoreOk)
                    reporter.Fail(caseTag, restoreError ?? "Chamber restore failed.", TestPhase.Teardown);
            }
            finally
            {
                if (!restored)
                    RestoreNow();

                if (seated && player is { active: true })
                {
                    player.Teleport(savedPosition, Style: 0);
                    player.velocity = savedVelocity;
                    MpCoordinator.SetAuthorityAnchor(null);
                    MpCoordinator.SendAuthorityTeleport(player);
                }

                (body as IDisposable)?.Dispose();
                Dispose();
            }
        }

        /// <summary>Writes chamber site depth, cell state, and overlap checks for the current phase.</summary>
        private void LogPlacement(ITestCaseReporter reporter, string caseTag, Point? seat, string phase)
        {
            // --- Site depth first, then one line per subject and support cell, then overlap and chest-reach checks.

            Point origin = new(_originX, _originY);
            Point playerTile = Main.LocalPlayer.Center.ToTileCoordinates();
            string seatText = seat is Point stand
                ? $"({stand.X},{stand.Y}) offset ({stand.X - origin.X},{stand.Y - origin.Y})"
                : "none";
            reporter.Info(
                $"{caseTag}: {phase} origin ({origin.X},{origin.Y}) player ({playerTile.X},{playerTile.Y}) offset ({playerTile.X - origin.X},{playerTile.Y - origin.Y}) seat {seatText}");
            LogSite(reporter, caseTag, phase);

            bool overlap = false;
            for (int i = 0; i < _chambers.Count; i++)
            {
                Chamber chamber = _chambers[i];
                Rectangle subject = chamber.Subject;
                string name = chamber.Name ?? "unnamed";
                reporter.Info(
                    $"{caseTag}: {phase} {name} subject offset ({subject.X - origin.X},{subject.Y - origin.Y}) size {subject.Width}x{subject.Height} chest={chamber.IsChest}");

                for (int y = subject.Y; y < subject.Bottom; y++)
                {
                    for (int x = subject.X; x < subject.Right; x++)
                    {
                        reporter.Info(
                            $"{caseTag}: {phase} {name} subject cell ({x},{y}) offset ({x - origin.X},{y - origin.Y}) {TileText(x, y)}");
                    }
                }

                for (int c = 0; c < chamber.SupportCells.Count; c++)
                {
                    Point cell = chamber.SupportCells[c];
                    reporter.Info(
                        $"{caseTag}: {phase} {name} support cell ({cell.X},{cell.Y}) offset ({cell.X - origin.X},{cell.Y - origin.Y}) {TileText(cell.X, cell.Y)}");
                }

                for (int j = i + 1; j < _chambers.Count; j++)
                {
                    Chamber other = _chambers[j];
                    string otherName = other.Name ?? "unnamed";
                    if (subject.Intersects(other.Subject))
                    {
                        overlap = true;
                        reporter.Info($"{caseTag}: {phase} OVERLAP {name} subject x {otherName} subject");
                    }

                    for (int c = 0; c < chamber.SupportCells.Count; c++)
                    {
                        Point cell = chamber.SupportCells[c];
                        if (other.Subject.Contains(cell.X, cell.Y))
                        {
                            overlap = true;
                            reporter.Info($"{caseTag}: {phase} OVERLAP {name} support ({cell.X},{cell.Y}) x {otherName} subject");
                        }
                    }

                    for (int c = 0; c < other.SupportCells.Count; c++)
                    {
                        Point cell = other.SupportCells[c];
                        if (subject.Contains(cell.X, cell.Y))
                        {
                            overlap = true;
                            reporter.Info($"{caseTag}: {phase} OVERLAP {otherName} support ({cell.X},{cell.Y}) x {name} subject");
                        }
                    }
                }
            }

            if (!overlap)
                reporter.Info($"{caseTag}: {phase} no subject overlap");

            if (TryGet("chest", out Chamber? chest) && chest is not null && TryGet("target", out Chamber? target) && target is not null)
                LogReach(reporter, caseTag, phase, "target", target.Subject, chest);

            if (TryGet("chest", out chest) && chest is not null && TryGet("targetB", out Chamber? targetB) && targetB is not null)
                LogReach(reporter, caseTag, phase, "targetB", targetB.Subject, chest);

            /// <summary>Names the live tile, wall, and liquid at one chamber cell.</summary>
            string TileText(int x, int y)
            {
                // --- Air or tile type, plus wall and liquid so an underground leak is visible.

                if (!WorldGen.InWorld(x, y))
                    return "out-of-world";

                Tile tile = Main.tile[x, y];
                string body;
                if (!tile.HasTile)
                    body = "air";
                else if (tile.TileType == TileID.ObsidianBrick)
                    body = "ObsidianBrick";
                else
                    body = $"type {tile.TileType}";

                return $"{body} wall={tile.WallType} liquid={tile.LiquidAmount}/{tile.LiquidType}";
            }
        }

        /// <summary>Writes world depth and the halo around the packed chambers.</summary>
        private void LogSite(ITestCaseReporter reporter, string caseTag, string phase)
        {
            // --- Compare origin Y to surface and rock layer, then count halo walls, liquid, and solid tiles.

            double surface = Main.worldSurface;
            double rock = Main.rockLayer;
            string band;
            if (_originY < surface)
                band = "surface";
            else if (_originY < rock)
                band = "underground";
            else if (_originY < Main.maxTilesY - 200)
                band = "cavern";
            else
                band = "underworld";

            int minX = _originX;
            int minY = _originY;
            int maxX = _originX;
            int maxY = _originY;
            for (int i = 0; i < _chambers.Count; i++)
            {
                Rectangle subject = _chambers[i].Subject;
                if (subject.Width <= 0 || subject.Height <= 0)
                    continue;

                minX = Math.Min(minX, subject.Left);
                minY = Math.Min(minY, subject.Top);
                maxX = Math.Max(maxX, subject.Right - 1);
                maxY = Math.Max(maxY, subject.Bottom - 1);
                for (int c = 0; c < _chambers[i].SupportCells.Count; c++)
                {
                    Point cell = _chambers[i].SupportCells[c];
                    minX = Math.Min(minX, cell.X);
                    minY = Math.Min(minY, cell.Y);
                    maxX = Math.Max(maxX, cell.X);
                    maxY = Math.Max(maxY, cell.Y);
                }
            }

            int haloWalls = 0;
            int haloLiquid = 0;
            int haloSolid = 0;
            int haloCells = 0;
            for (int y = minY - 1; y <= maxY + 1; y++)
            {
                for (int x = minX - 1; x <= maxX + 1; x++)
                {
                    bool inside = x >= minX && x <= maxX && y >= minY && y <= maxY;
                    if (inside || !WorldGen.InWorld(x, y))
                        continue;

                    haloCells++;
                    Tile tile = Main.tile[x, y];
                    if (tile.WallType != WallID.None)
                        haloWalls++;
                    if (tile.LiquidAmount > 0)
                        haloLiquid++;
                    if (tile.HasTile && Main.tileSolid[tile.TileType])
                        haloSolid++;
                }
            }

            reporter.Info(
                $"{caseTag}: {phase} site origin=({_originX},{_originY}) worldSurface={surface:0.##} rockLayer={rock:0.##} band={band} depthBelowSurface={_originY - surface:0.##} halo walls={haloWalls}/{haloCells} liquid={haloLiquid}/{haloCells} solid={haloSolid}/{haloCells}");
        }

        /// <summary>Writes whether the inflated target still contains every chest cell.</summary>
        private static void LogReach(
            ITestCaseReporter reporter,
            string caseTag,
            string phase,
            string targetName,
            Rectangle target,
            Chamber chest)
        {
            // --- Inflate the target the same way paste reach does, then list any chest cell outside it.

            Rectangle search = target;
            search.Inflate(Inventory.ReachTiles, Inventory.ReachTiles);
            string misses = string.Empty;
            Rectangle subject = chest.Subject;
            for (int y = subject.Y; y < subject.Bottom; y++)
            {
                for (int x = subject.X; x < subject.Right; x++)
                {
                    if (search.Contains(x, y))
                        continue;

                    if (misses.Length > 0)
                        misses += " ";
                    misses += $"({x},{y})";
                }
            }

            reporter.Info(misses.Length == 0
                ? $"{caseTag}: {phase} {targetName} reach covers every chest cell"
                : $"{caseTag}: {phase} {targetName} reach misses {misses}");
        }
#endif

        /// <summary>Drops this stack and unregisters it when it is the active one.</summary>
        public void Dispose()
        {
            // --- A second BeginStack is allowed once this stack is gone.

            if (_disposed)
                return;

            _disposed = true;
            _chamber.ReleaseActiveStack(this);
        }

        /// <summary>Packs a 1×1 discovery subject, snapshots the ring and convert neighborhood, then stamps DemoniteBrick around the origin.</summary>
        internal void StampDiscoverySite(int extraRadius)
        {
            // --- Snapshot first, clear the focal cell, then write the same 8-neighbor DemoniteBrick ring discovery used before.

            if (_chambers.Count == 0)
                Push(1, 1, name: "discovery");

            Point origin = _chambers[0].Origin;
            var writes = new List<StampCell>
            {
                new(origin.X, origin.Y, 0, 0, 0),
            };

            foreach ((int dx, int dy) in TestChamberSystem.RingOffsets)
                writes.Add(new StampCell(origin.X + dx, origin.Y + dy, TileID.DemoniteBrick, 0, 0));

            Remember(writes);

            // Convert size 3 can mutate tiles outside the 8-ring; snapshot those cells without restamping them.
            if (extraRadius > 0)
            {
                var extra = new List<StampCell>();
                for (int dy = -extraRadius; dy <= extraRadius; dy++)
                {
                    for (int dx = -extraRadius; dx <= extraRadius; dx++)
                        extra.Add(new StampCell(origin.X + dx, origin.Y + dy, 0, 0, 0));
                }

                Remember(extra);
            }

            WriteAll(writes);
        }

#if DEBUG
        /// <summary>Writes configured subject and support tiles on the paste authority and waits until they are visible.</summary>
        private IEnumerator Apply(ITestCaseReporter reporter, string caseTag, Action<bool, string?> onComplete)
        {
            // --- Local owners write in process. A remote client sends the same cells to the server.

            List<StampCell> writes = CollectWrites();
            if (!MpCoordinator.CanMutateWorldLocally())
                writes = NearPlayer(writes);

            if (!CellsInWorld(writes, out string? worldError))
            {
                onComplete(false, worldError);
                yield break;
            }

            if (MpCoordinator.CanMutateWorldLocally())
            {
                Remember(writes);
                WriteAll(writes);
                reporter.Info($"{caseTag}: chamber stack applied {writes.Count} cell(s) locally.");
                onComplete(true, null);
                yield break;
            }

            Remember(writes);

            Mod mod = ModContent.GetInstance<global::TheArchitectsBlueprintMod.TheArchitectsBlueprintMod>();
            int correlationId = MpNetworking.NextCorrelationId();
            if (!MpNetworking.TryBeginClientPending(correlationId))
            {
                onComplete(false, "Failed to register chamber stamp correlation id.");
                yield break;
            }

            MpNetworking.SendStampRequest(
                mod,
                correlationId,
                MpCoordinator.ResolveAuthorityAnchor(Main.LocalPlayer),
                MpCoordinator.ResolveAuthoritySeatOffsetY(),
                writes);

            bool ackOk = false;
            string? ackError = null;
            IEnumerator waitAck = MpCoordinator.AwaitClientAck(correlationId, reporter, caseTag, "chamber-stamp", (ok, err) =>
            {
                ackOk = ok;
                ackError = err;
            });
            while (waitAck.MoveNext())
                yield return waitAck.Current;

            if (!ackOk)
            {
                onComplete(false, ackError ?? "Chamber stamp ACK failed.");
                yield break;
            }

            IEnumerator waitVisible = WaitUntilMatch(writes, expectStamp: true, onComplete);
            while (waitVisible.MoveNext())
                yield return waitVisible.Current;
        }

        /// <summary>Restores snapshotted cells and waits for the remote client to see them.</summary>
        private IEnumerator RestoreAwait(ITestCaseReporter reporter, string caseTag, Action<bool, string?> onComplete)
        {
            // --- The process that wrote the cells puts the snapshots back.

            if (_snapshots.Count == 0)
            {
                onComplete(true, null);
                yield break;
            }

            if (MpCoordinator.CanMutateWorldLocally())
            {
                bool matched = RestoreLocal();
                onComplete(matched, matched ? null : "Chamber cell was not restored.");
                yield break;
            }

            Mod mod = ModContent.GetInstance<global::TheArchitectsBlueprintMod.TheArchitectsBlueprintMod>();
            int correlationId = MpNetworking.NextCorrelationId();
            if (!MpNetworking.TryBeginClientPending(correlationId))
            {
                onComplete(false, "Failed to register chamber restore correlation id.");
                yield break;
            }

            MpNetworking.SendRestoreRequest(mod, correlationId);

            bool ackOk = false;
            string? ackError = null;
            IEnumerator waitAck = MpCoordinator.AwaitClientAck(correlationId, reporter, caseTag, "chamber-restore", (ok, err) =>
            {
                ackOk = ok;
                ackError = err;
            });
            while (waitAck.MoveNext())
                yield return waitAck.Current;

            if (!ackOk)
            {
                onComplete(false, ackError ?? "Chamber restore ACK failed.");
                yield break;
            }

            List<StampCell> expected = SnapshotAsCells();
            IEnumerator waitVisible = WaitUntilMatch(expected, expectStamp: false, onComplete);
            while (waitVisible.MoveNext())
                yield return waitVisible.Current;
        }
#endif

        /// <summary>Writes local snapshots back and reports whether the live cells match.</summary>
        internal bool RestoreLocal()
        {
            // --- Compare after the write so a failed snapshot restore still fails the teardown check.

            for (int i = _snapshots.Count - 1; i >= 0; i--)
            {
                (int x, int y, TestChamberSystem.CellSnapshot snapshot) = _snapshots[i];
                _chamber.RestoreCell(x, y, snapshot);
                SyncCell(x, y);
            }

            if (_snapshots.Count > 0)
            {
                int minX = _snapshots[0].X;
                int minY = _snapshots[0].Y;
                int maxX = _snapshots[0].X;
                int maxY = _snapshots[0].Y;
                for (int i = 1; i < _snapshots.Count; i++)
                {
                    (int x, int y, _) = _snapshots[i];
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }

                _chamber.ClearChamberActors(new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1));
            }

            bool matched = MatchesSnapshots();
            _snapshots.Clear();
            return matched;
        }

#if DEBUG
        /// <summary>Puts local snapshots back, or asks the server to, without waiting.</summary>
        private void RestoreNow()
        {
            // --- Failure paths cannot yield. Local restore finishes here; a remote send is fire-and-forget.

            if (MpCoordinator.CanMutateWorldLocally())
            {
                RestoreLocal();
                return;
            }

            if (_snapshots.Count == 0)
                return;

            Mod mod = ModContent.GetInstance<global::TheArchitectsBlueprintMod.TheArchitectsBlueprintMod>();
            MpNetworking.SendRestoreRequest(mod, MpNetworking.NextCorrelationId());
            _snapshots.Clear();
        }

        /// <summary>Moves the player onto the in-range or out-of-range chamber seat and waits for the authority.</summary>
        public IEnumerator MoveToSeat(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            bool inRange,
            Rectangle? reach)
        {
            // --- Pick the seat, teleport locally, then ask the authority to match that stand.

            if (!TryPickSeat(reach, inRange, out Point seat, out string? seatError))
            {
                reporter.Fail(caseTag, seatError ?? "Chamber seat failed.", TestPhase.Setup);
                yield break;
            }

            Teleport(player, seat, inRange, reach);
            MpCoordinator.SetAuthorityAnchor(seat);

            bool teleported = false;
            string? teleportError = null;
            IEnumerator teleport = MpCoordinator.RequestAuthorityTeleport(
                player,
                seat,
                reporter,
                caseTag,
                (ok, err) =>
                {
                    teleported = ok;
                    teleportError = err;
                });
            while (teleport.MoveNext())
                yield return teleport.Current;

            if (!teleported)
            {
                reporter.Fail(caseTag, teleportError ?? "Authority teleport failed.", TestPhase.Setup);
                yield break;
            }

            Teleport(player, seat, inRange, reach);
            if (!SeatMatches(player, reach, inRange, seat, out string? seatMismatch))
                reporter.Fail(caseTag, seatMismatch ?? "Chamber seat contract failed.", TestPhase.Setup);
        }

        /// <summary>Picks a bottom support cell inside reach, or one step beyond the reach inflate.</summary>
        internal bool TryPickSeat(Rectangle? reach, bool inRange, out Point seat, out string? error)
        {
            // --- Stand beside the paste subject when a platform allows it, so the player does not occupy the cells being pasted.

            seat = default;
            error = null;
            List<Point> bottoms = BottomCells();
            if (bottoms.Count == 0)
            {
                error = "Seating needs a Bottom support, and this stack has none.";
                return false;
            }

            Rectangle area = reach ?? _chambers[0].Subject;
            Rectangle search = area;
            search.Inflate(Inventory.ReachTiles, Inventory.ReachTiles);

            Point? beside = null;
            Point? underReach = null;
            Point? inside = null;
            for (int i = 0; i < bottoms.Count; i++)
            {
                Point cell = bottoms[i];
                if (!search.Contains(cell.X, cell.Y))
                    continue;

                inside ??= cell;
                if (cell.Y == area.Bottom && (cell.X < area.Left || cell.X >= area.Right))
                    beside ??= cell;
                if (cell.Y == area.Bottom && cell.X >= area.Left && cell.X < area.Right)
                    underReach ??= cell;
            }

            Point stand;
            if (beside is Point side)
            {
                stand = side;
            }
            else if ((underReach ?? inside) is Point underSubject)
            {
                stand = new Point(area.Left - 1, underSubject.Y);
                if (!WorldGen.InWorld(stand.X, stand.Y) || !search.Contains(stand.X, stand.Y))
                {
                    error = $"No in-reach stand sits beside the paste subject ({area.X},{area.Y} {area.Width}x{area.Height}).";
                    return false;
                }

                _seatPad = stand;
            }
            else
            {
                error = "No bottom support cell sits inside the paste reach ring.";
                return false;
            }

            if (inRange)
            {
                seat = stand;
                return true;
            }

            seat = new Point(stand.X, stand.Y + Inventory.ReachTiles + 1);
            if (!WorldGen.InWorld(seat.X, seat.Y))
            {
                error = $"Out-of-range seat ({seat.X},{seat.Y}) is outside the world.";
                return false;
            }

            return true;
        }

        /// <summary>True when the live player pose matches the requested in-range or out-of-range seat.</summary>
        private bool SeatMatches(Player player, Rectangle? reach, bool inRange, Point seat, out string? error)
        {
            // --- In range, require reach and a hitbox clear of the subject. Out of range, keep the center on the seat tile.

            error = null;
            Rectangle area = reach ?? _chambers[0].Subject;
            Rectangle search = area;
            search.Inflate(Inventory.ReachTiles, Inventory.ReachTiles);
            Point live = player.Center.ToTileCoordinates();
            bool liveInRange = search.Contains(live.X, live.Y);
            bool seatInRange = search.Contains(seat.X, seat.Y);
            Rectangle subject = new(area.X * 16, area.Y * 16, area.Width * 16, area.Height * 16);
            bool overlapsSubject = player.Hitbox.Intersects(subject);
            if (inRange && liveInRange && seatInRange && !overlapsSubject)
                return true;
            if (!inRange && live == seat && !liveInRange && !seatInRange)
                return true;

            error =
                $"Seat contract failed. requested={(inRange ? "in-range" : "out-of-range")} seat=({seat.X},{seat.Y}) player=({live.X},{live.Y}) overlap={overlapsSubject} target=({area.X},{area.Y} {area.Width}x{area.Height}).";
            return false;
        }
#endif

        /// <summary>Records a placed subject and the support cells that survived the overlap rule.</summary>
        private void Commit(Chamber placed, Rectangle subject, List<Point> supports)
        {
            // --- Subjects are exclusive. Support cells were already filtered.

            placed.Subject = subject;
            for (int i = 0; i < supports.Count; i++)
                placed.SupportCells.Add(supports[i]);
            _chambers.Add(placed);
        }

        /// <summary>True when the rectangle or any support cell covers an existing subject.</summary>
        private bool HitsSubject(Rectangle subject, List<Point> supports)
        {
            // --- Support may overlap other support. It may not cover a subject, and subjects may not cover each other.

            if (OverlapsSubject(subject))
                return true;

            for (int i = 0; i < supports.Count; i++)
            {
                if (PointInSubject(supports[i]))
                    return true;
            }

            return false;
        }

        /// <summary>True when <paramref name="subject"/> intersects a chamber already on the stack.</summary>
        private bool OverlapsSubject(Rectangle subject)
        {
            for (int i = 0; i < _chambers.Count; i++)
            {
                if (_chambers[i].Subject.Intersects(subject))
                    return true;
            }

            return false;
        }

        /// <summary>True when <paramref name="cell"/> lies inside a placed subject.</summary>
        private bool PointInSubject(Point cell)
        {
            for (int i = 0; i < _chambers.Count; i++)
            {
                if (_chambers[i].Subject.Contains(cell.X, cell.Y))
                    return true;
            }

            return false;
        }

        /// <summary>Builds the one-cell strip on each requested side of <paramref name="subject"/>.</summary>
        private static List<Point> BuildSupport(Rectangle subject, SupportSide support)
        {
            // --- Each side is a single row or column flush with the subject.

            var cells = new List<Point>();
            if ((support & SupportSide.Left) != 0)
            {
                for (int y = subject.Y; y < subject.Bottom; y++)
                    cells.Add(new Point(subject.X - 1, y));
            }

            if ((support & SupportSide.Right) != 0)
            {
                for (int y = subject.Y; y < subject.Bottom; y++)
                    cells.Add(new Point(subject.Right, y));
            }

            if ((support & SupportSide.Top) != 0)
            {
                for (int x = subject.X; x < subject.Right; x++)
                    cells.Add(new Point(x, subject.Y - 1));
            }

            if ((support & SupportSide.Bottom) != 0)
            {
                for (int x = subject.X; x < subject.Right; x++)
                    cells.Add(new Point(x, subject.Bottom));
            }

            return cells;
        }

        /// <summary>Returns the bounding rectangle of the anchor subjects.</summary>
        private static Rectangle Union(IReadOnlyList<Chamber> anchors)
        {
            // --- The shared edge is the outer edge of every anchor, not of the first one only.

            Rectangle union = anchors[0].Subject;
            for (int i = 1; i < anchors.Count; i++)
            {
                Rectangle next = anchors[i].Subject;
                int left = Math.Min(union.X, next.X);
                int top = Math.Min(union.Y, next.Y);
                int right = Math.Max(union.Right, next.Right);
                int bottom = Math.Max(union.Bottom, next.Bottom);
                union = new Rectangle(left, top, right - left, bottom - top);
            }

            return union;
        }

        /// <summary>Places a width/height rectangle against one edge of <paramref name="union"/>.</summary>
        private static Rectangle Against(Rectangle union, SupportSide edge, int width, int height)
        {
            // --- The new subject shares that edge and is aligned to the union's minimum corner.

            return edge switch
            {
                SupportSide.Top => new Rectangle(union.X, union.Y - height, width, height),
                SupportSide.Bottom => new Rectangle(union.X, union.Bottom, width, height),
                SupportSide.Left => new Rectangle(union.X - width, union.Y, width, height),
                _ => new Rectangle(union.Right, union.Y, width, height),
            };
        }

        /// <summary>Collects every bottom support cell that was actually placed.</summary>
        private List<Point> BottomCells()
        {
            var cells = new List<Point>();
            for (int i = 0; i < _chambers.Count; i++)
            {
                if ((_chambers[i].Support & SupportSide.Bottom) == 0)
                    continue;

                for (int c = 0; c < _chambers[i].SupportCells.Count; c++)
                {
                    Point cell = _chambers[i].SupportCells[c];
                    if (cell.Y == _chambers[i].Subject.Bottom)
                        cells.Add(cell);
                }
            }

            if (_seatPad is Point pad)
                cells.Add(pad);

            return cells;
        }

        /// <summary>Lists the tile writes for every non-chest subject and kept support cell.</summary>
        private List<StampCell> CollectWrites()
        {
            // --- Air subjects stamp as type 0 so leftover walls and frames cannot survive apply.

            var writes = new List<StampCell>();
            for (int i = 0; i < _chambers.Count; i++)
            {
                Chamber chamber = _chambers[i];
                for (int c = 0; c < chamber.SupportCells.Count; c++)
                {
                    Point cell = chamber.SupportCells[c];
                    writes.Add(new StampCell(cell.X, cell.Y, chamber.SupportTile, 0, 0));
                }

                if (chamber.IsChest)
                    continue;

                ushort tileType = chamber.SubjectTile ?? 0;
                short frameX = chamber.SubjectTile is null ? (short)0 : chamber.SubjectFrameX;
                short frameY = chamber.SubjectTile is null ? (short)0 : chamber.SubjectFrameY;
                for (int y = chamber.Subject.Y; y < chamber.Subject.Bottom; y++)
                {
                    for (int x = chamber.Subject.X; x < chamber.Subject.Right; x++)
                        writes.Add(new StampCell(x, y, tileType, frameX, frameY));
                }
            }

            if (_seatPad is Point pad)
            {
                ushort padTile = _chambers.Count > 0 ? _chambers[0].SupportTile : TileID.ObsidianBrick;
                writes.Add(new StampCell(pad.X, pad.Y, padTile, 0, 0));
            }

            return writes;
        }

#if DEBUG
        /// <summary>Turns local snapshots into the tile state restore should make visible.</summary>
        private List<StampCell> SnapshotAsCells()
        {
            // --- HasTile false is represented by tile type 0 so the waiter can poll air.

            var cells = new List<StampCell>(_snapshots.Count);
            for (int i = 0; i < _snapshots.Count; i++)
            {
                (int x, int y, TestChamberSystem.CellSnapshot snapshot) = _snapshots[i];
                ushort type = snapshot.HasTile ? (ushort)snapshot.TileType : (ushort)0;
                cells.Add(new StampCell(x, y, type, 0, 0));
            }

            return cells;
        }
#endif

        /// <summary>Snapshots each write once, before the first mutation of that cell.</summary>
        private void Remember(List<StampCell> writes)
        {
            for (int i = 0; i < writes.Count; i++)
            {
                StampCell cell = writes[i];
                if (!WorldGen.InWorld(cell.X, cell.Y))
                    continue;

                bool seen = false;
                for (int s = 0; s < _snapshots.Count; s++)
                {
                    if (_snapshots[s].X == cell.X && _snapshots[s].Y == cell.Y)
                    {
                        seen = true;
                        break;
                    }
                }

                if (!seen)
                    _snapshots.Add((cell.X, cell.Y, _chamber.SaveCell(cell.X, cell.Y)));
            }
        }

        /// <summary>Writes every stamp on this process and syncs it when this process is the listen host.</summary>
        private void WriteAll(List<StampCell> writes)
        {
            for (int i = 0; i < writes.Count; i++)
            {
                StampCell cell = writes[i];
                _chamber.WriteStampedCell(cell.X, cell.Y, cell.TileType, cell.FrameX, cell.FrameY);
                SyncCell(cell.X, cell.Y);
            }

            if (writes.Count > 0)
            {
                int minX = writes[0].X;
                int minY = writes[0].Y;
                int maxX = writes[0].X;
                int maxY = writes[0].Y;
                for (int i = 1; i < writes.Count; i++)
                {
                    StampCell cell = writes[i];
                    if (cell.X < minX) minX = cell.X;
                    if (cell.Y < minY) minY = cell.Y;
                    if (cell.X > maxX) maxX = cell.X;
                    if (cell.Y > maxY) maxY = cell.Y;
                }

                _chamber.ClearChamberActors(new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1));
            }
        }

        /// <summary>True when every coordinate is inside the loaded world.</summary>
        private static bool CellsInWorld(List<StampCell> writes, out string? error)
        {
            for (int i = 0; i < writes.Count; i++)
            {
                if (!WorldGen.InWorld(writes[i].X, writes[i].Y))
                {
                    error = $"Chamber cell ({writes[i].X},{writes[i].Y}) is outside the world.";
                    return false;
                }
            }

            error = null;
            return true;
        }

#if DEBUG
        /// <summary>Polls until each cell shows the expected tile type, or the frame budget ends.</summary>
        private static IEnumerator WaitUntilMatch(List<StampCell> expected, bool expectStamp, Action<bool, string?> onComplete)
        {
            // --- Tile type 0 means air. Stamped cells must show the requested type.

            for (int frame = 0; frame < SyncTimeoutFrames; frame++)
            {
                if (AllMatch(expected))
                {
                    onComplete(true, null);
                    yield break;
                }

                yield return null;
            }

            onComplete(false, expectStamp
                ? $"Chamber stamp not visible within {SyncTimeoutFrames} frames."
                : "Chamber cell was not restored.");
        }

        /// <summary>True when every expected cell currently has that tile type.</summary>
        private static bool AllMatch(List<StampCell> expected)
        {
            for (int i = 0; i < expected.Count; i++)
            {
                StampCell cell = expected[i];
                if (!WorldGen.InWorld(cell.X, cell.Y))
                    return false;

                Tile tile = Main.tile[cell.X, cell.Y];
                if (cell.TileType == 0)
                {
                    if (tile.HasTile || tile.WallType != WallID.None)
                        return false;
                    continue;
                }

                if (!tile.HasTile || tile.TileType != cell.TileType)
                    return false;
            }

            return true;
        }

        /// <summary>Drops stamp cells the seated player is not allowed to ask a remote server to edit.</summary>
        private static List<StampCell> NearPlayer(List<StampCell> writes)
        {
            // --- The 8-tile guard is the same cap world setup uses. Far platform cells on a wide payload are skipped.

            Point playerTile = Main.LocalPlayer.Center.ToTileCoordinates();
            var near = new List<StampCell>(writes.Count);
            for (int i = 0; i < writes.Count; i++)
            {
                StampCell cell = writes[i];
                int dist = Math.Max(Math.Abs(cell.X - playerTile.X), Math.Abs(cell.Y - playerTile.Y));
                if (dist <= MpNetworking.MaxPlayerTileDistance)
                    near.Add(cell);
            }

            return near;
        }

        /// <summary>Moves the player onto the seat, standing clear of the paste subject when in range.</summary>
        private static void Teleport(Player player, Point seat, bool inRange, Rectangle? reach)
        {
            // --- In range, stand on the platform and keep the hitbox out of the subject. Out of range, park the center on the seat tile.

            Vector2 dest;
            if (inRange)
            {
                // Stand with feet on the platform so PlaceTile EmptyTile does not see the player inside the work cell.
                float x = seat.X * 16f + 8f - player.width / 2f;
                float y = seat.Y * 16f - player.height;
                if (reach is Rectangle area)
                {
                    Rectangle hit = new((int)x, (int)y, player.width, player.height);
                    Rectangle subject = new(area.X * 16, area.Y * 16, area.Width * 16, area.Height * 16);
                    if (hit.Intersects(subject))
                    {
                        // Slide fully beside the subject when the seat sits on its left or right edge.
                        if (seat.X < area.Left)
                            x = area.Left * 16f - player.width;
                        else if (seat.X >= area.Right)
                            x = area.Right * 16f;
                    }
                }

                dest = new Vector2(x, y);
            }
            else
            {
                dest = new Vector2(seat.X * 16f + 8f, seat.Y * 16f + 8f) - player.Size / 2f;
            }

            player.Teleport(dest, Style: 0);
            player.velocity = Vector2.Zero;
        }
#endif

        /// <summary>True when every local snapshot matches the live cell.</summary>
        private bool MatchesSnapshots()
        {
            for (int i = 0; i < _snapshots.Count; i++)
            {
                (int x, int y, TestChamberSystem.CellSnapshot snapshot) = _snapshots[i];
                TestChamberSystem.CellSnapshot current = _chamber.SaveCell(x, y);
                if (current.HasTile != snapshot.HasTile
                    || current.TileType != snapshot.TileType
                    || current.WallType != snapshot.WallType)
                    return false;
            }

            return true;
        }

        /// <summary>Broadcasts one cell when this process is the dedicated server or the listen host.</summary>
        private static void SyncCell(int x, int y)
        {
            if (Main.netMode == NetmodeID.Server || TileMappingAuthority.IsLocalHostClient())
                NetMessage.SendTileSquare(-1, x, y, 1);
        }
    }
}
