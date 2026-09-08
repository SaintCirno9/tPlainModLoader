using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TPML.Content;
using TPML.Core.Logging;
using FargoItems.Content.Logic;

namespace FargoItems
{
    /// <summary>
    /// 玩家进入世界通知与材质状态保障
    /// </summary>
    public class FargoItemsPlayerNotice : TPML.Content.ModPlayer
    {
        private bool _announced = false;

        public override void UpdatePrefix(Player This, int playerI)
        {
            if (!_announced && This.whoAmI == Main.myPlayer && !Main.gameMenu)
            {
                _announced = true;
                Main.NewText($"[FargoItems] Fargo 实用物品与建筑矩阵已就绪 (配方总数: {Recipe.numRecipes})", 255, 180, 80);
                
                // 保证材质在世界加载后完全绑定
                ItemLoader.ReloadTextures();
            }
        }
    }

    /// <summary>
    /// 主循环前置贴图就绪保障
    /// </summary>
    public class FargoItemsPatchMain : TPML.Content.ModSystem
    {
        private static bool _texturesReady = false;

        public override void AddRecipeGroups()
        {
            RecipeGroup groupAnvil = new RecipeGroup(() => Terraria.Localization.Language.GetTextValue("LegacyMisc.37") + " " + Lang.GetItemNameValue(ItemID.MythrilAnvil), ItemID.MythrilAnvil, ItemID.OrichalcumAnvil);
            RecipeLoader.AddRecipeGroup("FargoItems:AnyHMAnvil", groupAnvil);

            RecipeGroup groupForge = new RecipeGroup(() => Terraria.Localization.Language.GetTextValue("LegacyMisc.37") + " " + Lang.GetItemNameValue(ItemID.AdamantiteForge), ItemID.AdamantiteForge, ItemID.TitaniumForge);
            RecipeLoader.AddRecipeGroup("FargoItems:AnyForge", groupForge);
        }

        public override void MouseText_DrawItemTooltip_GetLinesInfoPostfix(Item item, ref int yoyoLogo, ref float oldKB, ref int numLines, ref string[] toolTipLine, ref Color[] lineColors)
        {
            if (item != null && item.type == ModContent.ItemType<Content.Items.Tiles.CrucibleCosmos>())
            {
                if (numLines > 0 && lineColors != null && lineColors.Length > 0)
                {
                    lineColors[0] = new Color(Main.DiscoR, Main.DiscoG, Main.DiscoB);
                }
            }
        }

        public override void UpdatePrefix(Microsoft.Xna.Framework.GameTime gameTime)
        {
            InstavatorShaftBuilder.Update();

            if (!_texturesReady)
            {
                if (Main.instance?.GraphicsDevice != null || Main.spriteBatch?.GraphicsDevice != null)
                {
                    _texturesReady = true;
                    ItemLoader.ReloadTextures();
                }
            }
        }
    }

    /// <summary>
    /// TPML 原生 Mod 内容定义
    /// </summary>
    public class FargoItemsMod : TPML.Content.Mod
    {
        public override string Name => "FargoItems";
        public override string DisplayName => "Fargo's Items";

        public override void Load()
        {
            Logger.Info("[FargoItems] 模组已由统一 ContentHost 载入，自动扫描并注册模组内容矩阵");
        }

        public const byte PacketId_SummonBoss = 1;
        public const byte PacketId_StartInvasion = 2;
        public const byte PacketId_BattleCryMessage = 7;
        public const byte PacketId_SyncBattleCry = 8;

        public override void HandlePacket(System.IO.BinaryReader reader, int whoAmI)
        {
            byte packetType = reader.ReadByte();
            if (packetType == PacketId_SummonBoss)
            {
                int playerIndex = reader.ReadByte();
                int bossType = reader.ReadInt16();
                int spawnX = reader.ReadInt32();
                int spawnY = reader.ReadInt32();
                bool broadcast = reader.ReadBoolean();

                if (Main.netMode == NetmodeID.Server)
                {
                    Player plr = (playerIndex >= 0 && playerIndex < Main.maxPlayers) ? Main.player[playerIndex] : null;
                    if (plr != null && plr.active)
                    {
                        if (bossType == FargoItems.Content.Items.Summons.FargoSummonHelper.TwinsPseudoId)
                        {
                            Vector2 leftPos = plr.Center + new Vector2(-400f, -400f);
                            Vector2 rightPos = plr.Center + new Vector2(400f, -400f);
                            FargoItems.Content.Items.Summons.FargoSummonHelper.SpawnBossInternal(plr, Terraria.ID.NPCID.Retinazer, leftPos, broadcast: false);
                            FargoItems.Content.Items.Summons.FargoSummonHelper.SpawnBossInternal(plr, Terraria.ID.NPCID.Spazmatism, rightPos, broadcast: false);
                            FargoItems.Content.Items.Summons.FargoSummonHelper.BroadcastBossAwoken("LegacyMisc.48");
                        }
                        else
                        {
                            FargoItems.Content.Items.Summons.FargoSummonHelper.SpawnBossInternal(plr, bossType, new Vector2(spawnX, spawnY), broadcast);
                        }
                    }
                }
            }
            else if (packetType == PacketId_StartInvasion)
            {
                int invasionId = reader.ReadInt32();
                if (Main.netMode == NetmodeID.Server)
                {
                    Main.StartInvasion(invasionId);
                    NetMessage.SendData(MessageID.WorldData);
                }
            }
            else if (packetType == PacketId_BattleCryMessage)
            {
                bool isBattle = reader.ReadBoolean();
                int p = reader.ReadInt32();
                bool cry = reader.ReadBoolean();
                if (p >= 0 && p < Main.maxPlayers && Main.player[p].active)
                {
                    FargoItems.Content.Items.Misc.BattleCry.GenerateText(isBattle, Main.player[p], cry);
                }
            }
            else if (packetType == PacketId_SyncBattleCry)
            {
                int p = reader.ReadInt32();
                bool battle = reader.ReadBoolean();
                bool calming = reader.ReadBoolean();
                if (p >= 0 && p < Main.maxPlayers && Main.player[p].active)
                {
                    var mp = Main.player[p].GetModPlayer<FargoItems.Content.Systems.FargoItemsPlayer>();
                    if (mp != null)
                    {
                        mp.BattleCry = battle;
                        mp.CalmingCry = calming;
                    }
                }

                if (Main.netMode == NetmodeID.Server)
                {
                    ModPacket packet = GetPacket();
                    packet.Write(PacketId_SyncBattleCry);
                    packet.Write(p);
                    packet.Write(battle);
                    packet.Write(calming);
                    packet.Send(-1, whoAmI);
                }
            }
        }

        public override void PostSetupContent()
        {
            // 由框架统一 RecipeLoader 管理，无需手动调用
        }
    }
}
