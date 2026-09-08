using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TPML.Content;
using FargoItems.Content.Systems;

namespace FargoItems.Content.Items.Summons
{
    public class SpentLantern : MatsuriLantern
    {
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
        }

        public override void SetDefaults()
        {
            base.SetDefaults();
            Item.consumable = false;
        }

        public override bool CanUseItem(Player player) => FargoItemsWorld.Matsuri;

        public override bool? UseItem(Player player)
        {
            FargoItemsWorld.Matsuri = false;
            FargoSummonHelper.PrintLocalization("MessageInfo.StopLanternNight", new Color(175, 75, 255));
            
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);

            Terraria.Audio.SoundEngine.PlaySound(SoundID.Roar, player.position);

            Item.SetDefaults(ModContent.ItemType<MatsuriLantern>());

            return true;
        }

        public override void AddRecipes()
        {
            ModRecipe.Create(Type)
                .AddIngredient(ModContent.ItemType<MatsuriLantern>())
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
