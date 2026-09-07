using CommandHelp;
using Microsoft.Xna.Framework;
using OptimizeAndTool.Utils;
using OptimizeAndTool.Utils.quickBuild;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.UI;

namespace OptimizeAndTool.Content.QoL
{
    /// <summary>
    /// 全屏视距通用交互系统门控
    /// 统一管辖开门/关门、开宝箱、杠杆开关、告示牌/假人/晶塔交互、哨兵炮塔收回、挖掘破坏、物块与墙壁放置、NPC 远程对话及智能工具推断。
    /// 内部通过轻量状态守卫隔离 Player.AdjTiles 制作站扫描，杜绝全屏数万图格双重遍历引发的掉帧卡顿。
    /// 作者: SaintCirno9
    /// </summary>
    public static class UniversalReachHooks
    {
        public static GetSetReset<bool> EnableUniversalReach = new GetSetReset<bool>(true, true);

        private static bool _registered = false;
        private static bool _isAdjTilesScanning = false;

        public static void RegisterAll()
        {
            if (_registered) return;
            On_TileReachCheckSettings.GetRanges += Hook_TileReach_GetRanges;
            On_Player.AdjTiles += Hook_Player_AdjTiles;
            On_NPC.AI_007_TownEntities += Hook_NPC_AI_007_TownEntities;
            On_Player.SmartSelect_GetAvailableToolRanges += Hook_SmartSelect_GetAvailableToolRanges;
            On_Player.SmartSelect_GetToolStrategy += Hook_SmartSelect_GetToolStrategy;
            _registered = true;
        }

        public static void UnregisterAll()
        {
            if (!_registered) return;
            On_TileReachCheckSettings.GetRanges -= Hook_TileReach_GetRanges;
            On_Player.AdjTiles -= Hook_Player_AdjTiles;
            On_NPC.AI_007_TownEntities -= Hook_NPC_AI_007_TownEntities;
            On_Player.SmartSelect_GetAvailableToolRanges -= Hook_SmartSelect_GetAvailableToolRanges;
            On_Player.SmartSelect_GetToolStrategy -= Hook_SmartSelect_GetToolStrategy;
            _registered = false;
        }

        public static List<CommandObject> GetCO()
        {
            return new List<CommandObject>
            {
                CommandBuild.get2("universalReach", EnableUniversalReach)
            };
        }

        public static List<UIElement> GetUI()
        {
            return new List<UIElement>
            {
                UIBuild.get2(
                    EnableUniversalReach,
                    "全屏视距交互：屏幕可见范围内直接开门/关门、开启宝箱、操作杠杆开关、告示牌/假人/晶塔交互、挖掘破坏、物块与墙壁放置、收回哨兵炮塔、NPC 视距对话及智能工具推断；自动隔离制作站扫描以保障满帧流畅运行",
                    "Images/Item_5010",
                    "全屏视距交互")
            };
        }

        /// <summary>
        /// 动态计算当前屏幕视距对应的图格半长（以人物为中心）：
        /// 1080p 默认全屏为 120*68 格（水平半长 60 格、垂直半长 34 格）。
        /// 动态结合实际分辨率与 GameViewMatrix.Zoom 缩放比，预留 5 格边界容差确保屏幕边缘四角无死角触达。
        /// </summary>
        public static void GetScreenReach(out int reachX, out int reachY)
        {
            float zoomX = 1f;
            float zoomY = 1f;
            if (Main.GameViewMatrix != null && Main.GameViewMatrix.Zoom.X > 0.1f)
            {
                zoomX = Main.GameViewMatrix.Zoom.X;
                zoomY = Main.GameViewMatrix.Zoom.Y;
            }

            int halfWidth = (int)System.Math.Ceiling((Main.screenWidth / 16f / 2f) / zoomX);
            int halfHeight = (int)System.Math.Ceiling((Main.screenHeight / 16f / 2f) / zoomY);

            // 契合 120*68 视距（单侧 60*34），预留 5 格边缘容差
            reachX = System.Math.Max(halfWidth + 5, 65);
            reachY = System.Math.Max(halfHeight + 5, 40);
        }

        /// <summary>
        /// 核心交互范围放宽：
        /// 当开启全屏视距交互时，在非制作站扫描期间将水平与垂直触及范围精准提升至当前全屏视距。
        /// </summary>
        private static void Hook_TileReach_GetRanges(On_TileReachCheckSettings.orig_GetRanges orig, ref TileReachCheckSettings self, out int x, out int y)
        {
            orig(ref self, out x, out y);

            if (EnableUniversalReach.val && !_isAdjTilesScanning)
            {
                GetScreenReach(out int reachX, out int reachY);
                if (x < reachX) x = reachX;
                if (y < reachY) y = reachY;
            }
        }

        /// <summary>
        /// 制作站扫描性能守卫：
        /// 标记当前正在执行制作站扫描，使 GetRanges 在双重循环期间严格维持原版范围，杜绝每帧全屏遍历数万图格引发卡顿。
        /// </summary>
        private static void Hook_Player_AdjTiles(On_Player.orig_AdjTiles orig, Player self)
        {
            if (self == Main.LocalPlayer)
            {
                _isAdjTilesScanning = true;
                try
                {
                    orig(self);
                }
                finally
                {
                    _isAdjTilesScanning = false;
                }
            }
            else
            {
                orig(self);
            }
        }

        /// <summary>
        /// NPC 远程对话体验保持：
        /// 当玩家在屏幕视距内与 NPC 远程对话期间，让目标 NPC 驻足并面向玩家，防止 NPC 走动脱节。
        /// </summary>
        private static void Hook_NPC_AI_007_TownEntities(On_NPC.orig_AI_007_TownEntities orig, NPC self)
        {
            orig(self);

            if (self == null || !self.active || !self.townNPC) return;
            if (EnableUniversalReach.val && Main.LocalPlayer != null && Main.LocalPlayer.talkNPC == self.whoAmI)
            {
                self.velocity.X = 0f;
                self.direction = (Main.LocalPlayer.Center.X < self.Center.X) ? -1 : 1;
                self.spriteDirection = self.direction;
            }
        }

        /// <summary>
        /// 智能工具选择范围同步：
        /// 当开启全屏视距交互时，背包中已有的破坏工具（镐/斧/锤等）推断范围同步提升至视距（150 格）。
        /// </summary>
        private static void Hook_SmartSelect_GetAvailableToolRanges(
            On_Player.orig_SmartSelect_GetAvailableToolRanges orig,
            Player self,
            out int pickRange,
            out int axeRange,
            out int hammerRange,
            out int cannonRange,
            out int extractItemRange,
            out int paintScraperRange)
        {
            orig(self, out pickRange, out axeRange, out hammerRange, out cannonRange, out extractItemRange, out paintScraperRange);

            if (self != Main.LocalPlayer) return;
            if (!EnableUniversalReach.val) return;

            GetScreenReach(out int reachX, out int reachY);
            int maxReach = System.Math.Max(reachX, reachY);

            if (pickRange != -10) pickRange = maxReach;
            if (axeRange != -10) axeRange = maxReach;
            if (hammerRange != -10) hammerRange = maxReach;
            if (cannonRange != -10) cannonRange = maxReach;
            if (extractItemRange != -10) extractItemRange = maxReach;
            if (paintScraperRange != -10) paintScraperRange = maxReach;
        }

        /// <summary>
        /// 全屏智能选斧树冠容差探测：
        /// 当光标指向树冠树叶或边缘空气时，向下/邻近容差探测树干，确保在屏幕远处按 Shift 也能精准切出斧子。
        /// </summary>
        private static void Hook_SmartSelect_GetToolStrategy(
            On_Player.orig_SmartSelect_GetToolStrategy orig,
            Player self,
            int tX,
            int tY,
            out int toolStrategy,
            out bool wetTile)
        {
            orig(self, tX, tY, out toolStrategy, out wetTile);

            if (self != Main.LocalPlayer) return;
            if (!EnableUniversalReach.val) return;

            // 若原版已选出破坏工具(1=锤, 2=斧, 3=镐, 6=大炮, 7=提炼机, 8=刮漆)，无需额外探测
            if (toolStrategy != 0 && toolStrategy != 4 && toolStrategy != 5) return;

            // 检查背包中是否有斧子
            bool hasAxe = false;
            for (int i = 0; i < 50; i++)
            {
                if (self.inventory[i].axe > 0)
                {
                    hasAxe = true;
                    break;
                }
            }

            if (!hasAxe) return;

            // 在鼠标周围 (左右2格，向下最多8格，向上最多2格) 探测树木/可用斧子破坏的物块
            for (int dy = 0; dy <= 8; dy++)
            {
                int scanY = tY + dy;
                if (scanY < 10 || scanY >= Main.maxTilesY - 10) continue;

                for (int dx = -2; dx <= 2; dx++)
                {
                    int scanX = tX + dx;
                    if (scanX < 10 || scanX >= Main.maxTilesX - 10) continue;

                    Tile tile = Main.tile[scanX, scanY];
                    if (tile == null || !tile.active()) continue;

                    int type = tile.type;
                    if (Main.tileAxe[type])
                    {
                        if (self.IsInTileInteractionRange(scanX, scanY, TileReachCheckSettings.Simple))
                        {
                            toolStrategy = 2; // 斧子策略
                            return;
                        }
                    }
                }
            }

            for (int dy = -1; dy >= -2; dy--)
            {
                int scanY = tY + dy;
                if (scanY < 10 || scanY >= Main.maxTilesY - 10) continue;

                for (int dx = -2; dx <= 2; dx++)
                {
                    int scanX = tX + dx;
                    if (scanX < 10 || scanX >= Main.maxTilesX - 10) continue;

                    Tile tile = Main.tile[scanX, scanY];
                    if (tile == null || !tile.active()) continue;

                    int type = tile.type;
                    if (Main.tileAxe[type])
                    {
                        if (self.IsInTileInteractionRange(scanX, scanY, TileReachCheckSettings.Simple))
                        {
                            toolStrategy = 2; // 斧子策略
                            return;
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// 兼容别名门面
    /// </summary>
    public static class UniversalReach
    {
        public static GetSetReset<bool> EnableUniversalReach => UniversalReachHooks.EnableUniversalReach;
        public static List<CommandObject> GetCO() => UniversalReachHooks.GetCO();
        public static List<UIElement> GetUI() => UniversalReachHooks.GetUI();
    }
}
