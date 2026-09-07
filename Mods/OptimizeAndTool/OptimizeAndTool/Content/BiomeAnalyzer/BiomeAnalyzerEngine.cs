using System;
using System.Collections.Generic;
using Terraria;

namespace OptimizeAndTool.Content.BiomeAnalyzer
{
    /// <summary>
    /// 环境诊断与状态分析引擎
    /// Author: SaintCirno9
    /// </summary>
    public static class BiomeAnalyzerEngine
    {
        /// <summary>
        /// 获取所有注册的环境定义
        /// </summary>
        public static IReadOnlyList<BiomeDefinition> GetAllBiomes()
        {
            return BiomeRegistry.Biomes;
        }

        /// <summary>
        /// 评估玩家当前活跃的复合环境清单
        /// </summary>
        public static List<BiomeDefinition> GetActiveBiomes(Player player, SceneMetrics metrics)
        {
            var active = new List<BiomeDefinition>();
            if (player == null || metrics == null) return active;

            var biomes = BiomeRegistry.Biomes;
            for (int i = 0; i < biomes.Count; i++)
            {
                var def = biomes[i];
                if (def.IsActiveGetter != null && def.IsActiveGetter(player, metrics))
                {
                    active.Add(def);
                }
            }

            return active;
        }

        /// <summary>
        /// 针对特定目标环境执行客观诊断
        /// </summary>
        public static BiomeDiagnosticResult Diagnose(BiomeDefinition def, Player player, SceneMetrics metrics)
        {
            if (def == null) return null;

            bool isActive = (player != null && metrics != null && def.IsActiveGetter != null) && def.IsActiveGetter(player, metrics);
            int currentTiles = (metrics != null && def.CurrentTileCountGetter != null) ? def.CurrentTileCountGetter(metrics) : 0;
            int threshold = (metrics != null && def.TileThresholdGetter != null) ? def.TileThresholdGetter(metrics) : 0;

            int remaining = 0;
            float progress = 1f;

            if (threshold > 0)
            {
                remaining = Math.Max(0, threshold - currentTiles);
                progress = Math.Min(1f, (float)currentTiles / threshold);
            }
            else if (threshold == 0)
            {
                // 无特定方块阈值（依靠地理或状态触发）
                remaining = 0;
                progress = isActive ? 1f : 0f;
            }
            else
            {
                // -1 表示依赖特殊结构/背景墙
                remaining = 0;
                progress = isActive ? 1f : 0f;
            }

            bool heightMet = (player == null || def.HeightCheck == null) || def.HeightCheck(player);

            var special = new List<(string Requirement, bool Met)>();
            if (player != null && metrics != null && def.SpecialConditionsGetter != null)
            {
                special = def.SpecialConditionsGetter(player, metrics) ?? new List<(string, bool)>();
            }

            return new BiomeDiagnosticResult
            {
                Definition = def,
                IsActive = isActive,
                CurrentTileCount = currentTiles,
                TargetThreshold = threshold,
                RemainingTiles = remaining,
                Progress = progress,
                HeightMet = heightMet,
                SpecialConditions = special
            };
        }

        /// <summary>
        /// 获取当前高度与深度层信息文本
        /// </summary>
        public static string GetDepthText(Player player)
        {
            if (player == null) return "未知深度";

            int tileY = (int)((player.position.Y + player.height) / 16f);
            int feet = (int)Math.Abs((tileY - (int)Main.worldSurface) * 2);

            if (player.ZoneSkyHeight)
                return $"太空 ({feet} 英尺)";
            if (player.ZoneOverworldHeight)
                return $"地表 ({feet} 英尺)";
            if (player.ZoneDirtLayerHeight)
                return $"地下 ({feet} 英尺)";
            if (player.ZoneRockLayerHeight)
                return $"洞穴 ({feet} 英尺)";
            if (player.ZoneUnderworldHeight)
                return $"地狱 ({feet} 英尺)";

            return $"深度: {feet} 英尺";
        }

        /// <summary>
        /// 获取周边设施与辅助装置状态标签列表
        /// </summary>
        public static List<string> GetNearbyBuffFacilities(SceneMetrics metrics)
        {
            var list = new List<string>();
            if (metrics == null) return list;

            if (metrics.HasSunflower) list.Add("向日葵 (+移速/压制邪恶)");
            if (metrics.HasCampfire) list.Add("营火 (+生命回复)");
            if (metrics.HasHeartLantern) list.Add("心形灯笼 (+生命回复)");
            if (metrics.HasStarInBottle) list.Add("星星瓶 (+魔力回复)");
            if (metrics.HasCatBast) list.Add("巴丝特雕像 (+5防御)");
            if (metrics.HasGardenGnome) list.Add("花园侏儒 (+幸运)");
            if (metrics.WaterCandleCount > 0) list.Add($"水蜡烛 x{metrics.WaterCandleCount} (+刷怪率)");
            if (metrics.PeaceCandleCount > 0) list.Add($"和平蜡烛 x{metrics.PeaceCandleCount} (-刷怪率)");
            if (metrics.ShadowCandleCount > 0) list.Add($"暗影蜡烛 x{metrics.ShadowCandleCount} (无视安全区)");

            return list;
        }
    }
}
