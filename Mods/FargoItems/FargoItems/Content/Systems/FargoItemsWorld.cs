using Terraria.GameContent.Events;
using TPML.Content;

namespace FargoItems.Content.Systems
{
    public class FargoItemsWorld : ModSystem
    {
        public static bool Matsuri;

        public override void SaveWorldData(TPML.Content.IO.TagCompound tag)
        {
            tag.Add("matsuri", Matsuri);
        }

        public override void LoadWorldData(TPML.Content.IO.TagCompound tag)
        {
            Matsuri = tag.Get<bool>("matsuri");
        }

        public override void NetSend(System.IO.BinaryWriter writer)
        {
            writer.Write(Matsuri);
        }

        public override void NetReceive(System.IO.BinaryReader reader)
        {
            Matsuri = reader.ReadBoolean();
        }

        public override void PreUpdateWorld()
        {
            if (Matsuri)
            {
                LanternNight.NextNightIsLanternNight = true;
            }
        }
    }
}
