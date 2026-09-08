using Terraria;
using TPML.Content;
using FargoItems.Content.Systems;

namespace FargoItems.Content.Buffs
{
    public class BigSuckBuff : ModBuff
    {
        public override void SetStaticDefaults()
        {
            Main.buffNoSave[Type] = true;
        }

        public override void Update(Player player, ref int buffIndex)
        {
            var fargoPlayer = player?.GetModPlayer<FargoItemsPlayer>();
            if (fargoPlayer != null)
                fargoPlayer.bigSuck = true;
        }
    }
}
