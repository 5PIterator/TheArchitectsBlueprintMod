#if DEBUG
#nullable enable

using System;
using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Graphics.Capture;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Content.Items;
using TheArchitectsBlueprintMod.Core.Architect;
using TheArchitectsBlueprintMod.UI;
using TheArchitectsBlueprintMod.Core.TestCases.ToolTests;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>
    /// Opens or denies an Architect Mode session, optionally arms the fullscreen map, then restores unlock, map, mouse, and Capture.
    /// </summary>
    internal static class ArchitectSessionFixture
    {
        /// <summary>ActionBar COPY slot index.</summary>
        public const int ActionBarCopy = ActionBar.Copy;

        /// <summary>ActionBar PIN/SET slot index.</summary>
        public const int ActionBarPinSet = ActionBar.PinSet;

        /// <summary>ActionBar map toggle slot index.</summary>
        public const int ActionBarMap = ActionBar.Map;

        /// <summary>ActionBar EXIT slot index.</summary>
        public const int ActionBarExit = ActionBar.Exit;

        /// <summary>Session open modes for Case setup.</summary>
        public enum OpenMode
        {
            /// <summary>Unlock, open, and clear JustActivated so ActionBar and world input are live.</summary>
            Ready,

            /// <summary>Unlock and open, but leave JustActivated set.</summary>
            JustActivated,

            /// <summary>Clear access and leave the session closed.</summary>
            Denied,
        }

        /// <summary>Runs <paramref name="body"/> inside a session fixture with the given open mode and optional map arming.</summary>
        public static IEnumerator Run(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            IEnumerator body,
            OpenMode openMode = OpenMode.Ready,
            bool enableMap = false,
            bool requireChamberOrigin = false)
        {
            // --- Snapshot session/map/mouse, apply the open mode, pump the body, then restore everything.

            ArchitectSystem architect = ModContent.GetInstance<ArchitectSystem>();
            ArchitectModePlayer mode = player.GetModPlayer<ArchitectModePlayer>();
            SessionSnapshot previous = Snapshot(player, architect);

            return Workflow.Run(
                reporter,
                caseTag,
                body,
                precondition: () =>
                    requireChamberOrigin && !TestChamberSystem.Instance.HasOrigin
                        ? "Test chamber origin is not set."
                        : null,
                forward: () => Forward(player, architect, mode, openMode, enableMap),
                setupPostcondition: () => DescribeSetupMismatch(architect, mode, openMode, enableMap),
                teardown: () =>
                {
                    ClearBlueprints(player);
                    Restore(player, architect, mode, previous);
                },
                restorationPostcondition: () => DescribeRestoreMismatch(architect, previous));
        }

        /// <summary>Pumps one ArchitectSystem.UpdateUI frame with a fresh GameTime.</summary>
        public static void PumpUpdateUi()
        {
            // --- Cases drive session input through the real UpdateUI path.
            ModContent.GetInstance<ArchitectSystem>().UpdateUI(new GameTime());
        }

        /// <summary>Clears JustActivated by consuming the suppressed first click, then settles mouse-up.</summary>
        public static void ClearJustActivated()
        {
            // --- Product clears on the first left-click edge, not while the mouse is idle.

            Main.mouseRight = false;
            Main.mouseRightRelease = true;

            // Sync _uiPrevLeftDown to up so the next down is a real edge.
            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            PumpUpdateUi();

            Main.mouseLeft = true;
            Main.mouseLeftRelease = false;
            PumpUpdateUi();

            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            PumpUpdateUi();
        }

        /// <summary>Aims the UI mouse at the center of a world tile on the fullscreen map.</summary>
        public static void AimMapMouseAtTile(Point tile)
        {
            // --- UI zoom owns map hit-tests. Cache the aimed mouse so SetZoom_UI keeps it.

            PlayerInput.SetZoom_UI();
            Vector2 screen = ArchitectMapTransform.TileToScreen(new Vector2(tile.X + 0.5f, tile.Y + 0.5f));
            Main.mouseX = (int)screen.X;
            Main.mouseY = (int)screen.Y;
            PlayerInput.CacheMousePositionForZoom();
        }

        /// <summary>Click, hold, and release the left mouse through UpdateUI at the current cursor.</summary>
        public static void GestureLeftThroughUpdateUi()
        {
            // --- Edge-detect click, hold while down, then release to commit.

            Main.mouseLeft = true;
            Main.mouseLeftRelease = false;
            PumpUpdateUi();

            Main.mouseLeft = true;
            Main.mouseLeftRelease = false;
            PumpUpdateUi();

            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            PumpUpdateUi();
        }

        /// <summary>Centers the fullscreen map on the chamber origin when one is pinned.</summary>
        public static void CenterMapOnChamber()
        {
            // --- Positive scale and a chamber-centered map position keep TileToScreen on-screen.

            Main.mapEnabled = true;
            Main.mapFullscreen = true;
            if (Main.mapFullscreenScale <= 0f)
                Main.mapFullscreenScale = 1f;

            if (TestChamberSystem.Instance.HasOrigin)
            {
                Point origin = TestChamberSystem.Instance.Origin;
                Main.mapFullscreenPos = new Vector2(origin.X, origin.Y);
            }
        }

        private static void Forward(
            Player player,
            ArchitectSystem architect,
            ArchitectModePlayer mode,
            OpenMode openMode,
            bool enableMap)
        {
            // --- Close any prior session, apply access, open when allowed, then optionally arm the map.

            if (architect.Active)
                architect.Toggle(false);

            CaptureManager.Instance.Active = false;
            mode.ResetEffects();
            architect.Actions.ResetPairMemory();

            if (openMode == OpenMode.Denied)
            {
                StripBlueprint(player);
                mode.ResetEffects();
                architect.Toggle(true);
                return;
            }

            EnsureBlueprint(player);
            mode.NotifyBlueprintPossessed();
            architect.Toggle(true);

            if (openMode == OpenMode.Ready)
                ClearJustActivated();

            if (enableMap)
                CenterMapOnChamber();
        }

        private static string? DescribeSetupMismatch(
            ArchitectSystem architect,
            ArchitectModePlayer mode,
            OpenMode openMode,
            bool enableMap)
        {
            // --- Fail setup when the open mode did not leave the expected session/map state.

            return openMode switch
            {
                OpenMode.Denied when architect.Active => "Denied open left Architect Mode active.",
                OpenMode.Denied when mode.CanAccessArchitectGui => "Denied open left Architect Mode accessible.",
                OpenMode.Ready when !architect.Active => "Ready open did not activate Architect Mode.",
                OpenMode.Ready when architect.JustActivated => "Ready open left JustActivated set.",
                OpenMode.JustActivated when !architect.Active => "JustActivated open did not activate Architect Mode.",
                OpenMode.JustActivated when !architect.JustActivated => "JustActivated open cleared JustActivated.",
                _ when enableMap && !Main.mapFullscreen => "Map arming did not open the fullscreen map.",
                _ => null,
            };
        }

        private static string? DescribeRestoreMismatch(ArchitectSystem architect, SessionSnapshot previous)
        {
            // --- Session must be closed and the map fullscreen flag must match the snapshot.

            if (architect.Active)
                return "Architect Mode remained active after teardown.";

            if (Main.mapFullscreen != previous.MapFullscreen)
                return "Fullscreen map state was not restored.";

            return null;
        }

        private static SessionSnapshot Snapshot(Player player, ArchitectSystem architect) =>
            new(
                InventoryHelpers.SnapshotInventory(player),
                SnapshotBank(player.bank),
                SnapshotBank(player.bank2),
                SnapshotBank(player.bank3),
                SnapshotBank(player.bank4),
                SnapshotMouseItem(),
                architect.Active,
                architect.SelectedAction,
                architect.JustActivated,
                Main.mapFullscreen,
                Main.mapEnabled,
                Main.mapFullscreenPos,
                Main.mapFullscreenScale,
                Main.mouseLeft,
                Main.mouseLeftRelease,
                Main.mouseRight,
                Main.mouseRightRelease,
                Main.mouseX,
                Main.mouseY,
                CaptureManager.Instance.Active);

        private static void Restore(
            Player player,
            ArchitectSystem architect,
            ArchitectModePlayer mode,
            SessionSnapshot previous)
        {
            // --- Close first, then put inventories, tool, map, mouse, and Capture back.

            if (architect.Active)
                architect.Toggle(false);

            InventoryHelpers.RestoreInventory(player, previous.Inventory);
            RestoreBank(player.bank, previous.Piggy);
            RestoreBank(player.bank2, previous.Safe);
            RestoreBank(player.bank3, previous.Forge);
            RestoreBank(player.bank4, previous.VoidVault);
            RestoreMouseItem(previous.MouseItem);
            mode.ResetEffects();

            architect.SelectedAction = previous.SelectedAction;
            Main.mapFullscreen = previous.MapFullscreen;
            Main.mapEnabled = previous.MapEnabled;
            Main.mapFullscreenPos = previous.MapFullscreenPos;
            Main.mapFullscreenScale = previous.MapFullscreenScale;
            Main.mouseLeft = previous.MouseLeft;
            Main.mouseLeftRelease = previous.MouseLeftRelease;
            Main.mouseRight = previous.MouseRight;
            Main.mouseRightRelease = previous.MouseRightRelease;
            Main.mouseX = previous.MouseX;
            Main.mouseY = previous.MouseY;
            CaptureManager.Instance.Active = previous.CaptureActive;
        }

        private static void ClearBlueprints(Player player)
        {
            // --- Map PIN cases can leave a selection; drop it with any projections.
            TestPinGesture.Clear(player);
        }

        /// <summary>Gives Architect's Blueprint when the player is not already carrying one.</summary>
        private static void EnsureBlueprint(Player player)
        {
            // --- UpdateInventory only sees a real carried item, so the session has to hold one.

            if (player.HasItemInInventoryOrOpenVoidBag(ModContent.ItemType<ArchitectsBlueprint>()))
                return;

            InventoryHelpers.GiveItem(player, ModContent.ItemType<ArchitectsBlueprint>(), 1);
        }

        /// <summary>Removes Architect's Blueprint from inventory, banks, and the mouse item.</summary>
        private static void StripBlueprint(Player player)
        {
            // --- Denied opens must stay denied after the next possession scan.

            int blueprintType = ModContent.ItemType<ArchitectsBlueprint>();
            StripItem(player.inventory, blueprintType);
            StripItem(player.bank?.item, blueprintType);
            StripItem(player.bank2?.item, blueprintType);
            StripItem(player.bank3?.item, blueprintType);
            StripItem(player.bank4?.item, blueprintType);
            if (Main.mouseItem is { IsAir: false } mouseItem && mouseItem.type == blueprintType)
                Main.mouseItem.TurnToAir();
        }

        /// <summary>Turns every matching stack in <paramref name="items"/> to air.</summary>
        private static void StripItem(Item[]? items, int itemType)
        {
            // --- Walk the slot array and clear Blueprint stacks.

            if (items is null)
                return;

            for (int i = 0; i < items.Length; i++)
            {
                Item item = items[i];
                if (item is not null && !item.IsAir && item.type == itemType)
                    item.TurnToAir();
            }
        }

        /// <summary>Captures type and stack for one bank.</summary>
        private static InventoryHelpers.InventorySnapshot SnapshotBank(Chest? bank)
        {
            // --- Banks use the same slot snapshot shape as the main inventory.

            Item[] items = bank?.item ?? [];
            var slots = new InventoryHelpers.InventorySlotSnapshot[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                Item slot = items[i];
                slots[i] = slot is null || slot.IsAir
                    ? InventoryHelpers.InventorySlotSnapshot.Air
                    : new InventoryHelpers.InventorySlotSnapshot(slot.type, slot.stack);
            }

            return new InventoryHelpers.InventorySnapshot(slots);
        }

        /// <summary>Writes a bank snapshot back onto the chest slots.</summary>
        private static void RestoreBank(Chest? bank, InventoryHelpers.InventorySnapshot snapshot)
        {
            // --- Recreate each saved stack so a denied strip does not leak into the live player.

            if (bank?.item is null)
                return;

            int slotCount = Math.Min(bank.item.Length, snapshot.Slots.Length);
            for (int i = 0; i < slotCount; i++)
            {
                InventoryHelpers.InventorySlotSnapshot saved = snapshot.Slots[i];
                bank.item[i] ??= new Item();
                if (saved.IsAir)
                {
                    bank.item[i].TurnToAir();
                    continue;
                }

                bank.item[i].SetDefaults(saved.Type);
                bank.item[i].stack = saved.Stack;
            }
        }

        /// <summary>Captures the local mouse item.</summary>
        private static InventoryHelpers.InventorySlotSnapshot SnapshotMouseItem()
        {
            // --- Possession also counts the cursor stack.

            Item mouseItem = Main.mouseItem;
            if (mouseItem is null || mouseItem.IsAir)
                return InventoryHelpers.InventorySlotSnapshot.Air;

            return new InventoryHelpers.InventorySlotSnapshot(mouseItem.type, mouseItem.stack);
        }

        /// <summary>Writes the saved mouse item back.</summary>
        private static void RestoreMouseItem(InventoryHelpers.InventorySlotSnapshot saved)
        {
            // --- Denied strips may have cleared a Blueprint held on the cursor.

            Main.mouseItem ??= new Item();
            if (saved.IsAir)
            {
                Main.mouseItem.TurnToAir();
                return;
            }

            Main.mouseItem.SetDefaults(saved.Type);
            Main.mouseItem.stack = saved.Stack;
        }

        private readonly record struct SessionSnapshot(
            InventoryHelpers.InventorySnapshot Inventory,
            InventoryHelpers.InventorySnapshot Piggy,
            InventoryHelpers.InventorySnapshot Safe,
            InventoryHelpers.InventorySnapshot Forge,
            InventoryHelpers.InventorySnapshot VoidVault,
            InventoryHelpers.InventorySlotSnapshot MouseItem,
            bool Active,
            ToolActionManager.ToolAction SelectedAction,
            bool JustActivated,
            bool MapFullscreen,
            bool MapEnabled,
            Vector2 MapFullscreenPos,
            float MapFullscreenScale,
            bool MouseLeft,
            bool MouseLeftRelease,
            bool MouseRight,
            bool MouseRightRelease,
            int MouseX,
            int MouseY,
            bool CaptureActive);
    }
}
#endif
