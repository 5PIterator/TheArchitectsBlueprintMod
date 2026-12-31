#if DEBUG
#nullable enable

using System;
using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>
    /// Test Fixture chain for 2x2 chest paste:
    /// ChestChambersPlaced → chests stamped in the case body → paste → teardown.
    /// </summary>
    internal static class ChestPasteFixture
    {
        /// <summary>Chest multitile width and height.</summary>
        public const int Size = 2;

        /// <summary>Packs source and target 2x2 chambers, seats the player, then runs <paramref name="body"/>.</summary>
        public static IEnumerator Run(
            Player player,
            IEnumerator body,
            ITestCaseReporter reporter,
            string caseTag)
        {
            // --- Bottom support holds the chest. Subjects start as air so the case can PlaceChest.

            if (!TestChamberSystem.Instance.HasOrigin)
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.", TestPhase.Setup);
                yield break;
            }

            ChamberStack stack = TestChamberSystem.Instance.BeginStack();
            IEnumerator? run = null;
            try
            {
                stack.Push(Size, Size, SupportSide.Bottom, supportTile: TileID.ObsidianBrick, name: "source");
                Chamber target = stack.Push(Size, Size, SupportSide.Bottom, supportTile: TileID.ObsidianBrick, name: "target");
                run = stack.Run(player, reporter, caseTag, body, seatInRange: true, reach: target.Subject);
                while (run.MoveNext())
                    yield return run.Current;
            }
            finally
            {
                if (run is null)
                    stack.Dispose();
                (run as IDisposable)?.Dispose();
            }
        }

        /// <summary>Places a wood chest at the origin, replacing any prior chest there.</summary>
        public static bool TryPlaceChest(Point origin, out string? error)
        {
            // --- Tear down leftovers, then PlaceChest so tiles and the table entry both exist.

            error = null;
            TearDown(origin);
            // PlaceChest takes the bottom-left tile. The chamber origin is the 2x2 top-left.
            int placeX = origin.X;
            int placeY = origin.Y + 1;
            int chestIndex = WorldGen.PlaceChest(placeX, placeY, TileID.Containers, notNearOtherChests: false, style: 0);
            if (chestIndex < 0 || !TryFindChest(origin, out Chest? chest) || chest is null)
            {
                var footprint = new System.Text.StringBuilder();
                footprint.Append("subject");
                for (int dy = 0; dy < Size; dy++)
                {
                    for (int dx = 0; dx < Size; dx++)
                    {
                        int x = origin.X + dx;
                        int y = origin.Y + dy;
                        footprint.Append($" ({x},{y})={DescribeLiveCell(x, y)}");
                    }
                }

                footprint.Append(" floor");
                for (int dx = 0; dx < Size; dx++)
                {
                    int x = origin.X + dx;
                    int y = origin.Y + Size;
                    footprint.Append($" ({x},{y})={DescribeLiveCell(x, y)}");
                }

                error =
                    $"Failed to place chest at top-left ({origin.X},{origin.Y}); PlaceChest({placeX},{placeY}) returned {chestIndex}. "
                    + footprint;
                return false;
            }

            ClearItems(chest);
            return true;
        }

        /// <summary>Writes one item stack into chest slot 0.</summary>
        public static bool TryStockSlot0(Point origin, int itemType, int stack, out string? error)
        {
            // --- Slot 0 is the identity slot the paste cases assert.

            error = null;
            if (!TryFindChest(origin, out Chest? chest) || chest is null)
            {
                error = $"No chest at ({origin.X},{origin.Y}) to stock.";
                return false;
            }

            chest.item[0] ??= new Item();
            chest.item[0].SetDefaults(itemType);
            chest.item[0].stack = Math.Max(1, stack);
            return true;
        }

        /// <summary>Reads chest slot 0, treating a missing chest as air.</summary>
        public static bool TryReadSlot0(Point origin, out int itemType, out int stack)
        {
            // --- Cases compare type and stack after paste arrows land.

            itemType = 0;
            stack = 0;
            if (!TryFindChest(origin, out Chest? chest) || chest is null || chest.item is null)
                return false;

            Item slot = chest.item[0];
            if (slot is null || slot.IsAir)
                return true;

            itemType = slot.type;
            stack = slot.stack;
            return true;
        }

        /// <summary>True when the chest exists and every item slot is air.</summary>
        public static bool ChestItemsEmpty(Point origin)
        {
            // --- A missing chest is not empty; clear cases still expect the host to remain.

            if (!TryFindChest(origin, out Chest? chest) || chest is null || chest.item is null)
                return false;

            for (int i = 0; i < chest.item.Length; i++)
            {
                Item slot = chest.item[i];
                if (slot is not null && !slot.IsAir)
                    return false;
            }

            return true;
        }

        /// <summary>Removes the chest table entry and clears the 2x2 footprint.</summary>
        public static void TearDown(Point origin)
        {
            // --- Chamber restore rewrites tiles; the chest table still needs an explicit clear.

            if (TryFindChest(origin, out Chest? chest) && chest is not null)
            {
                ClearChestItems(origin);
                for (int i = 0; i < Main.chest.Length; i++)
                {
                    if (ReferenceEquals(Main.chest[i], chest))
                    {
                        Main.chest[i] = null;
                        break;
                    }
                }
            }

            for (int dy = 0; dy < Size; dy++)
            {
                for (int dx = 0; dx < Size; dx++)
                    TestChamberSystem.Instance.ClearCell(origin.X + dx, origin.Y + dy);
            }
        }

        /// <summary>Names one live tile, wall, and liquid for a chest placement failure.</summary>
        private static string DescribeLiveCell(int x, int y)
        {
            // --- Out-of-world cells cannot hold a chest or its floor.

            if (!WorldGen.InWorld(x, y))
                return "out-of-world";

            Tile tile = Main.tile[x, y];
            string body = tile.HasTile ? $"type {tile.TileType}" : "air";
            return $"{body} wall={tile.WallType} liquid={tile.LiquidAmount}";
        }

        /// <summary>Finds the live chest whose origin matches <paramref name="origin"/>.</summary>
        private static bool TryFindChest(Point origin, out Chest? chest)
        {
            // --- Exact origin match, same as payload entity copy.

            chest = null;
            for (int i = 0; i < Main.chest.Length; i++)
            {
                Chest? candidate = Main.chest[i];
                if (candidate is null)
                    continue;
                if (candidate.x != origin.X || candidate.y != origin.Y)
                    continue;

                chest = candidate;
                return true;
            }

            return false;
        }

        /// <summary>Turns every slot of the chest at <paramref name="origin"/> to air.</summary>
        public static void ClearChestItems(Point origin)
        {
            // --- Nearby source chests stay tracked inventories unless their stacks are removed after copy.

            if (TryFindChest(origin, out Chest? chest) && chest is not null)
                ClearItems(chest);
        }

        /// <summary>Turns every chest slot to air.</summary>
        private static void ClearItems(Chest chest)
        {
            // --- PlaceChest can leave stale stacks if a prior chest reused the table slot.

            if (chest.item is null)
                return;

            for (int i = 0; i < chest.item.Length; i++)
            {
                chest.item[i] ??= new Item();
                chest.item[i].TurnToAir();
            }
        }
    }
}
#endif
