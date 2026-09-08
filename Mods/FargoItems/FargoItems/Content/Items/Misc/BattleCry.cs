using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using TPML.Content;
using FargoItems.Content.Systems;
using FargoItems.Content.Items.Summons;

namespace FargoItems.Content.Items.Misc
{
    public class BattleCry : ModItem
    {
        private int drawTimer = 0;

        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
        }

        public override void SetDefaults()
        {
            Item.width = 28;
            Item.height = 38;
            Item.value = Item.sellPrice(0, 0, 2);
            Item.rare = ItemRarityID.Pink;
            Item.useAnimation = 30;
            Item.useTime = 30;
            Item.useStyle = ItemUseStyleID.Shoot;
        }

        public override bool AltFunctionUse(Player player) => true;

        public static void GenerateText(bool isBattle, Player player, bool cry)
        {
            string cryToggled = Language.GetTextValue($"Mods.FargoItems.Items.BattleCry.{(isBattle ? "Battle" : "Calming")}");
            string toggle = Language.GetTextValue($"Mods.FargoItems.Items.BattleCry.{(cry ? "Activated" : "Deactivated")}");
            string punctuation = Language.GetTextValue($"Mods.FargoItems.MessageInfo.Common.{(isBattle ? "Exclamation" : "Period")}");

            string text = Language.GetTextValue("Mods.FargoItems.Items.BattleCry.CryText", cryToggled, toggle, player.name, punctuation);
            Color color = isBattle ? new Color(255, 0, 0) : new Color(0, 255, 255);

            FargoSummonHelper.PrintText(text, color);
        }

        public static void SyncCry(Player player)
        {
            if (player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
            {
                var modPlayer = player.GetModPlayer<FargoItemsPlayer>();
                var mod = ModContent.GetInstance<FargoItemsMod>();
                if (mod != null && modPlayer != null)
                {
                    ModPacket packet = mod.GetPacket();
                    packet.Write(FargoItemsMod.PacketId_SyncBattleCry);
                    packet.Write(player.whoAmI);
                    packet.Write(modPlayer.BattleCry);
                    packet.Write(modPlayer.CalmingCry);
                    packet.Send();
                }
            }
        }

        private void ToggleCry(bool isBattle, Player player, ref bool cry)
        {
            cry = !cry;

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                GenerateText(isBattle, player, cry);
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient && player.whoAmI == Main.myPlayer)
            {
                var mod = ModContent.GetInstance<FargoItemsMod>();
                if (mod != null)
                {
                    var packet = mod.GetPacket();
                    packet.Write(FargoItemsMod.PacketId_BattleCryMessage);
                    packet.Write(isBattle);
                    packet.Write(player.whoAmI);
                    packet.Write(cry);
                    packet.Send();
                }

                SyncCry(player);
            }
        }

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                var modPlayer = player.GetModPlayer<FargoItemsPlayer>();
                if (modPlayer == null) return true;

                if (player.altFunctionUse == 2)
                {
                    if (modPlayer.BattleCry)
                        ToggleCry(true, player, ref modPlayer.BattleCry);

                    ToggleCry(false, player, ref modPlayer.CalmingCry);
                }
                else
                {
                    if (modPlayer.CalmingCry)
                        ToggleCry(false, player, ref modPlayer.CalmingCry);

                    ToggleCry(true, player, ref modPlayer.BattleCry);
                }
            }
            return true;
        }

        public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
        {
            Player player = Main.LocalPlayer;
            var modPlayer = player?.GetModPlayer<FargoItemsPlayer>();
            if (modPlayer == null)
                return base.PreDrawInInventory(spriteBatch, position, frame, drawColor, itemColor, origin, scale);

            float glowscale = (Main.mouseTextColor / 400f - 0.35f) * 0.3f + 0.9f;
            glowscale *= scale;
            float modifier = 0.5f + ((float)Math.Sin(drawTimer / 30f) / 3);
            Texture2D texture = ModContent.Request<Texture2D>("FargoItems/Content/Items/Misc/BattleCry_Glow")?.Value;
            if (texture != null && player.whoAmI == Main.myPlayer)
            {
                if (modPlayer.CalmingCry)
                {
                    for (int j = 0; j < 12; j++)
                    {
                        Vector2 afterimageOffset = (MathHelper.TwoPi * j / 12f).ToRotationVector2() * 2;
                        Color glowColor = Color.Lerp(Color.SkyBlue, Color.CornflowerBlue, modifier) * 0.5f;
                        Main.EntitySpriteDraw(texture, position + afterimageOffset, frame, glowColor, 0, texture.Size() * 0.55f, glowscale, SpriteEffects.None, 0f);
                    }
                }
                else if (modPlayer.BattleCry)
                {
                    for (int j = 0; j < 12; j++)
                    {
                        Vector2 afterimageOffset = (MathHelper.TwoPi * j / 12f).ToRotationVector2() * 2;
                        Color glowColor = Color.Lerp(Color.Red, Color.PaleVioletRed, modifier) * 0.5f;
                        Main.EntitySpriteDraw(texture, position + afterimageOffset, frame, glowColor, 0, texture.Size() * 0.55f, glowscale, SpriteEffects.None, 0f);
                    }
                }
            }
            drawTimer++;
            return base.PreDrawInInventory(spriteBatch, position, frame, drawColor, itemColor, origin, scale);
        }

        public override void AddRecipes()
        {
            ModRecipe.Create(Type)
                .AddIngredient(ItemID.BattlePotion, 5)
                .AddIngredient(ItemID.WaterCandle, 1)
                .AddIngredient(ItemID.CalmingPotion, 5)
                .AddIngredient(ItemID.PeaceCandle, 1)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
