using Terraria;
using Terraria.GameContent.Events;
using TPML.Content;

namespace FargoItems.Content.Systems
{
    public class FargoItemsPlayer : ModPlayer
    {
        public bool BattleCry;
        public bool CalmingCry;
        public bool bigSuck;

        public override void ResetEffects()
        {
            bigSuck = false;
        }

        public override void SaveData(TPML.Content.IO.TagCompound tag)
        {
            if (BattleCry)
                tag.Add($"FargoBattleCry{Player.name}", true);

            if (CalmingCry)
                tag.Add($"FargoCalmingCry{Player.name}", true);
        }

        public override void LoadData(TPML.Content.IO.TagCompound tag)
        {
            BattleCry = tag.ContainsKey($"FargoBattleCry{Player.name}");
            CalmingCry = tag.ContainsKey($"FargoCalmingCry{Player.name}");
        }

        public override void OnEnterWorld()
        {
            Items.Misc.BattleCry.SyncCry(Player);
        }

        public override bool PreModifyLuck(ref float luck)
        {
            if (FargoItemsWorld.Matsuri && !Main.IsItRaining && !Main.IsItStorming)
            {
                LanternNight.GenuineLanterns = true;
                LanternNight.ManualLanterns = false;
            }
            return base.PreModifyLuck(ref luck);
        }
    }

    public static class FargoItemsPlayerExtensions
    {
        public static FargoItemsPlayer GetFargoItemsPlayer(this Player player) =>
            player?.GetModPlayer<FargoItemsPlayer>();
    }
}
