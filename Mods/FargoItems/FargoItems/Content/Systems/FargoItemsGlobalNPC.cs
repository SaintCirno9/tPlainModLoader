using Terraria;
using Terraria.ID;
using TPML.Content;

namespace FargoItems.Content.Systems
{
    public class FargoItemsGlobalNPC : GlobalNPC
    {
        public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
        {
            var fargoPlayer = player?.GetModPlayer<FargoItemsPlayer>();
            if (fargoPlayer == null)
                return;

            if (fargoPlayer.BattleCry)
            {
                spawnRate = (int)(spawnRate * 0.1);
                maxSpawns = (int)(maxSpawns * 10f);
            }

            if (fargoPlayer.CalmingCry)
            {
                float cryStrength = 1.15f;
                const float strPerBoss = 0.15f;
                if (Main.hardMode)
                    cryStrength += strPerBoss;
                if (NPC.downedMechBossAny)
                    cryStrength += strPerBoss;
                if (NPC.downedPlantBoss)
                    cryStrength += strPerBoss;
                if (NPC.downedGolemBoss)
                    cryStrength += strPerBoss;
                if (NPC.downedAncientCultist)
                    cryStrength += strPerBoss;

                spawnRate = (int)(spawnRate * cryStrength);
                maxSpawns = (int)(maxSpawns * (1f / cryStrength));
            }
        }
    }
}
