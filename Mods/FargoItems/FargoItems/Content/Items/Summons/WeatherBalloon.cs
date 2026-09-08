using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.Events;
using Terraria.ID;
using TPML.Content;

namespace FargoItems.Content.Items.Summons
{
    public class WeatherBalloon : ModItem
    {
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
        }

        public override void SetDefaults()
        {
            Item.width = 20;
            Item.height = 20;
            Item.maxStack = 20;
            Item.value = Item.sellPrice(0, 0, 2);
            Item.rare = ItemRarityID.Blue;
            Item.useAnimation = 30;
            Item.useTime = 30;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.consumable = true;
        }

        public override bool CanUseItem(Player player)
        {
            return true;
        }

        public override bool? UseItem(Player player)
        {
            if (Main.IsItRaining || Main.IsItStorming)
            {
                Main.StopRain();
                Main.cloudAlpha = 0f;

                if (Main.netMode == NetmodeID.Server)
                {
                    NetMessage.SendData(MessageID.WorldData);
                }

                FargoSummonHelper.PrintLocalization("MessageInfo.CancelRain", new Color(175, 75, 255));
                SoundEngine.PlaySound(SoundID.Roar, player.position);
            }
            else
            {
                LanternNight.GenuineLanterns = false;
                LanternNight.ManualLanterns = false;

                // sets rain time to 12 hours
                int day = 86400;
                int hour = day / 24;
                Main.rainTime = hour * 12;
                Main.raining = true;
                Main.maxRaining = Main.cloudAlpha = 0.9f;

                if (Main.netMode == NetmodeID.Server)
                {
                    NetMessage.SendData(MessageID.WorldData);
                }

                FargoSummonHelper.PrintLocalization("MessageInfo.StartRain", new Color(175, 75, 255));
                SoundEngine.PlaySound(SoundID.Roar, player.position);
            }

            return true;
        }

        public override void AddRecipes()
        {
            ModRecipe.Create(Type)
                .AddIngredient(ItemID.Cloud, 20)
                .AddIngredient(ItemID.BottledWater, 1)
                .AddIngredient(ItemID.Umbrella, 1)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
