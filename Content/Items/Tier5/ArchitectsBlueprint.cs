using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.Architect;

namespace TheArchitectsBlueprintMod.Content.Items
{
	/// <summary>
	/// ARCHITECT'S BLUEPRINT: late-game upgrade from Shimmering Architect's Hand.
	/// Grants Architect Mode while carried in inventory or an open Void Bag.
	/// </summary>
	public class ArchitectsBlueprint : ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 28;
			Item.height = 28;
			Item.rare = ItemRarityID.Red;
			Item.value = Item.buyPrice(gold: 10);
			Item.maxStack = 1;
		}

		/// <summary>Marks Architect's Blueprint as carried for this frame.</summary>
		public override void UpdateInventory(Player player)
		{
			// --- Vanilla calls this for inventory items and an open Void Vault, matching Radar and other carried tools.
			player.GetModPlayer<ArchitectModePlayer>().NotifyBlueprintPossessed();
		}
	}
}
