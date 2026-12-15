using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.Architect;

namespace TheArchitectsBlueprintMod.Content.Items
{
	/// <summary>
	/// ARCHITECT'S BLUEPRINT: late-game upgrade from Shimmering Architect's Hand.
	/// Permanently unlocks Architect Mode.
	/// </summary>
	public class ArchitectsBlueprint : ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 28;
			Item.height = 28;
			Item.useStyle = ItemUseStyleID.HoldUp;
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.rare = ItemRarityID.Red;
			Item.value = Item.buyPrice(gold: 10);
			Item.UseSound = SoundID.Item4;
			Item.consumable = true;
			Item.maxStack = 1;
		}

		/// <summary>Allows use only while Architect Mode is still locked.</summary>
		public override bool CanUseItem(Player player)
		{
			// --- A later use would only repeat the unlock.
			return !player.GetModPlayer<ArchitectModePlayer>().ArchitectGuiUnlocked;
		}

		/// <summary>Permanently unlocks Architect Mode for this character.</summary>
		public override bool? UseItem(Player player)/* tModPorter Suggestion: Return null instead of false */
		{
			// --- Apply the unlock on the local player, then consume the Blueprint.

			if (player.whoAmI != Main.myPlayer)
				return null;

			player.GetModPlayer<ArchitectModePlayer>().UnlockArchitectGuiPermanently();
			Main.NewText(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.UnlockChat"), byte.MaxValue, 220, 120);
			return true;
		}
	}
}
