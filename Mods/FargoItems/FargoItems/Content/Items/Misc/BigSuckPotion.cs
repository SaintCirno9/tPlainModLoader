using Terraria;
using Terraria.ID;
using TPML.Content;
using FargoItems.Content.Buffs;

namespace FargoItems.Content.Items.Misc
{
    public class BigSuckPotion : ModItem
    {
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
        }

        public override void SetDefaults()
        {
            Item.width = 14;
            Item.height = 24;
            Item.maxStack = 30;
            Item.rare = ItemRarityID.Blue;
            Item.useStyle = ItemUseStyleID.DrinkLiquid;
            Item.useAnimation = 17;
            Item.useTime = 17;
            Item.consumable = true;
            Item.useTurn = true;

            Item.UseSound = SoundID.Item3;
            Item.value = Item.buyPrice(silver: 10);
        }

        public override bool? UseItem(Player player)
        {
            player.AddBuff(ModContent.BuffType<BigSuckBuff>(), 180);
            return true;
        }

        public override void AddRecipes()
        {
            ModRecipe.Create(Type)
                .AddIngredient(ItemID.BottledWater)
                .AddIngredient(ItemID.Meteorite)
                .AddIngredient(ItemID.FallenStar)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
