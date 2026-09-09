# RecipeBrowser (核心/UIElements 之外) 代码审查报告

- **审查人**：SaintCirno9（AI 辅助审查）
- **日期**：2026-08-29
- **审查方式**：只读静态审查；对照 `TModSource/RecipeBrowser/v0.12`（tML 原版 v0.12.x）逐文件比对移植差异；对 `Chest.SetupShop`、`UIElement.GetClippingRectangle`、`Tilemap` 索引器、`Main.Pings` 等原版 API 语义以 `GameSource/` 反编译源码查证。

## 审查范围与规模

- **目录**：`tPlainModLoader/Mods/RecipeBrowser/RecipeBrowser/`（排除 `bin/`、`obj/`、`UIElements/`、`Properties/`）
- **文件数**：30 个（根目录 22 + Common 4 + TagHandlers 4）
- **代码行数**：约 7,442 行
- **涉及关键模块**：Harmony Patch（Patches.cs）、CraftPath 合成树搜索（RecipePath.cs / CraftPath.cs）、配方/物品/图鉴三大目录 UI（RecipeCatalogueUI / ItemCatalogueUI / BestiaryUI / SharedUI / RecipeBrowserUI）、掉落缓存（LootCacheManager）、富文本 TagHandler（4 个）、本地化 HJSON 解析（RBLanguage）、存档 Sidecar 绑定（RecipeBrowserPlayer / RecipeIO）
- **关联已知问题**：UIElements 子目录由另一份报告覆盖（见 `docs/CodeReview/RecipeBrowser-UI.md`），本文仅在关联处引用，不重复深挖。

---

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| RB-C-01 | P1 | RecipePath.cs:53,119 / RecipeBrowserMod.cs:98 / CraftUI.cs:76-98 | "可挖掘/捕虫网"扩展合成缓存永不构建，两个选项静默失效 | 已落地 |
| RB-C-02 | P1 | RecipePath.cs:106,159-186 | NPC 商店可购买缓存在 Load 时构建，依赖世界状态的商品永久缺失且整局不刷新 | 已落地 |
| RB-C-03 | P1 | RecipePath.cs:188-245 / RecipeBrowserMod.cs:195-202 | 扩展合成路径在后台线程读取游戏主状态（背包/图鉴/鼠标物品），与主线程构成数据竞争 | 已落地 |
| RB-C-04 | P1 | RecipeBrowserUI.cs:566-591 | 收藏面板每次重建向 UIDragablePanel.additionalDragTargets 追加元素且永不清理，构成无界引用累积（内存泄漏） | 已落地 |
| RB-C-05 | P2 | RecipeBrowserUI.cs:122 / FiltersAndCategories.cs:141-144 | ModIndex 变更时 FormatText 返回值被丢弃，循环模组过滤器按钮悬浮提示永不更新（移植回归） | 已落地 |
| RB-C-06 | P2 | Patches.cs:24-47 | GetClippingRectangle Postfix 在全局 UI 热路径每元素每帧调用 GetRenderTargets()，产生分配与驱动查询；零宽裁剪矩形被强制改为 1px | 未复核 |
| RB-C-07 | P2 | RecipeBrowserUI.cs:477-496 | 模组过滤器图标每次切换从 PNG 新建纹理且旧纹理从不 Dispose（GPU 泄漏），并含两分支完全相同的死代码 | 未复核 |
| RB-C-08 | P2 | RecipeBrowserMod.cs:181-211 | 并发任务调度器顶层 catch(Exception) 吞掉一切异常后循环永久退出，后续队列任务永不执行 | 已落地 |
| RB-C-09 | P2 | RecipePath.cs:74-93,103-106 | recipeDictionary 在 Load 时构建，全部模组配方缺失于扩展合成（2026-08-30 复核确认） | 已落地 |
| RB-C-10 | P2 | LootCacheManager.cs:57-68 / RecipePath.cs:302 | 掉落缓存 Setup 在 Load 时 ItemDropsDB 尚未填充即静默返回，掉落来源分支可能整局空转 | 已落地 |
| RB-C-11 | P2 | RecipeCatalogueUI.cs:528-537 / ItemCatalogueUI.cs:347-359 | Craftable 过滤对每条配方线性扫描 availableRecipe，O(配方数×可合成数) 每次刷新重算（继承上游） | 未复核 |
| RB-C-12 | P3 | ItemHoverFixTagHandler.cs:163 | [itemhover] 标签 stack 未钳制（可为负/超上限），仅影响显示 | 未复核 |
| RB-C-13 | P3 | RecipeIO.cs:96-119 | 收藏配方还原匹配忽略 requiredTile，多配方同产物同原料时可能还原到错误索引 | 未复核 |
| RB-C-14 | P3 | RecipeBrowserMod.cs:77-80,150-154 | ChatManager.Register 的 4 个标签处理器 Unload 不注销；Harmony 补丁失败仅打印后带病运行 | 未复核 |
| RB-C-15 | P3 | RBLanguage.cs:119-201 | 自研 HJSON 解析器对含 ':' / '}' 的普通行存在误解析风险（当前资源受控，无实际触发） | 未复核 |
| RB-C-16 | P3 | RecipeCatalogueUI.cs:755-765 / ItemCatalogueUI.cs:175-185 | 搜索防呆基于上一帧 resultCount 删字符，行为依赖帧序（继承上游设计） | 未复核 |

统计：P0 = 0，P1 = 4，P2 = 7，P3 = 5。共 16 条。（含 2026-08-30 复核调整）

---

## 问题详情

### RB-C-01 “可挖掘/捕虫网”扩展合成缓存永不构建，两个选项静默失效

- **严重度**：P1（功能错误）
- **位置**：
  - `RecipeBrowser\RecipePath.cs:53`（`internal static bool allowMineables = false;`）、`:56`（`allowBugNetables = false`）
  - `RecipeBrowser\RecipePath.cs:119`（`if (mineables != null || !allowMineables) return;`）
  - `RecipeBrowser\RecipeBrowserMod.cs:98`（`RecipePath.PrepareGetCraftPaths();` —— 全仓库唯一调用点）
  - `RecipeBrowser\CraftUI.cs:80-84`（mineables 复选框回调只置标志）
- **代码摘录**（CraftUI.cs:80-84）：
  ```csharp
  mineables.OnSelectedChanged += (s, e) =>
  {
      RecipeCatalogueUI.instance?.InvalidateExtendedCraft();
      RecipePath.allowMineables = mineables.Selected;
  };
  ```
- **问题分析**：原版 tML RecipeBrowser 在 `UIRecipeSlot.DoGetCraftPath()` 与 `CraftPathsImmediatelyNeeded()` 中**每次计算路径前**都调用 `RecipePath.PrepareGetCraftPaths()`（见 `TModSource/RecipeBrowser/v0.12/Source/RecipeBrowser.UIElements/UIRecipeSlot.cs:265、282`），因此 `mineables`/`bugNetables`/`purchasable` 在用户首次开启对应选项时惰性构建。移植版将唯一调用提前到 `RecipeBrowserMod.Load()`（此时 `allowMineables = allowBugNetables = false`），`PrepareGetCraftPaths` 在 RecipePath.cs:119 直接 return；用户之后在 Craft 页勾选"Mineable/Bugnet"只改布尔标志，从不触发缓存构建。`FindCraftPaths` 中两分支均要求 `mineables != null` / `bugNetables != null`（RecipePath.cs:319、338），故永远跳过。
- **影响**：Craft 页"可挖掘（Mineable）"与"捕虫网（Bugnet）"两个扩展合成选项完全无效，且无任何报错提示——用户勾选后重新计算的路径中不会出现采矿/捕捉来源。附带说明：一旦恢复惰性调用，RecipePath.cs:140-142 处 `Main.tile[0,0].active(true)` 的临时改写（继承自上游的探测手法）会真实改写世界左上角图块且永不还原，建议一并修正（探测后 `active(false)` 还原）。
- **修复建议**：在 CraftUI 各复选框回调及 `GetCraftPaths` 入口（或 `CraftPathsImmediatelyNeeded`）恢复调用 `RecipePath.PrepareGetCraftPaths()`；同时在探测器循环结束后还原 `Main.tile[0,0]`。

### RB-C-02 NPC 商店可购买缓存在 Load 时构建，依赖世界状态的商品永久缺失且整局不刷新

- **严重度**：P1（功能错误/数据不完整）
- **位置**：`RecipeBrowser\RecipePath.cs:106`（`if (purchasable == null && allowPurchasable) InitializePurchasable();`，`allowPurchasable` 默认 true）、`:159-186`
- **代码摘录**（RecipePath.cs:166-184）：
  ```csharp
  for (int npcId = 1; npcId < NPCID.Count; npcId++)
  {
      try
      {
          testChest.SetupShop(npcId);
          for (int s = 0; s < 40; s++) { ... list.Add(new ShopEntry(npcId, it.type, it.value)); }
      }
      catch { }
  }
  ```
- **问题分析**：`InitializePurchasable` 在 `Load()` 期间（主菜单、未加载世界、`Main.hardMode == false`、玩家无环境状态）被 `PrepareGetCraftPaths` 触发执行。已查证原版 `Chest.SetupShop(int)`（GameSource/Terraria/Terraria/Chest.cs:1354 起）内部大量读取世界/玩家状态：`Main.hardMode`、`Main.player[Main.myPlayer].ZoneSnow/ZoneJungle`、`Main.bloodMoon`、`Main.dayTime && Main.IsItAHappyWindyDay` 等。因此在 Load 时刻快照的商店目录只含无条件的商品；困难模式商品、生物群系商品、事件商品全部缺失。且 `purchasable` 一旦非 null 即永不重建（`Refresh(false)` 无人调用，只有 Unload 的 `Refresh(true)`）。原版在进入世界后惰性构建并基于 tML `NPCShop` 条目动态判定 `ConditionsMet()`。
- **影响**："可购买（Shop）"扩展合成路径对困难模式及多数条件商品永远不出现；价格取基础 `value`，无 shopCustomPrice/好感度修正（与原版存在偏差，属 TPML 无对应 API 的适配限制）。
- **修复建议**：将 `InitializePurchasable` 改为惰性触发（进入世界后首次计算路径时构建），或在 `Player.OnEnterWorld`/困难模式切换时调用 `RecipePath.Refresh()` 使其重建。

### RB-C-03 扩展合成路径在后台线程读取游戏主状态，与主线程构成数据竞争

- **严重度**：P1（确定的线程安全问题；继承上游 v0.12 同款设计，但代码路径确凿）
- **位置**：
  - `RecipeBrowser\RecipeBrowserMod.cs:195-202`（worker 线程 `result.Start()` 执行入队任务）
  - `RecipeBrowser\RecipePath.cs:188-245`（`GetCraftPaths` → `CalculateHaveItems`）
  - `RecipeBrowser\RecipePath.cs:321`（`Main.LocalPlayer.GetBestPickaxe()`）、`:354-359`（`Main.BestiaryDB.FindEntryByNPCID`）
  - 关联：`UIElements\UIRecipeSlots.cs:196-202`（`new Task(() => { craftPaths = RecipePath.GetCraftPaths(...); craftPathCalculated = true; RecipeCatalogueUI.instance.slowUpdateNeeded = 2; })` 入队）
- **代码摘录**（RecipePath.cs:218-224）：
  ```csharp
  for (int i = 0; i < 59; i++)
  {
      Item item = (i == 58) ? Main.mouseItem : Main.LocalPlayer.inventory[i];
      if (item != null && !item.IsAir && item.type > 0) { dict.Adjust(item.type, item.stack); }
  }
  ```
- **问题分析**：`UIRecipeSlot.CraftPathNeeded` 把计算任务投入 `RecipeBrowserMod.concurrentTasks`，由 `ConcurrentTaskHandler` 在线程池执行。任务体在非主线程读取 `Main.LocalPlayer.inventory`、`Main.mouseItem`、`Main.BestiaryDB`、`LootCache.instance`、`RecipeGroup.recipeGroups` 等主线程可变状态，并在 worker 线程**写回** `slot.craftPaths`/`craftPathCalculated` 与 `RecipeCatalogueUI.instance.slowUpdateNeeded`（后者属 UIElements 报告范围，此处引用关联）。主线程同帧可能在拾取/整理背包，`Item.stack`、`IsAir` 等字段无同步保护。
- **影响**：低概率读到撕裂/不一致状态（把不存在的物品当拥有、把空槽当有货），表现为扩展合成路径偶发错误或 hover UI 异常；`TPML.Core.PinyinHelper` 缓存为 ConcurrentDictionary，无此问题。上游 tML 原版同样如此，风险级别为罕见路径。
- **修复建议**：入队前在主线程先做 `CalculateHaveItems` 快照（把 `Dictionary<int,int>` 作为参数传入任务），或计算完成后统一经主线程队列写回结果字段。

### RB-C-04 收藏面板每次重建追加拖拽目标且永不清理（内存泄漏）

- **严重度**：P1（内存泄漏；触发模式继承上游，但泄漏量在移植版随重建频率累积）
- **位置**：`RecipeBrowser\RecipeBrowserUI.cs:554-593`（`favoritePanel.RemoveAllChildren()` 后反复 `AddDragTarget`）；`UIElements\UIDragablePanel.cs:31-35`（列表无任何移除 API，属关联代码）
- **代码摘录**（RecipeBrowserUI.cs:554-572、591）：
  ```csharp
  favoritePanel.RemoveAllChildren();
  ...
  favoritePanel.AddDragTarget(favGrid);
  favoritePanel.AddDragTarget(favGrid._innerList);
  ...
  favoritePanel.AddDragTarget(prog);   // 每条收藏配方一个 UIRecipeProgress
  ```
- **问题分析**：`UpdateFavoritedPanel` 在每次 `favoritePanelUpdateNeeded`（收藏切换、开关背包、进入世界、配方槽位重建等）时整体重建 favGrid 与全部 `UIRecipeProgress`。`RemoveAllChildren` 只移除子元素，而 `UIDragablePanel.additionalDragTargets` 没有清空/移除逻辑，旧 grid、innerList、每条收藏配方的 `UIRecipeProgress`（持有 `Recipe` 引用）被永久挂在列表上，直到整局结束才可回收。同时 `DragStart/DragEnd` 中的 `additionalDragTargets.Contains(...)` 为线性扫描，列表越长每次拖拽越慢。上游 tML 原版 UpdateFavoritedPanel 有相同的 AddDragTarget 模式（属继承缺陷），但移植版重建更频繁（配方槽位数量变化即触发），累积更快。
- **影响**：长时间会话中内存缓慢增长 + 拖拽命中检测线性退化；UIRecipeProgress 持有的 `Main.recipe` 引用阻碍配方数组元素回收。
- **修复建议**：重建前清空收藏面板的拖拽目标（为 UIDragablePanel 增加 `ClearDragTargets()`，或在 RemoveAllChildren 时同步移除），或仅对固定子元素注册拖拽、列表项改为命中面板自身。

### RB-C-05 ModIndex 变更时 FormatText 返回值被丢弃，循环模组过滤器悬浮文本永不更新

- **严重度**：P2（移植回归，UI 提示缺陷）
- **位置**：`RecipeBrowser\RecipeBrowserUI.cs:122`；`RecipeBrowser\FiltersAndCategories.cs:141-144`
- **代码摘录**（RecipeBrowserUI.cs:121-125）：
  ```csharp
  set
  {
      modIndex = value;
      SharedUI.instance?.ModFilterByFilter?.FormatText(instance?.mods != null && modIndex < instance.mods.Length ? instance.mods[modIndex] : "");
  ```
  （FiltersAndCategories.cs:143）
  ```csharp
  public string FormatText(string modName)
  {
      try { return string.Format(name, modName); } catch { return name; }
  }
  ```
- **问题分析**：原版 `CycleFilter.FormatText`（TModSource/.../CycleFilter.cs:121-127）是**有副作用**的方法：`buttons[i].hoverText = string.Format(...)` 会更新循环过滤器全部按钮（含 modFilter1/modFilter2 子按钮）的悬浮提示。移植版把语义改成了纯函数（返回格式化字符串），而调用方沿用了原版的无返回值调用形式——返回值被丢弃后什么都不发生。结果是"按模组循环过滤"按钮的 tooltip 永远停留在未格式化文案（或不含当前模组名的初始状态）。
- **影响**：切换模组过滤后，循环过滤器按钮的悬停提示不随模组名/当前子过滤器变化，用户无法从提示得知当前过滤目标（功能本身——过滤逻辑——不受影响）。
- **修复建议**：将 `FormatText` 恢复为直接给 `buttons[i].hoverText` 赋值的原版语义（移植版 CycleFilter 保存了 `buttons` 列表，改动局部）。

### RB-C-06 GetClippingRectangle Postfix 全局热路径调用 GetRenderTargets()

- **严重度**：P2（性能，全局生效）
- **位置**：`RecipeBrowser\Patches.cs:22-48`
- **代码摘录**（Patches.cs:29-37）：
  ```csharp
  var gd = spriteBatch.GraphicsDevice;
  int maxW = gd.Viewport.Width;
  int maxH = gd.Viewport.Height;
  var renderTargets = gd.GetRenderTargets();          // 每次调用都分配 + 查询设备
  if (renderTargets != null && renderTargets.Length > 0 && renderTargets[0].RenderTarget is Texture2D rt) { maxW = rt.Width; maxH = rt.Height; }
  ...
  __result.Width = Utils.Clamp(__result.Width, 1, maxW - __result.X);   // 强制 ≥ 1
  ```
- **问题分析**：该 Harmony Postfix 打在**原版** `UIElement.GetClippingRectangle` 上（非 RecipeBrowser 私有路径），所有 overflow-hidden 元素每帧绘制都会触发。`GraphicsDevice.GetRenderTargets()` 每次调用都向驱动查询并返回新分配的绑定数组，在 UI 元素较多的界面（主菜单、背包、RecipeBrowser 自身大量 Grid/Panel）造成每帧多次堆分配，加重 GC 压力。另外原版语义允许返回零宽/零高的裁剪矩形（元素被完全裁掉），此处 `Clamp(..., 1, ...)` 把它改成 1px——被完全裁剪的子元素仍可能画出 1 像素残影（视觉影响极小）。修复异常（XNA `ScissorRectangle` 越界抛 ArgumentException）的初衷合理，clamp 到 RT/视口的做法正确。
- **影响**：全局 UI 帧率与 GC 压力（每帧数十到数百次设备查询/分配）；极小概率的 1px 残影。
- **修复建议**：缓存当前帧的 RenderTarget 尺寸（按帧号或 `Main.GameUpdateCount` 缓存，或在 Begin/End 时更新），避免每元素查询；`Width/Height` 允许为 0（`Clamp(0)`）即可同时满足 ScissorRectangle 合法性与"完全裁剪"语义。

### RB-C-07 模组过滤器图标纹理泄漏与死代码

- **严重度**：P2（资源泄漏）
- **位置**：`RecipeBrowser\RecipeBrowserUI.cs:477-496`
- **代码摘录**（RecipeBrowserUI.cs:479-492）：
  ```csharp
  using (var ms = new MemoryStream(bytes))
  {
      Texture2D val = Texture2D.FromStream(Main.graphics.GraphicsDevice, ms);
      if (val.Width == 80 && val.Height == 80)
      {
          iconTex = val;
      }
      else
      {
          iconTex = val;                    // 两分支完全相同
      }
  }
  ```
- **问题分析**：`UpdateModHoverImage` 在 `modIndexPrevious` 变化时（ModIndex 切换、悬停下拉项、UnblockInput 后恢复）都会从 `icon.png` 新建 `Texture2D`；旧纹理没有 Dispose，XNA/FNA 纹理依赖显式释放，反复在模组间悬停/切换将持续占用 GPU 内存直至 GC 终结器兜底（FNA 终结化不及时且不保证）。`if/else` 两分支内容一致，属无意义死代码（疑似调试残留）。
- **影响**：长时间操作模组过滤器会累积显存占用；代码可读性问题。
- **修复建议**：`SetImage` 前对旧的自建纹理缓存并 Dispose（注意区分共享的 `RBTextures.FilterMod`，不可误释放）；删除相同分支，统一 `iconTex = val;`。

### RB-C-08 并发任务调度器顶层 catch 吞异常后永久停摆

- **严重度**：P2（异常处理导致功能静默失效）
- **位置**：`RecipeBrowser\RecipeBrowserMod.cs:181-211`
- **代码摘录**（RecipeBrowserMod.cs:203-210）：
  ```csharp
  else
  {
      await Task.Delay(100, concurrentTaskHandlerToken.Token);
  }
  }
  }
  catch (OperationCanceledException) { }
  catch (Exception) { }                  // 调度循环内的任何意外异常 => while 永久退出
  ```
- **问题分析**：`try` 包裹整个 `while` 调度循环。除 `Task.Delay` 的 OCE 外，`result.Start()`（例如任务已被外部取消时抛 InvalidOperationException）、`TryDequeue` 之后的任何意外异常都会跳出循环且被 `catch (Exception) { }` 静默吞掉——此后 `concurrentTasks` 仍被继续入队但永不再消费，"扩展合成"的后台路径计算整体静默失效，无日志、无 UI 提示。同时违反项目"禁止吞异常"的一般约定。
- **影响**：调度器一次意外故障即永久停摆且无从察觉。
- **修复建议**：把 try/catch 移入循环体内（单次任务失败仅跳过该任务并记日志，如 `Logger.Error`），或至少在顶层 catch 里输出日志。

### RB-C-09 recipeDictionary 在 Load 时构建，模组配方注册时序存疑

- **严重度**：P2（2026-08-30 复核维持，影响面扩大）
- **位置**：`RecipeBrowser\RecipeBrowserMod.cs:98` → `RecipePath.cs:103-106` → `:74-93`
- **代码摘录**（RecipePath.cs:77-86）：
  ```csharp
  for (int i = 0; i < Recipe.numRecipes; i++)
  {
      Recipe r = Main.recipe[i];
      ...
      list.Add(r);
  }
  ```
- **问题分析**：`InitializeRecipeDictionary` 在 RecipeBrowser 自身 `Load()` 时对 `Main.recipe` 做一次快照。若其它 TPML 内容模组在 RecipeBrowser 之后才向 `RecipeLoader` 注册配方，这些配方将不在 `recipeDictionary` 中，扩展合成树搜索对它们"视而不见"，且 `recipeDictionary` 无失效/重建机制（`Refresh(false)` 无人调用）。原版因惰性调用 `PrepareGetCraftPaths`（进入世界后），此时全部内容已注册完毕，无此时序问题。**不确定点（2026-08-30 复核已确认）**：TPML 加载序列已查明——全部模组配方在 `ContentHost.CompleteLoading()` 才统一注入，晚于 RecipeBrowser.Load 的快照，缺失的是全部模组配方（不限注册顺序），见下方复核标注。另外 >15 条配方的产物被刻意剔除出字典（防爆炸，上游一致），意味着此类物品（如原版若干药水）无法展开合成树——上游同款行为，仅提示。
- **影响**：若时序不利，模组配方的扩展合成路径缺失；无崩溃。
- **修复建议**：确认 TPML 加载顺序；如无法保证，改为惰性构建（首次 `GetCraftPaths` 前构建）或在 `Recipe.UpdateRecipeList` Postfix 中检测 `numRecipes` 变化并重建。

> **【2026-08-30 复核】结论：维持（影响面扩大）。**维持 P2，加载时序已逐文件确证：`LoadInstance.CreateModInstance`（LoadInstance.cs:31-97）**逐模组**执行 `ContentHost.RegisterFromAssembly(mo.assembly)`（:42），`ContentHost.Register` 随即触发 mod.Load（ContentHost.cs:53-56），RecipeBrowserMod.Load 就在此阶段运行并对 `Recipe.numRecipes` 做快照（RecipePath.cs:74-93）。而配方注入发生在**所有模组** Load/Loaded/补丁注册全部完成之后：ModLoader 在 Initialize.cs:128 调用 `ContentHost.CompleteLoading()`（源码注释"所有模组的 Load/Loaded 完成后，统一构建并注入 TPML.Content 配方"）→ `RecipeLoader.SetupRecipes()`（ContentHost.cs:130-140）→ 遍历 `mod.AddRecipes()`/`item.AddRecipes()` 并 `InjectIntoVanilla`（RecipeLoader.cs:26-56）。因此快照时刻全部 TPML 模组配方均未注入，缺失的是**全部**模组配方而非"晚注册模组的"，`recipeDictionary` 仅含原版配方。无自愈路径：`PrepareGetCraftPaths` 全仓库唯一调用点在 RecipeBrowserMod.Load（RB-C-01 已证），`Refresh(true)` 仅 Unload 调用，快照永不重建。影响边界：仅 CraftPath 扩展合成树（FindCraftPaths 使用 recipeDictionary）受累，普通配方目录走 `Main.recipe` 完整数据不受影响。

### RB-C-10 掉落缓存 Setup 在 Load 时静默返回，掉落来源分支可能整局空转

- **严重度**：P2（时序 + 静默失败；有部分自愈路径）
- **位置**：`RecipeBrowser\LootCacheManager.cs:57-68`；`RecipePath.cs:302-317`
- **代码摘录**（LootCacheManager.cs:59-68）：
  ```csharp
  if (LootCache.instance == null) { LootCache.instance = new LootCache(); }
  LootCache.instance.lootInfos.Clear();
  if (Main.ItemDropsDB == null) return;
  ```
- **问题分析**：`LootCacheManager.Setup()` 在 `Load()` 调用（RecipeBrowserMod.cs:97）。若此刻 `Main.ItemDropsDB` 尚未填充（掉落规则注册晚于模组 Load），方法静默返回，`lootInfos` 保持空。`ItemCatalogueUI.Update`（ItemCatalogueUI.cs:242-245）与 `BestiaryUI.Update`（BestiaryUI.cs:191-194）在发现缓存为空时会补跑 `Setup()`，具备自愈；但 `RecipePath.FindCraftPaths` 的 loot 分支（RecipePath.cs:302）只做 `LootCache.instance?.lootInfos != null` 判空后取 `Intersect`——缓存为空时静默产出"无掉落来源"路径，且若用户从不打开物品目录/图鉴页则整局不会触发补建。
- **影响**：扩展合成中"从怪物获取"来源可能缺失；数据查看器（ItemDropViewer）依赖独立的 `EnsureItemDropRates`，首次打开时兜底构建，受影响较小。
- **修复建议**：在 `FindCraftPaths` loot 分支前（或 `GetCraftPaths` 入口）检查 `lootInfos.Count == 0` 时调用 `LootCacheManager.Setup()`；或将 Setup 挪到进入世界后的一次性钩子。

### RB-C-11 Craftable 过滤 O(配方数×可合成数) 线性扫描

- **严重度**：P2（性能；继承上游 v0.12 同款实现）
- **位置**：`RecipeBrowser\RecipeCatalogueUI.cs:528-537`；`RecipeBrowser\ItemCatalogueUI.cs:347-359`
- **代码摘录**（RecipeCatalogueUI.cs:529-536）：
  ```csharp
  int idx = recipeSlot.index;
  bool avail = false;
  for (int i = 0; i < Main.numAvailableRecipes; i++)
  {
      if (idx == Main.availableRecipe[i]) { avail = true; break; }
  }
  if (!avail) return false;
  ```
- **问题分析**：勾选"可合成"过滤器后，`PassRecipeFilters` 对每条候选配方都在 `Main.availableRecipe` 数组中线性查找。大模组环境下配方总数数千、可合成数数百，每次过滤器刷新为 O(n×m)（约百万级比较），在每次切换过滤/每帧 `updateNeeded` 时执行。讽刺的是同文件上方 `UIRecipeSlot.RefreshAvailableRecipesCache()` 已构建了 `bool[Recipe.numRecipes]` 的 O(1) 查询缓存（UIRecipeSlots.cs:31-50），此处未复用。ItemCatalogueUI 的同名过滤同样如此（且额外按 `Main.recipe[Main.availableRecipe[i]].createItem.type` 间接寻址）。
- **影响**：勾选"可合成"时切换分类/搜索有可感知卡顿（中端机约几十 ms 级）；无正确性问题。
- **修复建议**：RecipeCatalogueUI 侧直接改用 `UIRecipeSlot.availableRecipesCache[idx]`；ItemCatalogueUI 侧在过滤前构建 `HashSet<int>`（可合成产物类型集合）。

### RB-C-12 [itemhover] 标签 stack 未钳制

- **严重度**：P3（显示边界）
- **位置**：`RecipeBrowser\TagHandlers\ItemHoverFixTagHandler.cs:118-121,163`
- **代码摘录**：
  ```csharp
  if (int.TryParse(opts[i].Substring(1), out var s)) { stack = s; }
  ...
  item.stack = stack;
  ```
- **问题分析**：`stack` 直接取自标签文本（`/s` 选项或冒号语法第二段），可为 0/负数/超过 `item.maxStack`（如 `[itemhover/s999999999:19]`），未按原版 tML `Math.Min(stack, item.maxStack)` 钳制。绘制与 hover 文案直接显示该值。恶意输入只能来自模组文本/聊天内容，无崩溃路径（`UniqueDraw` 只读）。
- **影响**：极小的显示异常面；无崩溃。
- **修复建议**：解析后 `stack = Math.Clamp(stack, 1, item.maxStack > 0 ? item.maxStack : 9999)`。

### RB-C-13 收藏配方还原匹配忽略 requiredTile

- **严重度**：P3（罕见路径精度）
- **位置**：`RecipeBrowser\RecipeIO.cs:96-117`
- **代码摘录**（RecipeIO.cs:101-115）：
  ```csharp
  if (rec.createItem.type == createType)
  {
      ... if (reqTypes.SetEquals(actualReqTypes)) { return i; }
  }
  ```
- **问题分析**：`Save` 只序列化 createItem + requiredItem（RecipeIO.cs:70-74），`Load` 取第一个"产物相同 + 原料集合相同"的配方。原版存在多张同产物同原料但不同制作站的配方（如不同站点可合成的同一物品），还原的索引可能指向与收藏时不同的配方（所需制作站不同），导致收藏面板显示的"可合成状态"（Craftable/ExtendedCraftable 路径）与收藏时不符。与原版 tML（序列化完整配方对象）相比是 TPML 适配下的精度取舍。
- **影响**：少数多站点同配方物品的收藏在重登后可能绑定到另一条等价配方。
- **修复建议**：`Save` 时补记 `requiredTile`，`Load` 匹配时作为附加条件（不匹配时再回退现逻辑）。

### RB-C-14 ChatManager 标签注册 Unload 不注销；Harmony 失败仅打印

- **严重度**：P3（生命周期清理；2026-08-30 复核维持）
- **位置**：`RecipeBrowser\RecipeBrowserMod.cs:77-80`（注册）、`:150-154`（Unload 未处理）
- **代码摘录**：
  ```csharp
  ChatManager.Register<LinkTagHandler>(new string[] { "l", "link" });
  ...
  public override void Unload()
  {
      concurrentTaskHandlerToken?.Cancel();
      try { concurrentTaskHandler?.Wait(500); } catch { }
      try { harmony?.UnpatchAll("saintcirno9.recipebrowser"); } catch { }
  ```
- **问题分析**：`ChatManager.Register` 的 4 个处理器在 Unload 中未反注册（原版 ChatManager 无 Unregister API，tML 同样存在该限制），若 TPML 支持卸载/重载会残留重复处理器。`harmony.PatchAll` 失败时（Load 内 catch）仅 `Console.WriteLine` 后继续运行，后续依赖 Patches 的功能（如 AdjTiles 联动刷新）静默缺失；Unload 的 `Wait(500)` 超时后后台任务可能仍在写已置空的 UI 静态字段（`RecipeCatalogueUI.instance` 等在 :161-166 置 null），依赖这些代码段的空判（`?.`）避免崩溃——目前审查未发现必然 NRE 路径，标提示级。
- **影响**：仅重载场景与补丁失败场景的隐患。
- **修复建议**：PatchAll 失败时记录到 TPML `Logger.Error` 并考虑置失败标志停用相关功能；Unload 中对并发任务增加 `Wait` 后的强制放弃日志。

> **【2026-08-30 复核】结论：维持（定性修正）。**TPML 已确认支持同进程模组级全量卸载-重载（`LoaderControl.Load()` 在 loadedMod != null 时先 Unload 再重载，LoaderControl.cs:46-97），但原版 `ChatManager.Register` 为字典覆盖语义——`_handlers[names[i].ToLower()] = val`（GameSource/Terraria/Terraria.UI.Chat/ChatManager.cs:58-65），重载后新处理器实例覆盖同名键、不会产生重复处理，仅卸载完成到重载完成的窗口内旧 handler 短暂可达、影响可忽略；"Unload 不注销"由"重复订阅"降级为卫生问题，P3 维持。

### RB-C-15 自研 HJSON 解析器的误解析边界

- **严重度**：P3（当前资源受控，无实际触发）
- **位置**：`RecipeBrowser\Common\RBLanguage.cs:101-201`
- **代码摘录**（RBLanguage.cs:101-107）：
  ```csharp
  int closeCount = 0;
  while (line.EndsWith("}"))
  {
      closeCount++;
      line = line.Substring(0, line.Length - 1).Trim();
  }
  ```
- **问题分析**：解析器以"行含 `:` 即键值对、行尾 `}` 计数退栈"的简化规则工作：值文本若以 `}` 结尾（如 `Toggle: 关闭}`）、单行值含三引号、或键名含 `:`，都会被误切分。已核对 `Resources/Localization/zh-Hans.hjson` 与 `en-US.hjson` 当前内容均不触发这些边界；多行 `'''` 块、空值后跟 `{`、去 `Mods.RecipeBrowser.` 前缀键等主路径均验证正确。另核对全部 `GetText(category, key)` 调用共 48 处引用，键在 zh-Hans/en-US 中均存在（含多行值键 Borders/Favorite/CategoriesSubCategoriesSortsAndFilters），**无悬空键**。
- **影响**：仅当未来词条值出现特殊字符时静默错译。
- **修复建议**：值以 `}` 结尾时视为普通文本值（先判断 `:` 再数 `}`），或对 `target[keyPath]` 赋值前校验 key 非空。

### RB-C-16 搜索防呆依赖上一帧 resultCount

- **严重度**：P3（行为怪癖；继承上游设计）
- **位置**：`RecipeBrowser\RecipeCatalogueUI.cs:755-765`；`RecipeBrowser\ItemCatalogueUI.cs:175-185`
- **代码摘录**（RecipeCatalogueUI.cs:757-764）：
  ```csharp
  if (itemNameFilter == null || itemNameFilter.currentString.Length == 0 || resultCount != 0)
  {
      updateNeeded = true;
      return;
  }
  itemNameFilter.SetText(itemNameFilter.currentString.Substring(0, itemNameFilter.currentString.Length - 1));
  ```
- **问题分析**：`ValidateItemFilter` 在 `OnTextChanged` 时读取的 `resultCount` 是上一次 UpdateGrid 的结果（帧延迟）。当当前过滤词结果为 0 时，用户随后输入的每个字符都会在下一帧被回删（等效"逐字符退格"），行为与上游 tML v0.12 一致（对齐原版注释亦已说明），非移植引入。在无结果状态下输入始终无法留下超过 1 个新字符，属可感知但继承的怪癖。
- **影响**：无正确性问题；与上游一致。
- **修复建议**：如需改进，改为在 UpdateGrid 完成后比较"本次结果为 0 且文本比上次成功查询长"再回退。

> **【2026-08-30 复核】结论：维持。**维持 P3——框架前提已确证：TPML 支持同进程模组全量卸载-重载（`LoaderControl.Load()` 在 loadedMod != null 时先 Unload 再重载，LoaderControl.cs:46-97；`ModLoader.Unload` 逐模组 `mod.Unload()` 并在 finally 中 `ContentHost.UnloadAll()` + Harmony 反注册，ModLoader.cs:42-56 / ContentHost.cs:146-178），重载后模组程序集经 `Assembly.Load(bytes)` 加载为全新程序集实例。但本条目行为为"搜索防呆基于上一帧 resultCount 删字符"（继承上游 v0.12 设计），与卸载/重载前提无关，维持原判。

---

## 已核查为无问题的重点项（避免误报）

- **配方槽位与索引缓存**：`RecipeCatalogueUI.UpdateGrid` 以 `Recipe.numRecipes != recipeSlots.Count` 触发全量重建（RecipeCatalogueUI.cs:298-327），与 favorited 索引联动正确；`RefreshAvailableRecipesCache` 每帧 O(可合成数) 刷新，代价可接受。
- **过滤组合逻辑**：`PassRecipeFilters` 的 ModIndex 主开关 / 循环过滤器 / NearbyChest / Tile / 分类 / 过滤器叠加顺序与原版一致，未见取反错误；`MutuallyExclusiveFilter` 通过双订阅实现互斥（FiltersAndCategories.cs:181-191），先后顺序正确。
- **CraftPath Push/Pop 对称性**：`Push`（CraftPath.cs:564-572、590-596）与 `Pop`（:577-588）的资源消耗/回退对称，`RecipeNode.Clone` 用 MemberwiseClone 保留决策快照（:211-231）注释与实现一致；`HaveItemsNode/HaveItemNode.Clone` 不克隆 children，但因 Clone 时刻树中必无 UnfulfilledNode（`GetCurrent` 先决），实际无害。
- **环检测**：`CheckParentsForRecipeLoopViaIngredients`（CraftPath.cs:88-99）仅移除祖先配方产物类型，配合 FindCraftPaths 的根配方直接原料短路（RecipePath.cs:269-276），未发现可行路径误杀。
- **Patches.AdjTiles 联动**：Prefix/Postfix 状态标志防递归（Patches.cs:67-120），首次快照后仅在变化时 `Recipe.UpdateRecipeList`，逻辑正确。
- **BestiaryUI 槽位数量守恒**：`NPCID.Count - 2 + 66 == npcSlots.Count`（BestiaryUI.cs:189）与实际循环数（-65..Count-1 去 0）一致。
- **规范检查**：范围内无 `FieldInfo/MethodInfo/Invoke` 反射访问原版成员（Publicizer 强类型直连，`LanguageManager._localizedTexts` 为公有化字段直写，合规）；无 `tContentPatch.Utils.Log/DualWriter/Log.Add` 等废弃日志，统一使用 `TPML.Core.Logging`/Console 诊断输出。
- **主线程约束**：UI 构建/更新/绘制、hotkey 触发（RecipeBrowserPlayer.ProcessTriggers）、ItemReceived/收藏面板均在主线程；后台仅 CraftPath 计算与 UIRecipeSlot 缓存写入（已在 RB-C-03 与 UIElements 报告覆盖）。
- **本地化资源键**：全部引用键（含多行值键）在 zh-Hans/en-US 两个资源中均存在，无悬空引用。

## 总体评价

**代码质量印象**：整体移植质量较高。相对 tML v0.12 原版，移植版多处主动修复了上游缺陷（`FindCraftPaths` 不再原地污染 `UnfulfilledNode.item`、`Pop` 增加父节点空判、除法增加 `Math.Max(1, stack)` 兜底、`GetCraftPaths` 空结果时返回部分路径改善 UX、移除反射改 Publicizer 直连），注释如实标注了取舍（Disabled/BossBag/PreHardmodeLikeBossBag 等 TPML 无数据源的省略均有 WALKTHROUGH 记录）。主要问题集中在**"原版惰性初始化 → 移植版 Load 时急切初始化"**这一移植模式上（RB-C-01/02/09/10 四条同根），以及少量全局 Harmony Postfix 的性能意识不足（RB-C-06）。

**共性风险**：
1. **初始化时序**：TPML 的 Load 阶段内容未就绪（掉落库、商店条件、其它模组配方），凡在 Load 做内容快照且无失效机制的缓存都会"快照即永恒"，建议统一改为惰性构建 + 内容变更失效钩子；
2. **静默失败**：大量 `catch { }`（LootCacheManager 逐 NPC、InitializePurchasable、UpdateModHoverImage 等）与调度器顶层吞异常叠加，故障发生后系统继续以"看起来正常"的降级状态运行，排障成本高，建议关键路径至少 `Logger.Warn` 一次；
3. **后台任务与主状态的边界**：CraftPath 计算的后台化沿袭上游，但没有"主线程快照入参、主线程写回结果"的清晰边界，是当前最值得重构的一处（与 UIElements 报告的后台写 UI 字段问题同根）。
