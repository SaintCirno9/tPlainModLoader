# RecipeBrowser (UIElements) 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）；日期：2026-08-29
- 审查范围：`tPlainModLoader/Mods/RecipeBrowser/RecipeBrowser/UIElements/`（排除 bin/、obj/）
- 审查规模：19 个 .cs 文件，共 4641 行（FixedScrollbars 96 / UIHorizontalScrollbar 123 / UIDragableElement 138 / UICheckbox 147 / UIDragablePanel 151 / UIItemSlot 154 / UIRecipePath 158 / NewUITextBox 183 / ArmorSetFeatureHelper 190 / UIHorizontalGrid 214 / ModFilterDropdown 226 / UIGrid 227 / UIMessageBox 254 / UIMiscElements 255 / UIButtons 265 / UIQuerySlots 271 / UIRecipeInfoElements 286 / UIRecipeSlots 643 / UICatalogueSlots 660）
- 审查方式：只读静态审查；原版 API 语义以 `GameSource/Terraria/` 反编译源码交叉验证（QuickSpawnItem 重载、UIElement 事件/HAlign 公式、CountItem、blockInput 写点、UIScrollbar 拖拽位置等），调用方语义以 RecipeBrowserUI/RecipeCatalogueUI/CraftUI/HelpUI 等范围外文件只读核对。

---

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| P1-1 | P1 | UIElements/NewUITextBox.cs:66-95 | 文本框焦点泄漏导致 Main.blockInput 卡死（关闭 RB 时未 Unfocus） | 已落地 |
| P1-2 | P1 | UIElements/UIRecipeSlots.cs:196-201 | 后台 craft-path Task 跨线程写 UI 状态与读取 Main.recipe，无同步 | 已落地 |
| P2-1 | P2 | UIElements/UIRecipeSlots.cs:210-218 | CraftPathsImmediatelyNeeded 与后台任务竞态，立即结果可被覆盖 | 未复核 |
| P2-2 | P2 | UIElements/UIQuerySlots.cs:48、81 | 归还真实物品走 (type,stack) 重载，词缀被 Prefix(-1) 重随机 | 已落地 |
| P2-3 | P2 | UIElements/UIRecipeSlots.cs:544-580 | UICraftButton 手动扣料绕过合成管线；mult 循环内反复全量 UpdateRecipeList | 未复核 |
| P2-4 | P2 | UIElements/UIGrid.cs:195-203、UIHorizontalGrid.cs:182-190 | DrawSelf 每帧全量 Recalculate（子树两遍布局） | 未复核 |
| P2-5 | P2 | UIElements/UIRecipeSlots.cs:339-346 | UIMockRecipeSlot 每帧线性扫描 availableRecipe，未用缓存 | 未复核 |
| P2-6 | P2 | UIElements/UIRecipeSlots.cs:438、462-494 | 材料计数与原版语义偏差（含 trash 槽、不计箱子/虚空袋） | 未复核 |
| P2-7 | P2 | UIElements/UIRecipeInfoElements.cs:240 等多处 | 每帧热路径分配（ParseMessage/StringBuilder/Clone/字符串插值） | 未复核 |
| P2-8 | P2 | RecipeBrowserUI.cs:633-642（关联 UIDragableElement） | 主面板边界钳制与 HAlign/VAlign=0.5f 双重基准，右/下边钳制失效 | 未复核 |
| P2-9 | P2 | UICatalogueSlots.cs:91、UIRecipeSlots.cs:492 等 | 多处静默吞异常，绘制/计算错误不可见 | 未复核 |
| P2-10 | P2 | UIElements/UIButtons.cs:79-84、164-167 | OnMiddleClick 无调度来源，中键功能全部失效 | 已落地 |
| P3-1 | P3 | UIElements/UICheckbox.cs:135-144 | UICycleImage 未校验 states<=0，存在除零风险 | 未复核 |
| P3-2 | P3 | UIElements/UIMessageBox.cs:48-56 | SetText 早于 SetScrollbar 时不触发重排（当前调用序未触发） | 未复核 |
| P3-3 | P3 | UIElements/UICatalogueSlots.cs:455-459 | UITileNoSlot.CompareTo 跨类型比较不对称 | 未复核 |
| P3-4 | P3 | UIElements/UIButtons.cs:223-233 | UIRadioButton.LeftClick 未调 base，LeftClick 事件冒泡中断 | 未复核 |
| P3-5 | P3 | UIElements/ModFilterDropdown.cs:182-187 | 不可见滚动条与 100% 宽列表重叠，形成行右侧点击死区 | 未复核 |
| P3-6 | P3 | UIElements/ModFilterDropdown.cs:71-75、93-101 | 截断一次性计算，首绘宽度为 0 时永久空文本 | 未复核 |
| P3-7 | P3 | UIElements/UIRecipeSlots.cs:632 | UIRecipeProgress 按 requiredItem 原始索引换行，空气材料致换行不均 | 未复核 |

统计：P0 ×0，P1 ×2，P2 ×10，P3 ×7。

---

## 问题详情

### P1-1 文本框焦点泄漏导致 Main.blockInput 卡死

- 严重度：P1
- 位置：`UIElements/NewUITextBox.cs:66-95`（Unfocus/Focus/Update）、`UIElements/NewUITextBox.cs:82`（`Main.blockInput = true`）；触发链：`RecipeBrowserUI.cs:346-348`
- 代码摘录：

```csharp
// NewUITextBox.cs
public void Focus()
{
    if (!focused)
    {
        Main.clrInput();
        focused = true;
        Main.blockInput = true;      // 只有两个解除点：自身 Unfocus / 按键重绑定
        OnFocus?.Invoke();
    }
}
public override void Update(GameTime gameTime)
{
    Vector2 mousePos = new Vector2(Main.mouseX, Main.mouseY);
    if (!ContainsPoint(mousePos) && (Main.mouseLeft || Main.mouseRight))
    {
        Unfocus();                    // 唯一的常规解除路径依赖本元素仍在 UI 树中被 Update
    }
    ...
}
```

```csharp
// RecipeBrowserUI.cs ToggleUI（触发链）
UnblockInput();                        // 仅移除 blockInput 遮罩与 activeDialog，不含文本框 Unfocus
instance.ShowRecipeBrowser = !instance.ShowRecipeBrowser;   // false 时 RemoveChild(mainPanel)
```

- 问题分析：`Focus()` 设置 `Main.blockInput = true`，只有 `Unfocus()`（NewUITextBox.cs:71）会复位。原版源码中 `blockInput` 仅在按键重绑定流程写回 `false`（`GameSource/Terraria/Terraria.GameInput/PlayerInput.cs:1665、1683`），不逐帧复位。当文本框处于聚焦状态时用户按热键关闭 RecipeBrowser，`mainPanel` 被 `RemoveChild` 移出 UI 树，`NewUITextBox.Update` 不再执行，`focused` 与 `Main.blockInput` 双双残留。
- 影响：RB 关闭后 `Main.blockInput=true` 持续生效，门控玩家输入（`GameSource/Terraria/Terraria/Player.cs:6728、17182、24960` 等多处 `!Main.blockInput` 判断），表现为"游戏输入被锁死"；恢复手段只有重新打开 RB 并点击文本框外部（让其 Update 走一次 Unfocus）或改键。搜索框（itemNameFilter 等）聚焦时按热键开关 RB 即可复现。
- 修复建议：`ShowRecipeBrowser=false` 分支（或 `UnblockInput()`/面板移除前）遍历所有 `NewUITextBox` 调用 `Unfocus()`；或在 `NewUITextBox.OnUnfocus` 之外增加"从 UI 树移除即 Unfocus"的防护（如 `OnDeactivate`/RemoveChild 钩子）。

### P1-2 后台 craft-path Task 跨线程写 UI 状态与读取 Main.recipe，无同步

- 严重度：P1（确定的线程安全问题）
- 位置：`UIElements/UIRecipeSlots.cs:187-204`（CraftPathNeeded）、消费端 `RecipeBrowserMod.cs:186-210`（线程池并发执行，上限 4）
- 代码摘录：

```csharp
craftPathCancellationTokenSource = new CancellationTokenSource();
RecipeBrowserMod.Instance.concurrentTasks.Enqueue(new Task(() =>
{
    craftPaths = RecipePath.GetCraftPaths(Main.recipe[index], craftPathCancellationTokenSource.Token, single: true);
    craftPathCalculated = true;
    RecipeCatalogueUI.instance.slowUpdateNeeded = 2;   // 后台线程写 UI 实例状态
}, craftPathCancellationTokenSource.Token));
```

- 问题分析：
  1. 该 Task 在线程池线程执行（`ConcurrentTaskHandler` 中 `result.Start()`，最多 4 个并发）。`craftPaths`、`craftPathCalculated` 由后台线程写、主线程 `DrawSelf`（UIRecipeSlots.cs:245、335）读取，均非 `volatile`、无锁、无内存屏障。
  2. `RecipeCatalogueUI.instance.slowUpdateNeeded = 2` 是在后台线程突变 UI 状态；RecipeCatalogueUI 主循环随后依据它触发重建，跨线程可见性与重入均无保护。
  3. 后台线程读取 `Main.recipe[index]`：主线程同帧可能正在 `Recipe.UpdateRecipeList()` 重建配方数组/可用列表（如 `ShowRecipeBrowser=true` 时、UICraftButton 点击时），存在读到 `null`/越界/与主线程不一致快照的竞态。
- 影响：扩展合成路径偶发不显示、慢更新标志丢失，或在特定时序下后台 NRE（该异常被 `ConcurrentTaskHandler` 的 `catch { }` 吞掉，见 P2-9）。
- 修复建议：后台任务只产出数据（局部变量返回），由主线程在队列/Update 中写回 `craftPaths`/`craftPathCalculated` 并置 `slowUpdateNeeded`；`GetCraftPaths` 入口对 `Main.recipe[index]` 先在主线程取好引用快照再传入。

### P2-1 CraftPathsImmediatelyNeeded 与后台任务竞态，立即结果可被覆盖

- 严重度：P2
- 位置：`UIElements/UIRecipeSlots.cs:206-224`（对比 P1-2 的后台写入）
- 代码摘录：

```csharp
if (!craftPathsCalculated)
{
    if (craftPathCalculationBegun)
    {
        craftPathCancellationTokenSource?.Cancel();     // 仅发出取消信号
    }
    craftPaths = RecipePath.GetCraftPaths(Main.recipe[index], CancellationToken.None, single: false);
    craftPathsCalculated = true;                        // 主线程写
}
```

- 问题分析：`Cancel()` 只是协作式信号；后台任务若已越过 `GetCraftPaths` 内部检查点，仍会执行完并**无条件**写 `craftPaths = ...`（single: true 的结果）与 `craftPathCalculated = true`，覆盖主线程刚刚写入的 `single: false` 完整结果，并额外触发一次 `slowUpdateNeeded`。字段写入顺序（先 craftPaths 后 craftPathCalculated）在无屏障下还可能被重排观察。
- 影响：CraftUI 立即计算出的完整合成链偶发被取消态的单路径结果替换，显示错误且难以复现。
- 修复建议：后台任务完成回调中检查 `craftPathsCalculated`，为 true 时放弃写回；或统一改为主线程写回（见 P1-2 建议）。

### P2-2 归还真实物品走 (type,stack) 重载，词缀被重随机

- 严重度：P2
- 位置：`UIElements/UIQuerySlots.cs:48`（LeftClick）、`:81`（RightClick）
- 代码摘录：

```csharp
// UIQueryItemSlot.LeftClick：槽内已有真实物品、鼠标又持有物品时
if (real && item != null && !item.IsAir)
{
    Main.LocalPlayer.QuickSpawnItem(null, item.type, item.stack);   // (int,int) 重载
}
```

- 问题分析：原版 `Player.QuickSpawnItem(IEntitySource, int, int)` 会 `new Item(); SetDefaults(type); Prefix(-1)`（`GameSource/Terraria/Terraria/Player.cs:7174-7184`），词缀随机重掷；而同类归还场景 `ReplaceWithFake`（UIQuerySlots.cs:30）使用 `QuickSpawnItem(null, item)`（Item 重载 → `GetItem` 原样归还，保留词缀）。两处语义不一致。
- 影响：玩家放入查询槽的带词缀真实物品，在"左键换放/右键取出"路径归还会被重随机词缀，玩家物品数据被意外改变。
- 修复建议：两处统一改为 `Main.LocalPlayer.QuickSpawnItem(null, item)`。

### P2-3 UICraftButton 手动扣料绕过合成管线 + 循环内反复全量 UpdateRecipeList

- 严重度：P2
- 位置：`UIElements/UIRecipeSlots.cs:544-580`
- 代码摘录：

```csharp
int mult = recipeNode != null ? recipeNode.multiplier : 1;
for (int i = 0; i < mult; i++)
{
    Recipe.UpdateRecipeList();                 // 全量重算可用配方，每次迭代一次
    if (AbleToCraft())
    {
        Item crafted = recipe.createItem.Clone();
        crafted.Prefix(-1);
        for (int k = 0; k < recipe.requiredItem.Length; k++)
        {
            ... // 手动遍历背包 0..57 扣料（自实现材料组匹配）
        }
        Main.LocalPlayer.QuickSpawnItem(null, crafted.type, crafted.stack);
    }
}
```

- 问题分析：
  1. 直接手动扣料+生成，完全绕过原版 `Player.ConsumeItem`/`Recipe` 消耗语义，也绕过 TPML `RecipeLoader` 的合成钩子（OnCraft/前后处理）——违反 TPML"内容加载引擎统一拦截"的架构约定，其他模组无法感知/拦截该合成。
  2. 自实现的材料组匹配遗漏原版部分语义（如 `ConsumeItem` 回调、`processStack`、反向消耗顺序），极端配方下会多扣/少扣。
  3. `Recipe.UpdateRecipeList()` 每次迭代全量重算所有配方×背包，`multiplier` 较大时（如批量 99 次）单次点击产生明显帧卡顿。
- 影响：功能可用但与生态钩子脱节；大批量合成卡顿。
- 修复建议：改走原版/TPML 合成入口（如 `RecipeLoader` 提供的执行路径），至少把 `UpdateRecipeList()` 移出循环，改为每轮扣料后增量校验。

### P2-4 UIGrid/UIHorizontalGrid DrawSelf 每帧全量 Recalculate

- 严重度：P2（性能，UI 每帧热路径）
- 位置：`UIElements/UIGrid.cs:195-203`（DrawSelf）、`:121-161`（Recalculate/RecalculateChildren）；`UIElements/UIHorizontalGrid.cs:182-190` 同构；`UIElements/UIMessageBox.cs:92-97` 同模式（有 early-out，影响较小）
- 代码摘录：

```csharp
protected override void DrawSelf(SpriteBatch spriteBatch)
{
    if (_scrollbar != null)
    {
        _innerList.Top.Set(-_scrollbar.GetValue(), 0f);
    }
    Recalculate();       // 每帧：base.Recalculate → base.RecalculateChildren（全子树）→ 再逐项 item.Recalculate()（第二次全子树）
}
```

- 问题分析：滚动偏移通过 `_innerList.Top.Set` 应用后依赖每帧 `Recalculate()` 生效。而 `RecalculateChildren` 先 `base.RecalculateChildren()`（全部子元素及其子树布局一遍），随后流式定位循环内又对每个 item 调 `item.Recalculate()`（子树再布局一遍）——配方目录/物品目录网格常有数百个槽位，等于每帧两遍全 UI 子树布局。原版 UIList 只在布局真正变化时重算。
- 影响：打开大型目录页时每帧 CPU 开销与 GC 压力显著，低端机掉帧。
- 修复建议：仅 `_innerList.Top.Set` 后调用 `_innerList.Recalculate()`（或缓存布局、仅在 Add/Remove/尺寸变化时全量重算），滚动只影响平移，不需要重排子元素。

### P2-5 UIMockRecipeSlot 每帧线性扫描 availableRecipe，未用缓存

- 严重度：P2（性能）
- 位置：`UIElements/UIRecipeSlots.cs:339-346`
- 代码摘录：

```csharp
protected override void DrawSelf(SpriteBatch spriteBatch)
{
    ...
    for (int i = 0; i < Main.numAvailableRecipes; i++)      // 每 mock 槽、每帧
    {
        if (slot.index == Main.availableRecipe[i])
        {
            backTex = ableToCraftBackgroundTexture ?? backTex;
            break;
        }
    }
```

- 问题分析：同类已有静态缓存 `UIRecipeSlot.availableRecipesCache`（UIRecipeSlots.cs:29-50，`RefreshAvailableRecipesCache` 每次目录刷新时重建）且 `UIRecipeSlot.AbleToCraft()`（:165-176）已优先走缓存；UIMockRecipeSlot（收藏面板每行一个，外加材料行）却仍每帧 O(numAvailableRecipes) 线性扫描。收藏配方多、可用配方多时放大为每帧数万次比较。
- 影响：收藏面板常驻显示时的持续 CPU 开销。
- 修复建议：改调 `slot.AbleToCraft()` 复用缓存。

### P2-6 材料计数与原版语义偏差（trash 槽 + 存储容器）

- 严重度：P2（显示准确性/边界条件）
- 位置：`UIElements/UIRecipeSlots.cs:434-495`（UITrackIngredientSlot.CountItemGroups）
- 代码摘录：

```csharp
for (int i = 0; i <= 58; i++)            // 含 index 58 = trash 垃圾桶槽
{
    Item inv = player.inventory[i];
    ...
}
// 仅再计 InventoryFusionManager 融合容器；未计打开的箱子/虚空袋
```

- 问题分析：原版配方可用性统计 `Player.CountItem` 与 `Recipe.CollectItemsToCraftWithFrom` 均为索引 0..57（`Player.cs:9338-9352` 的 `i != 58`；`Recipe.cs:369` 的 `CollectItems(player.inventory, 58)`），**不含垃圾桶**；同时原版会计入打开的容器（`GetCurrentContainer`）与虚空袋（`Recipe.cs:373-386` `CollectItemsFromChests`）。本实现多计 trash、少计箱子/虚空袋。
- 影响：材料计数（✓ 白色 / x/y 浅红）与实际可合成性不一致：垃圾桶里的材料被误判为可用；放在打开箱子/虚空袋中的材料被误判为不足（而原版配方判定可用），用户困惑。
- 修复建议：循环改 `i < 58`；补充 `player.chest != -1` 时的 `GetCurrentContainer()` 与 `useVoidBag()` 时的 `bank4` 统计（与 P1-2 相同，注意主线程内执行）。

### P2-7 每帧热路径分配

- 严重度：P2（性能）
- 位置与摘录：
  - `UIElements/UIRecipeInfoElements.cs:240`（UITextSnippet.DrawSelf，每个文本元素每帧）：
    ```csharp
    List<TextSnippet> snippetList = ChatManager.ParseMessage(Text, Color.White);   // 每帧解析
    ```
  - `UIElements/UIRecipeInfoElements.cs:66-70、137-139`（UIRecipeInfo.DrawSelf 每帧）：
    ```csharp
    StringBuilder sbTooltip = new StringBuilder();
    StringBuilder sbDisplay = new StringBuilder();
    Dictionary<string, int> tileNameMap = new Dictionary<string, int>();
    ...
    TextSnippet[] snippets = ChatManager.ParseMessage(sbDisplay.ToString(), Color.White).ToArray();
    ```
  - `UIElements/UIRecipeSlots.cs:423`（UITrackIngredientSlot.DrawSelf）：`string text = $"{count}/{item.stack}";` 每帧每槽分配；
  - `UIElements/UIMessageBox.cs:71、112`：`snippetList.ToArray()` 每帧每行分配（:71 在 DrawChildren 内）；
  - `UIElements/UIItemSlot.cs:104` 与 `UIRecipeSlots.cs:356、430`：悬停时每帧 `Main.HoverItem = item.Clone()`（Item.Clone 分配含数组）。
- 问题分析：以上均在 DrawSelf/DrawChildren 每帧路径，配方目录+物品目录同屏数百元素时每帧产生大量临时对象。ParseMessage/GetStringSize 尤其重（正则式标签解析 + 列表/快照分配）。
- 影响：Gen0 GC 频繁，偶发帧尖峰（Terraria 单线程，GC 停顿直接掉帧）。
- 修复建议：缓存解析结果（文本/字体不变时复用 snippet 列表，仅悬停/文本变化时重算）；`count/stack` 文本仅在数值变化时重建；悬停 Clone 可改为悬停进入帧克隆一次。

### P2-8 主面板边界钳制与 HAlign/VAlign=0.5f 双重基准（关联范围外文件）

- 严重度：P2（边界条件；问题代码在 RecipeBrowserUI.cs，属范围内 UIDragableElement 的使用契约，一并收录）
- 位置：`RecipeBrowserUI.cs:633-642`（Update 内钳制）；相关：`RecipeBrowserUI.cs:113-114`（mainPanel.HAlign=0.5f / VAlign=0.5f）、`UIElements/UIDragableElement.cs:99-116`
- 代码摘录：

```csharp
// RecipeBrowserUI.Update()：注释"主面板边界钳制（对齐原版：面板不允许拖出屏幕外）"
CalculatedStyle dims = mainPanel.GetDimensions();
float panelLeft = Math.Max(0f, Math.Min(dims.X, Main.screenWidth - dims.Width));
...
mainPanel.Left.Set(panelLeft, 0f);      // 写入的是"绝对屏幕 X"
```

- 问题分析：原版 `UIElement` 实际位置 = `Left.Pixels + (parentW - W) * HAlign`（`GameSource/Terraria/Terraria.UI/UIElement.cs:325-326`）。mainPanel 以 HAlign=VAlign=0.5f 锚定，钳制把绝对屏幕坐标写回 `Left.Pixels` 造成双重基准：右/下两侧最多可停在屏幕外 `(parentW - W)/2` 像素（钳制收敛点 `dims.X = HAlign基准 + clamp(...)`），与"不允许拖出屏幕外"的意图相悖；且越界状态下每帧条件成立 → 每帧 `Recalculate()` 空转。
- 影响：向右/向下拖动时面板可停留在部分出屏状态（最多半宽/半高），并伴随每帧无效重排；左/上方向正常。
- 修复建议：钳制时换算回相对坐标：`Left.Pixels = 目标绝对X - (parentW - W) * HAlign`（Top 同理），或拖动时临时清除 HAlign/VAlign。

### P2-9 多处静默吞异常

- 严重度：P2（异常处理）
- 位置与摘录：
  1. `UICatalogueSlots.cs:57-91`（DrawAdditionalBadges 整体 `catch { }`）：徽章绘制异常整块吞掉且无日志，绘制逻辑 bug 不可见；
  2. `UIRecipeSlots.cs:463-492`（融合物品计数 `try { ... } catch { }`）：计数静默失败，显示回退为不含融合容器；
  3. `UICatalogueSlots.cs:643-650`（护甲套装绘制）：
     ```csharp
     try { Main.PlayerRenderer.DrawPlayer(...); }
     catch { drawError = true; }        // 一次性异常 → 该槽永久停画，且无日志
     ```
  4. `UIDragablePanel.cs:84-93`（保存收藏面板位置 `catch { }`）：配置写失败静默。
- 问题分析：绘制路径吞异常可避免整帧崩溃（有一定合理性），但全部无日志，与项目"统一日志"规范相悖；第 3 处还会把瞬时错误（如贴图未就绪）固化为永久停画。
- 修复建议：至少 `Logger.Debug/Error` 记录一次；第 3 处可加重试计数或首帧延迟绘制。

### P2-10 OnMiddleClick 无调度来源，中键功能失效

- 严重度：P2（功能失效）
- 位置：`UIElements/UIButtons.cs:79-84`（UIHoverImageButton）、`:128、164-167`（UISilentImageButton）；订阅点：`FiltersAndCategories.cs:124`、`RecipeBrowserUI.cs:270、427`
- 代码摘录：

```csharp
public event MouseEvent OnMiddleClick;
public virtual void MiddleClick(UIMouseEvent evt)
{
    OnMiddleClick?.Invoke(evt, this);
}
```

- 问题分析：原版 `Terraria.UI.UIElement` / `UserInterface`（已核查 `GameSource/Terraria/Terraria.UI/UIElement.cs`、`UserInterface.cs`）不存在 MiddleClick/MiddleMouseDown 事件与分发；TPML 核心也未注入该分发（全仓 rg 仅命中本模组与 OptimizeAndTool 自用代码）。`MiddleClick()` 亦无任何手动调用点。
- 影响：订阅的 `OnMiddleClick` 回调（如分类按钮中键行为、模组过滤按钮中键 `ModFilterButton_OnMiddleClick`）永远不会触发，为静默失效的死功能。
- 修复建议：在主循环用 `Main.mouseMiddle` 自行检测并结合 `ContainsPoint` 调用 `MiddleClick()`，或移除相关订阅与死代码。

### P3-1 UICycleImage 未校验 states<=0

- 严重度：P3
- 位置：`UIElements/UICheckbox.cs:135-144`
- 代码摘录：

```csharp
public override void LeftClick(UIMouseEvent evt)
{
    CurrentState = (currentState + 1) % states;    // states=0 → DivideByZeroException
    ...
}
public override void RightClick(UIMouseEvent evt)
{
    CurrentState = (currentState + states - 1) % states;
```

- 问题分析：构造函数对 `states` 无下限校验；`states=0` 时点击直接抛异常（绘制路径外，会冒泡到点击处理）。另 `CurrentState` 若被外部设为 `>= states`，`DrawSelf` 的源矩形（UICheckbox.cs:126）会越出贴图范围（FNA 采样裁剪，不崩溃但显示错乱）。
- 影响：仅在非法参数下触发；当前调用点未传入 0，属防御性缺失。
- 修复建议：构造时 `states = Math.Max(1, states)`。

### P3-2 UIMessageBox.SetText 早于 SetScrollbar 时不触发重排

- 严重度：P3（罕见路径，当前未触发）
- 位置：`UIElements/UIMessageBox.cs:31-56`
- 代码摘录：

```csharp
public UIMessageBox(string text)
{
    this.text = text;
    if (_scrollbar != null)      // 构造期恒为 null，死分支
    { ... heightNeedsRecalculating = true; }
}
internal void SetText(string text)
{
    this.text = text;
    if (_scrollbar != null)      // scrollbar 未设置时遗漏 heightNeedsRecalculating = true
    { _scrollbar.ViewPosition = 0f; heightNeedsRecalculating = true; }
}
```

- 问题分析：`SetText` 在 `_scrollbar == null` 时不置 `heightNeedsRecalculating`，`RecalculateChildren` 的 early-out（:102）会导致新文本不换行、不更新缓存 snippets。当前唯一使用点 HelpUI 先 `SetScrollbar`（HelpUI.cs:71-73）且未再调 `SetText`，故未触发；属时序耦合地雷。
- 修复建议：`SetText` 无条件置 `heightNeedsRecalculating = true`，scrollbar 非空时才复位 ViewPosition。

### P3-3 UITileNoSlot.CompareTo 跨类型比较不对称

- 严重度：P3
- 位置：`UIElements/UICatalogueSlots.cs:455-459`（对比 `UITileSlot.CompareTo` :370-374）
- 代码摘录：

```csharp
public override int CompareTo(object obj)
{
    if (obj is UITileSlot other) return -order.CompareTo(other.order);
    return 0;                      // UITileNoSlot 之间恒 0；与 UITileSlot 混排时无全序
}
```

- 问题分析：`UITileSlot` 与 `UITileNoSlot` 混入同一排序容器时（A.CompareTo(B)=0 而 B 对 A 按各自类型可能非 0），违反 CompareTo 自反一致性，排序结果依赖输入顺序。当前两类分别加入不同网格，未实际混排。
- 修复建议：比较统一为"同类型按 -order，异类型按类型序"。

### P3-4 UIRadioButton.LeftClick 未调用 base，事件冒泡中断

- 严重度：P3
- 位置：`UIElements/UIButtons.cs:223-233`
- 代码摘录：

```csharp
public override void LeftClick(UIMouseEvent evt)
{
    if (group != null) { group.Select(this); }
    else { Selected = true; }
    // 未调用 base.LeftClick(evt)
}
```

- 问题分析：原版 `UIElement.LeftClick` 会触发 `OnLeftClick` 事件并冒泡 `Parent.LeftClick(evt)`（`GameSource/Terraria/Terraria.UI/UIElement.cs:443-451`）。跳过 base 确实避免了 UICheckbox 构造器注册的切换逻辑与 `group.Select` 双重触发（这是有意的），但父级冒泡也被一并切断，依赖冒泡的父级逻辑收不到该点击。
- 影响：当前父级链无 LeftClick 依赖，无实际故障；属可维护性隐患。
- 修复建议：如需保留单选语义，可改为重写 `OnLeftClick` 订阅逻辑或调用 base 前用标志位短路。

### P3-5 不可见滚动条与 100% 宽列表重叠，形成行右侧点击死区

- 严重度：P3
- 位置：`UIElements/ModFilterDropdown.cs:176-187`
- 代码摘录：

```csharp
UIList list = new UIList();
list.Width.Set(0f, 1f);            // 列表占满内宽
...
InvisibleFixedUIScrollbar scrollbar = new InvisibleFixedUIScrollbar(RecipeBrowserUI.instance.userInterface);
scrollbar.HAlign = 1f;             // 不可见但参与命中测试（默认 ~20px 宽）
Append(scrollbar);
```

- 问题分析：原版 `UIScrollbar` 的拖拽处理位于 `DrawSelf`（`GameSource/Terraria/Terraria.GameContent.UI.Elements/UIScrollbar.cs:109`），`InvisibleFixedUIScrollbar.DrawSelf` 置空使拖拽失效，但该元素仍在 UI 树中且后追加，命中测试（UserInterface 取最后命中的子元素）优先于列表行 → 每行最右约 20px 点击落空（无声效、无选择）。收藏面板处因 grid 已留 18px 无此问题。
- 影响：模组过滤下拉的行右侧条带不可点击；视觉上不可见，用户难以察觉原因。
- 修复建议：该处滚动条仅作为 UIList 的 ViewPosition 载体，可 `IgnoresMouseInteraction = true` 或不 Append（如 UIRecipeInfo 中仅 `SetScrollbar` 不 Append 的做法）。

### P3-6 ModFilterDropdownRow 截断一次性计算

- 严重度：P3
- 位置：`UIElements/ModFilterDropdown.cs:71-75、93-133`
- 代码摘录：

```csharp
if (!_hasComputedTruncation)
{
    ComputeTruncationOnce();
    _hasComputedTruncation = true;      // 一生一次
}
...
private void ComputeTruncationOnce()
{
    float width = GetInnerDimensions().Width;
    if (width <= 0f) { _label.SetText(string.Empty); _isTruncated = true; return; }  // 首绘未布局 → 永久空文本
```

- 问题分析：截断在首次 `DrawSelf` 计算一次；若首帧布局未完成（宽度 0），label 被永久置空；且面板宽度变化（当前固定 300，影响有限）不会重算。
- 修复建议：宽度非法时不清 `_hasComputedTruncation`，下一帧重试；宽度变化时重算。

### P3-7 UIRecipeProgress 按 requiredItem 原始索引换行

- 严重度：P3
- 位置：`UIElements/UIRecipeSlots.cs:618-637`
- 代码摘录：

```csharp
for (int i = 0; i < recipe.requiredItem.Length; i++)
{
    Item req = recipe.requiredItem[i];
    if (req == null || req.IsAir) continue;      // 空材料跳过但 i 继续
    ...
    if ((i + 1) % wrapCols == 0)                 // 按原始索引换行
    {
        offset = ...; rowTop += ...;
    }
}
```

- 问题分析：原版 `requiredItem` 为定长数组、尾部为 air 项；换行判定基于数组索引而非"实际已绘制材料数"，导致跳过 air 项后每行实际数量不均（无重叠、无越界，仅视觉换行参差）。`Height.Set(Math.Max(outer.Height, rowTop + outer.Height))` 在恰好在末项换行时多算一行高度，影响极小。
- 修复建议：以局部 `drawn` 计数替代 `i` 判定换行。

---

## 总体评价

**代码质量印象**：整体移植/重写质量较高。空引用防护普遍到位（`TextureAssets.X?.Value ?? fallback`、数组访问前长度守卫、`instance` 判空多数存在），19 个文件中未发现反射访问原版成员（全部为强类型直连，符合 Krafs.Publicizer 零反射规范），未使用废弃旧日志（RBProfiler 走 `TPML.Core` LogManager），Unload 对静态缓存（RBTextures、tileTextures、availableRecipesCache、hoveredItem、ArmorSetFeatureHelper）有较完整的清理，边角逻辑（如中文智能换行、收藏排序对齐原版）处理细致。

**共性风险**（建议按类治理而非逐点修补）：
1. **每帧 DrawSelf 中做重活**：两个 Grid 每帧全量 Recalculate（P2-4）+ 多处每帧 ParseMessage/StringBuilder/Clone 分配（P2-7），是本目录最大的性能债，治理收益最高。
2. **跨线程边界随意**：后台 Task 直写 UI 字段与 UI 实例状态（P1-2/P2-1），应建立"后台只产出、主线程写回"的固定模式。
3. **静默 catch 泛滥**：4 处 `catch { }` / `catch { drawError = true; }` 无任何日志（P2-9），与项目统一日志规范不符，出问题不可观测。
4. **与原版语义的细微漂移**：材料计数范围、QuickSpawnItem 重载选择、边界钳制坐标基准等（P2-2/P2-6/P2-8），单点看都是小偏差，叠加后表现为"和原版手感不一样"的难查问题；建议移植对齐类改动在代码注释处同步记录原版对应行号（部分已有，值得推广）。
