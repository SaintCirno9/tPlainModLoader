using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace OptimizeAndTool.Content.BiomeAnalyzer
{
    /// <summary>
    /// 原版所有环境判据与规则集中注册表
    /// Author: SaintCirno9
    /// </summary>
    public static class BiomeRegistry
    {
        private static readonly List<BiomeDefinition> _biomes = new List<BiomeDefinition>();

        public static IReadOnlyList<BiomeDefinition> Biomes => _biomes;

        static BiomeRegistry()
        {
            RegisterAll();
        }

        private static void RegisterAll()
        {
            _biomes.Clear();

            // ==================== 1. 地表地貌 (Surface) ====================

            // 森林 (纯净地表)
            _biomes.Add(new BiomeDefinition
            {
                Id = "Forest",
                DisplayName = "森林 (纯净)",
                Category = BiomeCategory.Surface,
                IconItemType = ItemID.PureWaterFountain,
                ThemeColor = new Color(76, 175, 80),
                TileThresholdGetter = _ => 0,
                CurrentTileCountGetter = _ => 0,
                IsActiveGetter = (player, metrics) =>
                    player.ZoneOverworldHeight &&
                    !player.ZoneDesert && !player.ZoneJungle && !player.ZoneSnow &&
                    !player.ZoneCorrupt && !player.ZoneCrimson && !player.ZoneHallow &&
                    !player.ZoneMeteor && !player.ZoneDungeon && !player.ZoneGlowshroom &&
                    !player.ZoneBeach,
                HeightRequirementText = "地表层 (Overworld)",
                HeightCheck = p => p.ZoneOverworldHeight,
                SpecialConditionsGetter = (p, m) => new List<(string, bool)>
                {
                    ("处于地表海拔范围", p.ZoneOverworldHeight),
                    ("无其它优势环境压制", !p.ZoneDesert && !p.ZoneJungle && !p.ZoneSnow && !p.ZoneCorrupt && !p.ZoneCrimson && !p.ZoneHallow)
                },
                ConflictNotes = new List<string>
                {
                    "森林是纯净地表默认环境；当附近丛林、雪原、沙漠或感染方块达标时，森林会被覆盖覆盖为其它环境。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.DirtBlock, "泥土块 / 草地", "纯净的草地与树木生长基础"),
                    new BiomeTileInfo(ItemID.Sunflower, "向日葵", "提供快乐增益并压制邪恶环境蔓延")
                }
            });

            // 沙漠
            _biomes.Add(new BiomeDefinition
            {
                Id = "Desert",
                DisplayName = "沙漠",
                Category = BiomeCategory.Surface,
                IconItemType = ItemID.DesertWaterFountain,
                ThemeColor = new Color(230, 190, 100),
                TileThresholdGetter = _ => SceneMetrics.DesertTileThreshold,
                CurrentTileCountGetter = m => m.DesertSandTileCount,
                IsActiveGetter = (player, _) => player.ZoneDesert,
                HeightRequirementText = "地表层 (若在地下则为地下沙漠)",
                HeightCheck = p => p.ZoneOverworldHeight,
                SpecialConditionsGetter = (p, m) => new List<(string, bool)>
                {
                    ($"沙类方块达到阈值 ({m.DesertSandTileCount}/{SceneMetrics.DesertTileThreshold})", m.DesertSandTileCount >= SceneMetrics.DesertTileThreshold),
                    ("非海洋水体区域 (海洋边缘沙不计入沙漠)", !p.ZoneBeach)
                },
                ConflictNotes = new List<string>
                {
                    "靠近世界两端边缘（约 250 格内）且处于地表时，沙块会被优先判定为海洋海滩。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.SandBlock, "沙块", "基础沙漠物块"),
                    new BiomeTileInfo(ItemID.HardenedSand, "硬化沙块", "地下与地表常见沙质物块"),
                    new BiomeTileInfo(ItemID.Sandstone, "砂岩块", "坚固沙质物块")
                }
            });

            // 苔原 / 雪原
            _biomes.Add(new BiomeDefinition
            {
                Id = "Snow",
                DisplayName = "苔原 (雪原)",
                Category = BiomeCategory.Surface,
                IconItemType = ItemID.IcyWaterFountain,
                ThemeColor = new Color(135, 206, 250),
                TileThresholdGetter = _ => SceneMetrics.SnowTileThreshold,
                CurrentTileCountGetter = m => m.SnowTileCount,
                IsActiveGetter = (player, _) => player.ZoneSnow,
                HeightRequirementText = "任意高度均可激活 (地表/地下/洞穴均有专属生成)",
                HeightCheck = _ => true,
                SpecialConditionsGetter = (_, m) => new List<(string, bool)>
                {
                    ($"雪原方块达到阈值 ({m.SnowTileCount}/{SceneMetrics.SnowTileThreshold})", m.SnowTileCount >= SceneMetrics.SnowTileThreshold)
                },
                ConflictNotes = new List<string>
                {
                    "空岛/天界高度时阈值下调为 300 块，正常世界高度需要 1500 块。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.SnowBlock, "雪块", "基础雪原方块"),
                    new BiomeTileInfo(ItemID.IceBlock, "冰雪块", "常规冰块，易滑"),
                    new BiomeTileInfo(ItemID.PinkIceBlock, "粉冰雪块", "神圣冰块，同时提供神圣与雪原计数")
                }
            });

            // 丛林
            _biomes.Add(new BiomeDefinition
            {
                Id = "Jungle",
                DisplayName = "丛林",
                Category = BiomeCategory.Surface,
                IconItemType = ItemID.JungleWaterFountain,
                ThemeColor = new Color(50, 205, 50),
                TileThresholdGetter = _ => SceneMetrics.JungleTileThreshold,
                CurrentTileCountGetter = m => m.JungleTileCount,
                IsActiveGetter = (player, _) => player.ZoneJungle,
                HeightRequirementText = "任意高度均可生效 (地表丛林与地下丛林生态共享方块池)",
                HeightCheck = _ => true,
                SpecialConditionsGetter = (_, m) => new List<(string, bool)>
                {
                    ($"丛林方块达到阈值 ({m.JungleTileCount}/{SceneMetrics.JungleTileThreshold})", m.JungleTileCount >= SceneMetrics.JungleTileThreshold)
                },
                ConflictNotes = new List<string>
                {
                    "只需 140 块丛林方块即可激活。当大量淤泥感染转变为黑檀石/猩红石时丛林会被破坏。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.MudBlock, "淤泥块", "长出丛林草后生效"),
                    new BiomeTileInfo(ItemID.JungleGrassSeeds, "丛林草种子", "种在淤泥块上蔓延"),
                    new BiomeTileInfo(ItemID.Hive, "蜂巢方块", "天然提供丛林方块计数")
                }
            });

            // 发光蘑菇地
            _biomes.Add(new BiomeDefinition
            {
                Id = "GlowingMushroom",
                DisplayName = "发光蘑菇地",
                Category = BiomeCategory.Surface,
                IconItemType = ItemID.GlowingMushroom,
                ThemeColor = new Color(30, 144, 255),
                TileThresholdGetter = _ => SceneMetrics.MushroomTileThreshold,
                CurrentTileCountGetter = m => m.MushroomTileCount,
                IsActiveGetter = (player, _) => player.ZoneGlowshroom,
                HeightRequirementText = "地表或地下均可 (地表发光蘑菇地可供松露人入住)",
                HeightCheck = _ => true,
                SpecialConditionsGetter = (_, m) => new List<(string, bool)>
                {
                    ($"发光蘑菇方块达到阈值 ({m.MushroomTileCount}/{SceneMetrics.MushroomTileThreshold})", m.MushroomTileCount >= SceneMetrics.MushroomTileThreshold)
                },
                ConflictNotes = new List<string>
                {
                    "需要 100 块带发光蘑菇草的淤泥块或大型发光蘑菇方块。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.MushroomGrassSeeds, "蘑菇草种子", "种在淤泥块上长出深蓝夜光草"),
                    new BiomeTileInfo(ItemID.MudBlock, "淤泥块", "发光蘑菇菌丝宿主方块")
                }
            });

            // 海洋
            _biomes.Add(new BiomeDefinition
            {
                Id = "Ocean",
                DisplayName = "海洋",
                Category = BiomeCategory.Surface,
                IconItemType = ItemID.BeachBall,
                ThemeColor = new Color(0, 191, 255),
                TileThresholdGetter = _ => 0,
                CurrentTileCountGetter = m => m.OceanSandTileCount,
                IsActiveGetter = (player, _) => player.ZoneBeach,
                HeightRequirementText = "地表层 (Overworld)",
                HeightCheck = p => p.ZoneOverworldHeight,
                SpecialConditionsGetter = (p, _) =>
                {
                    int x = (int)(p.Center.X / 16f);
                    bool atEdge = (x < 380 || x > Main.maxTilesX - 380);
                    return new List<(string, bool)>
                    {
                        ("处于地表高度层", p.ZoneOverworldHeight),
                        ("位于地图左/右外侧边缘区域 (距边缘约 380 格内)", atEdge),
                        ("存在较深水体或天然沙滩", p.ZoneBeach)
                    };
                },
                ConflictNotes = new List<string>
                {
                    "海洋判定严格受地理横坐标约束，内陆即使放置再多水和沙也无法判定为海洋。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.SandBlock, "沙块", "海洋底部与海滩基础物块"),
                    new BiomeTileInfo(ItemID.WaterBucket, "水", "充足的水深保证海洋生物生成与钓鱼")
                }
            });

            // ==================== 2. 邪恶与神圣 (Infection) ====================

            // 腐化之地
            _biomes.Add(new BiomeDefinition
            {
                Id = "Corruption",
                DisplayName = "腐化之地",
                Category = BiomeCategory.Infection,
                IconItemType = ItemID.CorruptWaterFountain,
                ThemeColor = new Color(138, 43, 226),
                TileThresholdGetter = _ => SceneMetrics.CorruptionTileThreshold,
                CurrentTileCountGetter = m => m.EvilTileCount,
                IsActiveGetter = (player, _) => player.ZoneCorrupt,
                HeightRequirementText = "任意高度均可生效",
                HeightCheck = _ => true,
                SpecialConditionsGetter = (_, m) =>
                {
                    int sf = m.GetTileCount(TileID.Sunflower);
                    int sfRate = Main.infectedSeed ? 30 : 10;
                    int sfPenalty = sf * sfRate;
                    int rawHoly = GetRawHolyTileCount(m);

                    var list = new List<(string, bool)>
                    {
                        ($"净腐化方块达到阈值 ({m.EvilTileCount}/{SceneMetrics.CorruptionTileThreshold})", m.EvilTileCount >= SceneMetrics.CorruptionTileThreshold)
                    };
                    if (sf > 0)
                    {
                        list.Add(($"向日葵压制: 检测到 {sf} 朵向日葵，削减了 {sfPenalty} 块邪恶计数 (每朵 -{sfRate})", m.EvilTileCount >= SceneMetrics.CorruptionTileThreshold));
                    }
                    if (rawHoly > 0)
                    {
                        list.Add(($"神圣物块互抵: 检测到 {rawHoly} 块神圣物块，1:1 扣减等量腐化计数", m.EvilTileCount > 0));
                    }
                    return list;
                },
                ConflictNotes = new List<string>
                {
                    "向日葵抵消机制：附近每存在 1 朵向日葵，直接扣减 10 块邪恶方块计数（特殊感染种子地图扣减 30 块）。",
                    "神圣与邪恶互抵机制：附近每存在 1 块神圣物块，就会 1:1 抵消扣减 1 块腐化方块计数！",
                    "当前净方块数已自动扣除向日葵与神圣互抵值。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.EbonstoneBlock, "黑檀石块", "天然高额腐化方块"),
                    new BiomeTileInfo(ItemID.EbonsandBlock, "黑檀沙块", "腐化沙漠物块"),
                    new BiomeTileInfo(ItemID.PurpleIceBlock, "紫冰雪块", "腐化雪原物块")
                }
            });

            // 猩红之地
            _biomes.Add(new BiomeDefinition
            {
                Id = "Crimson",
                DisplayName = "猩红之地",
                Category = BiomeCategory.Infection,
                IconItemType = ItemID.CrimsonWaterFountain,
                ThemeColor = new Color(220, 20, 60),
                TileThresholdGetter = _ => SceneMetrics.CrimsonTileThreshold,
                CurrentTileCountGetter = m => m.BloodTileCount,
                IsActiveGetter = (player, _) => player.ZoneCrimson,
                HeightRequirementText = "任意高度均可生效",
                HeightCheck = _ => true,
                SpecialConditionsGetter = (_, m) =>
                {
                    int sf = m.GetTileCount(TileID.Sunflower);
                    int sfRate = Main.infectedSeed ? 30 : 10;
                    int sfPenalty = sf * sfRate;
                    int rawHoly = GetRawHolyTileCount(m);

                    var list = new List<(string, bool)>
                    {
                        ($"净猩红方块达到阈值 ({m.BloodTileCount}/{SceneMetrics.CrimsonTileThreshold})", m.BloodTileCount >= SceneMetrics.CrimsonTileThreshold)
                    };
                    if (sf > 0)
                    {
                        list.Add(($"向日葵压制: 检测到 {sf} 朵向日葵，削减了 {sfPenalty} 块邪恶计数 (每朵 -{sfRate})", m.BloodTileCount >= SceneMetrics.CrimsonTileThreshold));
                    }
                    if (rawHoly > 0)
                    {
                        list.Add(($"神圣物块互抵: 检测到 {rawHoly} 块神圣物块，1:1 扣减等量猩红计数", m.BloodTileCount > 0));
                    }
                    return list;
                },
                ConflictNotes = new List<string>
                {
                    "向日葵抵消机制：附近每存在 1 朵向日葵，直接扣减 10 块邪恶方块计数（特殊感染种子地图扣减 30 块）。",
                    "神圣与邪恶互抵机制：附近每存在 1 块神圣物块，就会 1:1 抵消扣减 1 块猩红方块计数！",
                    "当前净方块数已自动扣除向日葵与神圣互抵值。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.CrimstoneBlock, "猩红石块", "核心猩红岩石物块"),
                    new BiomeTileInfo(ItemID.CrimsandBlock, "猩红沙块", "猩红沙漠沙粒"),
                    new BiomeTileInfo(ItemID.RedIceBlock, "红冰雪块", "猩红苔原冰块")
                }
            });

            // 神圣之地
            _biomes.Add(new BiomeDefinition
            {
                Id = "Hallow",
                DisplayName = "神圣之地",
                Category = BiomeCategory.Infection,
                IconItemType = ItemID.HallowedWaterFountain,
                ThemeColor = new Color(255, 105, 180),
                TileThresholdGetter = _ => SceneMetrics.HallowTileThreshold,
                CurrentTileCountGetter = m => m.HolyTileCount,
                IsActiveGetter = (player, _) => player.ZoneHallow,
                HeightRequirementText = "任意高度均可生效 (肉山后自然生成，肉前人工放置方块亦可激活环境)",
                HeightCheck = _ => true,
                SpecialConditionsGetter = (_, m) =>
                {
                    int rawEvil = GetRawEvilTileCount(m);
                    int rawBlood = GetRawBloodTileCount(m);
                    int totalEvil = rawEvil + rawBlood;

                    var list = new List<(string, bool)>
                    {
                        ($"净神圣方块达到阈值 ({m.HolyTileCount}/{SceneMetrics.HallowTileThreshold})", m.HolyTileCount >= SceneMetrics.HallowTileThreshold)
                    };
                    if (totalEvil > 0)
                    {
                        list.Add(($"邪恶物块互抵: 附近检测到 {totalEvil} 块邪恶方块 (腐化 {rawEvil} + 猩红 {rawBlood})，1:1 扣减了等量神圣计数", m.HolyTileCount > 0));
                    }
                    return list;
                },
                ConflictNotes = new List<string>
                {
                    "只需 125 块神圣物块即可生效。",
                    "神圣与邪恶互抵机制：腐化与猩红方块会 1:1 扣减神圣方块计数！",
                    "向日葵不压制神圣方块，神圣之地中向日葵正常提供快乐增益。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.PearlstoneBlock, "珍珠石块", "高效神圣岩石物块"),
                    new BiomeTileInfo(ItemID.PearlsandBlock, "珍珠沙块", "神圣沙漠物块"),
                    new BiomeTileInfo(ItemID.PinkIceBlock, "粉冰雪块", "神圣雪原物块")
                }
            });

            // ==================== 3. 地下与深度 (Underground) ====================

            // 地牢
            _biomes.Add(new BiomeDefinition
            {
                Id = "Dungeon",
                DisplayName = "地牢",
                Category = BiomeCategory.Underground,
                IconItemType = ItemID.GoldenKey,
                ThemeColor = new Color(65, 105, 225),
                TileThresholdGetter = _ => SceneMetrics.DungeonTileThreshold,
                CurrentTileCountGetter = m => m.DungeonTileCount,
                IsActiveGetter = (player, _) => player.ZoneDungeon,
                HeightRequirementText = "必须处于地表以下 (Y > 0 / 地下或洞穴层)",
                HeightCheck = p => p.Center.Y / 16f > Main.worldSurface,
                SpecialConditionsGetter = (p, m) =>
                {
                    bool underground = p.Center.Y / 16f > Main.worldSurface;
                    int tileX = (int)(p.Center.X / 16f);
                    int tileY = (int)(p.Center.Y / 16f);
                    bool hasNaturalWall = false;
                    if (tileX >= 0 && tileX < Main.maxTilesX && tileY >= 0 && tileY < Main.maxTilesY)
                    {
                        ushort wall = Main.tile[tileX, tileY]?.wall ?? 0;
                        hasNaturalWall = (wall >= WallID.BlueDungeonUnsafe && wall <= WallID.PinkDungeonTileUnsafe) ||
                                         (wall >= WallID.BlueDungeonSlabUnsafe && wall <= WallID.PinkDungeonSlabUnsafe);
                    }
                    return new List<(string, bool)>
                    {
                        ($"地牢砖达到阈值 ({m.DungeonTileCount}/{SceneMetrics.DungeonTileThreshold})", m.DungeonTileCount >= SceneMetrics.DungeonTileThreshold),
                        ("位于地表以下深度", underground),
                        ("站在天然地牢危险背景墙前 (玩家放置的安全墙无效)", hasNaturalWall)
                    };
                },
                ConflictNotes = new List<string>
                {
                    "即使放置了 250+ 块地牢砖，若没有未安全化的天然地牢背景墙，游戏不会视玩家处于地牢环境！"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.BlueBrick, "蓝地牢砖", "地牢建材方块"),
                    new BiomeTileInfo(ItemID.GreenBrick, "绿地牢砖", "地牢建材方块"),
                    new BiomeTileInfo(ItemID.PinkBrick, "粉地牢砖", "地牢建材方块")
                }
            });

            // 丛林神庙
            _biomes.Add(new BiomeDefinition
            {
                Id = "LihzhardTemple",
                DisplayName = "丛林神庙",
                Category = BiomeCategory.Underground,
                IconItemType = ItemID.LihzahrdBrick,
                ThemeColor = new Color(205, 133, 63),
                TileThresholdGetter = _ => -1,
                CurrentTileCountGetter = _ => 0,
                IsActiveGetter = (player, _) => player.ZoneLihzhardTemple,
                HeightRequirementText = "地下丛林深处",
                HeightCheck = p => p.Center.Y / 16f > Main.worldSurface,
                SpecialConditionsGetter = (p, _) => new List<(string, bool)>
                {
                    ("位于地下深度", p.Center.Y / 16f > Main.worldSurface),
                    ("站在天然蜥蜴神庙背景墙前", p.ZoneLihzhardTemple)
                },
                ConflictNotes = new List<string>
                {
                    "神庙环境要求玩家站在天然蜥蜴砖背景墙前。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.LihzahrdBrick, "蜥蜴砖", "防爆坚硬的神庙结构方块")
                }
            });

            // 地下沙漠
            _biomes.Add(new BiomeDefinition
            {
                Id = "UndergroundDesert",
                DisplayName = "地下沙漠",
                Category = BiomeCategory.Underground,
                IconItemType = ItemID.AncientChisel,
                ThemeColor = new Color(218, 165, 32),
                TileThresholdGetter = _ => SceneMetrics.DesertTileThreshold,
                CurrentTileCountGetter = m => m.DesertSandTileCount,
                IsActiveGetter = (player, _) => player.ZoneUndergroundDesert,
                HeightRequirementText = "泥土层以下 (地下或洞穴深度)",
                HeightCheck = p => !p.ZoneOverworldHeight && !p.ZoneSkyHeight,
                SpecialConditionsGetter = (p, m) => new List<(string, bool)>
                {
                    ($"沙类物块达标 ({m.DesertSandTileCount}/{SceneMetrics.DesertTileThreshold})", m.DesertSandTileCount >= SceneMetrics.DesertTileThreshold),
                    ("处于地下或洞穴层高度", !p.ZoneOverworldHeight && !p.ZoneSkyHeight),
                    ("处于天然危险沙岩/硬化沙墙前", p.ZoneUndergroundDesert)
                },
                ConflictNotes = new List<string>
                {
                    "必须同时满足沙漠方块阈值、非地表深度以及天然危险墙壁。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.HardenedSand, "硬化沙块", "地下沙漠主要构成"),
                    new BiomeTileInfo(ItemID.Sandstone, "砂岩块", "地下沙漠岩层")
                }
            });

            // 地狱 (The Underworld)
            _biomes.Add(new BiomeDefinition
            {
                Id = "Underworld",
                DisplayName = "地狱 (熔岩层底部)",
                Category = BiomeCategory.Underground,
                IconItemType = ItemID.Hellstone,
                ThemeColor = new Color(255, 69, 0),
                TileThresholdGetter = _ => 0,
                CurrentTileCountGetter = _ => 0,
                IsActiveGetter = (player, _) => player.ZoneUnderworldHeight,
                HeightRequirementText = "世界最底端深度 (地狱层)",
                HeightCheck = p => p.ZoneUnderworldHeight,
                SpecialConditionsGetter = (p, _) => new List<(string, bool)>
                {
                    ("垂直深度达到地狱层 (Underworld Height)", p.ZoneUnderworldHeight)
                },
                ConflictNotes = new List<string>
                {
                    "地狱环境仅由世界绝对垂直深度决定，与周边摆放的方块无关；普通水在此层会迅速蒸发消失。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.AshBlock, "灰烬块", "地狱天然地貌方块"),
                    new BiomeTileInfo(ItemID.Hellstone, "狱石", "地狱特产发光矿物，接触灼伤")
                }
            });

            // 地下与洞穴
            _biomes.Add(new BiomeDefinition
            {
                Id = "UndergroundCavern",
                DisplayName = "地下 / 洞穴层",
                Category = BiomeCategory.Underground,
                IconItemType = ItemID.DepthMeter,
                ThemeColor = new Color(112, 128, 144),
                TileThresholdGetter = _ => 0,
                CurrentTileCountGetter = _ => 0,
                IsActiveGetter = (player, _) => player.ZoneDirtLayerHeight || player.ZoneRockLayerHeight,
                HeightRequirementText = "地表深度线下，地狱层之上",
                HeightCheck = p => p.ZoneDirtLayerHeight || p.ZoneRockLayerHeight,
                SpecialConditionsGetter = (p, _) => new List<(string, bool)>
                {
                    ("泥土层深度 (Underground)", p.ZoneDirtLayerHeight),
                    ("岩石层深度 (Cavern)", p.ZoneRockLayerHeight)
                },
                ConflictNotes = new List<string>
                {
                    "由绝对高度层决定。岩石层（洞穴）背景变为灰色岩石，矿物与敌人更丰富。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.StoneBlock, "石块", "常规岩石层基础物块"),
                    new BiomeTileInfo(ItemID.DirtBlock, "泥土块", "地下土层基础物块")
                }
            });

            // ==================== 4. 微型与特殊环境 (Special) ====================

            // 墓地
            _biomes.Add(new BiomeDefinition
            {
                Id = "Graveyard",
                DisplayName = "墓地",
                Category = BiomeCategory.Special,
                IconItemType = ItemID.Tombstone,
                ThemeColor = new Color(105, 105, 105),
                TileThresholdGetter = _ => SceneMetrics.GraveyardTileThreshold,
                CurrentTileCountGetter = m => m.GraveyardTileCount,
                IsActiveGetter = (player, _) => player.ZoneGraveyard,
                HeightRequirementText = "任意高度均可生效",
                HeightCheck = _ => true,
                SpecialConditionsGetter = (_, m) =>
                {
                    int sf = m.GetTileCount(TileID.Sunflower);
                    int rawTombs = m.GetTileCount(TileID.Tombstones);
                    int sfPenalty = sf / 2;

                    var list = new List<(string, bool)>
                    {
                        ($"净墓碑达到阈值 ({m.GraveyardTileCount}/{SceneMetrics.GraveyardTileThreshold})", m.GraveyardTileCount >= SceneMetrics.GraveyardTileThreshold)
                    };
                    if (sf > 0)
                    {
                        list.Add(($"向日葵抵消: 检测到 {sf} 朵向日葵，抵消了 {sfPenalty} 个墓碑计数 (原始墓碑: {rawTombs}，每 2 朵 -1)", m.GraveyardTileCount >= SceneMetrics.GraveyardTileThreshold));
                    }
                    return list;
                },
                ConflictNotes = new List<string>
                {
                    "需要放置 28 个以上墓碑。每有 2 朵向日葵会抵消 1 个墓碑计数（每朵抵消 0.5）！",
                    "当墓地激活（净墓碑数 > 16）时，向日葵的快乐与减速增益将被游戏原版抑制。",
                    "墓地会使天空昏暗起雾，并解锁 NPC 专属特殊合成配方与墓地专属敌怪。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.Tombstone, "墓碑", "玩家死亡掉落或人工放置"),
                    new BiomeTileInfo(ItemID.GraveMarker, "墓穴标记", "墓碑变种")
                }
            });

            // 陨石区
            _biomes.Add(new BiomeDefinition
            {
                Id = "Meteor",
                DisplayName = "陨石区",
                Category = BiomeCategory.Special,
                IconItemType = ItemID.Meteorite,
                ThemeColor = new Color(210, 105, 30),
                TileThresholdGetter = _ => SceneMetrics.MeteorTileThreshold,
                CurrentTileCountGetter = m => m.MeteorTileCount,
                IsActiveGetter = (player, _) => player.ZoneMeteor,
                HeightRequirementText = "任意高度均可生效",
                HeightCheck = _ => true,
                SpecialConditionsGetter = (_, m) => new List<(string, bool)>
                {
                    ($"陨石方块达到阈值 ({m.MeteorTileCount}/{SceneMetrics.MeteorTileThreshold})", m.MeteorTileCount >= SceneMetrics.MeteorTileThreshold)
                },
                ConflictNotes = new List<string>
                {
                    "只需 75 块陨石矿方块即可激活，激活后生成流星头部并播放陨石区背景音。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.Meteorite, "陨石", "直接放置陨石矿石块")
                }
            });

            // 微光之湖 (The Aether / Shimmer)
            _biomes.Add(new BiomeDefinition
            {
                Id = "Shimmer",
                DisplayName = "微光之湖 (以太)",
                Category = BiomeCategory.Special,
                IconItemType = ItemID.BottomlessShimmerBucket,
                ThemeColor = new Color(186, 85, 211),
                TileThresholdGetter = _ => SceneMetrics.ShimmerTileThreshold,
                CurrentTileCountGetter = m => m.ShimmerTileCount,
                IsActiveGetter = (player, _) => player.ZoneShimmer,
                HeightRequirementText = "任意高度均可生效 (天然生成于世界靠海一侧的地下/洞穴)",
                HeightCheck = _ => true,
                SpecialConditionsGetter = (_, m) => new List<(string, bool)>
                {
                    ($"微光液体格数达到阈值 ({m.ShimmerTileCount}/{SceneMetrics.ShimmerTileThreshold})", m.ShimmerTileCount >= SceneMetrics.ShimmerTileThreshold)
                },
                ConflictNotes = new List<string>
                {
                    "需要约 300 格微光液体聚集成湖。玩家浸入微光会触发穿墙下坠或转化状态。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.BottomlessShimmerBucket, "无尽微光桶", "肉后夜明锭+水桶在微光转化获得"),
                    new BiomeTileInfo(ItemID.ShimmerCampfire, "以太篝火", "微光区域营火装饰")
                }
            });

            // 太空 / 空岛 (Space / Sky)
            _biomes.Add(new BiomeDefinition
            {
                Id = "Space",
                DisplayName = "太空 / 空岛",
                Category = BiomeCategory.Special,
                IconItemType = ItemID.SunplateBlock,
                ThemeColor = new Color(25, 25, 112),
                TileThresholdGetter = _ => 0,
                CurrentTileCountGetter = _ => 0,
                IsActiveGetter = (player, _) => player.ZoneSkyHeight,
                HeightRequirementText = "高空太空高度层",
                HeightCheck = p => p.ZoneSkyHeight,
                SpecialConditionsGetter = (p, _) => new List<(string, bool)>
                {
                    ("达到太空海拔高度 (低重力低空背景)", p.ZoneSkyHeight)
                },
                ConflictNotes = new List<string>
                {
                    "完全由世界垂直海拔高度决定；高空具备低重力，肉后会生成鸟妖和飞龙。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.SunplateBlock, "日盘块", "空岛神殿建筑方块"),
                    new BiomeTileInfo(ItemID.Cloud, "云", "空岛轻质物块，免疫摔落伤害")
                }
            });

            // 蜂巢
            _biomes.Add(new BiomeDefinition
            {
                Id = "Hive",
                DisplayName = "蜂巢",
                Category = BiomeCategory.Special,
                IconItemType = ItemID.Hive,
                ThemeColor = new Color(255, 165, 0),
                TileThresholdGetter = _ => -1,
                CurrentTileCountGetter = _ => 0,
                IsActiveGetter = (player, _) => player.ZoneHive,
                HeightRequirementText = "地下丛林深度",
                HeightCheck = p => p.ZoneJungle && !p.ZoneOverworldHeight,
                SpecialConditionsGetter = (p, _) => new List<(string, bool)>
                {
                    ("处于天然蜂巢结构/蜂巢墙壁中", p.ZoneHive)
                },
                ConflictNotes = new List<string>
                {
                    "属于微型结构环境，内部含有蜂蜜液体与幼虫。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.Hive, "蜂巢方块", "构成蜂巢外壳的方块"),
                    new BiomeTileInfo(ItemID.HoneyBucket, "蜂蜜", "缓慢回血且减缓移动速度")
                }
            });

            // 花岗岩洞
            _biomes.Add(new BiomeDefinition
            {
                Id = "Granite",
                DisplayName = "花岗岩洞",
                Category = BiomeCategory.Special,
                IconItemType = ItemID.GraniteBlock,
                ThemeColor = new Color(30, 50, 100),
                TileThresholdGetter = _ => -1,
                CurrentTileCountGetter = _ => 0,
                IsActiveGetter = (player, _) => player.ZoneGranite,
                HeightRequirementText = "地下或洞穴层",
                HeightCheck = p => !p.ZoneOverworldHeight,
                SpecialConditionsGetter = (p, _) => new List<(string, bool)>
                {
                    ("处于天然花岗岩矿脉/墙壁中", p.ZoneGranite)
                },
                ConflictNotes = new List<string>
                {
                    "微型洞穴环境，生成发光花岗岩巨人与飞行水母。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.GraniteBlock, "花岗岩块", "深蓝色平滑岩石")
                }
            });

            // 大理石洞
            _biomes.Add(new BiomeDefinition
            {
                Id = "Marble",
                DisplayName = "大理石洞",
                Category = BiomeCategory.Special,
                IconItemType = ItemID.MarbleBlock,
                ThemeColor = new Color(245, 245, 245),
                TileThresholdGetter = _ => -1,
                CurrentTileCountGetter = _ => 0,
                IsActiveGetter = (player, _) => player.ZoneMarble,
                HeightRequirementText = "地下或洞穴层",
                HeightCheck = p => !p.ZoneOverworldHeight,
                SpecialConditionsGetter = (p, _) => new List<(string, bool)>
                {
                    ("处于天然大理石矿脉/柱式建筑中", p.ZoneMarble)
                },
                ConflictNotes = new List<string>
                {
                    "微型洞穴环境，生成蛇发女妖与装甲步兵。"
                },
                RecommendedTiles = new List<BiomeTileInfo>
                {
                    new BiomeTileInfo(ItemID.MarbleBlock, "大理石块", "白色大理石物块")
                }
            });
        }

        #region 方块原始未扣除计数辅助方法
        /// <summary>
        /// 获取未扣除邪恶互抵前的神圣物块原始总数
        /// 原版 SceneMetrics.cs:603
        /// </summary>
        public static int GetRawHolyTileCount(SceneMetrics m)
        {
            if (m == null) return 0;
            return m.GetTileCount(109) + m.GetTileCount(492) + m.GetTileCount(110) +
                   m.GetTileCount(113) + m.GetTileCount(117) + m.GetTileCount(116) +
                   m.GetTileCount(164) + m.GetTileCount(403) + m.GetTileCount(402);
        }

        /// <summary>
        /// 获取未扣除向日葵与神圣互抵前的腐化物块原始总数
        /// 原版 SceneMetrics.cs:608, 614
        /// </summary>
        public static int GetRawEvilTileCount(SceneMetrics m)
        {
            if (m == null) return 0;
            int count = m.GetTileCount(23) + m.GetTileCount(661) + m.GetTileCount(24) +
                        m.GetTileCount(25) + m.GetTileCount(32) + m.GetTileCount(112) +
                        m.GetTileCount(163) + m.GetTileCount(400) + m.GetTileCount(398);
            if (Main.remixWorld) count += m.GetTileCount(474);
            return count;
        }

        /// <summary>
        /// 获取未扣除向日葵与神圣互抵前的猩红物块原始总数
        /// 原版 SceneMetrics.cs:609, 615
        /// </summary>
        public static int GetRawBloodTileCount(SceneMetrics m)
        {
            if (m == null) return 0;
            int count = m.GetTileCount(199) + m.GetTileCount(662) + m.GetTileCount(201) +
                        m.GetTileCount(203) + m.GetTileCount(200) + m.GetTileCount(401) +
                        m.GetTileCount(399) + m.GetTileCount(234) + m.GetTileCount(352);
            if (Main.remixWorld) count += m.GetTileCount(195);
            return count;
        }
        #endregion
    }
}
