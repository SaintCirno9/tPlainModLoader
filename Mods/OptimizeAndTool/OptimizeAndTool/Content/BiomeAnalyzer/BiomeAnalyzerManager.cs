using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.UI;

namespace OptimizeAndTool.Content.BiomeAnalyzer
{
    /// <summary>
    /// 环境分析与切换指南总管理器
    /// Author: SaintCirno9
    /// </summary>
    public static class BiomeAnalyzerManager
    {
        private static BiomeAnalyzerWindow _window;
        private static BiomeTrackerHUD _hud;

        public static bool IsWindowOpen => _window != null && _window.IsOpen;
        public static bool IsHUDVisible => _hud != null && _hud.IsVisible;

        public static BiomeAnalyzerWindow Window => _window;
        public static BiomeTrackerHUD HUD => _hud;

        public static void Initialize()
        {
            BiomeAnalyzerKeybind.Initialize();

            if (_window == null)
            {
                _window = new BiomeAnalyzerWindow();
            }

            if (_hud == null)
            {
                _hud = new BiomeTrackerHUD();
            }
        }

        public static void ToggleWindow()
        {
            Initialize();

            if (_window.IsOpen)
            {
                _window.Close();
            }
            else
            {
                _hud.IsVisible = false;
                _window.Open(ModifyInterfaceLayers.ui_state);
            }
        }

        public static void CollapseToHUD(string biomeId)
        {
            Initialize();

            if (_window.IsOpen)
            {
                _window.Close();
            }

            _hud.TrackedBiomeId = biomeId;
            _hud.IsVisible = true;
        }

        public static void ExpandToWindow()
        {
            Initialize();

            _hud.IsVisible = false;
            _window.SelectBiome(_hud.TrackedBiomeId);
            _window.Open(ModifyInterfaceLayers.ui_state);
        }

        public static void Update(GameTime gameTime)
        {
            if (Main.gameMenu)
            {
                if (_window?.IsOpen == true) _window.Close();
                if (_hud != null) _hud.IsVisible = false;
                return;
            }

            Initialize();

            // 快捷键检测
            if (BiomeAnalyzerKeybind.ToggleKeybind?.JustPressed == true)
            {
                ToggleWindow();
            }

            // 窗口状态更新
            if (_window.IsOpen)
            {
                _window.Update(gameTime);
            }

            if (_hud.IsVisible)
            {
                _hud.Update(gameTime);
            }
        }

        public static void DrawUI(SpriteBatch spriteBatch)
        {
            if (Main.gameMenu) return;

            Initialize();

            // 1. 绘制物品栏右侧生态分析入口按钮
            if (Main.playerInventory && !Main.hideUI)
            {
                DrawInventoryButton(spriteBatch);
            }

            // 2. 绘制微缩追踪条
            if (_hud.IsVisible)
            {
                _hud.Draw(spriteBatch);
            }
        }

        /// <summary>
        /// 绘制位于主背包右侧合适位置的生态罗盘/分析器按钮
        /// </summary>
        private static void DrawInventoryButton(SpriteBatch sb)
        {
            // 按钮位置对齐 PotionSlots 药水槽（X=571, Y=105~203）正下方，并位于 Fargowiltas 属性按钮（Y=245）上方
            float btnX = 570f;
            float btnY = 210f;
            float btnSize = 32f;

            Rectangle btnRect = new Rectangle((int)btnX, (int)btnY, (int)btnSize, (int)btnSize);
            bool isHover = btnRect.Contains(Main.mouseX, Main.mouseY);

            Color bgColor = isHover ? new Color(60, 95, 170) : new Color(25, 36, 75) * 0.9f;
            Color borderColor = isHover ? Color.Gold : new Color(80, 110, 190);

            // 绘制按钮底座与边框
            sb.Draw(TextureAssets.MagicPixel.Value, btnRect, bgColor);
            DrawBorder(sb, btnRect, borderColor, 1);

            // 绘制地球仪/生态罗盘图标 (ItemID.WorldGlobe 4987 或 ItemID.Compass 393)
            int iconItemId = 4987;
            if (TextureAssets.Item[iconItemId] == null || !TextureAssets.Item[iconItemId].IsLoaded)
            {
                try { Main.instance.LoadItem(iconItemId); } catch { iconItemId = ItemID.Compass; }
            }

            DrawItemIcon(sb, iconItemId, new Vector2(btnX + 4, btnY + 4), 24f);

            if (isHover)
            {
                Main.LocalPlayer.mouseInterface = true;
                Main.instance.MouseText("环境分析与切换指南 (左键开启/关闭)");

                if (Main.mouseLeft && Main.mouseLeftRelease)
                {
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    ToggleWindow();
                    Main.mouseLeftRelease = false;
                }
            }
        }

        private static void DrawBorder(SpriteBatch sb, Rectangle rect, Color color, int thickness)
        {
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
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
