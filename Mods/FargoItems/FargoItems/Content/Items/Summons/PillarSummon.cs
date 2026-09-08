using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using TPML.Content;

namespace FargoItems.Content.Items.Summons
{
    public class PillarSummon : ModItem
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
            Item.rare = ItemRarityID.Cyan;
            Item.useAnimation = 30;
            Item.useTime = 30;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.consumable = true;
        }

        public override bool CanUseItem(Player player)
        {
            return !NPC.AnyNPCs(NPCID.LunarTowerSolar) && !NPC.AnyNPCs(NPCID.LunarTowerVortex) &&
                   !NPC.AnyNPCs(NPCID.LunarTowerNebula) && !NPC.AnyNPCs(NPCID.LunarTowerStardust) &&
                   !NPC.AnyNPCs(NPCID.MoonLordCore);
        }

        public override bool? UseItem(Player player)
        {
            if (player == null || player.whoAmI != Main.myPlayer)
                return false;

            int[] pillars = [NPCID.LunarTowerNebula, NPCID.LunarTowerSolar, NPCID.LunarTowerStardust, NPCID.LunarTowerVortex];
            if (!NPC.AnyNPCs(NPCID.LunarTowerSolar))
            {
                NPC.ShieldStrengthTowerSolar = 0;
            }
            if (!NPC.AnyNPCs(NPCID.LunarTowerVortex))
            {
                NPC.ShieldStrengthTowerVortex = 0;
            }
            if (!NPC.AnyNPCs(NPCID.LunarTowerNebula))
            {
                NPC.ShieldStrengthTowerNebula = 0;
            }
            if (!NPC.AnyNPCs(NPCID.LunarTowerStardust))
            {
                NPC.ShieldStrengthTowerStardust = 0;
            }

            for (int i = 0; i < pillars.Length; i++)
            {
                Vector2 pos = new Vector2((int)player.position.X + (400 * i) - 600, (int)player.position.Y - 200);
                FargoSummonHelper.SummonBoss(player, pillars[i], pos, playSound: false, broadcast: false);
            }

            FargoSummonHelper.PrintLocalization("MessageInfo.StartLunarEvent", new Color(175, 75, 255));
            SoundEngine.PlaySound(SoundID.Roar, player.position);

            return true;
        }

        public override void AddRecipes()
        {
            ModRecipe.Create(Type)
                .AddIngredient(ItemID.FragmentSolar, 1)
                .AddIngredient(ItemID.FragmentVortex, 1)
                .AddIngredient(ItemID.FragmentNebula, 1)
                .AddIngredient(ItemID.FragmentStardust, 1)
                .AddIngredient(ItemID.FallenStar, 5)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
