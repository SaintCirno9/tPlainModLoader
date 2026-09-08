using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TPML.Content;

namespace FargoItems.Content.Items.Tiles
{
    public class CrucibleCosmos : ModItem
    {
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
        }

        public override void ModifyTooltips(List<TooltipLine> list)
        {
            foreach (TooltipLine tooltipLine in list)
            {
                if (tooltipLine.Mod?.Name == "FargoItems" && tooltipLine.Name == "ItemName")
                {
                    tooltipLine.OverrideColor = new Color(Main.DiscoR, Main.DiscoG, Main.DiscoB);
                }
            }
        }

        public override void SetDefaults()
        {
            Item.width = 28;
            Item.height = 14;
            Item.rare = ItemRarityID.Red;
            Item.maxStack = 99;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.consumable = true;
            Item.value = Item.buyPrice(gold: 50);
            Item.createTile = ModContent.TileType<CrucibleCosmosSheet>();
        }

        public override void AddRecipes()
        {
            ModRecipe.Create(Type)
                .AddIngredient(ItemID.LunarCraftingStation, 1)
                .AddIngredient(ItemID.Autohammer, 1)
                .AddRecipeGroup("FargoItems:AnyHMAnvil", 1)
                .AddRecipeGroup("FargoItems:AnyForge", 1)
                .AddIngredient(ItemID.TinkerersWorkshop, 1)
                .AddIngredient(ItemID.AlchemyTable, 1)
                .AddIngredient(ItemID.LunarBar, 20)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
