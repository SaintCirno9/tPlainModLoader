# OptimizeAndTool (UI/ServerList/Creative/其余) 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）
- 日期：2026-08-29
- 项目：tPlainModLoader / Mods / OptimizeAndTool（.NET Framework 4.7.2 x86，Harmony 运行时 Patch + tContentPatch 框架）

## 审查范围与规模

- 根目录：`Command.cs`、`ModifyInterfaceLayers.cs`、`SettingUI.cs`
- `Content` 根散文件 7 个、`Content/UI`（8）、`Content/ServerList`（6）、`Content/Creative` 含 ItemSort（8）、`Content/Patch`（4）、`Content/Optimize/ReduceMouseLag`（2）、`Content/EnhancedTooltips`（3）
- `ModLinkage`（3）、`Properties`（1）、`Utils` 含 quickBuild（6）
- 以及 `OptimizeAndTool.csproj`
- **合计 52 个 .cs 文件、约 5184 行代码 + 1 个工程文件**（已按要求排除 Content\QoL、Content\Cheat、Content\Storage、Content\BigBag 及 bin/obj）
- 查证手段：对原版 1.4.4 反编译源（GameSource/）与 tContentPatch / TPML.Content 框架源码做了只读交叉核对（Harmony 转译目标 IL 序列、`Utils.DrawLine` 坐标语义、`IdDictionary.GetName` 抛错行为、`ShimmerTransforms` 查找语义、`UserInterface` 滚轮分发顺序、`RemadeChatMonitor` 消息顺序、`Lighting.GetColor` 重载、原版月球砖/金币幸运数值等）。

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
| --- | --- | --- | --- | --- |
| M-01 | P1 | Content/EnhancedTooltips/EnhancedTooltipPatch.cs:203 | 物品底层数据提示对模组物品调用 `ItemID.Search.GetName` 抛 KeyNotFoundException，每帧异常并中断同帧后续 tooltip 处理器 | 已落地 |
| M-02 | P2 | Content/EnhancedTooltips/ShimmerHelper.cs:115-158 | 模组物品被误判为"可微光分解"，默认开启的微光提示对所有模组物品显示错误的分解材料（根因在 TPML.Content 扩容默认值，待确认） | 未复核 |
| M-03 | P2 | Content/DisplayProjectileInfo.cs:100 | 调试显示 `localAI` 实际输出的是 `p.ai`（复制粘贴错误） | 已落地 |
| M-04 | P2 | Content/Creative/UICreativeInventory.cs:283-309 | 每次列表重建对全部约 5000 个物品执行 `new Item()+SetDefaults`，首开与每次搜索防抖触发时主线程明显卡顿 | 未复核 |
| M-05 | P2 | Content/DisplayItemType.cs:12-35 | 模组重载时重复向静态 `ItemInfo` 注入 lambda，tooltip 行重复（代码 UI 文案自认"重新加载模组后该功能会失控"） | 已落地 |
| M-06 | P2 | Content/PatchGameViewMatrixZoomLimit.cs:69-93、Content/Patch/Patch_Main.cs:14-22 | 转译器匹配失败被双层 `catch{}` 静默吞掉，缩放限制功能失效且无任何日志 | 未复核 |
| M-07 | P3 | Content/ServerList/ServerList.cs:104-112 | `Join` 未校验空 IP / port=0，空条目点加入会停留在"正在连接"画面（与原版行为同构，ESC 可退） | 未复核 |
| M-08 | P3 | ModifyInterfaceLayers.cs:111-117 | 返回主菜单时未关闭创造物品浏览器窗口，重进世界后自动恢复打开 | 未复核 |
| M-09 | P3 | Content/Creative/ItemSort/itemsSort.cs:237-243 | `ItemsSort_Gets2` 边界判断 `>` 应为 `>=`/`ContainsKey`，键不稠密时将抛 KeyNotFoundException（当前常量恰好稠密，未触发） | 未复核 |
| M-10 | P3 | SettingUI.cs:255-643 | `Load` 每次调用向静态 `GetSetReset.OnValUpdate` 追加约 150 个订阅且从不退订，模组重载时旧实例泄漏、重复订阅 | 未复核 |
| M-11 | P3 | ModifyInterfaceLayers.cs:78-104 | "Windows Layer"/"Reforge UI Layer" 绘制回调 `catch { }` 吞掉全部 UI 异常，故障静默 | 未复核 |
| M-12 | P3 | ModLinkage/LinkageSetting.cs:33-39 | 解析成功且无需补齐时仍无条件 `NeedSave=true; Save()`，每次启动重写 LinkageSetting.json | 未复核 |
| M-13 | P3 | Content/EnhancedTooltips/EnhancedTooltipPatch.cs:58-168、232-253、ShimmerHelper.cs:161 | tooltip 每帧重建路径上的分配（HashSet/List/Item/StringBuilder），悬停期间持续产生 GC 压力 | 未复核 |
| M-14 | P3 | Content/PatchGameViewMatrixZoomLimit.cs:108-114、Content/Patch/Patch_Lighting.cs:11-17 | `Lighting.GetColor` 白化仅覆盖 (int,int) 重载，`GetColor(Point,Color)`/`GetColorClamped` 等调用方不受"透视照明"影响（部分场景效果不完整） | 未复核 |
| M-15 | P3 | ModifyInterfaceLayers.cs:207 | `SwitchBigBag(bool fromKeybind)` 参数从未使用 | 未复核 |
| M-16 | P3 | Content/UI/UIDrawer.cs（全文件） | 死代码，模组内无任何引用 | 未复核 |
| M-17 | P3 | ModLinkage/ModQuickButton.cs:37-59、ModQuickSetting.cs:25-41 | 反射+字符串类型名链接外部模组（QuickButton/QuickSetting），加载顺序依赖且静默失败（注：非"反射访问原版成员"违规） | 未复核 |
| M-18 | P3 | Content/Creative/ItemSort/itemsSort.cs、itemsSort_ID.cs | 中文注释以 GBK 存储，按 UTF-8 读取显示为乱码，不利维护 | 未复核 |

未发现 P0 级问题（无崩溃性空引用直连、无存档写入路径、无越界写）。

## 问题详情

### M-01 物品底层数据提示对模组物品抛 KeyNotFoundException
- 严重度：P1（开启该选项后对模组物品确定性触发；框架兜底使其不崩溃，但按帧刷异常并破坏同帧其余 tooltip 功能）
- 位置：`Content/EnhancedTooltips/EnhancedTooltipPatch.cs:203`
- 代码摘录：
  ```csharp
  toolTipLine[numLines] = $"[物品数据] ID: {item.type} | 内部名: {ItemID.Search.GetName(item.type)}";
  ```
- 问题分析：原版 `ItemID.Search` 是 `IdDictionary.Create<ItemID, short>()`（GameSource/Terraria/Terraria.ID/ItemID.cs:13940），其 `GetName` 实现为 `return _idToName[id];`（ReLogic/ReLogic.Reflection/IdDictionary.cs:43-45），id 不存在时抛 `KeyNotFoundException`。全仓库检索确认 TPML.Content / tContentPatch 均未把模组物品 id 注册进 `ItemID.Search`（TPML.Content 只扩容 `ItemID.Sets` 数组与 `ContentSamples.ItemsByType`）。因此当 `ShowMoreDataInfo` 开启且悬停任意 TPML 模组物品时必然抛错。
- 影响：框架层 `MouseText_DrawItemTooltip_GetLinesInfoPostfix` 用单个 try/catch 包住整个 PatchMain 遍历（tContentPatch/ModPatch/Patch_Main.cs:223-239），异常被吞但**该帧余下的所有 PatchMain tooltip 处理器被跳过**（如无限鱼饵提示、套装点亮、物品额外提示的执行顺序取决于注册先后），并且**每帧**触发 `OutputDebug.OutputException`，造成异常日志刷屏与额外开销。
- 修复建议：改为 `ItemID.Search.TryGetName(item.type, out var name)`，模组物品回退到 `TPML.Content.ItemLoader.GetItem(item.type)?.FullName`；或先判断 `item.type >= ItemID.Count` 走模组分支。

### M-02 模组物品被误判为"可微光分解"（待确认：根因在 TPML.Content）
- 严重度：P2（默认开启的功能对全部模组物品显示错误数据）
- 位置：`Content/EnhancedTooltips/ShimmerHelper.cs:115-158`
- 代码摘录：
  ```csharp
  int decraftIndex = ShimmerTransforms.GetDecraftingRecipeIndex(decraftShimmerType);
  if (decraftIndex >= 0 && decraftIndex < Main.recipe.Length) { ... isDecrafting = true; ... }
  ```
- 问题分析：原版语义下 `ItemID.Sets.IsCrafted` 以 -1 表示"不可分解"（`Factory.CreateIntSet()` 默认 -1，SetFactory.cs:111-116）。而 TPML.Content 的 `EnsureArraySizes`（TPML.Content/Core/ItemLoader.cs:88-101）对 `ItemID.Sets` 全部数组做 `Array.CreateInstance + Array.Copy` 扩容，**新增槽位默认值为 0 而非 -1**，且注册模组物品时未回填 `IsCrafted[type] = -1`（全项目检索无此写入）。于是模组物品 `IsCrafted[type]==0` → 原版 `GetDecraftingRecipeIndex` 返回 0（非 -1）→ 本代码将 `Main.recipe[0]` 当作分解配方，给每个模组物品拼出"微光分解: <配方0 材料>"的错误提示行。
- 影响：`ShowShimmerInfo` 默认为 true，悬停任何模组物品都会显示一条虚构的微光分解结果，误导用户。
- 待确认点：本审查未逐行验证 TPML.Content 是否在别处回填该集合默认值；但检索未发现，且 `Array.CreateInstance` 的新槽位为零值是确定的 .NET 语义。根因修复应在 TPML.Content 侧（扩容后把 `IsCrafted/IsCraftedCrimson/IsCraftedCorruption/ShimmerTransformToItem` 新增槽位填 -1），防御性修复可在 ShimmerHelper 增加 `item.type >= ItemID.Count` 时跳过 decraft 判定。
- 附带说明：`GetTransformToItem` 对模组物品同样依赖扩容后的数组与 `ContentSamples.ItemsByType`，因 TPML.Content 已扩容并填充样本，不会抛错（此点已核实）。

### M-03 localAI 调试显示实际输出 ai
- 严重度：P2（明确逻辑错误，但仅影响调试信息显示）
- 位置：`Content/DisplayProjectileInfo.cs:99-100`
- 代码摘录：
  ```csharp
  if (pai.val)
      text = stringHelp(text, "ai: ", p.ai);
  if (plocalAI.val)
      text = stringHelp(text, "localAI: ", p.ai);   // 应为 p.localAI
  ```
- 问题分析：复制粘贴错误，`localAI` 行展示的是 `p.ai` 数组。
- 影响：开启"射弹localAI"调试开关后数据错误，可能误导模组调试。
- 修复建议：`text = stringHelp(text, "localAI: ", p.localAI);`

### M-04 物品浏览器每次重建全量实例化约 5000 个物品
- 严重度：P2（性能）
- 位置：`Content/Creative/UICreativeInventory.cs:267-310`（`update_itemUI`）、`312-335`（`update_item`）
- 代码摘录：
  ```csharp
  itemsID.for_ItemsAll((i) =>
  {
      Item item = new Item();
      if (i < ItemID.Count) { ... item.SetDefaults(i); }
      ...
      if (!searchItem(item, Search_Text)) return;
      UIItemGrid it = new UIItemGrid(item, ...);
      panel_items_wp.Append(it);
  });
  ```
- 问题分析：选择"全部"分类时 `itemsSort.ID` 覆盖全部物品 ID（`itemsSort.load_id` 用 `Math.Max(ItemID.Count, ItemLoader.NextItemID)`，约 5000+）。每次触发 `update_itemUI` 都会对每个 ID 执行 `new Item()` + `SetDefaults`，**搜索过滤发生在 SetDefaults 之后**；构造函数（`update_item(-1,-1)`）与搜索框防抖（3 帧后 `Search_Text` 生效）都会触发全量重建。`Item.SetDefaults` 是较重的调用（初始化默认值、套装/动画数据等）。
- 影响：首次打开浏览器、每次输入搜索词（防抖后）、切换分类时主线程出现可感知卡顿与 GC 峰值；关闭窗口后约 5000 个 UIItemGrid+Item 仍被 `panel_items_wp` 持有不释放。
- 修复建议：按名称/ID 先过滤再 `SetDefaults`；或缓存一次全量 Item 快照，重建时仅做筛选与 UI 复用；窗口关闭时 `panel_items_wp.RemoveAllChildren()` 释放。

### M-05 模组重载后 DisplayItemType 重复注入提示行
- 严重度：P2（已知设计缺陷，重载路径确定性触发）
- 位置：`Content/DisplayItemType.cs:12-35`
- 代码摘录：
  ```csharp
  public override void Load()
  {
      ItemToolTipAdditional.ItemInfo.Add(item => { ... });
  }
  ```
- 问题分析：`ItemToolTipAdditional.ItemInfo` 是静态列表，`Load()` 只 Add 不去重。同模组 UI 文案（CleanRepeatChat.GetUI："重新加载模组后该功能会失控"）表明 TPML 存在同程序集重复 Load 的重载路径，届时同一 lambda 会累积多次，每个物品提示重复显示多行"物品ID"。
- 待确认点：若 TPML 重载总是重新加载程序集（静态字段重置），则不触发；但模组自身文案已承认存在失控场景。
- 修复建议：Load 前先 `ItemInfo.RemoveAll(...)` 或用 `Clear()`；更稳妥的是 ItemToolTipAdditional 提供 `UnLoad` 钩子清空列表。

### M-06 缩放限制转译器静默失败
- 严重度：P3（健壮性；归为轻微因原版 IL 已核对匹配成功，属防御性问题）
- 位置：`Content/PatchGameViewMatrixZoomLimit.cs:69-93`；`Content/Patch/Patch_Main.cs:12-22`
- 代码摘录：
  ```csharp
  try { codeMatcher.MatchStartForward(...); if (codeMatcher.IsValid) {...} }
  catch { }
  return instructions;   // 失败时无任何日志
  ```
- 问题分析：匹配目标已核对为 `Main.DoDraw` 中 `GameViewMatrix.Zoom = new Vector2(ForcedMinimumZoom * MathHelper.Clamp(GameZoomTarget, 1f, 2f))`（GameSource Main.cs:62995，位于 DoDraw 62702 起的方法内），IL 序列与 `.Advance(4).RemoveInstructions(1).InsertAndAdvance(PatchClamp)` 的替换位置（第 5 条指令 Call Clamp）均正确。但双层 `catch{}` 使未来版本 IL 变化导致的失配完全无感知。
- 影响：游戏版本升级后"取消限制/透视照明"缩放部分静默失效。
- 修复建议：失败分支至少 `Logger.Warn` 输出一条日志（规范允许 `LogManager`/`Mod.Logger`）。

### M-07 加入服务器未校验空条目
- 严重度：P3（与原版"最近服务器"入口行为同构，ESC 可退出连接画面）
- 位置：`Content/ServerList/ServerList.cs:104-112`
- 代码摘录：
  ```csharp
  public static void Join(ServerInfo si)
  {
      Main.getIP = si.ip;                       // 新建条目 si.ip == null
      Netplay.ListenPort = si.port;             // 新建条目 port == 0
      ...
      Netplay.SetRemoteIPAsync(Main.getIP, new Action(Main.StartClientGameplay));
      Main.menuMode = 14;
  ```
- 问题分析：原版 `SetRemoteIPAsync`（Netplay.cs:658-683）对 null/空串：`IPAddress.TryParse` 失败后 `Dns.BeginGetHostAddresses` 抛 `ArgumentNullException`，被其内部 `catch (Exception){}` 吞掉，回调永不触发；本方法已先把 `menuMode=14`、statusText="正在连接"，于是画面停留。原版菜单同样无校验（Main.cs:51607 一致写法），但原版入口数据源（已成功连接过的记录/输入框提交）不会为空。
- 影响：对"添加"生成的空条目点击加入会卡在连接画面（可 ESC 返回）。
- 修复建议：Join 前校验 `string.IsNullOrWhiteSpace(si.ip) || si.port <= 0` 直接提示返回。

### M-08 返回主菜单未关闭创造物品浏览器
- 严重度：P3
- 位置：`ModifyInterfaceLayers.cs:111-117`
- 代码摘录：
  ```csharp
  if (Main.gameMenu)
  {
      if (bigBagWindow?.IsOpen == true) bigBagWindow.Close();
      if (AccessoryBagWindow.IsOpen) AccessoryBagWindow.Instance.Close();
      if (InfiniteBuffWindow.IsWindowOpen) InfiniteBuffWindow.Instance.Close();
      return;   // 漏掉 CreativeInventory 的 UICreativeInventory
  }
  ```
- 问题分析：同一 `ui_game_state` 上挂载的创造物品浏览器不在关闭列表中。主菜单期间 `ui_game.Update` 被跳过、Windows 层只在游戏内绘制，故菜单中不可见；但 `IsOpen` 保持 true，重进世界后窗口原样恢复。
- 影响：轻微的 UI 状态不同步；`CreativeInventory.IsHovering` 在菜单中仍返回 true，若有其他逻辑依赖会受影响。
- 修复建议：gameMenu 分支补充 `if (CreativeInventory.IsOpen) CreativeInventory.UI.Close();`

### M-09 ItemsSort_Gets2 边界判断应为 >=
- 严重度：P3（当前调用方常量恰好稠密 0..10，未触发；属脆弱边界）
- 位置：`Content/Creative/ItemSort/itemsSort.cs:237-243`
- 代码摘录：
  ```csharp
  if (id1 > ID.ItemsSort.Count) return null;      // 应为 >= 或 ContainsKey
  if (id2 != null)
  {
      if (id2 > ID.ItemsSort[id1].ItemsSort.Count) return null;  // 同上
      return ID.ItemsSort[id1].ItemsSort[id2.Value];
  }
  ```
- 问题分析：字典 Count 是条目数而非最大键 +1；仅当"键从 0 起稠密"时 `id1 == Count` 才恰好等于越界键。一旦子分类键不再稠密（例如新增分类跳号），`id1/id2 == Count` 会直接 KeyNotFoundException 崩溃（本调用无 try/catch）。
- 修复建议：用 `TryGetValue` 或 `>=` 判断。

### M-10 SettingUI.Load 重复订阅静态事件
- 严重度：P3
- 位置：`SettingUI.cs:255-643`（Load 内约 150 处 `*.OnValUpdate += _ => NeedSave = true;`）
- 代码摘录：
  ```csharp
  CleanRepeatChat.Enable.OnValUpdate += _ => NeedSave = true;
  ...（约 150 条）
  ```
- 问题分析：订阅目标是**静态** `GetSetReset` 的委托字段，`Load` 无对应退订。若同程序集被重复 Load（同 M-05 的重载场景），订阅按次数累积：旧 SettingUI_player 实例被静态 Val 持有无法回收（内存泄漏），且每次值变更多次触发（当前处理器均为幂等 `NeedSave = true`，功能无损但随重载次数线性放大）。
- 修复建议：Load 开头先 `-=` 或改用"一次性注册"（如静态构造/首次 Load 标记）；或给 GetSetReset 提供 `ClearSubscriptions()`。

### M-11 UI 绘制回调吞异常
- 严重度：P3
- 位置：`ModifyInterfaceLayers.cs:82-101`
- 代码摘录：
  ```csharp
  try { ui_game?.Draw(Main.spriteBatch, Main.gameTimeCache); }
  catch { }
  ```
- 问题分析：整帧模组 UI（大背包/饰品箱/物品浏览器）与重铸 UI 的绘制异常被无条件吞掉，窗口消失/渲染残缺时无日志可查。绘制回调吞崩溃是合理的防崩策略，但应记录。
- 修复建议：`catch (Exception ex)` + 节流日志（如首次或每秒一条）。

### M-12 LinkageSetting.Load 每次启动无条件写盘
- 严重度：P3
- 位置：`ModLinkage/LinkageSetting.cs:33-39`
- 代码摘录：
  ```csharp
  if (v is List<bool> d)
  {
      while (d.Count < asd.Count) d.Add(true);
      data = d;
      NeedSave = true;   // 无论是否补齐过条目
      Save();
  }
  ```
- 问题分析：配置解析成功且条目数足够时也会重写文件；`Save()` 内部虽有 `NeedSave` 检查，但此处刚置 true，必然写盘。
- 影响：每次启动一次冗余磁盘写入；与"只有变更才保存"的惯例不符。
- 修复建议：仅当实际补齐了条目时置 `NeedSave=true`。

### M-13 tooltip 每帧重建路径上的分配
- 严重度：P3（悬停物品时 tooltip 每帧重算；单帧成本小但持续）
- 位置：
  - `Content/EnhancedTooltips/EnhancedTooltipPatch.cs:70`（`new HashSet<int>()` + 遍历所有饰品袋 `GetAllBags()`）
  - `Content/EnhancedTooltips/EnhancedTooltipPatch.cs:247`（`CountAllBait` 扫描背包/虚空袋/银行）
  - `Content/EnhancedTooltips/ShimmerHelper.cs:58-103、129、161`（`new List<Item>`、`new Item(...)`、`new StringBuilder()`）
- 问题分析：`MouseText_DrawItemTooltip_GetLinesInfo` 是每帧调用的热路径，以上均为每次调用重新分配；`ApplySetBonusHighlight` 还会遍历全部饰品袋槽位。
- 修复建议：结果缓存按 `item.type` 键控（悬停对象变化或世界事件时失效）；HashSet 提升为复用实例。

### M-14 "透视照明"仅覆盖部分 GetColor 重载
- 严重度：P3
- 位置：`Content/Patch/Patch_Lighting.cs:11-17`；原版 `Lighting.cs:184-222`
- 代码摘录：仅补丁了 `Lighting.GetColor(int, int)`；而 `GetColor(Point, Color)`、`GetColor(int,int,Color)`、`GetColorClamped` 直接调用 `_activeEngine.GetColor(...)`，不经过被补丁的重载。
- 问题分析：`Light.val` 开启后，走上述未补丁重载的调用方（如带原色叠加的绘制）不会被白化，效果不完整、画面不一致。
- 修复建议：如需完整效果，需一并前缀其他重载（注意保持原语义返回 `Color.White * oldColor` 还是纯白需按需求确认）。

### M-15 未使用参数 fromKeybind
- 严重度：P3
- 位置：`ModifyInterfaceLayers.cs:207`
- 代码摘录：`public static void SwitchBigBag(bool fromKeybind = false)`，方法体内未引用。
- 建议：删除参数或实现其语义。

### M-16 UIDrawer 死代码
- 严重度：P3
- 位置：`Content/UI/UIDrawer.cs`（全文件，仓库内无引用，仅一个无关 grep 命中）
- 建议：确认无外部模组使用后删除，或补充使用入口。

### M-17 跨模组链接的脆弱性
- 严重度：P3（设计权衡说明，非规范违例）
- 位置：`ModLinkage/ModQuickButton.cs:34-59`、`ModLinkage/ModQuickSetting.cs:22-41`
- 代码摘录：
  ```csharp
  Type type = mo.assembly.GetType("QuickButton.QuickButton.QuickButton");
  MethodInfo mi = type.GetMethod("Add", BindingFlags.Static | BindingFlags.Public);
  ...
  mi.Invoke(null, new object[] { "OptimizeAndTool.BigBag.Switch", ui_bag });
  ```
- 问题分析：对未被引用的外部模组程序集用反射定位入口是现实做法，**不属于"反射访问原版成员"的 P2 违例**；但字符串类型名/方法签名漂移、目标模组加载顺序晚于本模组时均静默失败（一连串 null return）。
- 建议：失败时输出一条调试日志，便于用户诊断"按钮没出现"。

### M-18 源码注释编码乱码
- 严重度：P3
- 位置：`Content/Creative/ItemSort/itemsSort.cs`、`itemsSort_ID.cs`（中文注释在 UTF-8 视角下为乱码，如 `/// <summary>ȫ"id</summary>`）
- 问题分析：文件以 GBK 保存且无 BOM，现代工具链默认 UTF-8。
- 影响：仅影响可读性/检索，不影响编译产物语义（注释不参与编译）。
- 建议：转换为 UTF-8 保存。

## 已排查未构成问题的事项（防误报记录）

1. **DisplayProjectileInfo 框线坐标**：`Terraria.Utils.DrawLine(Vector2,...)` 内部已减 `Main.screenPosition`（Utils.cs:2859-2870），配合 Game 缩放层与文字的 `- screenPosition` 均正确。
2. **UICreativeInventory 双路径滚轮处理**：原版 `UserInterface.Update` 先分发滚轮事件并立即清零 `PlayerInput.ScrollWheelDeltaForUI`（UserInterface.cs:219-222），再执行元素 Update；事件路径与 Update 兜底路径互斥，不会双重滚动。
3. **CleanRepeatChat 的 `chats.RemoveAt(0)`**：原版 `_messages.Insert(0, ...)`（RemadeChatMonitor.cs:47）最新消息在 index 0，`oldText` 恒跟踪最近一条，逻辑自洽；`DrawChat` 复制的起点换算循环与原版逐行一致。
4. **CopyChat 对 `_messages` 的访问**：Postfix 挂在 `RemadeChatMonitor.Draw` 上，`Main.chatMonitor is RemadeChatMonitor` 必为真，无空引用。
5. **ShimmerHelper 月球砖 5401-5408 与金币幸运 1/100/10000/1000000**：与原版 `GetLunarBrickTransformFromMoonPhase`（ShimmerTransforms.cs:113-126）及 `AddCoinLuck` 上限一致。
6. **UIItemGrid 每帧调用 ItemSlot.LeftClick/RightClick**：与原版 `ItemSlot.Draw` 的每帧调用模式一致，内部有按键沿判别。
7. **Zoom 转译器**：目标 IL 序列在 `Main.DoDraw` 内唯一点位匹配，`Advance(4)` 落点正确（见 M-06 中说明）。
8. **ServerList 的鼠标坐标**：`Main.MouseScreen` 即 `(mouseX, mouseY)`（Main.cs:2915），`UIServerList` 用 `Main.mouseY` 与 `GetDimensions` 比较同坐标系，无缩放错位问题。
9. **MouseLagFixEngine**：仅主线程（Main.Draw 前缀）执行；保留 XNA 按键/滚轮状态、窗口失活短路，语义与原版 `PlayerInput` 读取序列一致。
10. **Harmony 签名**：`Patch_Lighting`、`Patch_ReduceMouseLag`（`Main.Draw` 前缀）、`Patch_RemadeChatMonitor`（`AddNewMessage` 前缀，void 前缀不拦截）签名与返回值语义均正确；`PatchInit` 按本模组 id `PatchAll` 并在 `Unload` 中 `UnpatchAll(patchId)`，配对完整。
11. **线程安全**：范围内未发现工作线程触碰游戏状态/UI/背包的代码；ServerList 的 DNS 解析由原版异步 API 承担。
12. **规范检查**：未发现用反射访问原版成员（ModQuickButton/ModQuickSetting 的反射对象是外部模组，见 M-17）；未发现绕过 Sidecar 生成零散持久化文件（ServerList.json/LinkageSetting.json/setting.json 均走 `ModSetting` 体系）；未发现旧版日志（`tContentPatch.Utils.Log`/`Log.Add` 等）。

## 总体评价

整体代码质量**中等偏好**：结构分层清晰（PatchMain/ModSetting/静态配置中心三层职责明确）、强类型直连访问落实到位、开关粒度极细且配置回填/保存链路完整、Harmony 用法与 tContentPatch 框架约定吻合，转译器 IL 序列与原版 1.4.4 源逐条核对后也确认正确。主要共性风险有三类：

1. **对原版"集合语义"的隐式信任**：直接索引 `ItemID.Search`、依赖 `ItemID.Sets` 扩容后槽位的默认值（M-01、M-02），这类问题在纯原版物品下不可见，一旦模组物品介入即触发，建议统一封装"模组物品安全查询"工具方法。
2. **重载/生命周期假设**：静态集合（ItemInfo、OnValUpdate 订阅、ui 窗口单例）在"同程序集重复 Load"场景下会累积（M-05、M-10），模组自身的 UI 文案也承认该场景存在，建议建立统一的 Load/Unload 对称清理约定。
3. **热路径分配与静默失败**：tooltip 每帧重建中的分配（M-13）与多处 `catch{}`（M-06、M-11）都属于"出了问题无从知晓"的类型，建议至少保留一条日志通道。

P0/P1 面很窄：仅 M-01 一个确定性功能错误（且被框架兜底为不崩溃），存档安全与线程安全方面未发现风险。
