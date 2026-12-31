#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Inventory give/remove helpers for paste Case material control.</summary>
    internal static class InventoryHelpers
    {
        /// <summary>Main inventory slot count (excludes coin and ammo slots).</summary>
        public const int MainInventorySlotCount = 50;

        /// <summary>Gives the player stacks of an item type in main inventory slots only.</summary>
        public static int GiveItem(Player player, int itemType, int count)
        {
            // --- Top up matching stacks, then occupy empty main slots up to maxStack.

            ArgumentNullException.ThrowIfNull(player);
            if (itemType <= 0 || count <= 0)
                return 0;

            Item probe = new();
            probe.SetDefaults(itemType);
            int maxStack = Math.Max(1, probe.maxStack);
            int given = 0;
            int slotCount = MainSlotCount(player);

            for (int i = 0; i < slotCount && given < count; i++)
            {
                Item slot = player.inventory[i];
                if (slot is null || slot.IsAir || slot.type != itemType || slot.stack >= maxStack)
                    continue;

                int add = Math.Min(maxStack - slot.stack, count - given);
                slot.stack += add;
                given += add;
            }

            for (int i = 0; i < slotCount && given < count; i++)
            {
                Item slot = player.inventory[i];
                if (slot is not null && !slot.IsAir)
                    continue;

                player.inventory[i] ??= new Item();
                player.inventory[i].SetDefaults(itemType);
                int add = Math.Min(maxStack, count - given);
                player.inventory[i].stack = add;
                given += add;
            }

            return given;
        }

        /// <summary>Removes up to <paramref name="count"/> of an item type from the main inventory.</summary>
        public static int RemoveItem(Player player, int itemType, int count)
        {
            // --- Walk main inventory slots and shrink/clear stacks of the matching type.

            ArgumentNullException.ThrowIfNull(player);
            if (itemType <= 0 || count <= 0)
                return 0;

            int removed = 0;
            int slotCount = MainSlotCount(player);
            for (int i = 0; i < slotCount && removed < count; i++)
            {
                Item slot = player.inventory[i];
                if (slot is null || slot.IsAir || slot.type != itemType)
                    continue;

                int take = Math.Min(slot.stack, count - removed);
                slot.stack -= take;
                removed += take;
                if (slot.stack <= 0)
                    slot.TurnToAir();
            }

            return removed;
        }

        /// <summary>Counts how many of an item type the player currently holds in the main inventory.</summary>
        public static int CountItem(Player player, int itemType)
        {
            // --- Sum stacks of the matching type across main inventory slots.
            ArgumentNullException.ThrowIfNull(player);
            if (itemType <= 0)
                return 0;

            int total = 0;
            int slotCount = MainSlotCount(player);
            for (int i = 0; i < slotCount; i++)
            {
                Item slot = player.inventory[i];
                if (slot is not null && !slot.IsAir && slot.type == itemType)
                    total += slot.stack;
            }

            return total;
        }

        /// <summary>Clones type and stack for every player inventory slot paste can see.</summary>
        public static InventorySnapshot SnapshotInventory(Player player)
        {
            // --- Capture the full inventory array, including coins, ammo, and the mouse slot.
            ArgumentNullException.ThrowIfNull(player);
            int slotCount = player.inventory.Length;
            var slots = new InventorySlotSnapshot[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                Item slot = player.inventory[i];
                if (slot is null || slot.IsAir)
                    slots[i] = InventorySlotSnapshot.Air;
                else
                    slots[i] = new InventorySlotSnapshot(slot.type, slot.stack);
            }

            return new InventorySnapshot(slots);
        }

        /// <summary>Writes a prior main-inventory snapshot back onto the player.</summary>
        public static void RestoreInventory(Player player, InventorySnapshot snapshot)
        {
            // --- Replace each main slot with the saved type and stack.
            ArgumentNullException.ThrowIfNull(player);
            int slotCount = Math.Min(player.inventory.Length, snapshot.Slots.Length);
            for (int i = 0; i < slotCount; i++)
            {
                InventorySlotSnapshot saved = snapshot.Slots[i];
                player.inventory[i] ??= new Item();
                if (saved.IsAir)
                {
                    player.inventory[i].TurnToAir();
                    continue;
                }

                player.inventory[i].SetDefaults(saved.Type);
                player.inventory[i].stack = saved.Stack;
            }
        }

        /// <summary>True when the main inventory matches the snapshot type and stack for every slot.</summary>
        public static bool InventoryEquals(Player player, InventorySnapshot snapshot)
        {
            // --- Compare slot-by-slot; a mismatch means a give mutated the inventory.
            ArgumentNullException.ThrowIfNull(player);
            int slotCount = Math.Min(player.inventory.Length, snapshot.Slots.Length);
            if (slotCount != snapshot.Slots.Length || slotCount != player.inventory.Length)
                return false;

            for (int i = 0; i < slotCount; i++)
            {
                Item slot = player.inventory[i];
                InventorySlotSnapshot saved = snapshot.Slots[i];
                bool air = slot is null || slot.IsAir;
                if (saved.IsAir)
                {
                    if (!air)
                        return false;
                    continue;
                }

                if (air || slot!.type != saved.Type || slot.stack != saved.Stack)
                    return false;
            }

            return true;
        }

        /// <summary>Turns every paste-visible inventory slot to air so paste demand cannot come from the player.</summary>
        public static void ClearMainInventory(Player player)
        {
            // --- Chest-stocked pastes scan the full inventory array, including coins, ammo, and mouse.

            ArgumentNullException.ThrowIfNull(player);
            for (int i = 0; i < player.inventory.Length; i++)
            {
                player.inventory[i] ??= new Item();
                player.inventory[i].TurnToAir();
            }
        }

        /// <summary>Overwrites every main inventory slot with a junk item stack.</summary>
        public static void FillMainInventory(Player player, int itemType, int stackPerSlot = 1)
        {
            // --- Occupy every main slot so GiveRequiredItems has no free space or stack room.
            ArgumentNullException.ThrowIfNull(player);
            if (itemType <= 0)
                return;

            int slotCount = MainSlotCount(player);
            for (int i = 0; i < slotCount; i++)
            {
                player.inventory[i] ??= new Item();
                player.inventory[i].SetDefaults(itemType);
                player.inventory[i].stack = Math.Max(1, stackPerSlot);
            }
        }

        /// <summary>
        /// Snapshots the inventory, runs <paramref name="body"/>, then restores even when the body fails or cancels.
        /// </summary>
        public static IEnumerator RunWithInventoryRestore(Player player, IEnumerator body)
        {
            // --- Capture first; restore in finally so cancel and Fail paths leave no leftover stacks.

            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(body);
            InventorySnapshot snapshot = SnapshotInventory(player);
            try
            {
                while (body.MoveNext())
                    yield return body.Current;
            }
            finally
            {
                RestoreInventory(player, snapshot);
                (body as IDisposable)?.Dispose();
            }
        }

        /// <summary>
        /// Builds merged item id/count lines from projection manifest demand for chest stocking.
        /// Uses total demand counts so the chest alone can satisfy the paste.
        /// </summary>
        public static bool TryBuildRequiredItemLines(
            Projection projection,
            out List<(int ItemId, int Count)> lines,
            out string? error)
        {
            // --- Manifest TotalCount (+ one tool when distinct) merged by item id.
            lines = [];
            error = null;
            ArgumentNullException.ThrowIfNull(projection);

            if (!projection.HasPayload)
            {
                error = "Cannot build required item lines: projection has no payload.";
                return false;
            }

            Manifest manifest = ManifestBuilder.Build(projection);
            var merged = new Dictionary<int, int>();

            IReadOnlyList<ManifestEntry> entries = manifest.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                ManifestEntry entry = entries[i];
                int consumableNeed = Math.Max(entry.TotalCount, 0);
                if (consumableNeed > 0 && entry.ConsumableItemId > 0)
                {
                    merged.TryGetValue(entry.ConsumableItemId, out int existing);
                    merged[entry.ConsumableItemId] = existing + consumableNeed;
                }

                if (entry.HasDistinctTool && entry.ToolItemId > 0)
                {
                    merged.TryGetValue(entry.ToolItemId, out int existingTool);
                    merged[entry.ToolItemId] = Math.Max(existingTool, 1);
                }
            }

            foreach (KeyValuePair<int, int> pair in merged)
                lines.Add((pair.Key, pair.Value));

            return true;
        }

        /// <summary>
        /// Stocks the player from payload demand using the player's own stacks, without paste-reach filtering.
        /// </summary>
        public static bool GivePlayerDemand(
            Player player,
            Projection projection,
            ITestCaseReporter? reporter = null,
            string? caseTag = null)
        {
            // --- Count demand from the payload, give the shortfall into the player inventory, then confirm the bags hold it.

            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(projection);

            if (!TryBuildRequiredItemLines(projection, out List<(int ItemId, int Count)> lines, out string? buildError))
            {
                reporter?.Fail(caseTag ?? "inventory", buildError ?? "Cannot give player demand: projection has no payload.");
                return false;
            }

            int linesGiven = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                (int itemId, int count) = lines[i];
                int held = CountItem(player, itemId);
                int need = Math.Max(0, count - held);
                if (need <= 0)
                    continue;

                int given = GiveItem(player, itemId, need);
                if (given < need)
                {
                    reporter?.Fail(
                        caseTag ?? "inventory",
                        $"Could not give {need} of item {itemId} (gave {given}; inventory full?).");
                    return false;
                }

                linesGiven++;
            }

            var missing = new List<string>();
            for (int i = 0; i < lines.Count; i++)
            {
                (int itemId, int count) = lines[i];
                int held = CountItem(player, itemId);
                if (held < count)
                    missing.Add($"item {itemId} x{count - held}");
            }

            if (missing.Count > 0)
            {
                reporter?.Fail(
                    caseTag ?? "inventory",
                    "Player still missing after give: " + string.Join(", ", missing));
                return false;
            }

            reporter?.Info($"{caseTag ?? "inventory"}: stocked player demand for {linesGiven} item line(s).");
            return true;
        }

        /// <summary>
        /// Builds the projection paste manifest and gives every missing consumable (and tool) so the paste can succeed.
        /// Fails before mutating when the main inventory lacks space.
        /// </summary>
        public static bool GiveRequiredItems(
            Player player,
            Projection projection,
            ITestCaseReporter? reporter = null,
            string? caseTag = null)
        {
            // --- Preflight slot need, then ManifestBuilder demand → GiveItem. A second pass catches leftover MissingCount.

            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(projection);

            if (!projection.HasPayload)
            {
                reporter?.Fail(caseTag ?? "inventory", "Cannot give required items: projection has no payload.");
                return false;
            }

            Manifest manifest = ManifestBuilder.Build(projection);
            if (manifest.Unresolved.Count > 0)
            {
                reporter?.Info(
                    $"{caseTag ?? "inventory"}: manifest has {manifest.Unresolved.Count} unresolved demand line(s); giving resolved entries only.");
            }

            if (!TryEstimateMissingGiveNeed(player, manifest, out int slotsNeeded, out int freeSlots, out string? estimateError))
            {
                reporter?.Fail(caseTag ?? "inventory", estimateError ?? "Could not estimate inventory space.");
                return false;
            }

            if (slotsNeeded > freeSlots)
            {
                reporter?.Fail(
                    caseTag ?? "inventory",
                    $"Player inventory lacks space for required materials (need {slotsNeeded} free slot(s), have {freeSlots}).");
                return false;
            }

            int linesGiven = 0;
            if (!TryGiveManifestMissing(player, manifest, preferHotbarTools: true, out int firstPass, out string? giveError))
            {
                reporter?.Fail(caseTag ?? "inventory", giveError ?? "Could not give required materials.");
                return false;
            }

            linesGiven += firstPass;

            // Rebuild and top up anything place would still treat as missing (paint/wire/liquid tools especially).
            Manifest after = ManifestBuilder.Build(projection);
            if (!TryGiveManifestMissing(player, after, preferHotbarTools: true, out int secondPass, out giveError))
            {
                reporter?.Fail(caseTag ?? "inventory", giveError ?? "Could not top up required materials.");
                return false;
            }

            linesGiven += secondPass;

            Manifest satisfied = ManifestBuilder.Build(projection);
            if (!TryDescribeUnsatisfied(satisfied, out string? unsatisfied))
            {
                reporter?.Fail(
                    caseTag ?? "inventory",
                    unsatisfied ?? "Manifest still reports missing materials after give.");
                return false;
            }

            reporter?.Info($"{caseTag ?? "inventory"}: gave required materials for {linesGiven} manifest line(s).");
            return true;
        }

        /// <summary>Gives MissingCount / ToolMissingCount lines from a manifest. Tools prefer hotbar slots.</summary>
        private static bool TryGiveManifestMissing(
            Player player,
            Manifest manifest,
            bool preferHotbarTools,
            out int linesGiven,
            out string? error)
        {
            linesGiven = 0;
            error = null;
            IReadOnlyList<ManifestEntry> entries = manifest.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                ManifestEntry entry = entries[i];
                int consumableNeed = Math.Max(entry.MissingCount, 0);
                if (consumableNeed > 0 && entry.ConsumableItemId > 0)
                {
                    int given = GiveItem(player, entry.ConsumableItemId, consumableNeed);
                    if (given < consumableNeed)
                    {
                        error =
                            $"Could not give {consumableNeed} of item {entry.ConsumableItemId} (gave {given}; inventory full?).";
                        return false;
                    }

                    linesGiven++;
                }

                if (entry.HasDistinctTool && entry.ToolMissingCount > 0 && entry.ToolItemId > 0)
                {
                    int givenTool = preferHotbarTools
                        ? GiveItemPreferHotbar(player, entry.ToolItemId, entry.ToolMissingCount)
                        : GiveItem(player, entry.ToolItemId, entry.ToolMissingCount);
                    if (givenTool < entry.ToolMissingCount)
                    {
                        error = $"Could not give tool item {entry.ToolItemId} (gave {givenTool}).";
                        return false;
                    }

                    linesGiven++;
                }
            }

            return true;
        }

        /// <summary>True when every manifest line has zero MissingCount and ToolMissingCount.</summary>
        private static bool TryDescribeUnsatisfied(Manifest manifest, out string? error)
        {
            error = null;
            IReadOnlyList<ManifestEntry> entries = manifest.Entries;
            var missing = new List<string>();
            for (int i = 0; i < entries.Count; i++)
            {
                ManifestEntry entry = entries[i];
                if (entry.MissingCount > 0)
                    missing.Add($"item {entry.ConsumableItemId} x{entry.MissingCount}");
                if (entry.HasDistinctTool && entry.ToolMissingCount > 0)
                    missing.Add($"tool {entry.ToolItemId} x{entry.ToolMissingCount}");
            }

            if (missing.Count == 0)
                return true;

            error = "Manifest still missing after give: " + string.Join(", ", missing);
            return false;
        }

        /// <summary>Gives items preferring hotbar slots 0–9, then the rest of the main inventory.</summary>
        private static int GiveItemPreferHotbar(Player player, int itemType, int count)
        {
            // --- Paint/wire/liquid place looks up tools in inventory; hotbar first matches player habits.

            ArgumentNullException.ThrowIfNull(player);
            if (itemType <= 0 || count <= 0)
                return 0;

            Item probe = new();
            probe.SetDefaults(itemType);
            int maxStack = Math.Max(1, probe.maxStack);
            int given = 0;
            int slotCount = MainSlotCount(player);
            int hotbar = Math.Min(10, slotCount);

            void FillRange(int start, int end)
            {
                for (int i = start; i < end && given < count; i++)
                {
                    Item slot = player.inventory[i];
                    if (slot is null || slot.IsAir || slot.type != itemType || slot.stack >= maxStack)
                        continue;

                    int add = Math.Min(maxStack - slot.stack, count - given);
                    slot.stack += add;
                    given += add;
                }

                for (int i = start; i < end && given < count; i++)
                {
                    Item slot = player.inventory[i];
                    if (slot is not null && !slot.IsAir)
                        continue;

                    player.inventory[i] ??= new Item();
                    player.inventory[i].SetDefaults(itemType);
                    int add = Math.Min(maxStack, count - given);
                    player.inventory[i].stack = add;
                    given += add;
                }
            }

            FillRange(0, hotbar);
            FillRange(hotbar, slotCount);
            return given;
        }

        /// <summary>
        /// Builds the projection paste manifest and strips those consumables/tools from the player so paste should fail.
        /// </summary>
        public static bool RemoveRequiredItems(
            Player player,
            Projection projection,
            ITestCaseReporter? reporter = null,
            string? caseTag = null)
        {
            // --- ManifestBuilder demand → RemoveItem for each consumable/tool type (all held stacks).

            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(projection);

            if (!projection.HasPayload)
            {
                reporter?.Fail(caseTag ?? "inventory", "Cannot remove required items: projection has no payload.");
                return false;
            }

            Manifest manifest = ManifestBuilder.Build(projection);
            int linesCleared = 0;
            IReadOnlyList<ManifestEntry> entries = manifest.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                ManifestEntry entry = entries[i];
                if (entry.ConsumableItemId > 0)
                {
                    int held = CountItem(player, entry.ConsumableItemId);
                    if (held > 0)
                    {
                        RemoveItem(player, entry.ConsumableItemId, held);
                        linesCleared++;
                    }
                }

                if (entry.HasDistinctTool && entry.ToolItemId > 0)
                {
                    int heldTool = CountItem(player, entry.ToolItemId);
                    if (heldTool > 0)
                    {
                        RemoveItem(player, entry.ToolItemId, heldTool);
                        linesCleared++;
                    }
                }
            }

            // Recompute: success means the paste is no longer fully satisfiable from the player.
            Manifest after = ManifestBuilder.Build(projection);
            if (after.IsSatisfied && after.Entries.Count > 0)
            {
                reporter?.Fail(
                    caseTag ?? "inventory",
                    "RemoveRequiredItems left the manifest satisfied (items may come from nearby chests).");
                return false;
            }

            reporter?.Info($"{caseTag ?? "inventory"}: stripped required materials from {linesCleared} inventory line(s).");
            return true;
        }

        /// <summary>Estimates how many new empty main slots a missing-item give needs.</summary>
        public static bool TryEstimateMissingGiveNeed(
            Player player,
            Manifest manifest,
            out int slotsNeeded,
            out int freeSlots,
            out string? error)
        {
            // --- Merge missing lines by item id, subtract existing stack room, then count empty slots.

            slotsNeeded = 0;
            freeSlots = 0;
            error = null;
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(manifest);

            var missing = new Dictionary<int, int>();
            IReadOnlyList<ManifestEntry> entries = manifest.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                ManifestEntry entry = entries[i];
                int consumableNeed = Math.Max(entry.MissingCount, 0);
                if (consumableNeed > 0 && entry.ConsumableItemId > 0)
                {
                    missing.TryGetValue(entry.ConsumableItemId, out int existing);
                    missing[entry.ConsumableItemId] = existing + consumableNeed;
                }

                if (entry.HasDistinctTool && entry.ToolMissingCount > 0 && entry.ToolItemId > 0)
                {
                    missing.TryGetValue(entry.ToolItemId, out int existingTool);
                    missing[entry.ToolItemId] = existingTool + entry.ToolMissingCount;
                }
            }

            freeSlots = CountEmptyMainSlots(player);
            foreach (KeyValuePair<int, int> pair in missing)
            {
                int itemType = pair.Key;
                int need = pair.Value;
                Item probe = new();
                probe.SetDefaults(itemType);
                int maxStack = Math.Max(1, probe.maxStack);
                int stackRoom = CountStackRoom(player, itemType, maxStack);
                int remaining = Math.Max(0, need - stackRoom);
                if (remaining > 0)
                {
                    int slotsForItem = (remaining + maxStack - 1) / maxStack;
                    slotsNeeded += slotsForItem;
                }
            }

            return true;
        }

        private static int MainSlotCount(Player player) =>
            Math.Min(MainInventorySlotCount, player.inventory.Length);

        private static int CountEmptyMainSlots(Player player)
        {
            int empty = 0;
            int slotCount = MainSlotCount(player);
            for (int i = 0; i < slotCount; i++)
            {
                Item slot = player.inventory[i];
                if (slot is null || slot.IsAir)
                    empty++;
            }

            return empty;
        }

        private static int CountStackRoom(Player player, int itemType, int maxStack)
        {
            int room = 0;
            int slotCount = MainSlotCount(player);
            for (int i = 0; i < slotCount; i++)
            {
                Item slot = player.inventory[i];
                if (slot is null || slot.IsAir || slot.type != itemType || slot.stack >= maxStack)
                    continue;

                room += maxStack - slot.stack;
            }

            return room;
        }

        /// <summary>Immutable main-inventory snapshot used by Case teardown.</summary>
        internal readonly struct InventorySnapshot(InventorySlotSnapshot[] slots)
        {
            public InventorySlotSnapshot[] Slots { get; } = slots;
        }

        /// <summary>One main-inventory slot's type and stack.</summary>
        internal readonly struct InventorySlotSnapshot(int type, int stack)
        {
            public static InventorySlotSnapshot Air { get; } = new(0, 0);

            public int Type { get; } = type;
            public int Stack { get; } = stack;
            public bool IsAir => Type <= 0 || Stack <= 0;
        }
    }
}
#endif
