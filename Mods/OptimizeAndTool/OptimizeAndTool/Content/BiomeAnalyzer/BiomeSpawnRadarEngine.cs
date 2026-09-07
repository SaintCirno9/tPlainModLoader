using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace OptimizeAndTool.Content.BiomeAnalyzer
{
    /// <summary>
    /// 实时生态刷怪雷达与生物池推导引擎
    /// Author: SaintCirno9
    /// </summary>
    public static class BiomeSpawnRadarEngine
    {
        private static readonly Dictionary<int, (int hp, int def, int dmg, float kb, bool wall, bool fly)> _npcStatsCache 
            = new Dictionary<int, (int, int, int, float, bool, bool)>();

        private static readonly Dictionary<int, List<string>> _mobKeyDrops = new Dictionary<int, List<string>>
        {
            // 经典稀有与代表怪核心掉落
            [NPCID.ChaosElemental] = new List<string> { "混沌传送杖 (0.2%)", "明亮石", "凝胶" },
            [NPCID.IceTortoise] = new List<string> { "冰龟壳 (1%)", "冻结海龟壳" },
            [NPCID.LostGirl] = new List<string> { "金属探测器 (50%/100%)" },
            [NPCID.Nymph] = new List<string> { "金属探测器 (50%/100%)" },
            [NPCID.Tim] = new List<string> { "巫师帽 (100%)" },
            [NPCID.RuneWizard] = new List<string> { "符文长袍 (100%)", "符文宽檐帽 (100%)" },
            [NPCID.Mimic] = new List<string> { "哲学家之石 (16.7%)", "泰坦手套 (16.7%)", "双生魔眼晶状体", "十字项链" },
            [NPCID.IceMimic] = new List<string> { "冰霜之杖", "寒霜九头蛇法杖", "冰雪悠悠球" },
            [NPCID.WyvernHead] = new List<string> { "飞翔之魂 (100% x5-10)" },
            [NPCID.VoodooDemon] = new List<string> { "向导巫毒娃娃 (100%)", "恶魔之镰 (2.86%)" },
            [NPCID.Demon] = new List<string> { "恶魔之镰 (2.86%)" },
            [NPCID.DarkCaster] = new List<string> { "水球 (100%)", "金币" },
            [NPCID.SkeletonSniper] = new List<string> { "狙击步枪 (8.3%)", "步枪瞄准镜 (8.3%)" },
            [NPCID.TacticalSkeleton] = new List<string> { "战术霰弹枪 (8.3%)", "特警头盔 (8.3%)" },
            [NPCID.SkeletonCommando] = new List<string> { "火箭筒 (5%)", "火箭一型" },
            [NPCID.Necromancer] = new List<string> { "暗影束法杖 (2.5%)" },
            [NPCID.RaggedCaster] = new List<string> { "幽灵法杖 (2.5%)" },
            [NPCID.DiabolistRed] = new List<string> { "狱火叉 (2.5%)" },
            [NPCID.BoneLee] = new List<string> { "黑腰带 (8.3%)", "分角钉 (8.3%)" },
            [NPCID.GiantTortoise] = new List<string> { "海龟壳 (5.88%)" },
            [NPCID.Mothron] = new List<string> { "断裂英雄剑 (25%)", "蛾怪之翼" },
            [NPCID.Reaper] = new List<string> { "死神镰刀 (2.5%)" },
            [NPCID.Butcher] = new List<string> { "屠夫圆锯 (2.5%)" },
            [NPCID.SandElemental] = new List<string> { "禁戒碎片 (100%)" },
            [NPCID.SandShark] = new List<string> { "鱼鳍", "鲨鱼鱼鳍" },
            [NPCID.BloodEelHead] = new List<string> { "滴血泪滴", "血鳗鱼叉" },
            [NPCID.BloodNautilus] = new List<string> { "血色多头怪法杖", "滴血泪滴" },
            [NPCID.IchorSticker] = new List<string> { "灵液 (100% x2-5)" },
            [NPCID.Corruptor] = new List<string> { "腐化种子", "暗影之魂" },
            [NPCID.ArmoredSkeleton] = new List<string> { "盔甲背带 (1%)", "光束剑 (0.67%)" },
            [NPCID.SkeletonArcher] = new List<string> { "骨头弓 (0.5%)", "魔法箭袋 (1.25%)" },
            [NPCID.EnchantedSword] = new List<string> { "真空剑 (2%)", "飞刀 (1%)" },
            [NPCID.Medusa] = new List<string> { "美杜莎头部 (1%)" },
            [NPCID.TruffleWorm] = new List<string> { "召唤猪鲨公爵专用诱饵" },
            [NPCID.EmpressButterfly] = new List<string> { "召唤光之女皇专用触媒" }
        };

        // 刷怪环带物块扫描缓存
        private static TileDistributionData _cachedTileDist = null;
        private static Vector2 _lastScanPlayerPos = Vector2.Zero;
        private static int _lastScanTick = 0;

        /// <summary>
        /// 物块类型归类映射
        /// </summary>
        public static TileCategory ClassifyTile(int tileType)
        {
            if (tileType == 60) return TileCategory.JungleGrass;
            if (tileType == 70) return TileCategory.MushroomGrass;
            if (tileType == 117 || tileType == 109 || tileType == 116 || tileType == 164) return TileCategory.Hallow;
            if (tileType == 25 || tileType == 23 || tileType == 112 || tileType == 163 || tileType == 22 || tileType == 474) return TileCategory.Corruption;
            if (tileType == 200 || tileType == 199 || tileType == 203 || tileType == 234 || tileType == 204 || tileType == 195) return TileCategory.Crimson;
            if (tileType == 147 || tileType == 161) return TileCategory.SnowIce;
            if (tileType == 53 || tileType == 396 || tileType == 397) return TileCategory.Desert;
            if (tileType == 41 || tileType == 43 || tileType == 44) return TileCategory.Dungeon;
            if (tileType == 226) return TileCategory.Temple;
            if (tileType == 368) return TileCategory.Granite;
            if (tileType == 367) return TileCategory.Marble;
            if (tileType == 57) return TileCategory.Underworld;

            return TileCategory.Normal;
        }

        /// <summary>
        /// 获取物块分类的显示名与代表颜色
        /// </summary>
        public static (string Name, Color Color) GetCategoryMeta(TileCategory cat)
        {
            switch (cat)
            {
                case TileCategory.JungleGrass: return ("丛林草", Color.LimeGreen);
                case TileCategory.MushroomGrass: return ("蘑菇草", Color.DeepSkyBlue);
                case TileCategory.Hallow: return ("神圣方块", Color.LightPink);
                case TileCategory.Corruption: return ("腐化方块", Color.MediumPurple);
                case TileCategory.Crimson: return ("猩红方块", Color.IndianRed);
                case TileCategory.SnowIce: return ("雪/冰块", Color.LightCyan);
                case TileCategory.Desert: return ("沙块", Color.LightGoldenrodYellow);
                case TileCategory.Dungeon: return ("地牢砖", Color.CornflowerBlue);
                case TileCategory.Temple: return ("神庙砖", Color.SandyBrown);
                case TileCategory.Granite: return ("花岗岩", Color.SlateBlue);
                case TileCategory.Marble: return ("大理石", Color.AntiqueWhite);
                case TileCategory.Underworld: return ("灰烬块", Color.OrangeRed);
                case TileCategory.Water: return ("水体", Color.DodgerBlue);
                case TileCategory.Air: return ("高空悬空", Color.LightSkyBlue);
                default: return ("普通方块", Color.LightGray);
            }
        }

        /// <summary>
        /// 扫描玩家周围原版有效刷怪环带（宽 168、高 94，扣除屏幕内安全区 84x47）中的地面方块构成
        /// </summary>
        public static TileDistributionData ScanSpawnAreaTiles(Player player)
        {
            if (player == null) return new TileDistributionData();

            int nowTick = Environment.TickCount;
            if (_cachedTileDist != null && Math.Abs(nowTick - _lastScanTick) < 500 && Vector2.DistanceSquared(player.Center, _lastScanPlayerPos) < 4096)
            {
                return _cachedTileDist;
            }

            var dist = new TileDistributionData();
            int pX = (int)(player.Center.X / 16f);
            int pY = (int)(player.Center.Y / 16f);

            int minX = Math.Max(10, pX - 84);
            int maxX = Math.Min(Main.maxTilesX - 10, pX + 84);
            int minY = Math.Max(10, pY - 47);
            int maxY = Math.Min(Main.maxTilesY - 10, pY + 47);

            int safeLeft = pX - 42;
            int safeRight = pX + 42;
            int safeTop = pY - 23;
            int safeBottom = pY + 23;

            int validPoints = 0;
            var counts = new Dictionary<TileCategory, int>();
            foreach (TileCategory cat in Enum.GetValues(typeof(TileCategory)))
            {
                counts[cat] = 0;
            }

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    if (x >= safeLeft && x <= safeRight && y >= safeTop && y <= safeBottom)
                    {
                        continue;
                    }

                    Tile tile = Main.tile[x, y];
                    if (tile == null) continue;

                    bool isSolidOrPlatform = (tile.active() && (Main.tileSolid[tile.type] || TileID.Sets.Platforms[tile.type]));
                    if (!isSolidOrPlatform) continue;

                    if (y < 2) continue;
                    Tile above1 = Main.tile[x, y - 1];
                    Tile above2 = Main.tile[x, y - 2];
                    if (above1 == null || above2 == null) continue;

                    if (above1.active() && Main.tileSolid[above1.type] && !TileID.Sets.Platforms[above1.type]) continue;
                    if (above2.active() && Main.tileSolid[above2.type] && !TileID.Sets.Platforms[above2.type]) continue;

                    if (Main.wallHouse[above1.wall] || Main.wallHouse[above2.wall]) continue;
                    if (above1.lava() || above2.lava()) continue;

                    validPoints++;

                    TileCategory cat;
                    if (above1.liquid > 0 && above1.liquidType() == 0)
                    {
                        cat = TileCategory.Water;
                    }
                    else
                    {
                        cat = ClassifyTile(tile.type);
                    }

                    counts[cat]++;
                }
            }

            dist.TotalValidPoints = validPoints;
            dist.CategoryCounts = counts;

            var ratios = new Dictionary<TileCategory, float>();
            float totalFloat = Math.Max(1f, (float)validPoints);
            foreach (var kvp in counts)
            {
                ratios[kvp.Key] = kvp.Value / totalFloat;
            }
            dist.CategoryRatios = ratios;

            var sorted = new List<KeyValuePair<TileCategory, int>>(counts);
            sorted.Sort((a, b) => b.Value.CompareTo(a.Value));

            var top = new List<(string, float, Color)>();
            foreach (var item in sorted)
            {
                if (item.Value <= 0) continue;
                float pct = (item.Value / totalFloat) * 100f;
                if (pct < 1f && top.Count >= 2) continue;
                var (name, col) = GetCategoryMeta(item.Key);
                top.Add((name, pct, col));
                if (top.Count >= 3) break;
            }
            dist.TopCategories = top;

            _cachedTileDist = dist;
            _lastScanPlayerPos = player.Center;
            _lastScanTick = nowTick;
            return dist;
        }

        /// <summary>
        /// 获取目标 NPC 基础三维与机制属性（带缓存）
        /// </summary>
        public static (int hp, int def, int dmg, float kb, bool wall, bool fly) GetNpcStats(int npcType)
        {
            if (_npcStatsCache.TryGetValue(npcType, out var stats))
            {
                return stats;
            }

            try
            {
                NPC dummy = new NPC();
                dummy.SetDefaults(npcType);
                var tuple = (dummy.lifeMax, dummy.defense, dummy.damage, dummy.knockBackResist, dummy.noTileCollide, dummy.noGravity);
                _npcStatsCache[npcType] = tuple;
                return tuple;
            }
            catch
            {
                var fallback = (100, 10, 20, 0.5f, false, false);
                _npcStatsCache[npcType] = fallback;
                return fallback;
            }
        }

        /// <summary>
        /// 获取特定 NPC 的代表性掉落物
        /// </summary>
        public static List<string> GetKeyDrops(int npcType)
        {
            if (_mobKeyDrops.TryGetValue(npcType, out var list))
            {
                return list;
            }
            return new List<string>();
        }

        /// <summary>
        /// 评估玩家当前脚下的实时刷怪率、上限与加成装置状态
        /// </summary>
        public static SpawnRateRadarData GetSpawnRateRadar(Player player, SceneMetrics metrics)
        {
            var data = new SpawnRateRadarData();
            if (player == null) return data;

            try
            {
                // 还原泰拉瑞亚官方刷怪率精确计算公式
                int spawnRate = 600;
                int maxSpawns = 5;

                if (Main.hardMode)
                {
                    spawnRate = (int)(spawnRate * 0.9);
                    maxSpawns += 1;
                }

                // 深度层调整
                if (player.position.Y > Main.UnderworldLayer * 16f)
                {
                    maxSpawns = (int)(maxSpawns * 2f);
                }
                else if (player.position.Y > Main.rockLayer * 16f)
                {
                    spawnRate = (int)(spawnRate * 0.4);
                    maxSpawns = (int)(maxSpawns * 1.9f);
                }
                else if (player.position.Y > Main.worldSurface * 16f)
                {
                    spawnRate = (int)(spawnRate * (Main.hardMode ? 0.45 : 0.5));
                    maxSpawns = (int)(maxSpawns * (Main.hardMode ? 1.8f : 1.7f));
                }

                // 邪恶生态（腐化/猩红）加成：大幅加速刷怪与提升上限
                bool isEvil = player.ZoneCorrupt || player.ZoneCrimson;
                if (isEvil)
                {
                    spawnRate = (int)(spawnRate * 0.65);
                    maxSpawns = (int)(maxSpawns * 1.3f);
                }

                // 药水与蜡烛加成
                if (player.enemySpawns)
                {
                    spawnRate = (int)(spawnRate * 0.5);
                    maxSpawns = (int)(maxSpawns * 2f);
                }

                bool hasWaterCandle = player.ZoneWaterCandle || (metrics != null && metrics.WaterCandleCount > 0);
                bool hasPeaceCandle = player.ZonePeaceCandle || (metrics != null && metrics.PeaceCandleCount > 0);

                if (hasWaterCandle)
                {
                    if (!hasPeaceCandle)
                    {
                        spawnRate = (int)(spawnRate * 0.75);
                        maxSpawns = (int)(maxSpawns * 1.5f);
                    }
                }
                else if (hasPeaceCandle)
                {
                    spawnRate = (int)(spawnRate * 1.3);
                    maxSpawns = (int)(maxSpawns * 0.7f);
                }

                if (player.calmed)
                {
                    spawnRate = (int)(spawnRate * 1.35f);
                    maxSpawns = (int)(maxSpawns * 0.7f);
                }

                if (player.sunflower)
                {
                    spawnRate = (int)(spawnRate * 1.2f);
                    maxSpawns = (int)(maxSpawns * 0.8f);
                }

                // 城镇 NPC 压制（官方规则：在腐化/猩红生态中城镇保护完全失效）
                if (player.townNPCs > 0 && !player.ZoneShadowCandle && !isEvil)
                {
                    if (player.townNPCs == 1)
                    {
                        spawnRate = (int)(spawnRate * 1.5f);
                        maxSpawns = (int)(maxSpawns * 0.7f);
                    }
                    else if (player.townNPCs == 2)
                    {
                        spawnRate = (int)(spawnRate * 2.0f);
                        maxSpawns = (int)(maxSpawns * 0.5f);
                    }
                    else
                    {
                        spawnRate = (int)(spawnRate * 3.0f);
                        maxSpawns = (int)(maxSpawns * 0.3f);
                    }
                }

                // 天象事件激化
                if (Main.bloodMoon)
                {
                    spawnRate = (int)(spawnRate * 0.3);
                    maxSpawns = (int)(maxSpawns * 2.2f);
                }
                if (Main.eclipse)
                {
                    spawnRate = (int)(spawnRate * 0.25);
                    maxSpawns = (int)(maxSpawns * 2.0f);
                }

                // 边界约束
                spawnRate = Math.Max(10, spawnRate);
                maxSpawns = Math.Max(1, Math.Min(35, maxSpawns));

                data.SpawnRate = spawnRate;
                data.MaxSpawns = maxSpawns;
                data.IntervalSeconds = data.SpawnRate / 60f;
                data.ExpectedPerMinute = (data.IntervalSeconds > 0.01f) ? (60f / data.IntervalSeconds) : 0f;

                // 相对默认基准地表 600 的加成倍率
                float baseRate = 600f;
                data.Multiplier = baseRate / data.SpawnRate;
                data.CurrentNearby = (int)player.nearbyActiveNPCs;

                // 统计生效 Buff 与环境装置
                var buffs = new List<string>();
                if (isEvil)
                {
                    buffs.Add(player.ZoneCorrupt ? "腐化之地 (+54%刷怪率/+30%上限)" : "猩红之地 (+54%刷怪率/+30%上限)");
                    if (player.townNPCs > 0) buffs.Add("城镇安全区失效 (邪恶侵蚀)");
                }
                else if (player.townNPCs > 0 && !player.ZoneShadowCandle)
                {
                    buffs.Add($"城镇安全区 ({player.townNPCs}位NPC压制)");
                }

                if (hasWaterCandle) buffs.Add("水蜡烛 (+33%刷怪率/+50%上限)");
                if (hasPeaceCandle) buffs.Add("和平蜡烛 (-23%刷怪率/-30%上限)");
                if (player.ZoneShadowCandle) buffs.Add("暗影蜡烛 (无视城镇压制)");
                if (player.enemySpawns) buffs.Add("战斗药水 (+100%刷怪率/+100%上限)");
                if (player.calmed) buffs.Add("镇静药水 (-26%刷怪率/-30%上限)");
                if (player.sunflower) buffs.Add("向日葵 (-17%刷怪率/-20%上限)");

                if (Main.bloodMoon) buffs.Add("血月狂暴 (+大量刷怪率与上限)");
                if (Main.eclipse) buffs.Add("日食天象 (强敌入侵)");
                if (Main.raining) buffs.Add("雨天湿润 (+水生/雨天特有生物)");

                data.ActiveBuffs = buffs;
                data.TileDistribution = ScanSpawnAreaTiles(player);
            }
            catch
            {
                data.SpawnRate = 600;
                data.MaxSpawns = 5;
                data.IntervalSeconds = 10f;
                data.ExpectedPerMinute = 6f;
                data.Multiplier = 1f;
                data.CurrentNearby = 0;
            }

            return data;
        }

        /// <summary>
        /// 动态评估当前环境玩家脚下会刷新的物块感知生物池
        /// </summary>
        public static List<BiomeSpawnMobInfo> GetSpawnMobPool(Player player, SceneMetrics metrics)
        {
            var rawList = new List<BiomeSpawnMobInfo>();
            if (player == null) return rawList;

            var tileDist = ScanSpawnAreaTiles(player);

            bool isDay = Main.dayTime;
            bool isHardMode = Main.hardMode;
            bool isRaining = Main.raining;
            bool isBloodMoon = Main.bloodMoon;
            bool isEclipse = Main.eclipse;

            bool isSky = player.ZoneSkyHeight;
            bool isSurface = player.ZoneOverworldHeight;
            bool isDirt = player.ZoneDirtLayerHeight;
            bool isCavern = player.ZoneRockLayerHeight;
            bool isUnderworld = player.ZoneUnderworldHeight;
            bool isUndergroundAll = isDirt || isCavern;

            bool inJungle = player.ZoneJungle;
            bool inSnow = player.ZoneSnow;
            bool inDesert = player.ZoneDesert;
            bool inCorrupt = player.ZoneCorrupt;
            bool inCrimson = player.ZoneCrimson;
            bool inHallow = player.ZoneHallow;
            bool inGlowshroom = player.ZoneGlowshroom;
            bool inMeteor = player.ZoneMeteor;
            bool inDungeon = player.ZoneDungeon;
            bool inTemple = player.ZoneLihzhardTemple;
            bool inBeach = player.ZoneBeach;
            bool inGraveyard = player.ZoneGraveyard;
            bool inShimmer = (metrics != null && metrics.ShimmerTileCount > 0);

            bool hasJungleGrass = tileDist.CategoryCounts.TryGetValue(TileCategory.JungleGrass, out int jgc) && jgc > 0;
            bool hasMushroomGrass = tileDist.CategoryCounts.TryGetValue(TileCategory.MushroomGrass, out int mgc) && mgc > 0;
            bool hasHallowTile = tileDist.CategoryCounts.TryGetValue(TileCategory.Hallow, out int htc) && htc > 0;
            bool hasNormalTile = tileDist.CategoryCounts.TryGetValue(TileCategory.Normal, out int ntc) && ntc > 0;

            // ================= 1. 事件天象覆盖 =================
            if (isEclipse && isSurface && isHardMode)
            {
                AddMob(rawList, tileDist, NPCID.Frankenstein, 100f, "普通", Color.LightGreen, "日食强敌", false, false, TileCategory.Normal, "地表常规方块");
                AddMob(rawList, tileDist, NPCID.SwampThing, 100f, "普通", Color.LightGreen, "日食强敌", false, false, TileCategory.Normal, "地表常规方块");
                AddMob(rawList, tileDist, NPCID.Vampire, 80f, "常见", Color.LightSkyBlue, "可化为蝙蝠飞行", false, false, TileCategory.Air, "悬空飞行");
                AddMob(rawList, tileDist, NPCID.Eyezor, 70f, "常见", Color.LightSkyBlue, "激光眼强敌", false, false, TileCategory.Normal, "地表常规方块");
                AddMob(rawList, tileDist, NPCID.Reaper, 50f, "罕见", Color.Violet, "穿墙飞行死神", false, false, TileCategory.Air, "无视物块/穿墙");
                if (NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3)
                {
                    AddMob(rawList, tileDist, NPCID.Mothron, 25f, "稀有", Color.Gold, "蛾怪 (断裂英雄剑)", false, true, TileCategory.Air, "高空飞入");
                    AddMob(rawList, tileDist, NPCID.Butcher, 50f, "罕见", Color.Violet, "电锯杀手", false, false, TileCategory.Normal, "地表常规方块");
                    AddMob(rawList, tileDist, NPCID.Nailhead, 40f, "罕见", Color.Violet, "钉子头强敌", false, false, TileCategory.Normal, "地表常规方块");
                }
            }

            if (isBloodMoon && isSurface)
            {
                AddMob(rawList, tileDist, NPCID.BloodZombie, 100f, "高频", Color.IndianRed, "血月感染体", false, false, TileCategory.Normal, "地表常规方块");
                AddMob(rawList, tileDist, NPCID.Drippler, 100f, "高频", Color.IndianRed, "漂浮滴落者", false, false, TileCategory.Air, "空中飘浮");
                AddMob(rawList, tileDist, NPCID.CorruptBunny, 80f, "常见", Color.LightSkyBlue, "被血月腐化的兔兔", false, false, TileCategory.Normal, "地表草地");
                AddMob(rawList, tileDist, NPCID.CorruptGoldfish, 80f, "常见", Color.LightSkyBlue, "狂暴金鱼", false, false, TileCategory.Normal, "地表陆行");
                if (isHardMode)
                {
                    AddMob(rawList, tileDist, NPCID.Clown, 30f, "罕见", Color.Violet, "欢乐小丑 (炸弹)", false, false, TileCategory.Normal, "地表常规方块");
                    AddMob(rawList, tileDist, NPCID.ChatteringTeethBomb, 40f, "罕见", Color.Violet, "发条假牙炸弹", false, false, TileCategory.Normal, "地表常规方块");
                }
            }

            // ================= 2. 陨石区 =================
            if (inMeteor)
            {
                AddMob(rawList, tileDist, NPCID.MeteorHead, 250f, "高频", Color.Orange, "陨石怪 (压倒性生成)", false, false, TileCategory.Air, "悬空飞行");
            }

            // ================= 3. 地牢 =================
            if (inDungeon)
            {
                AddMob(rawList, tileDist, NPCID.AngryBones, 120f, "高频", Color.LightGreen, "愤怒骷髅大军", false, false, TileCategory.Dungeon, "需: 地牢砖");
                AddMob(rawList, tileDist, NPCID.CursedSkull, 80f, "常见", Color.LightSkyBlue, "穿墙诅咒头颅", false, false, TileCategory.Air, "悬空穿墙");
                AddMob(rawList, tileDist, NPCID.DarkCaster, 70f, "常见", Color.LightSkyBlue, "水球暗黑法师", false, false, TileCategory.Dungeon, "需: 地牢砖");
                AddMob(rawList, tileDist, NPCID.DungeonSlime, 40f, "罕见", Color.Violet, "携带金钥匙", false, false, TileCategory.Dungeon, "需: 地牢砖");

                if (isHardMode && NPC.downedPlantBoss)
                {
                    AddMob(rawList, tileDist, NPCID.BlueArmoredBonesSword, 80f, "常见", Color.LightSkyBlue, "瓦片墙蓝装甲骷髅", false, false, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.HellArmoredBonesSword, 80f, "常见", Color.LightSkyBlue, "砖墙地狱骷髅", false, false, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.RustyArmoredBonesSword, 80f, "常见", Color.LightSkyBlue, "石板墙铁锈骷髅", false, false, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.Necromancer, 40f, "罕见", Color.Violet, "死灵法师", false, false, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.RaggedCaster, 40f, "罕见", Color.Violet, "褴褛法师", false, false, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.DiabolistRed, 40f, "罕见", Color.Violet, "魔教徒 (爆炎)", false, false, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.BoneLee, 25f, "稀有", Color.Gold, "李小龙骷髅", false, true, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.SkeletonSniper, 25f, "稀有", Color.Gold, "骷髅狙击手", false, true, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.TacticalSkeleton, 25f, "稀有", Color.Gold, "战术骷髅", false, true, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.SkeletonCommando, 25f, "稀有", Color.Gold, "火箭筒骷髅", false, true, TileCategory.Dungeon, "需: 地牢砖");
                    AddMob(rawList, tileDist, NPCID.Paladin, 15f, "极稀有", Color.OrangeRed, "圣骑士精英 (圣锤)", false, true, TileCategory.Dungeon, "需: 地牢砖");
                }
            }

            // ================= 4. 神庙 =================
            if (inTemple)
            {
                AddMob(rawList, tileDist, NPCID.Lihzahrd, 140f, "高频", Color.LightGreen, "丛林蜥蜴战士", false, false, TileCategory.Temple, "需: 神庙砖");
                AddMob(rawList, tileDist, NPCID.FlyingSnake, 100f, "高频", Color.LightGreen, "狂暴飞蛇", false, false, TileCategory.Air, "悬空飞蛇");
            }

            // ================= 5. 地狱 (Underworld) =================
            if (isUnderworld)
            {
                AddMob(rawList, tileDist, NPCID.LavaSlime, 110f, "高频", Color.Orange, "死后产生熔岩", false, false, TileCategory.Underworld, "需: 灰烬块/下界地面");
                AddMob(rawList, tileDist, NPCID.Hellbat, 100f, "高频", Color.Orange, "高速地狱蝙蝠", false, false, TileCategory.Air, "悬空飞行");
                AddMob(rawList, tileDist, NPCID.Demon, 80f, "常见", Color.LightSkyBlue, "恶魔 (魔法镰刀)", false, false, TileCategory.Air, "悬空飞行");
                AddMob(rawList, tileDist, NPCID.VoodooDemon, 30f, "罕见", Color.Violet, "向导巫毒娃娃", false, false, TileCategory.Air, "悬空飞行");
                AddMob(rawList, tileDist, NPCID.BoneSerpentHead, 50f, "普通", Color.LightGreen, "地狱骨蛇", false, false, TileCategory.Underworld, "地底潜伏");
                AddMob(rawList, tileDist, NPCID.FireImp, 70f, "常见", Color.LightSkyBlue, "火焰小鬼", false, false, TileCategory.Underworld, "需: 灰烬块/下界地面");
                if (isHardMode)
                {
                    AddMob(rawList, tileDist, NPCID.RedDevil, 35f, "罕见", Color.Violet, "红魔鬼 (高危穿透矛)", false, false, TileCategory.Air, "悬空飞行");
                    AddMob(rawList, tileDist, NPCID.Lavabat, 60f, "普通", Color.LightGreen, "熔岩巨蝠", false, false, TileCategory.Air, "悬空飞行");
                }
            }

            // ================= 6. 太空 / 天空 =================
            if (isSky)
            {
                AddMob(rawList, tileDist, NPCID.Harpy, 160f, "高频", Color.LightSkyBlue, "鹰身女妖 (羽毛射击)", false, false, TileCategory.Air, "高空悬空");
                if (isHardMode)
                {
                    AddMob(rawList, tileDist, NPCID.WyvernHead, 35f, "罕见", Color.Gold, "飞龙 (飞翔之魂)", false, true, TileCategory.Air, "高空悬空");
                }
            }

            // ================= 7. 海洋 =================
            if (inBeach && isSurface)
            {
                AddMob(rawList, tileDist, NPCID.Shark, 90f, "常见", Color.LightSkyBlue, "深海鲨鱼", false, false, TileCategory.Water, "需: 水体");
                AddMob(rawList, tileDist, NPCID.PinkJellyfish, 90f, "常见", Color.LightSkyBlue, "粉水母 (带电攻击)", false, false, TileCategory.Water, "需: 水体");
                AddMob(rawList, tileDist, NPCID.Crab, 80f, "普通", Color.LightGreen, "沙滩螃蟹", false, false, TileCategory.Desert, "需: 沙滩/沙块");
                AddMob(rawList, tileDist, NPCID.SeaTurtle, 40f, "小动物", Color.LightCyan, "海龟 (温顺)", true, false, TileCategory.Water, "需: 水体");
                AddMob(rawList, tileDist, NPCID.Seahorse, 40f, "小动物", Color.LightCyan, "海马 (温顺)", true, false, TileCategory.Water, "需: 水体");
            }

            // ================= 8. 丛林物块生态（源码核心：只要有丛林草即激活） =================
            if (inJungle || hasJungleGrass)
            {
                if (isSurface)
                {
                    AddMob(rawList, tileDist, NPCID.JungleSlime, 100f, "高频", Color.LightGreen, "丛林史莱姆", false, false, TileCategory.JungleGrass, "需: 丛林草");
                    AddMob(rawList, tileDist, NPCID.Snatcher, 80f, "常见", Color.LightSkyBlue, "地表抓人草", false, false, TileCategory.JungleGrass, "需: 丛林草");
                    AddMob(rawList, tileDist, NPCID.JungleBat, 70f, "常见", Color.LightSkyBlue, "丛林蝙蝠", false, false, TileCategory.Air, "悬空飞行");
                    AddMob(rawList, tileDist, NPCID.Frog, 40f, "小动物", Color.LightCyan, "青蛙 (小动物)", true, false, TileCategory.JungleGrass, "需: 丛林草");
                    if (!isDay) AddMob(rawList, tileDist, NPCID.DoctorBones, 5f, "极稀有", Color.Gold, "骷髅博士 (考古帽)", false, true, TileCategory.JungleGrass, "需: 丛林草");
                }
                else if (isUndergroundAll)
                {
                    AddMob(rawList, tileDist, NPCID.Hornet, 100f, "高频", Color.LightGreen, "剧毒大黄蜂", false, false, TileCategory.JungleGrass, "需: 丛林草");
                    AddMob(rawList, tileDist, NPCID.ManEater, 90f, "常见", Color.LightSkyBlue, "食人花 (穿墙咬合)", false, false, TileCategory.JungleGrass, "需: 丛林草");
                    AddMob(rawList, tileDist, NPCID.SpikedJungleSlime, 80f, "常见", Color.LightSkyBlue, "尖刺丛林史莱姆", false, false, TileCategory.JungleGrass, "需: 丛林草");
                    AddMob(rawList, tileDist, NPCID.LacBeetle, 30f, "罕见", Color.Violet, "紫胶甲虫", false, false, TileCategory.JungleGrass, "需: 丛林草");
                    if (isHardMode)
                    {
                        AddMob(rawList, tileDist, NPCID.GiantTortoise, 55f, "罕见", Color.Violet, "巨型陆龟 (海龟壳)", false, false, TileCategory.JungleGrass, "需: 丛林草");
                        AddMob(rawList, tileDist, NPCID.MossHornet, 60f, "常见", Color.LightSkyBlue, "苔藓大黄蜂", false, false, TileCategory.JungleGrass, "需: 丛林草");
                        AddMob(rawList, tileDist, NPCID.Derpling, 60f, "常见", Color.LightSkyBlue, "飞蛾跳蚤怪", false, false, TileCategory.JungleGrass, "需: 丛林草");
                        AddMob(rawList, tileDist, NPCID.GiantFlyingFox, 50f, "普通", Color.LightGreen, "巨型飞狐", false, false, TileCategory.JungleGrass, "需: 丛林草");
                    }
                }
            }

            // ================= 9. 苔原（雪原） =================
            if (inSnow)
            {
                if (isSurface)
                {
                    AddMob(rawList, tileDist, NPCID.IceSlime, 100f, "高频", Color.LightSkyBlue, "冰雪史莱姆", false, false, TileCategory.SnowIce, "需: 雪/冰块");
                    AddMob(rawList, tileDist, NPCID.Penguin, 50f, "小动物", Color.LightCyan, "企鹅 (温顺小动物)", true, false, TileCategory.SnowIce, "需: 雪块");
                    if (!isDay)
                    {
                        AddMob(rawList, tileDist, NPCID.ZombieEskimo, 90f, "高频", Color.LightGreen, "爱斯基摩僵尸", false, false, TileCategory.SnowIce, "需: 雪/冰块");
                        AddMob(rawList, tileDist, NPCID.IceElemental, 50f, "普通", Color.LightSkyBlue, "寒霜眼球", false, false, TileCategory.Air, "悬空飞行");
                    }
                    if (isRaining)
                    {
                        AddMob(rawList, tileDist, NPCID.IceGolem, 20f, "极稀有", Color.Gold, "冰雪巨人精英 (寒霜核)", false, true, TileCategory.SnowIce, "需: 暴风雪/雪原地面");
                    }
                    if (isHardMode && !isDay)
                    {
                        AddMob(rawList, tileDist, NPCID.Wolf, 60f, "常见", Color.LightSkyBlue, "高速凶狼", false, false, TileCategory.SnowIce, "需: 雪/冰块");
                    }
                }
                else if (isUndergroundAll)
                {
                    AddMob(rawList, tileDist, NPCID.IceBat, 90f, "常见", Color.LightSkyBlue, "冰雪蝙蝠", false, false, TileCategory.Air, "悬空飞行");
                    AddMob(rawList, tileDist, NPCID.SnowFlinx, 80f, "常见", Color.LightSkyBlue, "雪怪 (长绒毛皮)", false, false, TileCategory.SnowIce, "需: 雪/冰块");
                    AddMob(rawList, tileDist, NPCID.SpikedIceSlime, 70f, "普通", Color.LightGreen, "发射冰针尖刺", false, false, TileCategory.SnowIce, "需: 雪/冰块");
                    AddMob(rawList, tileDist, NPCID.UndeadViking, 60f, "普通", Color.LightGreen, "不死维京海盗", false, false, TileCategory.SnowIce, "需: 雪/冰块");
                    if (isHardMode)
                    {
                        AddMob(rawList, tileDist, NPCID.IceTortoise, 35f, "罕见", Color.Violet, "冰雪陆龟 (冰龟壳)", false, false, TileCategory.SnowIce, "需: 冰/雪块");
                        AddMob(rawList, tileDist, NPCID.IcyMerman, 50f, "普通", Color.LightSkyBlue, "冰雪精", false, false, TileCategory.SnowIce, "需: 冰/雪块");
                        AddMob(rawList, tileDist, NPCID.ArmoredViking, 60f, "常见", Color.LightSkyBlue, "装甲维京人", false, false, TileCategory.SnowIce, "需: 冰/雪块");
                        AddMob(rawList, tileDist, NPCID.IceMimic, 15f, "稀有", Color.Gold, "冰雪宝箱怪 (拟态)", false, true, TileCategory.SnowIce, "需: 冰/雪块");
                    }
                }
            }

            // ================= 10. 沙漠 =================
            if (inDesert)
            {
                if (isSurface)
                {
                    AddMob(rawList, tileDist, NPCID.Antlion, 90f, "常见", Color.LightGoldenrodYellow, "沙丘喷砂蚁狮", false, false, TileCategory.Desert, "需: 沙块");
                    AddMob(rawList, tileDist, NPCID.Vulture, 80f, "常见", Color.LightGoldenrodYellow, "秃鹰", false, false, TileCategory.Desert, "栖息沙地");
                    AddMob(rawList, tileDist, NPCID.TombCrawlerHead, 60f, "普通", Color.LightGreen, "地下潜伏沙虫", false, false, TileCategory.Desert, "需: 沙块");
                    if (player.ZoneSandstorm)
                    {
                        AddMob(rawList, tileDist, NPCID.Tumbleweed, 90f, "高频", Color.Orange, "愤怒风滚草", false, false, TileCategory.Desert, "需: 沙暴沙地");
                        AddMob(rawList, tileDist, NPCID.SandShark, 50f, "罕见", Color.Violet, "沙鲨 (潜地冲刺)", false, false, TileCategory.Desert, "需: 沙暴沙地");
                        if (isHardMode) AddMob(rawList, tileDist, NPCID.SandElemental, 20f, "稀有", Color.Gold, "沙尘精精英 (禁戒碎片)", false, true, TileCategory.Air, "沙暴旋风");
                    }
                }
                else if (isUndergroundAll)
                {
                    AddMob(rawList, tileDist, NPCID.WalkingAntlion, 90f, "高频", Color.LightGoldenrodYellow, "蚁狮马", false, false, TileCategory.Desert, "需: 地下沙/砂岩");
                    AddMob(rawList, tileDist, NPCID.FlyingAntlion, 90f, "高频", Color.LightGoldenrodYellow, "蚁狮蜂", false, false, TileCategory.Desert, "需: 地下沙/砂岩");
                    AddMob(rawList, tileDist, NPCID.DuneSplicerHead, 50f, "普通", Color.LightGreen, "沙丘切断者 (巨虫)", false, false, TileCategory.Desert, "需: 地下沙/砂岩");
                    if (isHardMode)
                    {
                        AddMob(rawList, tileDist, NPCID.Mummy, 70f, "常见", Color.LightSkyBlue, "普通木乃伊", false, false, TileCategory.Desert, "需: 普通沙");
                        if (inCorrupt) AddMob(rawList, tileDist, NPCID.DarkMummy, 60f, "常见", Color.LightSkyBlue, "暗影木乃伊", false, false, TileCategory.Corruption, "需: 黑檀沙");
                        if (inCrimson) AddMob(rawList, tileDist, NPCID.BloodMummy, 60f, "常见", Color.LightSkyBlue, "血木乃伊", false, false, TileCategory.Crimson, "需: 猩红沙");
                        if (inHallow) AddMob(rawList, tileDist, NPCID.LightMummy, 60f, "常见", Color.LightSkyBlue, "光明木乃伊", false, false, TileCategory.Hallow, "需: 珍珠沙");
                    }
                }
            }

            // ================= 11. 腐化之地 =================
            if (inCorrupt)
            {
                if (isSurface)
                {
                    AddMob(rawList, tileDist, NPCID.EaterofSouls, 140f, "高频", Color.MediumPurple, "噬魂怪 (俯冲攻击)", false, false, TileCategory.Air, "悬空俯冲");
                    AddMob(rawList, tileDist, NPCID.DevourerHead, 80f, "常见", Color.MediumPurple, "吞噬怪 (多节蠕虫)", false, false, TileCategory.Corruption, "需: 腐化物块");
                    AddMob(rawList, tileDist, NPCID.CorruptBunny, 70f, "常见", Color.MediumPurple, "腐化兔兔", false, false, TileCategory.Corruption, "需: 腐化草地");
                    if (isHardMode)
                    {
                        AddMob(rawList, tileDist, NPCID.Corruptor, 70f, "常见", Color.MediumPurple, "腐化者 (吐酸攻击)", false, false, TileCategory.Air, "悬空飞行");
                        AddMob(rawList, tileDist, NPCID.CorruptSlime, 60f, "常见", Color.MediumPurple, "腐化史莱姆", false, false, TileCategory.Corruption, "需: 腐化物块");
                    }
                }
                else if (isUndergroundAll)
                {
                    AddMob(rawList, tileDist, NPCID.EaterofSouls, 100f, "高频", Color.MediumPurple, "地下噬魂怪", false, false, TileCategory.Air, "悬空俯冲");
                    AddMob(rawList, tileDist, NPCID.DevourerHead, 70f, "常见", Color.MediumPurple, "吞噬怪", false, false, TileCategory.Corruption, "需: 腐化物块");
                    if (isHardMode)
                    {
                        AddMob(rawList, tileDist, NPCID.Clinger, 80f, "高频", Color.MediumPurple, "爬藤怪 (诅咒焰)", false, false, TileCategory.Corruption, "需: 腐化物块");
                        AddMob(rawList, tileDist, NPCID.Corruptor, 60f, "常见", Color.MediumPurple, "地下腐化者", false, false, TileCategory.Air, "悬空飞行");
                        AddMob(rawList, tileDist, NPCID.SeekerHead, 50f, "普通", Color.MediumPurple, "世界溃烂探求者", false, false, TileCategory.Corruption, "需: 腐化物块");
                        AddMob(rawList, tileDist, NPCID.PigronCorruption, 25f, "稀有", Color.Gold, "猪龙 (腐化)", false, true, TileCategory.Corruption, "需: 腐化冰块");
                    }
                }
            }

            // ================= 12. 猩红之地 =================
            if (inCrimson)
            {
                if (isSurface)
                {
                    AddMob(rawList, tileDist, NPCID.Crimera, 140f, "高频", Color.IndianRed, "喀迈拉 (冲撞)", false, false, TileCategory.Air, "悬空俯冲");
                    AddMob(rawList, tileDist, NPCID.FaceMonster, 110f, "高频", Color.IndianRed, "血肉爬虫", false, false, TileCategory.Crimson, "需: 猩红物块");
                    AddMob(rawList, tileDist, NPCID.BloodCrawler, 90f, "常见", Color.IndianRed, "血爬虫 (爬墙)", false, false, TileCategory.Crimson, "需: 猩红物块");
                    if (isHardMode)
                    {
                        AddMob(rawList, tileDist, NPCID.Herpling, 70f, "常见", Color.IndianRed, "跳跳兽 (高频跳跃)", false, false, TileCategory.Crimson, "需: 猩红物块");
                        AddMob(rawList, tileDist, NPCID.Crimslime, 60f, "常见", Color.IndianRed, "猩红史莱姆", false, false, TileCategory.Crimson, "需: 猩红物块");
                    }
                }
                else if (isUndergroundAll)
                {
                    AddMob(rawList, tileDist, NPCID.BloodCrawlerWall, 90f, "常见", Color.IndianRed, "地下血爬虫", false, false, TileCategory.Crimson, "需: 猩红物块/墙壁");
                    if (isHardMode)
                    {
                        AddMob(rawList, tileDist, NPCID.IchorSticker, 90f, "高频", Color.Goldenrod, "灵液黏怪 (破防)", false, false, TileCategory.Crimson, "需: 猩红物块");
                        AddMob(rawList, tileDist, NPCID.FloatyGross, 70f, "常见", Color.IndianRed, "恶心浮游怪 (穿墙)", false, false, TileCategory.Air, "悬空穿墙");
                        AddMob(rawList, tileDist, NPCID.Herpling, 60f, "常见", Color.IndianRed, "跳跳兽", false, false, TileCategory.Crimson, "需: 猩红物块");
                        AddMob(rawList, tileDist, NPCID.PigronCrimson, 25f, "稀有", Color.Gold, "猪龙 (猩红)", false, true, TileCategory.Crimson, "需: 猩红冰块");
                    }
                }
            }

            // ================= 13. 神圣之地（肉后专属，强绑定神圣方块） =================
            if (inHallow && isHardMode)
            {
                if (isSurface)
                {
                    AddMob(rawList, tileDist, NPCID.Pixie, 130f, "高频", Color.LightPink, "妖精 (快速扑击)", false, false, TileCategory.Air, "悬空扑击");
                    AddMob(rawList, tileDist, NPCID.Unicorn, 90f, "高频", Color.LightYellow, "独角兽 (角突冲撞)", false, false, TileCategory.Hallow, "需: 神圣草地");
                    if (!isDay) AddMob(rawList, tileDist, NPCID.Gastropod, 90f, "常见", Color.LightPink, "腹足怪 (精准激光)", false, false, TileCategory.Air, "悬空飘浮");
                    if (Main.time > 16200 && Main.time < 32400)
                    {
                        AddMob(rawList, tileDist, NPCID.EmpressButterfly, 15f, "稀有小动物", Color.Gold, "七彩草蛉 (夜间触媒)", true, true, TileCategory.Air, "悬空飘飞");
                    }
                }
                else if (isUndergroundAll)
                {
                    // 混沌精与附魔剑：原版源码强硬绑定必须落脚在珍珠石/神圣草上！
                    AddMob(rawList, tileDist, NPCID.ChaosElemental, 65f, "常见", Color.LightPink, "混沌精 (瞬移/传送权杖)", false, false, 
                        TileCategory.Hallow, "需: 珍珠石/神圣草/珍珠沙", "⚠️ 处于地下神圣环境，但刷怪平台缺少【珍珠石/神圣草】，混沌精无法生成！");
                    AddMob(rawList, tileDist, NPCID.EnchantedSword, 30f, "罕见", Color.Gold, "附魔剑 (悬浮剑刃)", false, true, 
                        TileCategory.Hallow, "需: 珍珠石/神圣草", "⚠️ 处于地下神圣环境，但刷怪平台缺少【珍珠石/神圣草】，附魔剑无法生成！");
                    AddMob(rawList, tileDist, NPCID.IlluminantBat, 80f, "常见", Color.LightPink, "发光蝙蝠", false, false, TileCategory.Air, "悬空飞行");
                    AddMob(rawList, tileDist, NPCID.IlluminantSlime, 80f, "常见", Color.LightPink, "发光史莱姆", false, false, TileCategory.Hallow, "需: 珍珠石/神圣草");
                    AddMob(rawList, tileDist, NPCID.PigronHallow, 25f, "稀有", Color.Gold, "猪龙 (神圣)", false, true, TileCategory.Hallow, "需: 神圣冰块");
                }
            }

            // ================= 14. 发光蘑菇地（只要有蘑菇草即激活） =================
            if (inGlowshroom || hasMushroomGrass)
            {
                AddMob(rawList, tileDist, NPCID.AnomuraFungus, 90f, "常见", Color.DeepSkyBlue, "真菌球虫", false, false, TileCategory.MushroomGrass, "需: 发光蘑菇草");
                AddMob(rawList, tileDist, NPCID.MushiLadybug, 80f, "常见", Color.DeepSkyBlue, "巨型真菌球虫", false, false, TileCategory.MushroomGrass, "需: 发光蘑菇草");
                AddMob(rawList, tileDist, NPCID.ZombieMushroom, 80f, "常见", Color.DeepSkyBlue, "孢子僵尸", false, false, TileCategory.MushroomGrass, "需: 发光蘑菇草");
                AddMob(rawList, tileDist, NPCID.SporeSkeleton, 70f, "常见", Color.DeepSkyBlue, "孢子骷髅", false, false, TileCategory.MushroomGrass, "需: 发光蘑菇草");
                if (isHardMode && isUndergroundAll)
                {
                    AddMob(rawList, tileDist, NPCID.TruffleWorm, 12f, "极稀有", Color.Gold, "松露虫 (猪鲨诱饵)", true, true, TileCategory.MushroomGrass, "需: 发光蘑菇草");
                    AddMob(rawList, tileDist, NPCID.FungiBulb, 50f, "普通", Color.DeepSkyBlue, "真菌球根", false, false, TileCategory.MushroomGrass, "需: 发光蘑菇草");
                }
            }

            // ================= 15. 墓地 =================
            if (inGraveyard)
            {
                AddMob(rawList, tileDist, NPCID.Ghost, 80f, "常见", Color.LightSlateGray, "墓地鬼魂 (穿墙)", false, false, TileCategory.Air, "悬空穿墙");
                AddMob(rawList, tileDist, NPCID.MaggotZombie, 80f, "常见", Color.LightSlateGray, "蛆虫僵尸", false, false, TileCategory.Normal, "需: 普通方块");
            }

            // ================= 16. 微光之湖 =================
            if (inShimmer)
            {
                AddMob(rawList, tileDist, NPCID.Shimmerfly, 60f, "小动物", Color.Plum, "微光仙灵 (小动物)", true, false, TileCategory.Air, "微光浮空");
                AddMob(rawList, tileDist, NPCID.ShimmerSlime, 70f, "常见", Color.Plum, "微光史莱姆", false, false, TileCategory.Normal, "需: 微光附近方块");
            }

            // ================= 17. 地下与洞穴层基础兜底（物块互斥与宁芙） =================
            if (isUndergroundAll && !inDungeon && !inTemple)
            {
                bool inEvilUnderground = inCorrupt || inCrimson;
                float baseWeight = inEvilUnderground ? 20f : 80f;

                AddMob(rawList, tileDist, NPCID.BlueSlime, baseWeight * 0.8f, inEvilUnderground ? "稀疏残留" : "普通", Color.LightSkyBlue, "地下史莱姆", false, false, TileCategory.Normal, "需: 普通方块");
                AddMob(rawList, tileDist, NPCID.CaveBat, baseWeight, inEvilUnderground ? "稀疏残留" : "常见", Color.LightSkyBlue, "洞穴蝙蝠", false, false, TileCategory.Air, "悬空飞行");
                AddMob(rawList, tileDist, NPCID.Skeleton, baseWeight, inEvilUnderground ? "稀疏残留" : "常见", Color.LightSkyBlue, "普通骷髅", false, false, TileCategory.Normal, "需: 普通方块");
                AddMob(rawList, tileDist, NPCID.GiantWormHead, baseWeight * 0.6f, inEvilUnderground ? "稀疏残留" : "普通", Color.LightGreen, "巨型蠕虫", false, false, TileCategory.Normal, "穿地游荡");
                AddMob(rawList, tileDist, NPCID.BlackSlime, baseWeight * 0.5f, inEvilUnderground ? "稀疏残留" : "普通", Color.LightSkyBlue, "黑史莱姆", false, false, TileCategory.Normal, "需: 普通方块");

                if (!inEvilUnderground && !inSnow && !inJungle && !inHallow)
                {
                    AddMob(rawList, tileDist, NPCID.Salamander, 40f, "普通", Color.LightSkyBlue, "蝾螈 (纯净洞穴)", false, false, TileCategory.Normal, "需: 普通未感染方块");
                    AddMob(rawList, tileDist, NPCID.GiantShelly, 40f, "普通", Color.LightSkyBlue, "巨型贝壳 (纯净洞穴)", false, false, TileCategory.Normal, "需: 普通未感染方块");
                    AddMob(rawList, tileDist, NPCID.Crawdad, 40f, "普通", Color.LightSkyBlue, "弹涂虾 (纯净洞穴)", false, false, TileCategory.Normal, "需: 普通未感染方块");
                }

                // 迷失女孩（宁芙）与法师蒂姆：原版硬核机制必须落在普通未感染方块上
                string evilDiag = inEvilUnderground 
                    ? "⚠️ 周围刷怪平台全为黑檀石/猩红石！迷失女孩(宁芙)在底层被邪恶怪完全拦截截流！需铺设普通方块(石块/泥土/平台)。" 
                    : "⚠️ 平台缺少普通未感染方块，无法生成！";
                AddMob(rawList, tileDist, NPCID.LostGirl, 10f, "稀有", Color.Gold, "迷失女孩 (宁芙/金属探测器)", false, true, 
                    TileCategory.Normal, "需: 普通未感染方块(石/泥/平台)", evilDiag);
                AddMob(rawList, tileDist, NPCID.Tim, 5f, "极稀有", Color.Gold, "法师蒂姆 (巫师帽)", false, true, 
                    TileCategory.Normal, "需: 普通未感染方块", evilDiag);

                if (isHardMode)
                {
                    AddMob(rawList, tileDist, NPCID.ArmoredSkeleton, baseWeight, inEvilUnderground ? "稀疏残留" : "常见", Color.LightSkyBlue, "装甲骷髅 (光束剑)", false, false, TileCategory.Normal, "需: 普通方块");
                    AddMob(rawList, tileDist, NPCID.SkeletonArcher, baseWeight * 0.7f, inEvilUnderground ? "稀疏残留" : "普通", Color.LightGreen, "骷髅弓箭手", false, false, TileCategory.Normal, "需: 普通方块");
                    AddMob(rawList, tileDist, NPCID.RockGolem, baseWeight * 0.6f, inEvilUnderground ? "稀疏残留" : "普通", Color.LightGreen, "岩石巨人", false, false, TileCategory.Normal, "需: 普通方块");
                    AddMob(rawList, tileDist, NPCID.Mimic, 20f, "稀有", Color.Gold, "洞穴宝箱怪 (伪装木箱)", false, true, TileCategory.Normal, "需: 普通方块", evilDiag);
                    AddMob(rawList, tileDist, NPCID.RuneWizard, 4f, "极稀有", Color.Gold, "符文巫师", false, true, TileCategory.Normal, "需: 普通方块", evilDiag);
                }
            }

            // ================= 18. 地表常规森林与小动物 =================
            if (isSurface && !inCorrupt && !inCrimson && !inDungeon && !inMeteor)
            {
                if (isDay)
                {
                    AddMob(rawList, tileDist, NPCID.BlueSlime, 110f, "高频", Color.LightGreen, "蓝/绿史莱姆", false, false, TileCategory.Normal, "需: 地表普通方块");
                    AddMob(rawList, tileDist, NPCID.Bunny, 50f, "小动物", Color.LightCyan, "兔兔 (小动物)", true, false, TileCategory.Normal, "需: 地表普通草地");
                    AddMob(rawList, tileDist, NPCID.Squirrel, 50f, "小动物", Color.LightCyan, "松鼠 (小动物)", true, false, TileCategory.Normal, "需: 地表普通草地");
                    AddMob(rawList, tileDist, NPCID.Bird, 40f, "小动物", Color.LightCyan, "鸟类 (小动物)", true, false, TileCategory.Air, "悬空飞翔");
                    AddMob(rawList, tileDist, NPCID.GoldGoldfish, 2f, "极稀有小动物", Color.Gold, "金金鱼 (稀有变种)", true, true, TileCategory.Normal, "地表水边");
                }
                else
                {
                    AddMob(rawList, tileDist, NPCID.Zombie, 120f, "高频", Color.LightGreen, "普通僵尸", false, false, TileCategory.Normal, "需: 地表普通方块");
                    AddMob(rawList, tileDist, NPCID.DemonEye, 100f, "高频", Color.LightGreen, "恶魔之眼", false, false, TileCategory.Air, "夜间悬空");
                    if (isHardMode)
                    {
                        AddMob(rawList, tileDist, NPCID.PossessedArmor, 70f, "常见", Color.LightSkyBlue, "附魔盔甲", false, false, TileCategory.Normal, "需: 地表普通方块");
                        AddMob(rawList, tileDist, NPCID.Wraith, 60f, "常见", Color.LightSkyBlue, "幽灵 (穿墙飘浮)", false, false, TileCategory.Air, "悬空穿墙");
                        AddMob(rawList, tileDist, NPCID.WanderingEye, 60f, "常见", Color.LightSkyBlue, "游荡眼球怪", false, false, TileCategory.Air, "夜间悬空");
                    }
                }

                if (isRaining)
                {
                    AddMob(rawList, tileDist, NPCID.UmbrellaSlime, 90f, "常见", Color.LightSkyBlue, "雨伞史莱姆", false, false, TileCategory.Normal, "地表雨天");
                    AddMob(rawList, tileDist, NPCID.FlyingFish, 80f, "常见", Color.LightSkyBlue, "飞鱼 (雨天跃行)", false, false, TileCategory.Air, "雨天悬空");
                    if (isHardMode) AddMob(rawList, tileDist, NPCID.AngryNimbus, 30f, "罕见", Color.Violet, "愤怒雨云 (雷电)", false, false, TileCategory.Air, "高空暴雨");
                }
            }

            if (rawList.Count == 0)
            {
                AddMob(rawList, tileDist, NPCID.BlueSlime, 100f, "普通", Color.LightGreen, "常规生物", false, false, TileCategory.Normal, "普通地面");
                AddMob(rawList, tileDist, NPCID.Zombie, 80f, "普通", Color.LightGreen, "常态敌人", false, false, TileCategory.Normal, "普通地面");
            }

            // 去重并按物块有效性合并
            var dict = new Dictionary<int, BiomeSpawnMobInfo>();
            for (int i = 0; i < rawList.Count; i++)
            {
                var mob = rawList[i];
                if (dict.TryGetValue(mob.NpcType, out var existing))
                {
                    if (mob.HasValidTile && !existing.HasValidTile)
                    {
                        dict[mob.NpcType] = mob;
                    }
                    else
                    {
                        existing.SpawnWeight = Math.Max(existing.SpawnWeight, mob.SpawnWeight);
                    }
                }
                else
                {
                    dict[mob.NpcType] = mob;
                }
            }

            var result = new List<BiomeSpawnMobInfo>(dict.Values);

            // 仅对有效生物计算总权重
            float totalValidWeight = 0f;
            for (int i = 0; i < result.Count; i++)
            {
                if (result[i].HasValidTile)
                {
                    totalValidWeight += result[i].SpawnWeight;
                }
            }

            for (int i = 0; i < result.Count; i++)
            {
                if (result[i].HasValidTile && totalValidWeight > 0f)
                {
                    result[i].EstimatedChancePercent = (result[i].SpawnWeight / totalValidWeight) * 100f;
                }
                else
                {
                    result[i].EstimatedChancePercent = 0f;
                }
            }

            // 排序：先排有方块可刷新的（按概率降序），最后排缺少方块无法刷新的（供诊断查阅）
            result.Sort((a, b) =>
            {
                if (a.HasValidTile != b.HasValidTile)
                {
                    return b.HasValidTile.CompareTo(a.HasValidTile);
                }
                return b.SpawnWeight.CompareTo(a.SpawnWeight);
            });

            return result;
        }

        private static void AddMob(
            List<BiomeSpawnMobInfo> list,
            TileDistributionData tileDist,
            int npcType,
            float weight,
            string rarityTag,
            Color rarityColor,
            string cond = "",
            bool isCritter = false,
            bool isRare = false,
            TileCategory reqCategory = TileCategory.Normal,
            string reqDesc = "",
            string missingDiag = "")
        {
            if (npcType <= 0) return;

            string name;
            try
            {
                name = Lang.GetNPCNameValue(npcType);
                if (string.IsNullOrEmpty(name)) name = $"NPC #{npcType}";
            }
            catch
            {
                name = $"NPC #{npcType}";
            }

            bool hasValid = true;
            float ratio = 1f;

            if (reqCategory != TileCategory.Air && tileDist != null && tileDist.TotalValidPoints > 0)
            {
                if (tileDist.CategoryCounts.TryGetValue(reqCategory, out int count) && count > 0)
                {
                    hasValid = true;
                    ratio = tileDist.CategoryRatios.TryGetValue(reqCategory, out float r) ? r : 1f;
                }
                else
                {
                    hasValid = false;
                    ratio = 0f;
                }
            }

            // 依据物块占比加权计算权重
            float adjustedWeight = hasValid ? (weight * (0.3f + 0.7f * ratio)) : 0.001f;

            string diag = missingDiag;
            if (!hasValid && string.IsNullOrEmpty(diag))
            {
                var (catName, _) = GetCategoryMeta(reqCategory);
                diag = $"⚠️ 周围刷怪平台缺少所需方块【{catName}】，当前无法生成！";
            }

            var mob = new BiomeSpawnMobInfo
            {
                NpcType = npcType,
                DisplayName = name,
                SpawnWeight = adjustedWeight,
                RarityTag = rarityTag,
                RarityColor = rarityColor,
                ConditionDesc = cond,
                IsCritter = isCritter,
                IsRare = isRare,
                KeyDrops = GetKeyDrops(npcType),
                RequiredTileCategory = reqCategory,
                RequiredTileDesc = string.IsNullOrEmpty(reqDesc) ? GetCategoryMeta(reqCategory).Name : reqDesc,
                HasValidTile = hasValid,
                TileRatio = ratio,
                MissingTileDiagnostic = diag
            };

            list.Add(mob);
        }
    }
}
