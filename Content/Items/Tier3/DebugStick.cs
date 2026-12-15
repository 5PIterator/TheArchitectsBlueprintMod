using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Architect;
using TheArchitectsBlueprintMod.Debug;
using TheArchitectsBlueprintMod.Utils;
#if DEBUG
using TheArchitectsBlueprintMod.Core.TestCases;
#endif

namespace TheArchitectsBlueprintMod.Content.Items
{
	/// <summary>
	/// DEBUG STICK: action wheel plus stepped sessions via <see cref="DebugStepper"/> (discovery, stepped paste).
	/// </summary>
	public class DebugStick : ModItem
	{
		private static ProjectionSystem ProjectionSystem => ModContent.GetInstance<ProjectionSystem>();
		private static BlueprintSystem BlueprintSystem => ModContent.GetInstance<BlueprintSystem>();
		private enum DebugStickAction
		{
			ToggleProjectionCutSource = 0,
			StepPaste = 1,
			RunBlueprintTests = 2,
			SetTestChamberOrigin = 3,
		}

		private DebugStickAction _mode = DebugStickAction.ToggleProjectionCutSource;

		public override void SetDefaults()
		{
			Item.width = 28;
			Item.height = 28;
			Item.useStyle = ItemUseStyleID.HoldUp;
			Item.useTime = 8;
			Item.useAnimation = 8;
			Item.rare = ItemRarityID.Orange;
			Item.value = Item.buyPrice(silver: 10);
			Item.autoReuse = false;
		}

		public override ModItem Clone(Item newEntity)
		{
			var clone = (DebugStick)base.Clone(newEntity);
			clone._mode = _mode;
			return clone;
		}

		public override void SaveData(TagCompound tag) => tag["debugMode"] = (int)_mode;

		public override void LoadData(TagCompound tag)
		{
			if (!tag.ContainsKey("debugMode"))
				return;
			int raw = tag.GetInt("debugMode");
			if (Enum.IsDefined(typeof(DebugStickAction), raw))
				_mode = (DebugStickAction)raw;
		}

		public override bool AltFunctionUse(Player player) => true;

		public override bool CanUseItem(Player player) =>
			!ArchitectModeGuards.SuppressHeldToolInput(player)
			&& !ActionWheel.IsActive
			&& !ActionWheel.IsPendingOpen;

		public override Nullable<bool> UseItem(Player player)/* tModPorter Suggestion: Return null instead of false */
		{
			if (player.whoAmI != Main.myPlayer)
				return null;

			if (ArchitectModeGuards.SuppressHeldToolInput(player))
				return null;

			if (!ModContent.GetInstance<ArchitectSystem>().TryGetCursorTile(player, out Point cursorTile))
				return true;

			if (player.altFunctionUse == 0)
			{
				if (DebugStepper.TryAdvanceSession(player))
					return true;
				ApplyDebugMode(player, cursorTile);
			}
			else if (player.altFunctionUse == 2 && !Main.mouseLeft)
			{
				if (ActionWheel.IsOwnedBy(Main.myPlayer, Item.type))
					ActionWheel.CancelActive();
				else
					ActionWheel.OpenNew(Main.myPlayer, Item.type, CreateWheelEntries());
			}

			return true;
		}

		/// <summary>Builds wheel slices. Add a <see cref="DebugStickAction"/> value, then append a matching entry here.</summary>
		private List<ActionWheelEntry> CreateWheelEntries()
		{
			return
			[
				new ActionWheelEntry(
					"toggle_projection_cut",
					"CUT",
					onSelect: () => _mode = DebugStickAction.ToggleProjectionCutSource,
					isSelected: () => _mode == DebugStickAction.ToggleProjectionCutSource),
				new ActionWheelEntry(
					"step_paste",
					"STP",
					onSelect: () => _mode = DebugStickAction.StepPaste,
					isSelected: () => _mode == DebugStickAction.StepPaste),
				new ActionWheelEntry(
					"set_test_chamber",
					"CHM",
					onSelect: () => _mode = DebugStickAction.SetTestChamberOrigin,
					isSelected: () => _mode == DebugStickAction.SetTestChamberOrigin),
				new ActionWheelEntry(
					"toggle_manual_step",
					"MAN",
					onSelect: () =>
					{
						DebugStepper.ManualStepping = !DebugStepper.ManualStepping;
						Main.NewText(
							DebugStepper.ManualStepping
								? "Manual stepping on."
								: "Manual stepping off.",
							DebugStepper.ManualStepping ? Color.LightGreen : Color.Gray);
					},
					isSelected: () => DebugStepper.ManualStepping),
#if DEBUG
				new ActionWheelEntry(
					"run_tests",
					"TST",
					onSelect: () => _mode = DebugStickAction.RunBlueprintTests,
					isSelected: () => _mode == DebugStickAction.RunBlueprintTests),
#endif
			];
		}

		private void ApplyDebugMode(Player player, Point cursorTile)
		{
			switch (_mode)
			{
				case DebugStickAction.ToggleProjectionCutSource:

					ProjectionSystem.ToggleCutSource(cursorTile);
					return;
				case DebugStickAction.StepPaste:
					BeginPasteStepSession(player, cursorTile);
					return;
				case DebugStickAction.SetTestChamberOrigin:
					SetTestChamberOrigin(cursorTile);
					return;
#if DEBUG
				case DebugStickAction.RunBlueprintTests:
					TestCaseRunner.RunAll(new DelegateTestCaseReporter((msg, color) => Main.NewText(msg, color)), player);
					return;
#endif
				default:
					throw new ArgumentOutOfRangeException(nameof(_mode), _mode, "Unknown debug stick action.");
			}
		}

		/// <summary>Pins the universal test chamber origin to the cursor tile and syncs peers.</summary>
		private void SetTestChamberOrigin(Point cursorTile)
		{
			// --- Write origin, broadcast, then confirm in chat so discovery and /tab.test share one anchor.

			TestChamberSystem chamber = TestChamberSystem.Instance;
			chamber.SetOrigin(cursorTile);
			chamber.BroadcastOriginSync(Mod);
			Main.NewText($"Test chamber origin set to ({cursorTile.X}, {cursorTile.Y}).", Color.LightGreen);
		}
		private void BeginPasteStepSession(Player player, Point cursorTile)
		{
			if (!BlueprintSystem.GetTopmostProjectionAt(cursorTile, out Projection projection) ||
			    projection is null ||
			    !projection.IsDefined)
			{
				Main.NewText("Debug: no projection at cursor.", Color.OrangeRed);
				return;
			}

			ModContent.GetInstance<PastingSystem>().BeginDebugStepSession(player, projection);
		}
	}
}
