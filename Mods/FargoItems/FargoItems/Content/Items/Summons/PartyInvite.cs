using System.Linq;
using Terraria;
using Terraria.GameContent.Events;
using Terraria.ID;
using TPML.Content;

namespace FargoItems.Content.Items.Summons
{
    public class PartyInvite : ModItem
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
            return (Main.dayTime || Main.remixWorld) && !BirthdayParty.PartyIsUp && Main.npc.Count(n => n.active && n.townNPC && n.aiStyle != 0 && n.type != NPCID.OldMan && n.type != NPCID.SkeletonMerchant && n.type != NPCID.TaxCollector && !NPCID.Sets.IsTownPet[n.type]) >= 5;
        }

        public override bool? UseItem(Player player)
        {
            if (!NPC.AnyNPCs(NPCID.PartyGirl))
                NPC.SpawnOnPlayer(player.whoAmI, NPCID.PartyGirl);

            BirthdayParty.PartyDaysOnCooldown = 0;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                for (int i = 0; i < 100; i++)
                {
                    if (BirthdayParty.PartyIsUp)
                        break;
                    BirthdayParty.CheckMorning();
                }
            }

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);

            return true;
        }

        public override void AddRecipes()
        {
            ModRecipe.Create(Type)
                .AddIngredient(ItemID.Silk, 5)
                .AddIngredient(ItemID.Confetti, 10)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
