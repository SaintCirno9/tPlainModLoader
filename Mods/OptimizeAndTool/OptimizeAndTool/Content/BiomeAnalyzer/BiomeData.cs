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
}
