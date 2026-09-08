using Terraria;
using Terraria.ID;
using TPML.Content;

namespace FargoItems.Content.Items.Tiles
{
    public class Omnistation : ModItem
    {
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
        }

        public override void SetDefaults()
        {
            Item.width = 20;
            Item.height = 20;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.rare = ItemRarityID.Blue;
            Item.value = Item.buyPrice(gold: 50);
            Item.createTile = ModContent.TileType<OmnistationSheet>();
        }

        public override void AddRecipes()
        {
            ModRecipe.Create(Type)
                .AddIngredient(ItemID.Campfire, 1)
                .AddIngredient(ItemID.HeartLantern, 1)
                .AddIngredient(ItemID.StarinaBottle, 1)
                .AddIngredient(ItemID.Sunflower, 1)
                .AddIngredient(ItemID.CatBast, 1)
                .AddIngredient(ItemID.GardenGnome, 1)
                .AddIngredient(ItemID.HoneyBucket, 5)
                .AddRecipeGroup(RecipeGroupID.IronBar, 10)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
