using Terraria;
using Terraria.ID;
using TPML.Content;

namespace FargoItems.Content.Systems
{
    public class FargoItemsGlobalItem : GlobalItem
    {
        public override void GrabRange(Item item, Player player, ref int grabRange)
        {
            var fargoPlayer = player?.GetModPlayer<FargoItemsPlayer>();
            if (fargoPlayer != null && fargoPlayer.bigSuck && !ItemID.Sets.IsAPickup[item.type])
            {
                grabRange += 9000 * 16;
            }
        }
    }
}
