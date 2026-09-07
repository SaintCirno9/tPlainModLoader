using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using TPML.UI;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.UI;

namespace OptimizeAndTool.Content.BiomeAnalyzer
{
    /// <summary>
    /// 环境分析与切换条件指南主双栏窗口
    /// Author: SaintCirno9
    /// </summary>
    public class BiomeAnalyzerWindow : UIWindow
    {
        private string _selectedBiomeId = "Jungle";
        private int _selectedCategoryFilter = -1; // -1 表示全部
        private string _searchText = string.Empty;

        // 选项卡：0 = 环境指南与条件, 1 = 实时生态雷达与生物池
        private int _activeRightTab = 0;

        private float _scrollOffset = 0f;
        private float _maxScroll = 0f;
        private float _rightScrollOffset = 0f;
        private float _rightMaxScroll = 0f;
        private float _radarScrollOffset = 0f;
        private float _radarMaxScroll = 0f;

        private readonly List<BiomeDefinition> _filteredBiomes = new List<BiomeDefinition>();
        private bool _initializedPos = false;

        public string SelectedBiomeId => _selectedBiomeId;

        public BiomeAnalyzerWindow() : base("环境分析与切换条件指南", 740, 520)
        {
            BackgroundColor = new Color(18, 22, 46) * 0.96f;

            // 标题栏：一键居中按钮
            UIText ui_center = new UIText("[居中]");
            ui_center.Left.Set(-160, 1f);
            ui_center.Top.Set(10, 0f);
            ui_center.OnUpdate += _ => ui_center.TextColor = ui_center.IsMouseHovering ? Color.Gold : Color.LightSkyBlue;
            ui_center.OnLeftClick += (e, s) =>
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                ResetToCenter();
            };
            Append(ui_center);

            // 标题栏额外添加“追踪”按钮（使用安全字符避免缺字乱码）
            UIText ui_pin = new UIText("[+] 追踪");
            ui_pin.Left.Set(-90, 1f);
            ui_pin.Top.Set(10, 0f);
            ui_pin.OnUpdate += _ => ui_pin.TextColor = ui_pin.IsMouseHovering ? Color.Gold : Color.LightGoldenrodYellow;
            ui_pin.OnLeftClick += (e, s) =>
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                BiomeAnalyzerManager.CollapseToHUD(_selectedBiomeId);
            };
            Append(ui_pin);

            // 拖拽移动结束时自动落盘持久化
            OnMoved += () =>
            {
                SettingUI_player.BiomeAnalyzerPosX = Left.Pixels;
                SettingUI_player.BiomeAnalyzerPosY = Top.Pixels;
                SettingUI_player.SaveSetting();
            };
        }

        /// <summary>
        /// 恢复窗口到当前屏幕绝对居中位置并落盘保存
        /// </summary>
        public void ResetToCenter()
        {
            Left.Pixels = Math.Max(10f, (Main.screenWidth - Width.Pixels) / 2f);
            Top.Pixels = Math.Max(10f, (Main.screenHeight - Height.Pixels) / 2f);
            ClampToScreen();
            SettingUI_player.BiomeAnalyzerPosX = Left.Pixels;
            SettingUI_player.BiomeAnalyzerPosY = Top.Pixels;
            SettingUI_player.SaveSetting();
        }

        public void SelectBiome(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                _selectedBiomeId = id;
                _rightScrollOffset = 0f;
            }
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (!IsOpen) return;

            // 初次打开时加载持久化位置，未自定义或存在偏位脏数据时严格屏幕居中
            if (!_initializedPos)
            {
                bool isDirtyOldPos = SettingUI_player.BiomeAnalyzerPosX.HasValue &&
                                     Math.Abs(SettingUI_player.BiomeAnalyzerPosX.Value - 474f) < 2f &&
                                     SettingUI_player.BiomeAnalyzerPosY.HasValue &&
                                     Math.Abs(SettingUI_player.BiomeAnalyzerPosY.Value - 209f) < 2f;

                if (!isDirtyOldPos && SettingUI_player.BiomeAnalyzerPosX.HasValue && SettingUI_player.BiomeAnalyzerPosY.HasValue)
                {
                    Left.Pixels = SettingUI_player.BiomeAnalyzerPosX.Value;
                    Top.Pixels = SettingUI_player.BiomeAnalyzerPosY.Value;
                }
                else
                {
                    ResetToCenter();
                }
                _initializedPos = true;
            }

            // 过滤环境列表
            RefreshFilteredList();

            // 滚轮控制左侧与右侧面板
            if (IsMouseHovering)
            {
                Main.LocalPlayer.mouseInterface = true;

                int wheel = Terraria.GameInput.PlayerInput.ScrollWheelDelta / 120;
                if (wheel != 0)
                {
                    Rectangle leftArea = new Rectangle((int)Left.Pixels + 12, (int)Top.Pixels + 42, 225, (int)Height.Pixels - 54);
                    Rectangle rightArea = new Rectangle((int)Left.Pixels + 249, (int)Top.Pixels + 42, (int)Width.Pixels - 261, (int)Height.Pixels - 54);

                    if (leftArea.Contains(Main.mouseX, Main.mouseY))
                    {
                        _scrollOffset -= wheel * 36f;
                        _scrollOffset = MathHelper.Clamp(_scrollOffset, 0f, Math.Max(0f, _maxScroll));
                    }
                    else if (rightArea.Contains(Main.mouseX, Main.mouseY))
                    {
                        if (_activeRightTab == 0)
                        {
                            _rightScrollOffset -= wheel * 32f;
                            _rightScrollOffset = MathHelper.Clamp(_rightScrollOffset, 0f, Math.Max(0f, _rightMaxScroll));
                        }
                        else
                        {
                            _radarScrollOffset -= wheel * 40f;
                            _radarScrollOffset = MathHelper.Clamp(_radarScrollOffset, 0f, Math.Max(0f, _radarMaxScroll));
                        }
                    }
                }
            }
        }

        private void RefreshFilteredList()
        {
            _filteredBiomes.Clear();
            var all = BiomeRegistry.Biomes;

            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i];
                if (_selectedCategoryFilter >= 0 && (int)b.Category != _selectedCategoryFilter)
                    continue;

                if (!string.IsNullOrEmpty(_searchText) && !b.DisplayName.Contains(_searchText))
                    continue;

                _filteredBiomes.Add(b);
            }

            float totalH = _filteredBiomes.Count * 40f;
            float visibleH = Height.Pixels - 120f;
            _maxScroll = Math.Max(0f, totalH - visibleH);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            if (!IsOpen) return;

            base.DrawSelf(spriteBatch);

            CalculatedStyle dim = GetDimensions();
            Rectangle clientRect = dim.ToRectangle();

            // 区域划分：左栏 225px，右栏自适应
            float leftW = 225f;
            float pad = 12f;
            float topY = clientRect.Y + 42f;
            float contentH = clientRect.Height - 54f;

            Rectangle leftRect = new Rectangle((int)(clientRect.X + pad), (int)topY, (int)leftW, (int)contentH);
            Rectangle rightRect = new Rectangle((int)(leftRect.Right + pad), (int)topY, (int)(clientRect.Width - leftW - pad * 3), (int)contentH);

            // 绘制左栏背景
            Terraria.Utils.DrawInvBG(spriteBatch, leftRect, new Color(12, 16, 36) * 0.90f);

            // 绘制右栏背景
            Terraria.Utils.DrawInvBG(spriteBatch, rightRect, new Color(14, 18, 40) * 0.90f);

            // 绘制左栏内容
            DrawLeftPanel(spriteBatch, leftRect);

            // 绘制右栏顶部选项卡
            Rectangle tabArea = new Rectangle(rightRect.X, rightRect.Y, rightRect.Width, 34);
            DrawRightTabs(spriteBatch, tabArea);

            // 绘制右栏主体内容（Tab 0: 环境指南, Tab 1: 实时生态雷达）
            Rectangle contentArea = new Rectangle(rightRect.X, rightRect.Y + 36, rightRect.Width, rightRect.Height - 40);
            if (_activeRightTab == 0)
            {
                DrawRightPanel_Guide(spriteBatch, contentArea);
            }
            else
            {
                DrawRightPanel_Radar(spriteBatch, contentArea);
            }
        }

        #region 左栏绘制：分类与环境列表

        private void DrawLeftPanel(SpriteBatch sb, Rectangle area)
        {
            float curY = area.Y + 6;

            // 1. 分类 Tab 按钮 (全部, 地表, 感染, 地下, 特殊)
            string[] tabs = { "全部", "地表", "感染", "地下", "特殊" };
            int[] catMap = { -1, 0, 1, 2, 3 };
            float tabW = (area.Width - 14f) / tabs.Length;
            float tabH = 22f;

            for (int i = 0; i < tabs.Length; i++)
            {
                Rectangle tabRect = new Rectangle((int)(area.X + 7 + i * tabW), (int)curY, (int)tabW - 2, (int)tabH);
                bool isSelected = (_selectedCategoryFilter == catMap[i]);
                bool isHover = tabRect.Contains(Main.mouseX, Main.mouseY);

                Color tabBg = isSelected ? new Color(55, 85, 175) : (isHover ? new Color(38, 52, 105) : new Color(22, 28, 58));
                sb.Draw(TextureAssets.MagicPixel.Value, tabRect, tabBg);

                if (isSelected)
                {
                    DrawBorder(sb, tabRect, Color.Gold, 1);
                }

                Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, tabs[i],
                    tabRect.X + (tabRect.Width - FontAssets.MouseText.Value.MeasureString(tabs[i]).X * 0.68f) / 2f,
                    tabRect.Y + 3, isSelected ? Color.Yellow : Color.White, Color.Black, Vector2.Zero, 0.68f);

                if (isHover && Main.mouseLeft && Main.mouseLeftRelease)
                {
                    _selectedCategoryFilter = catMap[i];
                    _scrollOffset = 0f;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    Main.mouseLeftRelease = false;
                }
            }

            curY += tabH + 6;

            // 2. 环境列表视图（带裁剪区）
            Rectangle listArea = new Rectangle(area.X + 4, (int)curY, area.Width - 8, (int)(area.Bottom - curY - 6));
            RasterizerState prevRaster = sb.GraphicsDevice.RasterizerState;
            Rectangle prevScissor = sb.GraphicsDevice.ScissorRectangle;

            try
            {
                sb.End();
                Rectangle scissor = Rectangle.Intersect(new Rectangle(
                    (int)(listArea.X * Main.UIScale),
                    (int)(listArea.Y * Main.UIScale),
                    (int)(listArea.Width * Main.UIScale),
                    (int)(listArea.Height * Main.UIScale)), sb.GraphicsDevice.Viewport.Bounds);

                sb.GraphicsDevice.ScissorRectangle = scissor;
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                    new RasterizerState { CullMode = CullMode.None, ScissorTestEnable = true }, null, Main.UIScaleMatrix);

                float itemH = 38f;
                float startY = listArea.Y - _scrollOffset;

                for (int i = 0; i < _filteredBiomes.Count; i++)
                {
                    var b = _filteredBiomes[i];
                    Rectangle itemRect = new Rectangle(listArea.X + 2, (int)(startY + i * itemH), listArea.Width - 4, (int)itemH - 3);

                    if (itemRect.Bottom < listArea.Y || itemRect.Y > listArea.Bottom)
                        continue;

                    bool isSelected = (b.Id == _selectedBiomeId);
                    bool isHover = itemRect.Contains(Main.mouseX, Main.mouseY) && listArea.Contains(Main.mouseX, Main.mouseY);

                    // 状态诊断
                    var diag = BiomeAnalyzerEngine.Diagnose(b, Main.LocalPlayer, Main.SceneMetrics);

                    Color itemBg = isSelected
                        ? new Color(45, 70, 140) * 0.95f
                        : (isHover ? new Color(30, 42, 85) * 0.88f : new Color(16, 22, 45) * 0.72f);

                    sb.Draw(TextureAssets.MagicPixel.Value, itemRect, itemBg);
                    if (isSelected)
                    {
                        DrawBorder(sb, itemRect, Color.LightSkyBlue, 1);
                    }

                    // 图标 (22x22)
                    Vector2 iconPos = new Vector2(itemRect.X + 6, itemRect.Y + (itemH - 26f) / 2f);
                    DrawItemIcon(sb, b.IconItemType, iconPos, 22f);

                    // 环境名称
                    float nameX = iconPos.X + 28f;
                    Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, b.DisplayName,
                        nameX, itemRect.Y + 4, isSelected ? Color.Gold : Color.White, Color.Black, Vector2.Zero, 0.68f);

                    // 状态指示（统一右对齐，极具秩序感）
                    string statusStr;
                    Color statusColor;
                    if (diag.IsActive)
                    {
                        statusStr = "● 活跃";
                        statusColor = Color.LightGreen;
                    }
                    else if (diag.TargetThreshold > 0)
                    {
                        statusStr = $"{diag.CurrentTileCount}/{diag.TargetThreshold}";
                        statusColor = (diag.CurrentTileCount > 0) ? Color.LightSkyBlue : Color.Gray;
                    }
                    else
                    {
                        statusStr = diag.HeightMet ? "高度达标" : "未达标";
                        statusColor = diag.HeightMet ? Color.LightSkyBlue : Color.DimGray;
                    }

                    Vector2 statusSize = FontAssets.MouseText.Value.MeasureString(statusStr) * 0.58f;
                    Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, statusStr,
                        itemRect.Right - 8 - statusSize.X, itemRect.Y + 19, statusColor, Color.Black, Vector2.Zero, 0.58f);

                    // 点击切换选中
                    if (isHover && Main.mouseLeft && Main.mouseLeftRelease)
                    {
                        _selectedBiomeId = b.Id;
                        SoundEngine.PlaySound(SoundID.MenuTick);
                        Main.mouseLeftRelease = false;
                    }
                }
            }
            finally
            {
                sb.End();
                sb.GraphicsDevice.ScissorRectangle = prevScissor;
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                    prevRaster, null, Main.UIScaleMatrix);
            }
        }

        #endregion

        #region 右栏顶部选项卡切换 (Tabs)

        private void DrawRightTabs(SpriteBatch sb, Rectangle area)
        {
            string[] tabNames = { "✦ 环境切换指南", "◎ 实时生态雷达" };
            float tabW = 160f;
            float tabH = 25f;
            float startX = area.X + 12f;
            float curY = area.Y + 6f;

            for (int i = 0; i < tabNames.Length; i++)
            {
                Rectangle tabRect = new Rectangle((int)(startX + i * (tabW + 8f)), (int)curY, (int)tabW, (int)tabH);
                bool isSelected = (_activeRightTab == i);
                bool isHover = tabRect.Contains(Main.mouseX, Main.mouseY);

                Color bg = isSelected
                    ? new Color(50, 75, 150) * 0.95f
                    : (isHover ? new Color(32, 45, 90) * 0.85f : new Color(18, 24, 48) * 0.75f);

                sb.Draw(TextureAssets.MagicPixel.Value, tabRect, bg);

                if (isSelected)
                {
                    DrawBorder(sb, tabRect, Color.Gold, 1);
                    // 底部高亮条
                    Rectangle bottomLine = new Rectangle(tabRect.X, tabRect.Bottom - 2, tabRect.Width, 2);
                    sb.Draw(TextureAssets.MagicPixel.Value, bottomLine, Color.Gold);
                }
                else
                {
                    DrawBorder(sb, tabRect, new Color(40, 55, 105), 1);
                }

                Vector2 textSize = FontAssets.MouseText.Value.MeasureString(tabNames[i]) * 0.72f;
                Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, tabNames[i],
                    tabRect.X + (tabRect.Width - textSize.X) / 2f,
                    tabRect.Y + 4, isSelected ? Color.Gold : Color.White, Color.Black, Vector2.Zero, 0.72f);

                if (isHover && Main.mouseLeft && Main.mouseLeftRelease)
                {
                    _activeRightTab = i;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    Main.mouseLeftRelease = false;
                }
            }
        }

        #endregion

        #region 右栏 Tab 0：环境指南与切换条件

        private void DrawRightPanel_Guide(SpriteBatch sb, Rectangle area)
        {
            float curY = area.Y + 2;
            float padX = area.X + 12;
            float rightW = area.Width - 24;

            Player player = Main.LocalPlayer;
            SceneMetrics metrics = Main.SceneMetrics;

            // ================= 1. 当前所在复合环境摘要卡片 =================
            string depthText = BiomeAnalyzerEngine.GetDepthText(player);
            var buffs = BiomeAnalyzerEngine.GetNearbyBuffFacilities(metrics);
            string buffSummary = buffs.Count > 0 ? string.Join(", ", buffs) : "无特殊增益装置";
            string fullFacilityText = $"{depthText}  |  设施: {buffSummary}";

            float textWrapW = rightW - 16;
            List<string> facilityLines = UIWordWrap.WrapText(FontAssets.MouseText.Value, fullFacilityText, textWrapW, 0.60f);
            int topBoxH = Math.Max(74, 46 + facilityLines.Count * 15 + 4);

            Rectangle topBox = new Rectangle((int)padX, (int)curY, (int)rightW, topBoxH);
            sb.Draw(TextureAssets.MagicPixel.Value, topBox, new Color(10, 14, 28) * 0.75f);
            DrawBorder(sb, topBox, new Color(45, 60, 110), 1);

            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "当前所在环境与位置：",
                topBox.X + 8, topBox.Y + 6, Color.LightCyan, Color.Black, Vector2.Zero, 0.72f);

            var activeBiomes = BiomeAnalyzerEngine.GetActiveBiomes(player, metrics);
            float badgeX = topBox.X + 8;
            float badgeY = topBox.Y + 26;

            if (activeBiomes.Count == 0)
            {
                Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "[常规中立地带]",
                    badgeX, badgeY, Color.Silver, Color.Black, Vector2.Zero, 0.65f);
            }
            else
            {
                for (int i = 0; i < activeBiomes.Count; i++)
                {
                    var ab = activeBiomes[i];
                    string badgeText = ab.DisplayName.Split(' ')[0];
                    Vector2 bSize = FontAssets.MouseText.Value.MeasureString(badgeText) * 0.62f;
                    Rectangle badgeRect = new Rectangle((int)badgeX, (int)badgeY, (int)bSize.X + 10, 18);

                    sb.Draw(TextureAssets.MagicPixel.Value, badgeRect, ab.ThemeColor * 0.35f);
                    DrawBorder(sb, badgeRect, ab.ThemeColor, 1);

                    Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, badgeText,
                        badgeRect.X + 5, badgeRect.Y + 2, Color.White, Color.Black, Vector2.Zero, 0.62f);

                    badgeX += badgeRect.Width + 6;
                    if (badgeX + 60 > topBox.Right) break;
                }
            }

            UIWordWrap.DrawBorderStringWrapped(
                sb, FontAssets.MouseText.Value, fullFacilityText,
                topBox.X + 8, topBox.Y + 48, Color.LightGoldenrodYellow, Color.Black,
                textWrapW, 0.60f, 15f);

            curY += topBox.Height + 8;

            // ================= 2. 选中目标环境达成诊断卡 =================
            BiomeDefinition targetDef = null;
            var biomes = BiomeRegistry.Biomes;
            for (int i = 0; i < biomes.Count; i++)
            {
                if (biomes[i].Id == _selectedBiomeId)
                {
                    targetDef = biomes[i];
                    break;
                }
            }
            if (targetDef == null && biomes.Count > 0) targetDef = biomes[0];
            if (targetDef == null) return;

            var diag = BiomeAnalyzerEngine.Diagnose(targetDef, player, metrics);

            Rectangle diagBox = new Rectangle((int)padX, (int)curY, (int)rightW, (int)(area.Bottom - curY - 6));
            sb.Draw(TextureAssets.MagicPixel.Value, diagBox, new Color(10, 14, 28) * 0.75f);
            DrawBorder(sb, diagBox, new Color(45, 60, 110), 1);

            float dY = diagBox.Y + 10;

            // 标题图标 (32x32) 与环境大名
            DrawItemIcon(sb, targetDef.IconItemType, new Vector2(diagBox.X + 10, dY), 32f);

            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, targetDef.DisplayName,
                diagBox.X + 50, dY + 4, Color.White, Color.Black, Vector2.Zero, 0.9f);

            // 激活状态徽章
            string activeBadge = diag.IsActive ? "【环境已激活】" : "【条件未满足】";
            Color activeColor = diag.IsActive ? Color.LightGreen : new Color(255, 100, 100);
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, activeBadge,
                diagBox.Right - 115, dY + 6, activeColor, Color.Black, Vector2.Zero, 0.7f);

            dY += 38;

            // 进度条组件
            float barW = diagBox.Width - 24;
            float barH = 22f;
            Rectangle barRect = new Rectangle((int)(diagBox.X + 12), (int)dY, (int)barW, (int)barH);

            sb.Draw(TextureAssets.MagicPixel.Value, barRect, Color.Black * 0.7f);
            DrawBorder(sb, barRect, Color.Gray, 1);

            float p = MathHelper.Clamp(diag.Progress, 0f, 1f);
            if (p > 0)
            {
                Rectangle fill = new Rectangle(barRect.X + 1, barRect.Y + 1, (int)((barRect.Width - 2) * p), barRect.Height - 2);
                sb.Draw(TextureAssets.MagicPixel.Value, fill, targetDef.ThemeColor * 0.85f);
            }

            string barText;
            if (diag.TargetThreshold > 0)
            {
                barText = diag.IsActive
                    ? $"感应方块: {diag.CurrentTileCount} / 需求: {diag.TargetThreshold} (达标 100%)"
                    : $"感应方块: {diag.CurrentTileCount} / 需求: {diag.TargetThreshold} (还差 {diag.RemainingTiles} 块) [{(p * 100f):F1}%]";
            }
            else
            {
                barText = diag.IsActive ? "状态达标 (100%)" : "需要满足高度或特殊条件";
            }

            Vector2 textSize = FontAssets.MouseText.Value.MeasureString(barText) * 0.68f;
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, barText,
                barRect.X + (barRect.Width - textSize.X) / 2f, barRect.Y + 3, Color.White, Color.Black, Vector2.Zero, 0.68f);

            dY += barH + 10;

            // 下部可滚动内容区域（带 Scissor 裁剪）
            Rectangle scrollArea = new Rectangle(diagBox.X + 8, (int)dY, diagBox.Width - 16, (int)(diagBox.Bottom - dY - 8));

            RasterizerState prevRaster = sb.GraphicsDevice.RasterizerState;
            Rectangle prevScissor = sb.GraphicsDevice.ScissorRectangle;

            try
            {
                sb.End();
                Rectangle scissor = Rectangle.Intersect(new Rectangle(
                    (int)(scrollArea.X * Main.UIScale),
                    (int)(scrollArea.Y * Main.UIScale),
                    (int)(scrollArea.Width * Main.UIScale),
                    (int)(scrollArea.Height * Main.UIScale)), sb.GraphicsDevice.Viewport.Bounds);

                sb.GraphicsDevice.ScissorRectangle = scissor;
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                    new RasterizerState { CullMode = CullMode.None, ScissorTestEnable = true }, null, Main.UIScaleMatrix);

                float contentY = scrollArea.Y - _rightScrollOffset;
                float wrapW = scrollArea.Width - 20;

                // 达成条件标题
                Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "达成条件与环境约束：",
                    scrollArea.X + 4, contentY, Color.LightSkyBlue, Color.Black, Vector2.Zero, 0.72f);
                contentY += 20;

                // 检查项 1：方块数量
                if (diag.TargetThreshold > 0)
                {
                    bool countOk = diag.CurrentTileCount >= diag.TargetThreshold;
                    string line = $"{(countOk ? "✓" : "✗")} 方块数量: 当前 {diag.CurrentTileCount} / 需求 {diag.TargetThreshold} 块 {(countOk ? "" : $"(差 {diag.RemainingTiles} 块)")}";
                    float hLine = UIWordWrap.DrawBorderStringWrapped(
                        sb, FontAssets.MouseText.Value, line,
                        scrollArea.X + 8, contentY, countOk ? Color.LightGreen : Color.LightSalmon, Color.Black,
                        wrapW, 0.65f, 16f);
                    contentY += hLine + 4;
                }

                // 检查项 2：高度要求
                bool hOk = diag.HeightMet;
                string hLineStr = $"{(hOk ? "✓" : "✗")} 高度限制: {targetDef.HeightRequirementText} {(hOk ? "(当前符合)" : "(当前不符合)")}";
                float hHeight = UIWordWrap.DrawBorderStringWrapped(
                    sb, FontAssets.MouseText.Value, hLineStr,
                    scrollArea.X + 8, contentY, hOk ? Color.LightGreen : Color.Orange, Color.Black,
                    wrapW, 0.65f, 16f);
                contentY += hHeight + 4;

                // 检查项 3：特殊附加条件
                for (int i = 0; i < diag.SpecialConditions.Count; i++)
                {
                    var cond = diag.SpecialConditions[i];
                    string sLine = $"{(cond.Met ? "✓" : "✗")} {cond.Requirement}";
                    float sH = UIWordWrap.DrawBorderStringWrapped(
                        sb, FontAssets.MouseText.Value, sLine,
                        scrollArea.X + 8, contentY, cond.Met ? Color.LightGreen : Color.LightSalmon, Color.Black,
                        wrapW, 0.65f, 16f);
                    contentY += sH + 4;
                }

                // 检查项 4：冲突与抵消说明
                if (targetDef.ConflictNotes.Count > 0)
                {
                    contentY += 2;
                    for (int i = 0; i < targetDef.ConflictNotes.Count; i++)
                    {
                        string noteLine = $"[!] {targetDef.ConflictNotes[i]}";
                        float nH = UIWordWrap.DrawBorderStringWrapped(
                            sb, FontAssets.MouseText.Value, noteLine,
                            scrollArea.X + 8, contentY, Color.Goldenrod, Color.Black,
                            wrapW, 0.62f, 16f);
                        contentY += nH + 4;
                    }
                }

                // 3. 推荐有效方块参考栏
                if (targetDef.RecommendedTiles.Count > 0)
                {
                    contentY += 6;
                    Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "推荐铺设方块（悬停查看）：",
                        scrollArea.X + 4, contentY, Color.LightSkyBlue, Color.Black, Vector2.Zero, 0.72f);
                    contentY += 22;

                    float tileSlotX = scrollArea.X + 8;
                    for (int i = 0; i < targetDef.RecommendedTiles.Count; i++)
                    {
                        var rec = targetDef.RecommendedTiles[i];
                        Rectangle slotRect = new Rectangle((int)tileSlotX, (int)contentY, 32, 32);

                        bool slotHover = slotRect.Contains(Main.mouseX, Main.mouseY) && scrollArea.Contains(Main.mouseX, Main.mouseY);
                        sb.Draw(TextureAssets.MagicPixel.Value, slotRect, slotHover ? new Color(60, 80, 140) : new Color(25, 35, 70));
                        DrawBorder(sb, slotRect, slotHover ? Color.Gold : Color.Gray, 1);

                        DrawItemIcon(sb, rec.ItemType, new Vector2(slotRect.X + 4, slotRect.Y + 4), 24f);

                        if (slotHover)
                        {
                            Main.instance.MouseText($"{rec.DisplayName}\n{rec.Description}");
                        }

                        tileSlotX += 38f;
                    }
                    contentY += 38f;
                }

                float totalContentH = (contentY + _rightScrollOffset) - scrollArea.Y;
                _rightMaxScroll = Math.Max(0f, totalContentH - scrollArea.Height);
            }
            finally
            {
                sb.End();
                sb.GraphicsDevice.ScissorRectangle = prevScissor;
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                    prevRaster, null, Main.UIScaleMatrix);
            }

            if (_rightMaxScroll > 0f)
            {
                float scrollBarH = Math.Max(20f, scrollArea.Height * (scrollArea.Height / (_rightMaxScroll + scrollArea.Height)));
                float scrollBarY = scrollArea.Y + (_rightScrollOffset / _rightMaxScroll) * (scrollArea.Height - scrollBarH);
                Rectangle scrollBarRect = new Rectangle(scrollArea.Right - 5, (int)scrollBarY, 4, (int)scrollBarH);
                sb.Draw(TextureAssets.MagicPixel.Value, scrollBarRect, Color.White * 0.4f);
            }
        }

        #endregion

        #region 右栏 Tab 1：实时生态雷达与全量生物池

        private void DrawRightPanel_Radar(SpriteBatch sb, Rectangle area)
        {
            float curY = area.Y + 2;
            float padX = area.X + 12;
            float rightW = area.Width - 24;

            Player player = Main.LocalPlayer;
            SceneMetrics metrics = Main.SceneMetrics;

            // 获取实时刷怪率与怪数数据
            var radarData = BiomeSpawnRadarEngine.GetSpawnRateRadar(player, metrics);

            // ================= 1. 顶部三联实时刷怪仪表盘 =================
            float cardGap = 8f;
            float cardW = (rightW - cardGap * 2) / 3f;
            float cardH = 72f;

            // 卡片 1：刷怪判定周期
            Rectangle card1 = new Rectangle((int)padX, (int)curY, (int)cardW, (int)cardH);
            sb.Draw(TextureAssets.MagicPixel.Value, card1, new Color(10, 14, 28) * 0.75f);
            DrawBorder(sb, card1, new Color(45, 60, 110), 1);
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "刷怪判定周期",
                card1.X + 8, card1.Y + 5, Color.LightCyan, Color.Black, Vector2.Zero, 0.65f);
            string intervalStr = $"{radarData.IntervalSeconds:F1}s / 次";
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, intervalStr,
                card1.X + 8, card1.Y + 22, Color.LightGreen, Color.Black, Vector2.Zero, 0.88f);
            string expStr = $"期望: ~{radarData.ExpectedPerMinute:F1} 次/分";
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, expStr,
                card1.X + 8, card1.Y + 48, Color.LightYellow, Color.Black, Vector2.Zero, 0.58f);

            // 卡片 2：周围怪数与上限
            Rectangle card2 = new Rectangle((int)(card1.Right + cardGap), (int)curY, (int)cardW, (int)cardH);
            sb.Draw(TextureAssets.MagicPixel.Value, card2, new Color(10, 14, 28) * 0.75f);
            DrawBorder(sb, card2, new Color(45, 60, 110), 1);
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "周围怪数 / 上限",
                card2.X + 8, card2.Y + 5, Color.LightCyan, Color.Black, Vector2.Zero, 0.65f);
            string mobCountStr = $"{radarData.CurrentNearby} / {radarData.MaxSpawns} 只";
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, mobCountStr,
                card2.X + 8, card2.Y + 22, Color.LightSkyBlue, Color.Black, Vector2.Zero, 0.88f);

            // 微型进度条
            float densityRatio = MathHelper.Clamp((float)radarData.CurrentNearby / Math.Max(1, radarData.MaxSpawns), 0f, 1f);
            Rectangle densityBar = new Rectangle(card2.X + 8, card2.Y + 49, (int)(card2.Width - 16), 8);
            sb.Draw(TextureAssets.MagicPixel.Value, densityBar, Color.Black * 0.6f);
            DrawBorder(sb, densityBar, Color.Gray * 0.5f, 1);
            if (densityRatio > 0f)
            {
                Rectangle densityFill = new Rectangle(densityBar.X + 1, densityBar.Y + 1, (int)((densityBar.Width - 2) * densityRatio), densityBar.Height - 2);
                Color barCol = densityRatio > 0.8f ? Color.OrangeRed : (densityRatio > 0.5f ? Color.Gold : Color.LightSkyBlue);
                sb.Draw(TextureAssets.MagicPixel.Value, densityFill, barCol);
            }

            // 卡片 3：综合加成倍率
            Rectangle card3 = new Rectangle((int)(card2.Right + cardGap), (int)curY, (int)cardW, (int)cardH);
            sb.Draw(TextureAssets.MagicPixel.Value, card3, new Color(10, 14, 28) * 0.75f);
            DrawBorder(sb, card3, new Color(45, 60, 110), 1);
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "综合加成倍率",
                card3.X + 8, card3.Y + 5, Color.LightCyan, Color.Black, Vector2.Zero, 0.65f);
            string multStr = $"{radarData.Multiplier:F2}x 速率";
            Color multCol = radarData.Multiplier > 1.2f ? Color.Orange : (radarData.Multiplier < 0.8f ? Color.LightGreen : Color.White);
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, multStr,
                card3.X + 8, card3.Y + 22, multCol, Color.Black, Vector2.Zero, 0.88f);

            string buffBrief = radarData.ActiveBuffs.Count > 0 ? string.Join(", ", radarData.ActiveBuffs) : "常态无特殊加成";
            if (buffBrief.Length > 16) buffBrief = buffBrief.Substring(0, 15) + "..";
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, buffBrief,
                card3.X + 8, card3.Y + 48, Color.Goldenrod, Color.Black, Vector2.Zero, 0.58f);

            curY += cardH + 6;

            // ================= 1.5 刷怪平台物块构成与落脚点实况 =================
            Rectangle platformBar = new Rectangle((int)padX, (int)curY, (int)rightW, 24);
            sb.Draw(TextureAssets.MagicPixel.Value, platformBar, new Color(10, 14, 28) * 0.75f);
            DrawBorder(sb, platformBar, new Color(45, 60, 110), 1);

            var tileDist = radarData.TileDistribution;
            if (tileDist != null && tileDist.TotalValidPoints > 0)
            {
                float tagX = platformBar.X + 8;
                Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "刷怪面构成:",
                    tagX, platformBar.Y + 4, Color.LightSkyBlue, Color.Black, Vector2.Zero, 0.62f);
                tagX += 70f;

                for (int t = 0; t < tileDist.TopCategories.Count; t++)
                {
                    var topItem = tileDist.TopCategories[t];
                    string catStr = $"{topItem.Name} {topItem.Percent:F0}%";
                    Vector2 strSize = FontAssets.MouseText.Value.MeasureString(catStr) * 0.58f;
                    Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, catStr,
                        tagX, platformBar.Y + 4, topItem.Col, Color.Black, Vector2.Zero, 0.58f);
                    tagX += strSize.X + 12f;
                    if (t < tileDist.TopCategories.Count - 1 && tagX < platformBar.Right - 140)
                    {
                        Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "·",
                            tagX - 6, platformBar.Y + 4, Color.Gray * 0.8f, Color.Black, Vector2.Zero, 0.58f);
                    }
                }

                string pointsStr = $"🎯 有效刷怪面: {tileDist.TotalValidPoints} 格";
                Vector2 ptsSize = FontAssets.MouseText.Value.MeasureString(pointsStr) * 0.58f;
                Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, pointsStr,
                    platformBar.Right - ptsSize.X - 8, platformBar.Y + 4, Color.LightGreen, Color.Black, Vector2.Zero, 0.58f);
            }
            else
            {
                Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "⚠️ 周围 168x94 刷怪带未检测到有效实体刷怪面 (当前实际刷怪率为 0)",
                    platformBar.X + 8, platformBar.Y + 4, Color.OrangeRed, Color.Black, Vector2.Zero, 0.62f);
            }

            curY += 24 + 6;

            // ================= 2. 纯扁平全量生物池网格 =================
            var mobPool = BiomeSpawnRadarEngine.GetSpawnMobPool(player, metrics);

            Rectangle gridBox = new Rectangle((int)padX, (int)curY, (int)rightW, (int)(area.Bottom - curY - 6));
            sb.Draw(TextureAssets.MagicPixel.Value, gridBox, new Color(10, 14, 28) * 0.75f);
            DrawBorder(sb, gridBox, new Color(45, 60, 110), 1);

            // 标题说明
            string gridTitle = $"当前脚下可能生成的生物（共 {mobPool.Count} 种，含物块感知与加权概率）：";
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, gridTitle,
                gridBox.X + 10, gridBox.Y + 6, Color.LightSkyBlue, Color.Black, Vector2.Zero, 0.70f);

            Rectangle scrollArea = new Rectangle(gridBox.X + 6, gridBox.Y + 28, gridBox.Width - 12, gridBox.Height - 34);

            RasterizerState prevRaster = sb.GraphicsDevice.RasterizerState;
            Rectangle prevScissor = sb.GraphicsDevice.ScissorRectangle;

            BiomeSpawnMobInfo hoveredMob = null;

            try
            {
                sb.End();
                Rectangle scissor = Rectangle.Intersect(new Rectangle(
                    (int)(scrollArea.X * Main.UIScale),
                    (int)(scrollArea.Y * Main.UIScale),
                    (int)(scrollArea.Width * Main.UIScale),
                    (int)(scrollArea.Height * Main.UIScale)), sb.GraphicsDevice.Viewport.Bounds);

                sb.GraphicsDevice.ScissorRectangle = scissor;
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                    new RasterizerState { CullMode = CullMode.None, ScissorTestEnable = true }, null, Main.UIScaleMatrix);

                int cols = 6;
                float slotGap = 6f;
                float slotW = (scrollArea.Width - 12f - slotGap * (cols - 1)) / cols; // 约 72px
                float slotH = 84f;

                int totalRows = (int)Math.Ceiling((double)mobPool.Count / cols);
                float totalH = totalRows * (slotH + slotGap);
                _radarMaxScroll = Math.Max(0f, totalH - scrollArea.Height + 8f);

                float startY = scrollArea.Y - _radarScrollOffset;

                for (int i = 0; i < mobPool.Count; i++)
                {
                    var mob = mobPool[i];
                    int col = i % cols;
                    int row = i / cols;

                    float slotX = scrollArea.X + 4 + col * (slotW + slotGap);
                    float slotY = startY + row * (slotH + slotGap);
                    Rectangle slotRect = new Rectangle((int)slotX, (int)slotY, (int)slotW, (int)slotH);

                    if (slotRect.Bottom < scrollArea.Y || slotRect.Y > scrollArea.Bottom)
                        continue;

                    bool isHover = slotRect.Contains(Main.mouseX, Main.mouseY) && scrollArea.Contains(Main.mouseX, Main.mouseY);
                    if (isHover) hoveredMob = mob;

                    // 背景与边框（无有效方块的生物置灰）
                    Color slotBg;
                    Color borderCol;
                    if (!mob.HasValidTile)
                    {
                        slotBg = isHover ? new Color(32, 20, 24) * 0.85f : new Color(14, 16, 24) * 0.45f;
                        borderCol = isHover ? Color.OrangeRed : (Color.DarkRed * 0.55f);
                    }
                    else
                    {
                        slotBg = isHover ? new Color(42, 58, 120) * 0.90f : new Color(18, 24, 52) * 0.75f;
                        borderCol = isHover ? Color.Gold : (mob.RarityColor * 0.85f);
                    }

                    sb.Draw(TextureAssets.MagicPixel.Value, slotRect, slotBg);
                    DrawBorder(sb, slotRect, borderCol, 1);

                    // 绘制 NPC 头像 (40x40 居中，无方块时灰度半透明)
                    Vector2 iconCenter = new Vector2(slotRect.X + slotRect.Width / 2f, slotRect.Y + 22);
                    Color iconCol = mob.HasValidTile ? Color.White : (Color.Gray * 0.40f);
                    DrawNpcIcon(sb, mob.NpcType, iconCenter, 38f, iconCol);

                    // 绘制右上角角标
                    if (!mob.HasValidTile)
                    {
                        Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "✕",
                            slotRect.Right - 12, slotRect.Y + 2, Color.OrangeRed, Color.Black, Vector2.Zero, 0.55f);
                    }
                    else if (mob.IsRare)
                    {
                        Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "★",
                            slotRect.Right - 12, slotRect.Y + 2, Color.Gold, Color.Black, Vector2.Zero, 0.60f);
                    }
                    else if (mob.IsCritter)
                    {
                        Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, "✿",
                            slotRect.Right - 12, slotRect.Y + 2, Color.LightCyan, Color.Black, Vector2.Zero, 0.60f);
                    }

                    // 绘制生物名称
                    string dName = mob.DisplayName;
                    if (dName.Length > 5) dName = dName.Substring(0, 4) + "..";
                    Vector2 nameSize = FontAssets.MouseText.Value.MeasureString(dName) * 0.58f;
                    Color nameCol = !mob.HasValidTile ? (Color.Gray * 0.8f) : (isHover ? Color.Gold : Color.White);
                    Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, dName,
                        slotRect.X + (slotRect.Width - nameSize.X) / 2f,
                        slotRect.Y + 46, nameCol, Color.Black, Vector2.Zero, 0.58f);

                    // 绘制稀有度/概率小胶囊 (底部)
                    string chanceStr;
                    Color tagBg;
                    Color tagBorder;
                    if (!mob.HasValidTile)
                    {
                        chanceStr = "缺物块 0%";
                        tagBg = Color.DarkRed * 0.40f;
                        tagBorder = Color.Crimson * 0.60f;
                    }
                    else
                    {
                        chanceStr = (mob.EstimatedChancePercent >= 10f)
                            ? $"{mob.RarityTag} {mob.EstimatedChancePercent:F0}%"
                            : $"{mob.RarityTag} {mob.EstimatedChancePercent:F1}%";
                        tagBg = mob.RarityColor * 0.30f;
                        tagBorder = mob.RarityColor * 0.60f;
                    }

                    Vector2 chanceSize = FontAssets.MouseText.Value.MeasureString(chanceStr) * 0.50f;
                    Rectangle tagRect = new Rectangle(slotRect.X + 3, slotRect.Bottom - 17, slotRect.Width - 6, 14);
                    sb.Draw(TextureAssets.MagicPixel.Value, tagRect, tagBg);
                    DrawBorder(sb, tagRect, tagBorder, 1);

                    Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, chanceStr,
                        tagRect.X + (tagRect.Width - chanceSize.X) / 2f,
                        tagRect.Y + 1, mob.HasValidTile ? Color.White : Color.LightSalmon, Color.Black, Vector2.Zero, 0.50f);
                }
            }
            finally
            {
                sb.End();
                sb.GraphicsDevice.ScissorRectangle = prevScissor;
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                    prevRaster, null, Main.UIScaleMatrix);
            }

            // 绘制右侧滚动条
            if (_radarMaxScroll > 0f)
            {
                float scrollBarH = Math.Max(20f, scrollArea.Height * (scrollArea.Height / (_radarMaxScroll + scrollArea.Height)));
                float scrollBarY = scrollArea.Y + (_radarScrollOffset / _radarMaxScroll) * (scrollArea.Height - scrollBarH);
                Rectangle scrollBarRect = new Rectangle(scrollArea.Right - 5, (int)scrollBarY, 4, (int)scrollBarH);
                sb.Draw(TextureAssets.MagicPixel.Value, scrollBarRect, Color.White * 0.45f);
            }

            // 鼠标悬停详尽 Tooltip
            if (hoveredMob != null)
            {
                var stats = BiomeSpawnRadarEngine.GetNpcStats(hoveredMob.NpcType);
                string kbPercent = $"{((1f - stats.kb) * 100f):F0}%";
                string flyText = stats.fly ? "是" : "否";
                string wallText = stats.wall ? "是" : "否";

                string tileInfo = hoveredMob.HasValidTile
                    ? $"落脚需求: {hoveredMob.RequiredTileDesc} (周围占比: ~{(hoveredMob.TileRatio * 100f):F0}%)\n"
                    : $"落脚需求: {hoveredMob.RequiredTileDesc} (周围现存: 0 格 ❌)\n";

                string chanceLine = hoveredMob.HasValidTile
                    ? $"实际刷新概率: ~{hoveredMob.EstimatedChancePercent:F1}% (相对加权: {hoveredMob.SpawnWeight:F1})\n"
                    : $"刷新状态: ⚠️ 无法生成 (概率: 0%)\n";

                string diagLine = !hoveredMob.HasValidTile ? $"{hoveredMob.MissingTileDiagnostic}\n" : "";

                string tooltip = $"【{hoveredMob.DisplayName}】 (NPC #{hoveredMob.NpcType})\n" +
                                 $"生命值: {stats.hp}  |  防御: {stats.def}  |  接触伤害: {stats.dmg}\n" +
                                 $"击退抗性: {kbPercent}  |  穿墙: {wallText}  |  飞行/悬浮: {flyText}\n" +
                                 tileInfo +
                                 chanceLine +
                                 diagLine +
                                 (!string.IsNullOrEmpty(hoveredMob.ConditionDesc) ? $"出现约束: {hoveredMob.ConditionDesc}\n" : "") +
                                 (hoveredMob.KeyDrops.Count > 0 ? $"主要掉落: {string.Join(", ", hoveredMob.KeyDrops)}" : "主要掉落: 常规货币与基础材料");

                Main.instance.MouseText(tooltip);
            }
        }

        #endregion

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

        private static void DrawNpcIcon(SpriteBatch sb, int npcType, Vector2 center, float targetSize, Color drawColor = default)
        {
            if (npcType <= 0) return;

            try
            {
                Main.instance.LoadNPC(npcType);
                if (npcType >= TextureAssets.Npc.Length) return;

                Texture2D tex = TextureAssets.Npc[npcType]?.Value;
                if (tex == null) return;

                int frames = Math.Max(1, Main.npcFrameCount[npcType]);
                Rectangle frame = tex.Frame(1, frames, 0, 0);

                float maxSide = Math.Max(frame.Width, frame.Height);
                float scale = (maxSide > 0) ? Math.Min(1.2f, targetSize / maxSide) : 1f;

                Vector2 origin = new Vector2(frame.Width / 2f, frame.Height / 2f);
                Color col = (drawColor == default) ? Color.White : drawColor;
                sb.Draw(tex, center, frame, col, 0f, origin, scale, SpriteEffects.None, 0f);
            }
            catch
            {
                // 静默兼容个别加载异常贴图
            }
        }
    }
}

