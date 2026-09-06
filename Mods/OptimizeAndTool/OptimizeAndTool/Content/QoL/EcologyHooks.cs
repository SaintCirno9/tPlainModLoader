using System;
using Microsoft.Xna.Framework;
using MonoMod.Cil;
using TPML;
using Terraria;
using Terraria.ID;
namespace OptimizeAndTool.Content.QoL
{
    /// <summary>
    /// 生态与植被增强门控（草药极速生长/开花/补种、全树种生长/最高高度锁定/掉果/宝石树掉宝石、移除墓地暗角与音乐，基于 HookGen 强类型 On_ / IL_ 门控）
    /// 作者: SaintCirno9
    /// </summary>
    public class EcologyHooks : TPML.Content.ModSystem
    {
        private static bool _registered = false;

        public static void RegisterAll()
        {
            if (_registered) return;
            On_WorldGen.PlaceTile += Hook_PlaceTile;
            On_WorldGen.GrowAlch += Hook_GrowAlch;
            On_WorldGen.IsHarvestableHerbWithSeed += Hook_IsHarvestableHerbWithSeed;
            On_WorldGen.IsAlchemyPlantHarvestable += Hook_IsAlchemyPlantHarvestable;
            On_WorldGen.KillTile += Hook_KillTile;
            On_WorldGen.AttemptToGrowTreeFromSapling += Hook_AttemptToGrowTreeFromSapling;
            IL_WorldGen.GrowTree += Hook_GrowTree_IL;
            IL_WorldGen.GrowPalmTree += Hook_GrowPalmTree_IL;
            IL_WorldGen.GrowTreeWithSettings += Hook_GrowTreeWithSettings_IL;
            IL_WorldGen.GrowUndergroundTree += Hook_GrowUndergroundTree_IL;
            IL_WorldGen.GrowEpicTree += Hook_GrowEpicTree_IL;
            On_WorldGen.GrowShroom += Hook_GrowShroom;
            On_WorldGen.ShakeTree += Hook_ShakeTree;
            On_SceneMetrics.CalculateZones += Hook_CalculateZones;
            _registered = true;
        }

        public static void UnregisterAll()
        {
            if (!_registered) return;
            On_WorldGen.PlaceTile -= Hook_PlaceTile;
            On_WorldGen.GrowAlch -= Hook_GrowAlch;
            On_WorldGen.IsHarvestableHerbWithSeed -= Hook_IsHarvestableHerbWithSeed;
            On_WorldGen.IsAlchemyPlantHarvestable -= Hook_IsAlchemyPlantHarvestable;
            On_WorldGen.KillTile -= Hook_KillTile;
            On_WorldGen.AttemptToGrowTreeFromSapling -= Hook_AttemptToGrowTreeFromSapling;
            IL_WorldGen.GrowTree -= Hook_GrowTree_IL;
            IL_WorldGen.GrowPalmTree -= Hook_GrowPalmTree_IL;
            IL_WorldGen.GrowTreeWithSettings -= Hook_GrowTreeWithSettings_IL;
            IL_WorldGen.GrowUndergroundTree -= Hook_GrowUndergroundTree_IL;
            IL_WorldGen.GrowEpicTree -= Hook_GrowEpicTree_IL;
            On_WorldGen.GrowShroom -= Hook_GrowShroom;
            On_WorldGen.ShakeTree -= Hook_ShakeTree;
            On_SceneMetrics.CalculateZones -= Hook_CalculateZones;
            SetTreeSettings(false);
            _registered = false;
        }

        private static int _growthTimer = 0;

        public override void UpdatePrefix(GameTime gameTime)
        {
            if (QoLValSet.removeGraveyardVisuals.val)
            {
                Main.GraveyardVisualIntensity = 0f;
                if (Main.curMusic == MusicID.Graveyard)
                {
                    Main.curMusic = Main.newMusic;
                }
            }

            UpdateActiveEcoGrowth();
        }

        private static void UpdateActiveEcoGrowth()
        {
            // 仅在单人模式或服务端执行生态加速，避免客户端脱节
            if (Main.netMode == 1) return;

            // 每 10 帧触发一次平滑抽样推进（约 5~10 秒内平滑长成）
            _growthTimer++;
            if (_growthTimer % 10 != 0) return;

            bool growTree = QoLValSet.treeFastGrow.val;
            bool growHerb = QoLValSet.herbFastGrow.val;
            bool growPumpkin = EcoGrowthHooks.EnablePumpkinFastGrow.val;
            bool naturalBoost = QoLValSet.naturalGrowthBoost.val;
            bool mushroomBoost = QoLValSet.mushroomWeightBoost.val;
            bool evilMushroomBoost = QoLValSet.evilMushroomWeightBoost.val;
            bool wildHerbBoost = QoLValSet.wildHerbSpawnBoost.val;

            if (!growTree && !growHerb && !growPumpkin && !naturalBoost && !mushroomBoost && !evilMushroomBoost && !wildHerbBoost) return;

            int speedMult = naturalBoost ? Math.Max(1, Math.Min(30, QoLValSet.naturalGrowthMultiplier.val)) : 1;
            int sampleCount = naturalBoost ? Math.Min(250, 40 + speedMult * 7) : 50;

            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player player = Main.player[p];
                if (!player.active || player.dead) continue;

                int playerTileX = (int)(player.Center.X / 16f);
                int playerTileY = (int)(player.Center.Y / 16f);

                // 视野缓冲范围内随机采样
                for (int k = 0; k < sampleCount; k++)
                {
                    int rx = playerTileX + Main.rand.Next(-70, 71);
                    int ry = playerTileY + Main.rand.Next(-50, 51);

                    if (rx < 5 || rx >= Main.maxTilesX - 5 || ry < 5 || ry >= Main.maxTilesY - 5) continue;
                    Tile tile = Main.tile[rx, ry];
                    if (tile == null || !tile.active()) continue;

                    // 1. 树苗生长（支持森林/针叶/丛林/腐化/猩红/神圣/棕榈/灰烬/樱花/黄柳/7种宝石树）
                    if ((growTree || naturalBoost) && (tile.type == TileID.Saplings || tile.type == TileID.GemSaplings || tile.type == TileID.VanityTreeSakuraSaplings || tile.type == TileID.VanityTreeWillowSaplings))
                    {
                        int treeChance = Math.Max(1, 4 - (speedMult - 1) / 5);
                        if (Main.rand.Next(treeChance) == 0)
                        {
                            bool isUnderground = (double)ry > Main.worldSurface;
                            WorldGen.AttemptToGrowTreeFromSapling(rx, ry, isUnderground);
                        }
                    }
                    // 2. 草药平滑两阶段生长（幼苗 -> 成熟 -> 开花）
                    else if ((growHerb || naturalBoost) && (tile.type == TileID.ImmatureHerbs || tile.type == TileID.MatureHerbs))
                    {
                        int herbChance = Math.Max(1, 3 - (speedMult - 1) / 8);
                        if (Main.rand.Next(herbChance) == 0)
                        {
                            if (tile.type == TileID.ImmatureHerbs)
                            {
                                tile.type = TileID.MatureHerbs;
                            }
                            else if (tile.type == TileID.MatureHerbs)
                            {
                                tile.type = TileID.BloomingHerbs;
                            }
                            WorldGen.SquareTileFrame(rx, ry);
                            if (Main.netMode == 2) NetMessage.SendTileSquare(-1, rx, ry, 1);
                        }
                    }
                    // 3. 南瓜平滑生长
                    else if ((growPumpkin || naturalBoost) && tile.type == TileID.Pumpkins)
                    {
                        int pumpkinChance = Math.Max(1, 3 - (speedMult - 1) / 8);
                        if (Main.rand.Next(pumpkinChance) == 0)
                        {
                            WorldGen.GrowPumpkin(rx, ry, tile.type);
                        }
                    }
                    // 4. 仙人掌平滑生长
                    else if ((growHerb || naturalBoost) && tile.type == TileID.Cactus)
                    {
                        int cactusChance = Math.Max(1, 6 - (speedMult - 1) / 4);
                        if (Main.rand.Next(cactusChance) == 0)
                        {
                            WorldGen.GrowCactus(rx, ry);
                        }
                    }
                    // 5. 竹子平滑生长
                    else if ((growHerb || naturalBoost) && (tile.type == 571 || tile.type == 572))
                    {
                        int bambooChance = Math.Max(1, 6 - (speedMult - 1) / 4);
                        if (Main.rand.Next(bambooChance) == 0 && (!Main.tile[rx, ry - 1].active() || Main.tile[rx, ry - 1].type == 61 || Main.tile[rx, ry - 1].type == 74))
                        {
                            WorldGen.PlaceBamboo(rx, ry - 1);
                        }
                    }
                    // 6. 发光蘑菇树生长（支持地表与地下发光蘑菇草皮 MushroomGrass 及其上的小蘑菇 MushroomPlants）
                    else if ((growTree || naturalBoost) && (tile.type == TileID.MushroomGrass || tile.type == TileID.MushroomPlants))
                    {
                        int groundY = (tile.type == TileID.MushroomPlants) ? ry + 1 : ry;
                        if (groundY < Main.maxTilesY - 5 && Main.tile[rx, groundY] != null && Main.tile[rx, groundY].active() && Main.tile[rx, groundY].type == TileID.MushroomGrass)
                        {
                            int mushroomTreeChance = Math.Max(1, 4 - (speedMult - 1) / 5);
                            if (Main.rand.Next(mushroomTreeChance) == 0)
                            {
                                // 若草皮上方有小发光蘑菇，先清理小蘑菇以便树木生长空间判定通过
                                if (Main.tile[rx, groundY - 1] != null && Main.tile[rx, groundY - 1].active() && Main.tile[rx, groundY - 1].type == TileID.MushroomPlants)
                                {
                                    WorldGen.KillTile(rx, groundY - 1, noItem: true);
                                }
                                // 调用 GrowTree 催生具有完整左右侧枝（Tree_Branches_14 带小伞盖）、巨型饱满树冠（Tree_Tops_14）与发光落叶的真正发光蘑菇树！
                                WorldGen.GrowTree(rx, groundY);
                            }
                        }
                    }
                    // 7. 草坪自然作物与地表蘑菇主动催生（隔离腐化蔓延，仅生成植物与蘑菇）
                    else if ((naturalBoost || mushroomBoost || evilMushroomBoost) && (tile.type == TileID.Grass || tile.type == TileID.CorruptGrass || tile.type == TileID.CrimsonGrass || tile.type == TileID.HallowedGrass || tile.type == TileID.MushroomGrass))
                    {
                        int aboveY = ry - 1;
                        if (aboveY >= 5 && !Main.tile[rx, aboveY].active() && Main.tile[rx, aboveY].liquid == 0)
                        {
                            int grassPlantChance = Math.Max(1, 14 - speedMult / 2);
                            if (Main.rand.Next(grassPlantChance) == 0)
                            {
                                ushort plantType = 0;
                                if (tile.type == TileID.Grass) plantType = TileID.Plants;
                                else if (tile.type == TileID.CorruptGrass) plantType = TileID.CorruptPlants;
                                else if (tile.type == TileID.CrimsonGrass) plantType = TileID.CrimsonPlants;
                                else if (tile.type == TileID.HallowedGrass) plantType = TileID.HallowedPlants;
                                else if (tile.type == TileID.MushroomGrass) plantType = TileID.MushroomPlants;

                                if (plantType > 0)
                                {
                                    WorldGen.PlaceTile(rx, aboveY, plantType, mute: true);
                                    if (Main.tile[rx, aboveY].active())
                                    {
                                        Main.tile[rx, aboveY].CopyPaintAndCoating(tile);
                                        if (Main.netMode == 2) NetMessage.SendTileSquare(-1, rx, aboveY, 1);
                                    }
                                }
                            }
                        }
                    }
                }

                // 8. 野生药草平滑自然播种加倍
                if (wildHerbBoost)
                {
                    int herbSpawnMult = Math.Max(1, Math.Min(10, QoLValSet.wildHerbSpawnMultiplier.val));
                    for (int h = 0; h < herbSpawnMult; h++)
                    {
                        if (Main.rand.Next(25) == 0)
                        {
                            WorldGen.PlantAlch();
                        }
                    }
                }
            }
        }

        #region 草药极速生长与任意时刻开花

        private static void Hook_GrowAlch(On_WorldGen.orig_GrowAlch orig, int x, int y)
        {
            if (!QoLValSet.herbFastGrow.val)
            {
                orig(x, y);
                return;
            }

            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
            {
                orig(x, y);
                return;
            }

            Tile tile = Main.tile[x, y];
            if (tile == null || !tile.active())
            {
                orig(x, y);
                return;
            }

            if (tile.type == TileID.ImmatureHerbs)
            {
                tile.type = TileID.MatureHerbs;
                WorldGen.SquareTileFrame(x, y);
                if (Main.netMode == 2) NetMessage.SendTileSquare(-1, x, y, 1);
                else if (Main.netMode == 1) NetMessage.SendTileSquare(Main.myPlayer, x, y, 1);
                return;
            }
            else if (tile.type == TileID.MatureHerbs)
            {
                tile.type = TileID.BloomingHerbs;
                WorldGen.SquareTileFrame(x, y);
                if (Main.netMode == 2) NetMessage.SendTileSquare(-1, x, y, 1);
                else if (Main.netMode == 1) NetMessage.SendTileSquare(Main.myPlayer, x, y, 1);
                return;
            }

            orig(x, y);
        }

        private static bool Hook_IsHarvestableHerbWithSeed(On_WorldGen.orig_IsHarvestableHerbWithSeed orig, int type, int style, int y)
        {
            if (QoLValSet.herbBloomAnytime.val)
            {
                return true;
            }
            return orig(type, style, y);
        }

        private static bool Hook_IsAlchemyPlantHarvestable(On_WorldGen.orig_IsAlchemyPlantHarvestable orig, int style, int y)
        {
            if (QoLValSet.herbBloomAnytime.val)
            {
                return true;
            }
            return orig(style, y);
        }

        #endregion

        #region 再生法杖自动补种 & 宝石树全段掉宝石

        private static void Hook_KillTile(On_WorldGen.orig_KillTile orig, int i, int j, bool fail, bool effectOnly, bool noItem)
        {
            if (!fail && !effectOnly && !noItem && i >= 0 && i < Main.maxTilesX && j >= 0 && j < Main.maxTilesY)
            {
                Tile tile = Main.tile[i, j];
                if (tile != null && tile.active())
                {
                    // 1. 宝石树全段必掉宝石
                    if (QoLValSet.gemTreeFullGemDrops.val && Main.netMode != 1)
                    {
                        int gemItem = GetGemTreeGemItem(tile.type);
                        if (gemItem > 0)
                        {
                            int gemCount = Main.rand.Next(1, 3);
                            Vector2 dropPos = new Vector2(i * 16 + 8, j * 16 + 8);
                            Item.NewItem(WorldGen.GetItemSource_FromTileBreak(i, j), dropPos, gemItem, gemCount);
                        }
                    }

                    // 2. 再生法杖/再生之斧自动原地补种（需检查下方物块是否有效）
                    if (QoLValSet.staffOfRegenAutoReplant.val)
                    {
                        if (tile.type == TileID.ImmatureHerbs || tile.type == TileID.MatureHerbs || tile.type == TileID.BloomingHerbs)
                        {
                            Player player = Main.LocalPlayer;
                            if (player != null && (player.HeldItem.type == ItemID.StaffofRegrowth || player.HeldItem.type == ItemID.AcornAxe))
                            {
                                int style = tile.frameX / 18;
                                int targetX = i;
                                int targetY = j;

                                Main.QueueMainThreadAction(() =>
                                {
                                    if (!Main.tile[targetX, targetY].active() &&
                                        Main.tile[targetX, targetY + 1] != null &&
                                        Main.tile[targetX, targetY + 1].active())
                                    {
                                        WorldGen.PlaceTile(targetX, targetY, TileID.ImmatureHerbs, mute: true, forced: true, style: style);
                                        if (Main.netMode == 1)
                                        {
                                            NetMessage.SendTileSquare(player.whoAmI, targetX, targetY, 1);
                                        }
                                    }
                                });
                            }
                        }
                    }
                }
            }

            orig(i, j, fail, effectOnly, noItem);
        }

        private static int GetGemTreeGemItem(int tileType)
        {
            switch (tileType)
            {
                case TileID.TreeTopaz: return ItemID.Topaz;
                case TileID.TreeAmethyst: return ItemID.Amethyst;
                case TileID.TreeSapphire: return ItemID.Sapphire;
                case TileID.TreeEmerald: return ItemID.Emerald;
                case TileID.TreeRuby: return ItemID.Ruby;
                case TileID.TreeDiamond: return ItemID.Diamond;
                case TileID.TreeAmber: return ItemID.Amber;
                default: return 0;
            }
        }

        #endregion

        #region 树木极速生长、最高高度锁定 & 摇树必掉水果

        private static bool Hook_AttemptToGrowTreeFromSapling(On_WorldGen.orig_AttemptToGrowTreeFromSapling orig, int x, int y, bool underground, int treeHeightAddon, bool ignoreWalls)
        {
            // 每次尝试从树苗生长前，按开关状态同步宝石树、樱花树、黄柳树与灰烬树的高度结构体 Profile
            SetTreeSettings(QoLValSet.treeFastGrow.val);
            return orig(x, y, underground, treeHeightAddon, ignoreWalls);
        }

        private static void SetTreeSettings(bool enableMaxHeight)
        {
            int gemMin = enableMaxHeight ? 24 : 7;
            int gemMax = enableMaxHeight ? 24 : 12;
            int vanityMin = enableMaxHeight ? 12 : 7;
            int vanityMax = 12;

            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.GemTree_Ruby, gemMin, gemMax);
            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.GemTree_Diamond, gemMin, gemMax);
            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.GemTree_Topaz, gemMin, gemMax);
            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.GemTree_Amethyst, gemMin, gemMax);
            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.GemTree_Sapphire, gemMin, gemMax);
            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.GemTree_Emerald, gemMin, gemMax);
            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.GemTree_Amber, gemMin, gemMax);

            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.VanityTree_Sakura, vanityMin, vanityMax);
            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.VanityTree_Willow, vanityMin, vanityMax);
            SetProfileHeight(ref WorldGen.GrowTreeSettings.Profiles.Tree_Ash, vanityMin, vanityMax);
        }

        private static void SetProfileHeight(ref WorldGen.GrowTreeSettings profile, int minHeight, int maxHeight)
        {
            profile.TreeHeightMin = minHeight;
            profile.TreeHeightMax = maxHeight;
        }

        private static int ComputeAdaptiveTreeHeight(int x, int groundY, int targetMaxHeight)
        {
            // 向上探测实心障碍物，探测区间 [groundY - 1, groundY - (targetMaxHeight + 4)]
            int maxScan = targetMaxHeight + 4;
            int availableSpace = maxScan;
            for (int dy = 1; dy <= maxScan; dy++)
            {
                int checkY = groundY - dy;
                if (checkY < 5)
                {
                    availableSpace = dy - 1;
                    break;
                }
                Tile tile = Main.tile[x, checkY];
                if (tile != null && tile.active())
                {
                    // 若为树苗、小蘑菇或普通无害杂草，不算实体遮挡
                    if (tile.type == TileID.Saplings || tile.type == TileID.GemSaplings ||
                        tile.type == TileID.VanityTreeSakuraSaplings || tile.type == TileID.VanityTreeWillowSaplings ||
                        tile.type == TileID.Plants || tile.type == TileID.MushroomPlants)
                    {
                        continue;
                    }
                    availableSpace = dy - 1;
                    break;
                }
            }
            int maxFit = availableSpace - 4;
            if (maxFit < 5) maxFit = 5;
            return Math.Min(targetMaxHeight, maxFit);
        }

        private static void Hook_GrowTree_IL(ILContext il)
        {
            var cursor = new ILCursor(il);

            // 0. 放开液体限制：允许在水下、微光池等液体中自然破土生长
            cursor.Index = 0;
            if (cursor.TryGotoNext(MoveType.After,
                instr => instr.MatchLdsfld(out var field) && field.Name == "notTheBees"))
            {
                cursor.EmitDelegate<Func<bool, bool>>(vanillaNotTheBees => QoLValSet.treeFastGrow.val || vanillaNotTheBees);
            }

            // 1. 拦截最终高度汇聚点：覆盖 errorWorld (2~101) 与 extraLivingTrees (+0~10)
            // 原版对应: int num3 = num2 + 4; 即 ldloc.s V_4; ldc.i4.4; add; stloc.s V_5;
            if (cursor.TryGotoNext(MoveType.Before,
                instr => instr.MatchLdloc(4) || instr.OpCode == Mono.Cecil.Cil.OpCodes.Ldloc_S,
                instr => instr.MatchLdcI4(4),
                instr => instr.MatchAdd(),
                instr => instr.MatchStloc(5) || instr.OpCode == Mono.Cecil.Cil.OpCodes.Stloc_S))
            {
                // 移动到 ldloc.s V_4 之后，此时栈顶是 num2
                cursor.Index++;
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); // int i (树根X)
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Ldloc_0); // int j (草皮Y)
                cursor.EmitDelegate<Func<int, int, int, int>>((currentHeight, x, groundY) =>
                {
                    if (!QoLValSet.treeFastGrow.val) return currentHeight;
                    return ComputeAdaptiveTreeHeight(x, groundY, 26);
                });
                // 存回局部变量 V_4 (num2)，使后续循环画树干与树顶坐标全部使用 26 格自适应高度
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Dup);
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Stloc_S, il.Body.Variables[4]);
            }

            // 2. 100% 饱满树冠与巨型蘑菇伞盖生成：彻底杜绝原版 1/13 (7.7%) 稀有秃顶断桩与天顶世界断桩
            // 原版对应: if (genRand.Next(13) != 0 && !flag3) 即指令 1589~1596 处的判定
            // 指令特征: ldc.i4 176 -> stfld frameY -> call get_genRand -> ldc.i4.s 13 -> callvirt Next(int)
            cursor.Index = 0;
            if (cursor.TryGotoNext(MoveType.After,
                instr => instr.MatchLdcI4(176),
                instr => instr.MatchStfld(out var field) && field.Name == "frameY",
                instr => instr.MatchCall(out var getRand) && getRand.Name == "get_genRand",
                instr => instr.MatchLdcI4(13),
                instr => instr.MatchCallvirt(out var nextMethod) && nextMethod.Name == "Next"))
            {
                // 1) 拦截 Next(13) 返回值：若开启急速生长，强制返回 1（非 0），杜绝 brfalse IL_1168 跳转至秃顶分支
                cursor.EmitDelegate<Func<int, int>>(randVal => QoLValSet.treeFastGrow.val ? 1 : randVal);

                // 2) 移至 ldloc.s V_7 (flag3) 之后，短路 remixWorld 天顶世界检查
                if (cursor.TryGotoNext(MoveType.After,
                    instr => instr.MatchLdloc(7) || instr.OpCode == Mono.Cecil.Cil.OpCodes.Ldloc_S || (instr.Operand is Mono.Cecil.Cil.VariableDefinition v && v.Index == 7)))
                {
                    // 若开启急速生长，强制 flag3 为 false，杜绝 brtrue IL_1168 跳转
                    cursor.EmitDelegate<Func<bool, bool>>(vanillaFlag3 => QoLValSet.treeFastGrow.val ? false : vanillaFlag3);
                }
            }
        }

        private static void Hook_GrowPalmTree_IL(ILContext il)
        {
            var cursor = new ILCursor(il);
            // 原版 WorldGen.GrowPalmTree: int num3 = genRand.Next(10, 21) + treeHeightAddon;
            // 匹配加法完成后存储高度处，自适应锁定为 25 格
            if (cursor.TryGotoNext(MoveType.After,
                instr => instr.MatchCallvirt(out var method) && method.Name == "Next",
                instr => instr.MatchLdarg(2),
                instr => instr.MatchAdd()))
            {
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); // i (树根X)
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Ldloc_0); // j (沙块Y)
                cursor.EmitDelegate<Func<int, int, int, int>>((currentHeight, x, groundY) =>
                {
                    if (!QoLValSet.treeFastGrow.val) return currentHeight;
                    return ComputeAdaptiveTreeHeight(x, groundY, 25);
                });
            }
        }

        private static void Hook_GrowTreeWithSettings_IL(ILContext il)
        {
            var cursor = new ILCursor(il);

            // 1. 拦截最终高度汇聚点：覆盖 errorWorld 分支，针对宝石树自适应锁定为 24 格
            // 原版对应: int num4 = num3 + settings.TreeTopPaddingNeeded; 即 ldloc.s V_5; ldarg.2; ldfld TreeTopPaddingNeeded; add; stloc.s V_6;
            if (cursor.TryGotoNext(MoveType.Before,
                instr => instr.MatchLdloc(5) || instr.OpCode == Mono.Cecil.Cil.OpCodes.Ldloc_S,
                instr => instr.MatchLdarg(2),
                instr => instr.MatchLdfld(out var field) && field.Name == "TreeTopPaddingNeeded",
                instr => instr.MatchAdd(),
                instr => instr.MatchStloc(6) || instr.OpCode == Mono.Cecil.Cil.OpCodes.Stloc_S))
            {
                cursor.Index++; // 移至 ldloc.s V_5 之后，此时栈顶是 num3 (基础树高)
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); // checkedX
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Ldloc_0); // num (groundY)
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_2); // settings (struct)
                cursor.EmitDelegate<Func<int, int, int, WorldGen.GrowTreeSettings, int>>((currentHeight, x, groundY, settings) =>
                {
                    if (!QoLValSet.treeFastGrow.val) return currentHeight;
                    // 宝石树 (583~589) 拉高至 24 格超高发光宝石水晶树
                    if (settings.TreeTileType >= 583 && settings.TreeTileType <= 589)
                    {
                        return ComputeAdaptiveTreeHeight(x, groundY, 24);
                    }
                    // 灰烬树/樱花/黄柳保持 12 格
                    return ComputeAdaptiveTreeHeight(x, groundY, 12);
                });
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Dup);
                cursor.Emit(Mono.Cecil.Cil.OpCodes.Stloc_S, il.Body.Variables[5]);
            }

            // 2. 100% 饱满宝石水晶树冠与灰烬树冠生成：彻底杜绝原版 1/13 (7.7%) 稀有秃顶断头木桩
            // 原版对应: if (genRand.Next(13) != 0) 即指令 1211~1216 处 frameY = 176 后的 Next(13)
            cursor.Index = 0;
            if (cursor.TryGotoNext(MoveType.After,
                instr => instr.MatchLdcI4(176),
                instr => instr.MatchStfld(out var field) && field.Name == "frameY",
                instr => instr.MatchCall(out var getRand) && getRand.Name == "get_genRand",
                instr => instr.MatchLdcI4(13),
                instr => instr.MatchCallvirt(out var nextMethod) && nextMethod.Name == "Next"))
            {
                cursor.EmitDelegate<Func<int, int>>(randVal => QoLValSet.treeFastGrow.val ? 1 : randVal);
            }
        }

        private static void Hook_GrowUndergroundTree_IL(ILContext il)
        {
            var cursor = new ILCursor(il);
            // 地下丛林树 100% 饱满树冠：彻底杜绝原版 1/8 秃顶断桩（指令 1429~1434）
            if (cursor.TryGotoNext(MoveType.After,
                instr => instr.MatchLdcI4(176),
                instr => instr.MatchStfld(out var field) && field.Name == "frameY",
                instr => instr.MatchCall(out var getRand) && getRand.Name == "get_genRand",
                instr => instr.MatchLdcI4(8),
                instr => instr.MatchCallvirt(out var nextMethod) && nextMethod.Name == "Next"))
            {
                cursor.EmitDelegate<Func<int, int>>(randVal => QoLValSet.treeFastGrow.val ? 1 : randVal);
            }
        }

        private static void Hook_GrowEpicTree_IL(ILContext il)
        {
            var cursor = new ILCursor(il);
            // 醉酒巨树 100% 饱满树冠：彻底杜绝原版 1/13 秃顶断桩（指令 1481~1486）
            if (cursor.TryGotoNext(MoveType.After,
                instr => instr.MatchLdcI4(176),
                instr => instr.MatchStfld(out var field) && field.Name == "frameY",
                instr => instr.MatchCall(out var getRand) && getRand.Name == "get_genRand",
                instr => instr.MatchLdcI4(13),
                instr => instr.MatchCallvirt(out var nextMethod) && nextMethod.Name == "Next"))
            {
                cursor.EmitDelegate<Func<int, int>>(randVal => QoLValSet.treeFastGrow.val ? 1 : randVal);
            }
        }

        private static bool Hook_GrowShroom(On_WorldGen.orig_GrowShroom orig, int i, int y)
        {
            if (!QoLValSet.treeFastGrow.val)
            {
                return orig(i, y);
            }

            // 边界基础安全校验
            if (i < 5 || i >= Main.maxTilesX - 5 || y < 35 || y >= Main.maxTilesY - 5)
            {
                return false;
            }

            // 1. 岩浆阻断检查
            if (Main.tile[i - 1, y - 1].anyLava() || Main.tile[i, y - 1].anyLava() || Main.tile[i + 1, y - 1].anyLava()) return false;

            // 2. 基座物块与背景墙检查（左右与中心必须为发光蘑菇草皮 70，上方无实体墙且无半砖/斜坡）
            Tile baseTile = Main.tile[i, y];
            if (baseTile == null || !baseTile.nactive() || baseTile.type != TileID.MushroomGrass || baseTile.halfBrick() || baseTile.slope() != 0)
            {
                return false;
            }
            if (Main.tile[i, y - 1].wall != 0)
            {
                return false;
            }
            Tile leftTile = Main.tile[i - 1, y];
            Tile rightTile = Main.tile[i + 1, y];
            if (leftTile == null || !leftTile.active() || leftTile.type != TileID.MushroomGrass ||
                rightTile == null || !rightTile.active() || rightTile.type != TileID.MushroomGrass)
            {
                return false;
            }

            // 4. 自适应测高：目标 24 格超高发光蘑菇树，向上探测实心方块避让天花板与建筑
            int targetHeight = 24;
            int adaptiveHeight = ComputeAdaptiveTreeHeight(i, y, targetHeight);
            if (adaptiveHeight < 5 || (y - adaptiveHeight - 4 < 5))
            {
                return false; // 空间严重不足，无法成树
            }

            // 5. 空间净空检查（EmptyTileCheck）：
            // 顶部伞盖需要左右各 2 格空间（i - 2 到 i + 2），高度为伞盖区域 (y - adaptiveHeight - 3 到 y - adaptiveHeight)
            // 树干通道需要左右各 1 格空间（i - 1 到 i + 1），高度为树干区域 (y - adaptiveHeight + 1 到 y - 1)
            if (!WorldGen.EmptyTileCheck(i - 2, i + 2, y - adaptiveHeight - 3, y - adaptiveHeight, TileID.MushroomPlants))
            {
                return false;
            }
            if (!WorldGen.EmptyTileCheck(i - 1, i + 1, y - adaptiveHeight + 1, y - 1, TileID.MushroomPlants))
            {
                return false;
            }

            // 6. 生成 24 格（或自适应高度）发光蘑菇树树干
            int num = adaptiveHeight;
            for (int j = y - num; j < y; j++)
            {
                Tile trunkTile = Main.tile[i, j];
                trunkTile.active(true);
                trunkTile.type = TileID.MushroomTrees;
                int style = Main.rand.Next(3);
                trunkTile.frameX = 0;
                trunkTile.frameY = (short)(style * 18);
            }

            // 树干顶部（frameX = 36 触发游戏绘制巨型发光蘑菇伞盖）
            int topStyle = Main.rand.Next(3);
            Tile topTile = Main.tile[i, y - num];
            topTile.frameX = 36;
            topTile.frameY = (short)(topStyle * 18);

            // 刷新周围图元帧与网络同步
            WorldGen.RangeFrame(i - 2, y - num - 1, i + 2, y + 1);
            if (Main.netMode == 2)
            {
                NetMessage.SendTileSquare(-1, i - 1, y - num, 3, num + 1);
            }
            return true;
        }

        private static void Hook_ShakeTree(On_WorldGen.orig_ShakeTree orig, int i, int j)
        {
            int beforeShakes = WorldGen.numTreeShakes;
            orig(i, j);

            if (!QoLValSet.treeShakeGuaranteeFruit.val) return;
            if (Main.netMode == 1) return; // 仅服务端或单人负责掉落生成

            // 只有当原版 ShakeTree 真正成功执行了有效摇树（计数自增，且未被跳过）时才保证掉落水果
            if (WorldGen.numTreeShakes <= beforeShakes) return;

            int fruitItem = GetTreeFruitItem(i, j);
            if (fruitItem > 0)
            {
                Vector2 dropPos = new Vector2(i * 16 + 8, j * 16 + 8);
                Item.NewItem(WorldGen.GetItemSource_FromTreeShake(i, j), dropPos, fruitItem, 1);
            }
        }

        private static int GetTreeFruitItem(int x, int y)
        {
            // 向下探测树根物块
            int groundY = y;
            while (groundY < Main.maxTilesY - 10 && Main.tile[x, groundY] != null && Main.tile[x, groundY].active() && TileID.Sets.IsShakeable[Main.tile[x, groundY].type])
            {
                groundY++;
            }
            Tile baseTile = Main.tile[x, groundY];
            if (baseTile == null || !baseTile.active()) return ItemID.Apple;

            int soilType = baseTile.type;
            if (soilType == TileID.SnowBlock || soilType == TileID.IceBlock)
            {
                return Main.rand.Next(2) == 0 ? ItemID.Cherry : ItemID.Plum;
            }
            if (soilType == TileID.Sand || soilType == TileID.Ebonsand || soilType == TileID.Crimsand || soilType == TileID.Pearlsand)
            {
                return Main.rand.Next(2) == 0 ? ItemID.Banana : ItemID.Coconut;
            }
            if (soilType == TileID.JungleGrass)
            {
                return Main.rand.Next(2) == 0 ? ItemID.Mango : ItemID.Pineapple;
            }
            if (soilType == TileID.CorruptGrass)
            {
                return Main.rand.Next(2) == 0 ? ItemID.Elderberry : ItemID.BlackCurrant;
            }
            if (soilType == TileID.CrimsonGrass)
            {
                return Main.rand.Next(2) == 0 ? ItemID.BloodOrange : ItemID.Rambutan;
            }
            if (soilType == TileID.HallowedGrass)
            {
                return Main.rand.Next(2) == 0 ? ItemID.Dragonfruit : ItemID.Starfruit;
            }
            if (soilType == TileID.AshGrass || soilType == TileID.Ash)
            {
                return Main.rand.Next(2) == 0 ? ItemID.SpicyPepper : ItemID.Pomegranate;
            }

            // 普通纯净森林树木
            int r = Main.rand.Next(5);
            switch (r)
            {
                case 0: return ItemID.Apple;
                case 1: return ItemID.Peach;
                case 2: return ItemID.Apricot;
                case 3: return ItemID.Grapefruit;
                default: return ItemID.Lemon;
            }
        }

        #endregion

        #region 移除墓地环境视觉与音乐

        private static void Hook_CalculateZones(On_SceneMetrics.orig_CalculateZones orig, SceneMetrics self)
        {
            orig(self);

            if (QoLValSet.removeGraveyardVisuals.val)
            {
                self.GraveyardTileCount = 0;
                self.ZoneGraveyard = false;
            }
        }

        #endregion

        #region 地表蘑菇与邪恶植物权重置换门控

        private static bool Hook_PlaceTile(On_WorldGen.orig_PlaceTile orig, int i, int j, int Type, bool mute, bool forced, int plr, int style)
        {
            bool result = orig(i, j, Type, mute, forced, plr, style);
            if (!result) return false;

            if (i < 0 || i >= Main.maxTilesX || j < 0 || j >= Main.maxTilesY) return result;
            Tile tile = Main.tile[i, j];
            if (tile == null || !tile.active()) return result;

            // 1. 地表普通植物 (TileID.Plants = 3) 置换为地表红蘑菇 (frameX = 144)
            if (Type == TileID.Plants && QoLValSet.mushroomWeightBoost.val)
            {
                int mult = QoLValSet.mushroomWeightMultiplier.val;
                if (mult > 1 && tile.frameX != 144)
                {
                    // 原版基础概率为 1/50 (2%)。50x 对应 100% 转化。
                    // 目标几率 targetChance = Math.Min(1.0f, 0.02f * mult)
                    // 条件几率：在未命中原版 2% 的情况下，转化几率为 (targetChance - 0.02) / 0.98
                    float targetChance = Math.Min(1.0f, 0.02f * mult);
                    float extraChance = (targetChance - 0.02f) / 0.98f;
                    if (Main.rand.NextFloat() < extraChance)
                    {
                        tile.frameX = 144;
                        if (Main.netMode == 2) NetMessage.SendTileSquare(-1, i, j, 1);
                        else if (Main.netMode == 1) NetMessage.SendTileSquare(Main.myPlayer, i, j, 1);
                    }
                }
            }
            // 2. 腐化植物 (TileID.CorruptPlants = 24) 置换为魔菇 (frameX = 144)
            else if (Type == TileID.CorruptPlants && QoLValSet.evilMushroomWeightBoost.val)
            {
                int mult = QoLValSet.evilMushroomWeightMultiplier.val;
                if (mult > 1 && tile.frameX != 144)
                {
                    // 原版基础概率为 1/40 (2.5%)。25x 对应 62.5% 转化。
                    float targetChance = Math.Min(1.0f, 0.025f * mult);
                    float extraChance = (targetChance - 0.025f) / 0.975f;
                    if (Main.rand.NextFloat() < extraChance)
                    {
                        tile.frameX = 144;
                        if (Main.netMode == 2) NetMessage.SendTileSquare(-1, i, j, 1);
                        else if (Main.netMode == 1) NetMessage.SendTileSquare(Main.myPlayer, i, j, 1);
                    }
                }
            }
            // 3. 猩红植物 (TileID.CrimsonPlants = 201) 置换为毒蘑菇 (frameX = 270)
            else if (Type == TileID.CrimsonPlants && QoLValSet.evilMushroomWeightBoost.val)
            {
                int mult = QoLValSet.evilMushroomWeightMultiplier.val;
                if (mult > 1 && tile.frameX != 270)
                {
                    // 原版基础概率为 1/40 (2.5%)
                    float targetChance = Math.Min(1.0f, 0.025f * mult);
                    float extraChance = (targetChance - 0.025f) / 0.975f;
                    if (Main.rand.NextFloat() < extraChance)
                    {
                        tile.frameX = 270;
                        if (Main.netMode == 2) NetMessage.SendTileSquare(-1, i, j, 1);
                        else if (Main.netMode == 1) NetMessage.SendTileSquare(Main.myPlayer, i, j, 1);
                    }
                }
            }

            return result;
        }

        #endregion
    }

    /// <summary>
    /// 兼容别名类
    /// </summary>
    public class Patch_Ecology : EcologyHooks
    {
    }
}
