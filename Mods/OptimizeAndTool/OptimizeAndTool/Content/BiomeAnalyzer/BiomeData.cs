using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;

namespace OptimizeAndTool.Content.BiomeAnalyzer
{
    /// <summary>
    /// 环境分类类别
    /// Author: SaintCirno9
    /// </summary>
    public enum BiomeCategory
    {
        Surface = 0,     // 地表地貌
        Infection = 1,   // 邪恶与神圣
        Underground = 2, // 地下与深度
        Special = 3      // 微型与特殊
    }

    /// <summary>
    /// 环境推荐有效物块参考条目
    /// </summary>
    public class BiomeTileInfo
    {
        public int ItemType { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }

        public BiomeTileInfo(int itemType, string displayName, string description)
        {
            ItemType = itemType;
            DisplayName = displayName;
            Description = description;
        }
    }

    /// <summary>
    /// 环境判定与规则定义模型
    /// </summary>
    public class BiomeDefinition
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public BiomeCategory Category { get; set; }
        public int IconItemType { get; set; }
        public Color ThemeColor { get; set; }

        /// <summary>
        /// 判定所需方块数量阈值（-1 表示不以方块数量为唯一判定条件）
        /// </summary>
        public Func<SceneMetrics, int> TileThresholdGetter { get; set; }

        /// <summary>
        /// 当前场景已感应到的该环境方块计数
        /// </summary>
        public Func<SceneMetrics, int> CurrentTileCountGetter { get; set; }

        /// <summary>
        /// 判定玩家当前是否处于该环境
        /// </summary>
        public Func<Player, SceneMetrics, bool> IsActiveGetter { get; set; }

        /// <summary>
        /// 高度层限制说明文本
        /// </summary>
        public string HeightRequirementText { get; set; }

        /// <summary>
        /// 检查玩家当前高度层是否符合
        /// </summary>
        public Func<Player, bool> HeightCheck { get; set; }

        /// <summary>
        /// 附加特殊条件检测（如背景墙、液体、水平坐标等），返回条件说明与当前是否满足
        /// </summary>
        public Func<Player, SceneMetrics, List<(string Text, bool Met)>> SpecialConditionsGetter { get; set; }

        /// <summary>
        /// 冲突与相互抵消机制说明
        /// </summary>
        public List<string> ConflictNotes { get; set; } = new List<string>();

        /// <summary>
        /// 推荐放置的有效方块参考列表
        /// </summary>
        public List<BiomeTileInfo> RecommendedTiles { get; set; } = new List<BiomeTileInfo>();
    }

    /// <summary>
    /// 目标环境诊断报告结果
    /// </summary>
    public class BiomeDiagnosticResult
    {
        public BiomeDefinition Definition { get; set; }
        public bool IsActive { get; set; }
        public int CurrentTileCount { get; set; }
        public int TargetThreshold { get; set; }
        public int RemainingTiles { get; set; }
        public float Progress { get; set; }
        public bool HeightMet { get; set; }
        public List<(string Requirement, bool Met)> SpecialConditions { get; set; } = new List<(string Requirement, bool Met)>();
    }

    /// <summary>
    /// 落脚物块微生态分类
    /// </summary>
    public enum TileCategory
    {
        Normal = 0,       // 普通未感染物块（石、泥、土、木平台等）
        JungleGrass = 1,  // 丛林草 (TileID 60)
        MushroomGrass = 2,// 发光蘑菇草 (TileID 70)
        Hallow = 3,       // 神圣物块 (珍珠石117, 神圣草109, 珍珠沙116, 神圣冰164)
        Corruption = 4,   // 腐化物块 (黑檀石25, 腐化草23, 黑檀沙112, 腐化冰163)
        Crimson = 5,      // 猩红物块 (猩红石200, 猩红草199, 猩红沙203, 猩红冰234)
        SnowIce = 6,      // 雪块/冰块 (147, 161)
        Desert = 7,       // 沙块 (53)
        Dungeon = 8,      // 地牢砖 (41, 43, 44)
        Temple = 9,       // 神庙砖 (226)
        Granite = 10,     // 花岗岩 (368)
        Marble = 11,      // 大理石 (367)
        Underworld = 12,  // 灰烬块/地狱 (57)
        Water = 13,       // 水生/液体
        Air = 14          // 高空悬浮/无需物块
    }

    /// <summary>
    /// 刷怪环带物块空间分布统计模型
    /// </summary>
    public class TileDistributionData
    {
        public int TotalValidPoints { get; set; } // 有效刷怪位总数
        public Dictionary<TileCategory, int> CategoryCounts { get; set; } = new Dictionary<TileCategory, int>();
        public Dictionary<TileCategory, float> CategoryRatios { get; set; } = new Dictionary<TileCategory, float>();
        public List<(string Name, float Percent, Color Col)> TopCategories { get; set; } = new List<(string, float, Color)>();
    }

    /// <summary>
    /// 环境生物刷新条目数据模型
    /// </summary>
    public class BiomeSpawnMobInfo
    {
        public int NpcType { get; set; }
        public string DisplayName { get; set; }
        public float SpawnWeight { get; set; } // 相对权重
        public float EstimatedChancePercent { get; set; } // 归一化预估概率百分比
        public string RarityTag { get; set; }  // 如：高频、普通、罕见、极稀有、小动物
        public Color RarityColor { get; set; } // 稀有度底框/文字颜色
        public string ConditionDesc { get; set; } // 出现条件提示，如“仅夜间”、“水下”
        public List<string> KeyDrops { get; set; } = new List<string>(); // 代表性掉落
        public bool IsCritter { get; set; } // 是否为小动物
        public bool IsRare { get; set; }    // 是否为稀有生物/精英怪

        // === 物块微生态感知扩展 ===
        public TileCategory RequiredTileCategory { get; set; } = TileCategory.Normal;
        public string RequiredTileDesc { get; set; } // 如 "需: 丛林草"
        public bool HasValidTile { get; set; } = true; // 周围是否有此类落脚物块
        public float TileRatio { get; set; } = 1f;    // 该类物块在刷怪面中的占比
        public string MissingTileDiagnostic { get; set; } // 缺方块时的精准诊断提示
    }

    /// <summary>
    /// 实时刷怪率与环境活跃度雷达数据模型
    /// </summary>
    public class SpawnRateRadarData
    {
        public int SpawnRate { get; set; }             // 底层 SpawnRate 刻数
        public float IntervalSeconds { get; set; }     // 平均判定周期（秒）
        public float ExpectedPerMinute { get; set; }   // 每分钟期望判定期望
        public int MaxSpawns { get; set; }             // 当前最大刷怪上限
        public int CurrentNearby { get; set; }         // 当前周围活跃敌人数量
        public float Multiplier { get; set; }          // 综合加成倍率（基于地表默认 600）
        public List<string> ActiveBuffs { get; set; } = new List<string>(); // 影响刷怪率的设施与药水
        public TileDistributionData TileDistribution { get; set; } = new TileDistributionData(); // 刷怪环带物块分布
    }
}

