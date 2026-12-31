#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.TileMapping;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Opens a discovery chamber stack, stamps the work site, and restores the captured cells.</summary>
    internal static class DiscoveryChamberFixture
    {
        /// <summary>The loaded mod instance used by discovery enumerators.</summary>
        internal static Mod Mod =>
            ModContent.GetInstance<global::TheArchitectsBlueprintMod.TheArchitectsBlueprintMod>();

        /// <summary>One captured tile/wall cell used to assert restore.</summary>
        internal readonly struct CapturedCell
        {
            public CapturedCell(int x, int y, TestChamberSystem.CellSnapshot snapshot)
            {
                X = x;
                Y = y;
                Snapshot = snapshot;
            }

            public int X { get; }
            public int Y { get; }
            public TestChamberSystem.CellSnapshot Snapshot { get; }
        }

        /// <summary>Stamps a discovery site, runs the body, then restores the pre-stamp cells.</summary>
        internal static IEnumerator RunStamped(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            int extraRadius,
            Func<Point, IReadOnlyList<CapturedCell>, IEnumerator> body)
        {
            // --- Capture the neighborhood, stamp the Demonite ring, then restore even when the body fails.

            _ = player;
            ChamberStack? stack = null;
            Point origin = Point.Zero;
            List<CapturedCell> before = [];
            int captureRadius = extraRadius > 0 ? extraRadius : 1;

            IEnumerator stampedBody = PumpStampedBody();
            return Workflow.Run(
                reporter,
                caseTag,
                stampedBody,
                precondition: () =>
                {
                    if (!TestChamberSystem.Instance.TryGetOrigin(out origin))
                        return "Test chamber origin is not set.";
                    if (!WorldGen.InWorld(origin.X - captureRadius, origin.Y - captureRadius)
                        || !WorldGen.InWorld(origin.X + captureRadius, origin.Y + captureRadius))
                        return $"Discovery neighborhood around ({origin.X},{origin.Y}) is outside the world.";
                    return null;
                },
                forward: () =>
                {
                    before = CaptureNeighborhood(origin, captureRadius);
                    stack = TestChamberSystem.Instance.BeginStack();
                    stack.StampDiscoverySite(extraRadius);
                },
                setupPostcondition: () => DescribeStamp(origin),
                teardown: () =>
                {
                    if (stack is null)
                        return;

                    stack.RestoreLocal();
                    stack.Dispose();
                    stack = null;
                },
                restorationPostcondition: () => DescribeRestore(before));

            IEnumerator PumpStampedBody()
            {
                // --- Body starts after Workflow forward, so origin and capture are already filled.

                IEnumerator inner = body(origin, before);
                while (inner.MoveNext())
                    yield return inner.Current;
            }
        }

        /// <summary>Captures every cell in the square of the given Chebyshev radius.</summary>
        internal static List<CapturedCell> CaptureNeighborhood(Point origin, int radius)
        {
            // --- Save tile presence, type, and wall so restore can be compared later.

            var cells = new List<CapturedCell>();
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = origin.X + dx;
                    int y = origin.Y + dy;
                    cells.Add(new CapturedCell(x, y, TestChamberSystem.Instance.SaveCell(x, y)));
                }
            }

            return cells;
        }

        /// <summary>Returns a failure message when any captured cell no longer matches the live world.</summary>
        internal static string? DescribeRestore(IReadOnlyList<CapturedCell> before)
        {
            // --- Compare HasTile, TileType, and WallType against the pre-stamp capture.

            for (int i = 0; i < before.Count; i++)
            {
                CapturedCell cell = before[i];
                TestChamberSystem.CellSnapshot live = TestChamberSystem.Instance.SaveCell(cell.X, cell.Y);
                if (live.HasTile != cell.Snapshot.HasTile
                    || live.TileType != cell.Snapshot.TileType
                    || live.WallType != cell.Snapshot.WallType)
                {
                    return $"Cell ({cell.X},{cell.Y}) was not restored.";
                }
            }

            return TestChamberSystem.Instance.ActiveStack is null
                ? null
                : "A chamber stack remained active after discovery restore.";
        }

        /// <summary>True when the in-memory placement map contains the item on the given tile.</summary>
        internal static bool MapHasTileItem(PlacementInteractionMap map, int tileId, int itemId)
        {
            // --- Scan tile-first rows for a matching item id.

            foreach ((int mappedTileId, List<InteractionEntry> entries) in map.GetAllTileEntries())
            {
                if (mappedTileId != tileId)
                    continue;

                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].ItemId == itemId)
                        return true;
                }
            }

            return false;
        }

        /// <summary>Pumps a discovery enumerator until the Demonite ring is stamped, then cancels it.</summary>
        internal static IEnumerator CancelAfterStamp(
            IEnumerator enumerator,
            Action onCancel,
            Point origin,
            Action<bool> onStamped)
        {
            // --- Stop as soon as the ring appears so a full scan cannot write source maps.

            bool stamped = false;
            try
            {
                for (int step = 0; step < 30; step++)
                {
                    if (!enumerator.MoveNext())
                        break;

                    yield return enumerator.Current;
                    Tile ring = Main.tile[origin.X - 1, origin.Y];
                    if (ring.HasTile && ring.TileType == TileID.DemoniteBrick)
                    {
                        stamped = true;
                        break;
                    }
                }

                if (stamped)
                    onCancel();
            }
            finally
            {
                (enumerator as IDisposable)?.Dispose();
            }

            onStamped(stamped);
        }

        /// <summary>Returns a failure message when the stamped origin or Demonite ring is wrong.</summary>
        private static string? DescribeStamp(Point origin)
        {
            // --- Discovery stamps air at the focal cell and DemoniteBrick on the eight neighbors.

            Tile focal = Main.tile[origin.X, origin.Y];
            if (focal.HasTile)
                return $"Discovery origin ({origin.X},{origin.Y}) still has a tile after the stamp.";

            foreach ((int dx, int dy) in TestChamberSystem.RingOffsets)
            {
                int x = origin.X + dx;
                int y = origin.Y + dy;
                Tile ring = Main.tile[x, y];
                if (!ring.HasTile || ring.TileType != TileID.DemoniteBrick)
                    return $"Discovery ring cell ({x},{y}) is not DemoniteBrick.";
            }

            return TestChamberSystem.Instance.ActiveStack is null
                ? "Discovery stamp did not leave an active chamber stack."
                : null;
        }
    }
}
#endif
