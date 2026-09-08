using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ObjectData;
using TPML.Content;

namespace FargoItems.Content.Items.Tiles
{
    public class CrucibleCosmosSheet : ModTile
    {
        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
            TileObjectData.newTile.Width = 4;
            TileObjectData.newTile.CoordinateHeights = [16, 16, 16];
            TileObjectData.addTile(Type);

            LocalizedText name = CreateMapEntryName();
            AddMapEntry(new Color(200, 200, 200), name);
            TileID.Sets.DisableSmartCursor[Type] = true;

            AdjTiles = [
                TileID.WorkBenches, TileID.HeavyWorkBench, TileID.Furnaces, TileID.Anvils,
                TileID.Bottles, TileID.Sawmill, TileID.Loom, TileID.Tables, TileID.Chairs,
                TileID.CookingPots, TileID.Sinks, TileID.Kegs, TileID.Hellforge, TileID.AlchemyTable,
                TileID.TinkerersWorkbench, TileID.ImbuingStation, TileID.DyeVat, TileID.LivingLoom,
                TileID.GlassKiln, TileID.IceMachine, TileID.HoneyDispenser, TileID.SkyMill,
                TileID.Solidifier, TileID.BoneWelder, TileID.MythrilAnvil, TileID.AdamantiteForge,
                TileID.DemonAltar, TileID.Bookcases, TileID.CrystalBall, TileID.Autohammer,
                TileID.LunarCraftingStation, TileID.LesionStation, TileID.FleshCloningVat,
                TileID.LihzahrdFurnace, TileID.SteampunkBoiler, TileID.Blendomatic, TileID.MeatGrinder,
                TileID.Tombstones
            ];

            AnimationFrameHeight = 54;
        }

        public override void NumDust(int i, int j, bool fail, ref int num)
        {
            num = fail ? 1 : 3;
        }

        public override void AnimateTile(ref int frame, ref int frameCounter)
        {
            frameCounter++;
            if (frameCounter >= 5)
            {
                frameCounter = 0;
                frame++;
                frame %= 8;
            }
        }

        public override void NearbyEffects(int i, int j, bool closer)
        {
            if (closer)
            {
                Main.LocalPlayer.adjWaterSource = true;
                Main.LocalPlayer.adjLava = true;
                Main.LocalPlayer.adjHoney = true;
            }
        }
    }
}
