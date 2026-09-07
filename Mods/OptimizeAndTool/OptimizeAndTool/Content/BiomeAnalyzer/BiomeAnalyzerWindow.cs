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

        private float _scrollOffset = 0f;
        private float _maxScroll = 0f;
        private float _rightScrollOffset = 0f;
        private float _rightMaxScroll = 0f;

        private readonly List<BiomeDefinition> _filteredBiomes = new List<BiomeDefinition>();
        private bool _initializedPos = false;

        public string SelectedBiomeId => _selectedBiomeId;

        public BiomeAnalyzerWindow() : base("环境分析与切换条件指南", 660, 490)
        {
            BackgroundColor = new Color(22, 26, 52) * 0.95f;

            // 标题栏：一键居中按钮
            UIText ui_center = new UIText("[居中]");
            ui_center.Left.Set(-155, 1f);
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
                    Rectangle leftArea = new Rectangle((int)Left.Pixels + 12, (int)Top.Pixels + 80, 210, (int)Height.Pixels - 100);
                    Rectangle rightArea = new Rectangle((int)Left.Pixels + 230, (int)Top.Pixels + 40, (int)Width.Pixels - 240, (int)Height.Pixels - 50);

                    if (leftArea.Contains(Main.mouseX, Main.mouseY))
                    {
                        _scrollOffset -= wheel * 36f;
                        _scrollOffset = MathHelper.Clamp(_scrollOffset, 0f, Math.Max(0f, _maxScroll));
                    }
                    else if (rightArea.Contains(Main.mouseX, Main.mouseY))
                    {
                        _rightScrollOffset -= wheel * 30f;
                        _rightScrollOffset = MathHelper.Clamp(_rightScrollOffset, 0f, Math.Max(0f, _rightMaxScroll));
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

            // 区域划分
            float leftW = 210f;
            float pad = 12f;
            float topY = clientRect.Y + 42f;
            float contentH = clientRect.Height - 54f;

            Rectangle leftRect = new Rectangle((int)(clientRect.X + pad), (int)topY, (int)leftW, (int)contentH);
            Rectangle rightRect = new Rectangle((int)(leftRect.Right + pad), (int)topY, (int)(clientRect.Width - leftW - pad * 3), (int)contentH);

            // 绘制左栏背景
            Terraria.Utils.DrawInvBG(spriteBatch, leftRect, new Color(14, 18, 38) * 0.85f);

            // 绘制右栏背景
            Terraria.Utils.DrawInvBG(spriteBatch, rightRect, new Color(16, 20, 42) * 0.85f);

            // 绘制左栏内容与右栏内容
            DrawLeftPanel(spriteBatch, leftRect);
            DrawRightPanel(spriteBatch, rightRect);
        }

        #region 左栏绘制：分类与环境列表

        private void DrawLeftPanel(SpriteBatch sb, Rectangle area)
        {
            float curY = area.Y + 6;

            // 1. 分类 Tab 按钮 (全部, 地表, 感染, 地下, 特殊)
            string[] tabs = { "全部", "地表", "感染", "地下", "特殊" };
            int[] catMap = { -1, 0, 1, 2, 3 };
            float tabW = (area.Width - 12f) / tabs.Length;
            float tabH = 22f;

            for (int i = 0; i < tabs.Length; i++)
            {
                Rectangle tabRect = new Rectangle((int)(area.X + 6 + i * tabW), (int)curY, (int)tabW - 2, (int)tabH);
                bool isSelected = (_selectedCategoryFilter == catMap[i]);
                bool isHover = tabRect.Contains(Main.mouseX, Main.mouseY);

                Color tabBg = isSelected ? new Color(60, 90, 180) : (isHover ? new Color(40, 55, 110) : new Color(25, 32, 65));
                sb.Draw(TextureAssets.MagicPixel.Value, tabRect, tabBg);

                Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, tabs[i],
                    tabRect.X + (tabRect.Width - FontAssets.MouseText.Value.MeasureString(tabs[i]).X * 0.65f) / 2f,
                    tabRect.Y + 3, isSelected ? Color.Yellow : Color.White, Color.Black, Vector2.Zero, 0.65f);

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
                        ? new Color(50, 75, 145) * 0.9f
                        : (isHover ? new Color(35, 48, 95) * 0.85f : new Color(20, 26, 52) * 0.7f);

                    sb.Draw(TextureAssets.MagicPixel.Value, itemRect, itemBg);
                    if (isSelected)
                    {
                        DrawBorder(sb, itemRect, Color.LightSkyBlue, 1);
                    }

                    // 图标 (24x24)
                    Vector2 iconPos = new Vector2(itemRect.X + 4, itemRect.Y + (itemH - 26f) / 2f);
                    DrawItemIcon(sb, b.IconItemType, iconPos, 22f);

                    // 环境名称
                    float nameX = iconPos.X + 26f;
                    Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, b.DisplayName,
                        nameX, itemRect.Y + 4, isSelected ? Color.Gold : Color.White, Color.Black, Vector2.Zero, 0.68f);

                    // 状态指示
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
                        statusColor = Color.Gray;
                    }
                    else
                    {
                        statusStr = diag.HeightMet ? "高度满足" : "未达标";
                        statusColor = diag.HeightMet ? Color.LightSkyBlue : Color.DimGray;
                    }

                    Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, statusStr,
                        nameX, itemRect.Y + 19, statusColor, Color.Black, Vector2.Zero, 0.58f);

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

        #region 右栏绘制：全局摘要与目标诊断卡

        private void DrawRightPanel(SpriteBatch sb, Rectangle area)
        {
            float curY = area.Y + 8;
            float padX = area.X + 12;
            float rightW = area.Width - 24;

            Player player = Main.LocalPlayer;
            SceneMetrics metrics = Main.SceneMetrics;

            // ================= 1. 当前所在复合环境摘要卡片 =================
            string depthText = BiomeAnalyzerEngine.GetDepthText(player);
            var buffs = BiomeAnalyzerEngine.GetNearbyBuffFacilities(metrics);
            string buffSummary = buffs.Count > 0 ? string.Join(", ", buffs) : "无特殊增益装置";
            string fullFacilityText = $"{depthText}  |  设施: {buffSummary}";

            // 预估设施文字占用高度
            float textWrapW = rightW - 16;
            List<string> facilityLines = UIWordWrap.WrapText(FontAssets.MouseText.Value, fullFacilityText, textWrapW, 0.60f);
            int topBoxH = Math.Max(76, 48 + facilityLines.Count * 15 + 6);

            Rectangle topBox = new Rectangle((int)padX, (int)curY, (int)rightW, topBoxH);
            sb.Draw(TextureAssets.MagicPixel.Value, topBox, new Color(10, 14, 28) * 0.7f);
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

            // 绘制智能换行的深度与设施文本
            UIWordWrap.DrawBorderStringWrapped(
                sb, FontAssets.MouseText.Value, fullFacilityText,
                topBox.X + 8, topBox.Y + 48, Color.LightGoldenrodYellow, Color.Black,
                textWrapW, 0.60f, 15f);

            curY += topBox.Height + 10;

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

            Rectangle diagBox = new Rectangle((int)padX, (int)curY, (int)rightW, (int)(area.Bottom - curY - 8));
            sb.Draw(TextureAssets.MagicPixel.Value, diagBox, new Color(10, 14, 28) * 0.7f);
            DrawBorder(sb, diagBox, new Color(45, 60, 110), 1);

            float dY = diagBox.Y + 10;

            // 标题大图标 (32x32) 与环境大名
            DrawItemIcon(sb, targetDef.IconItemType, new Vector2(diagBox.X + 10, dY), 32f);

            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, targetDef.DisplayName,
                diagBox.X + 50, dY + 4, Color.White, Color.Black, Vector2.Zero, 0.9f);

            // 激活状态徽章
            string activeBadge = diag.IsActive ? "【环境已激活】" : "【条件未满足】";
            Color activeColor = diag.IsActive ? Color.LightGreen : new Color(255, 100, 100);
            Terraria.Utils.DrawBorderStringFourWay(sb, FontAssets.MouseText.Value, activeBadge,
                diagBox.Right - 110, dY + 6, activeColor, Color.Black, Vector2.Zero, 0.7f);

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

                // 计算右侧总高度与最大滚动距离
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

            // 绘制右侧纤细滚动指示条
            if (_rightMaxScroll > 0f)
            {
                float scrollBarH = Math.Max(20f, scrollArea.Height * (scrollArea.Height / (_rightMaxScroll + scrollArea.Height)));
                float scrollBarY = scrollArea.Y + (_rightScrollOffset / _rightMaxScroll) * (scrollArea.Height - scrollBarH);
                Rectangle scrollBarRect = new Rectangle(scrollArea.Right - 5, (int)scrollBarY, 4, (int)scrollBarH);
                sb.Draw(TextureAssets.MagicPixel.Value, scrollBarRect, Color.White * 0.4f);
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
    }
}
