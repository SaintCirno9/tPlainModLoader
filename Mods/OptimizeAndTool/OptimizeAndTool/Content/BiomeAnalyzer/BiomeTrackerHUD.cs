using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace OptimizeAndTool.Content.BiomeAnalyzer
{
    /// <summary>
    /// 环境达标进度悬浮微缩追踪条 (HUD)
    /// 自包含独立悬浮组件，拥有确定像素坐标，彻底杜绝孤儿 UIElement 尺寸为 0 导致的左上角与无边框问题
    /// Author: SaintCirno9
    /// </summary>
    public class BiomeTrackerHUD
    {
        public bool IsVisible { get; set; } = false;
        public string TrackedBiomeId { get; set; } = "Jungle";

        public float X { get; set; } = 0f;
        public float Y { get; set; } = 0f;
        public float Width { get; set; } = 240f;
        public float Height { get; set; } = 50f;

        public Rectangle Rect => new Rectangle((int)X, (int)Y, (int)Width, (int)Height);

        private bool _isDragging = false;
        private Vector2 _dragOffset = Vector2.Zero;
        private bool _initializedPos = false;

        public BiomeTrackerHUD()
        {
        }

        public void ResetToDefaultPosition()
        {
            // 默认放置在屏幕右侧安全区域，垂直位于 220px（完全避开原版左上角快捷栏、Buff栏、地图等）
            X = Math.Max(20f, Main.screenWidth - Width - 20f);
            Y = 220f;
            ClampToScreen();
            SettingUI_player.BiomeTrackerHUDPosX = X;
            SettingUI_player.BiomeTrackerHUDPosY = Y;
            SettingUI_player.SaveSetting();
        }

        public void Update(GameTime gameTime)
        {
            if (!IsVisible) return;

            // 首次显示时加载持久化坐标，若未配置或非法则放置于右侧安全区域
            if (!_initializedPos)
            {
                if (SettingUI_player.BiomeTrackerHUDPosX.HasValue && SettingUI_player.BiomeTrackerHUDPosY.HasValue)
                {
                    X = SettingUI_player.BiomeTrackerHUDPosX.Value;
                    Y = SettingUI_player.BiomeTrackerHUDPosY.Value;

                    // 历史残留脏数据保护：若坐标落在左上角原版快捷栏危险区 (X < 50 && Y < 120)，直接重置到右侧安全区
                    if (X < 50f && Y < 120f)
                    {
                        ResetToDefaultPosition();
                    }
                }
                else
                {
                    ResetToDefaultPosition();
                }
                _initializedPos = true;
            }

            Rectangle rect = Rect;
            Rectangle expandBtn = new Rectangle(rect.Right - 36, rect.Y + 6, 14, 14);
            Rectangle closeBtn = new Rectangle(rect.Right - 18, rect.Y + 6, 14, 14);
            bool hoverButtons = expandBtn.Contains(Main.mouseX, Main.mouseY) || closeBtn.Contains(Main.mouseX, Main.mouseY);

            // 悬停交互与拖拽启动（支持鼠标左键与右键自由拖拽）
            if (rect.Contains(Main.mouseX, Main.mouseY))
            {
                Main.LocalPlayer.mouseInterface = true;

                if (!hoverButtons && (Main.mouseLeft || Main.mouseRight) && !_isDragging)
                {
                    _isDragging = true;
                    _dragOffset = new Vector2(X - Main.mouseX, Y - Main.mouseY);
                }
            }

            // 拖拽过程更新与松手持久化
            if (_isDragging)
            {
                Main.LocalPlayer.mouseInterface = true;
                X = Main.mouseX + _dragOffset.X;
                Y = Main.mouseY + _dragOffset.Y;

                // 松开鼠标时结束拖拽并落盘保存
                if (!Main.mouseLeft && !Main.mouseRight)
                {
                    _isDragging = false;
                    SettingUI_player.BiomeTrackerHUDPosX = X;
                    SettingUI_player.BiomeTrackerHUDPosY = Y;
                    SettingUI_player.SaveSetting();
                }
            }

            ClampToScreen();
        }

        private void ClampToScreen()
        {
            const float margin = 10f;
            if (X < margin) X = margin;
            if (X + Width > Main.screenWidth - margin)
                X = Math.Max(margin, Main.screenWidth - margin - Width);

            if (Y < margin) Y = margin;
            if (Y + Height > Main.screenHeight - margin)
                Y = Math.Max(margin, Main.screenHeight - margin - Height);
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            if (!IsVisible) return;

            Rectangle rect = Rect;

            // 1. 半透明质感背景与边框
            Color bgColor = new Color(20, 24, 46) * 0.92f;
            Terraria.Utils.DrawInvBG(spriteBatch, rect, bgColor);

            // 2. 获取目标环境诊断数据
            BiomeDefinition def = null;
            var biomes = BiomeRegistry.Biomes;
            for (int i = 0; i < biomes.Count; i++)
            {
                if (biomes[i].Id == TrackedBiomeId)
                {
                    def = biomes[i];
                    break;
                }
            }
            if (def == null && biomes.Count > 0)
            {
                def = biomes[0];
            }

            if (def == null) return;

            var diag = BiomeAnalyzerEngine.Diagnose(def, Main.LocalPlayer, Main.SceneMetrics);

            // 3. 绘制代表物块图标 (26x26)
            float iconSize = 26f;
            Vector2 iconPos = new Vector2(rect.X + 8, rect.Y + (rect.Height - iconSize) / 2f);
            DrawItemIcon(spriteBatch, def.IconItemType, iconPos, iconSize);

            // 4. 文字标题与状态
            float textX = iconPos.X + iconSize + 8;
            string titleText = def.DisplayName;
            string countText;
            Color countColor;

            if (diag.TargetThreshold > 0)
            {
                if (diag.IsActive)
                {
                    countText = $"{diag.CurrentTileCount}/{diag.TargetThreshold} (已激活)";
                    countColor = Color.LightGreen;
                }
                else
                {
                    countText = $"{diag.CurrentTileCount}/{diag.TargetThreshold} (-{diag.RemainingTiles})";
                    countColor = diag.RemainingTiles <= 30 ? Color.Yellow : Color.Orange;
                }
            }
            else
            {
                countText = diag.IsActive ? "已处于该环境" : (diag.HeightMet ? "高度符合" : "高度未满足");
                countColor = diag.IsActive ? Color.LightGreen : Color.LightSalmon;
            }

            // 绘制文字
            Terraria.Utils.DrawBorderStringFourWay(spriteBatch, FontAssets.MouseText.Value, titleText,
                textX, rect.Y + 6, Color.White, Color.Black, Vector2.Zero, 0.72f);

            Terraria.Utils.DrawBorderStringFourWay(spriteBatch, FontAssets.MouseText.Value, countText,
                textX, rect.Y + 22, countColor, Color.Black, Vector2.Zero, 0.65f);

            // 5. 纤细进度条 (宽 145, 高 5)
            float barW = 145f;
            float barH = 5f;
            float barX = textX;
            float barY = rect.Y + 38;
            Rectangle barBg = new Rectangle((int)barX, (int)barY, (int)barW, (int)barH);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, barBg, Color.Black * 0.6f);

            float fillPercent = MathHelper.Clamp(diag.Progress, 0f, 1f);
            if (fillPercent > 0)
            {
                Rectangle barFill = new Rectangle((int)barX, (int)barY, (int)(barW * fillPercent), (int)barH);
                spriteBatch.Draw(TextureAssets.MagicPixel.Value, barFill, def.ThemeColor);
            }

            // 6. 右侧小按钮：展开完整大窗口 [[]] 与 关闭追踪 [X]
            Rectangle expandBtn = new Rectangle(rect.Right - 36, rect.Y + 6, 14, 14);
            Rectangle closeBtn = new Rectangle(rect.Right - 18, rect.Y + 6, 14, 14);

            bool hoverExpand = expandBtn.Contains(Main.mouseX, Main.mouseY);
            bool hoverClose = closeBtn.Contains(Main.mouseX, Main.mouseY);

            Terraria.Utils.DrawBorderStringFourWay(spriteBatch, FontAssets.MouseText.Value, "[]",
                expandBtn.X - 1, expandBtn.Y - 2, hoverExpand ? Color.Yellow : Color.LightCyan, Color.Black, Vector2.Zero, 0.65f);

            Terraria.Utils.DrawBorderStringFourWay(spriteBatch, FontAssets.MouseText.Value, "X",
                closeBtn.X, closeBtn.Y - 2, hoverClose ? Color.Red : Color.White, Color.Black, Vector2.Zero, 0.65f);

            if (hoverExpand)
            {
                Main.LocalPlayer.mouseInterface = true;
                Main.instance.MouseText("点击还原展开为完整环境分析窗口");
                if (Main.mouseLeft && Main.mouseLeftRelease)
                {
                    SoundEngine.PlaySound(SoundID.MenuOpen);
                    BiomeAnalyzerManager.ExpandToWindow();
                    Main.mouseLeftRelease = false;
                }
            }
            else if (hoverClose)
            {
                Main.LocalPlayer.mouseInterface = true;
                Main.instance.MouseText("关闭追踪悬浮条");
                if (Main.mouseLeft && Main.mouseLeftRelease)
                {
                    SoundEngine.PlaySound(SoundID.MenuClose);
                    IsVisible = false;
                    Main.mouseLeftRelease = false;
                }
            }
            else if (rect.Contains(Main.mouseX, Main.mouseY))
            {
                Main.LocalPlayer.mouseInterface = true;
                Main.instance.MouseText($"【{def.DisplayName}】追踪中 (按住鼠标左键或右键可拖拽移动)");
            }
        }

        private static void DrawItemIcon(SpriteBatch sb, int itemType, Vector2 pos, float targetSize)
        {
            if (itemType <= 0) return;
            Main.instance.LoadItem(itemType);
            Texture2D tex = TextureAssets.Item[itemType].Value;
            if (tex == null) return;

            Rectangle frame = (Main.itemAnimations[itemType] != null)
                ? Main.itemAnimations[itemType].GetFrame(tex)
                : tex.Frame();

            float maxSide = Math.Max(frame.Width, frame.Height);
            float scale = (maxSide > 0) ? targetSize / maxSide : 1f;
            Vector2 drawPos = pos + new Vector2((targetSize - frame.Width * scale) / 2f, (targetSize - frame.Height * scale) / 2f);

            sb.Draw(tex, drawPos, frame, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }
    }
}
