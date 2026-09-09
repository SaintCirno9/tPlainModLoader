# Instavator & QuickButton & QuickSetting & 批量生成 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）
- 日期：2026-08-29
- 审查方式：只读人工审查 + 原版源码（GameSource 1.4.5 反编译）与 TPML 框架源码交叉查证

## 审查范围与规模

| 模组 | 路径 | C# 文件数 | 行数 |
|---|---|---|---|
| Instavator | `tPlainModLoader/Mods/Instavator/` | 9 | 1475 |
| QuickButton | `tPlainModLoader/Mods/QuickButton/` | 6 | 606 |
| QuickSetting | `tPlainModLoader/Mods/QuickSetting/` | 10 | 673 |
| 批量生成 | `tPlainModLoader/Mods/批量生成/` | 3 | 193 |

合计 28 个 C# 文件，约 2947 行（排除 bin/obj）。"批量生成"实为独立控制台工具（net472 Exe，复制模组发布文件），并非游戏内批量实体生成逻辑。

查证过的关键原版/框架语义：
- `WorldGen.PlaceTile`：`tile.liquid > 0` 时对 `TileID.Sets.Torches` 类（含普通火把 style 0）直接 `return false`（WorldGen.cs:59954）；`Collision.EmptyTile` 只检查活跃物块与玩家/NPC 占位，不检查液体（Collision.cs:1361）。
- `Chest.DestroyChest`：箱子非空时返回 `false`（Chest.cs:619）；KillTile 经由该检查拒绝破坏非空箱子（WorldGen.cs:63014 附近）。
- `WorldGen.PlaceWall`：目标格 `wall == 0` 即无条件写入，无邻接要求（WorldGen.cs:75735）。
- `PlaceChest(x, y, 21, false, 44)`：黑曜石箱 placeStyle 确为 44（Item.cs SetDefaults case 2618: `placeStyle = 41 + type - 2615`），style 合法。
- `WorldItem.active => type != 0`，`wi.type = 0` 即等于失活，无幽灵物品残留（WorldItem.cs）。
- `Item.NewItem(null, ...)`：1.4.5 原版函数体不解引用 source，传 null 安全。
- `Item.Check` 消耗链：原版 consumable 自动消耗仅发生在设置过 `itemTime` 的路径（放物块/武具 `ApplyItemTime`）与 `ItemCheck_Shoot`（有 `shoot` 的投掷物）中；Instavator 三件物品 `useStyle=Swing、shoot=0、createTile=-1`，均不触发原版自动消耗，因此 `UseItem` 内手动 `stack--` 是唯一消耗路径（见"排除项"）。
- TPML 钩子：`ContentHookDispatcher` 挂 `Player.ItemCheck` 前缀（CanUseItem）与 `Player.ItemCheck_StartActualUse` 后缀（UseItem）；`ItemLoader.UseItem` 忽略返回值（ModItem.UseItem 的 `bool?` 返回在 TPML 中无实际语义）。
- `TPML.Content.Mod` 基类构造器中已赋值 `Logger`（Core/Mod.cs:39），InstavatorMod 内 `Logger.Info` 有效。
- `ModSetting` 生命周期：全部 `Mod.Load()` → 全部 `ModSetting.Load()` → 全部 `Mod.Loaded()`（ModLoad/ModLoader/Initialize.cs:25-37），QuickSetting 的 Setting.Load 先于 ModQuickButton.Loaded 执行，持久化开关顺序正确。

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| I-1 | P1 | InstavatorShaftBuilder.cs:561-571 | 收纳箱部署强清 2x2 区域，可静默毁掉玩家已有箱子及其内物品 | 已落地 |
| I-2 | P2 | InstavatorShaftBuilder.cs:667-699 | 液体未在放置前清除，含水井段火把必放置失败，且放置计数不校验结果 | 未复核 |
| I-3 | P2 | InstavatorShaftBuilder.cs:701-704 等 | 多人模式下清除物块/墙、删除液体、部署底座均无网络同步 | 未复核 |
| I-4 | P2 | InstavatorShaftBuilder.cs:281-285, 327-331 | 建造中断（退世界/异常）时已提取的宝箱战利品静默丢失 | 未复核 |
| I-5 | P2 | InstavatorShaftBuilder.cs:329, 378；InstavatorPrepatcher.cs:26, 30 | 使用 Console.WriteLine 而非 TPML 统一日志（规范违例） | 未复核 |
| I-6 | P3 | InstavatorPrepatcher.cs:20-24 | 预修补全局关闭 Item.SetDefaults/netDefaults 内联与优化 | 未复核 |
| Q-1 | P2 | UIQuickButton.cs:44-48, 91-111；UIQuickSetting.cs:74, 88-99；UIKeyOrder.cs:101 | 拖动/拖动指示混用屏幕坐标与 UI 坐标，UI 缩放非 100% 时错位 | 未复核 |
| S-1 | P3 | ModQuickButton.cs:26-46 | 通过反射调用 QuickButton.Add（规范灰区） | 未复核 |
| B-1 | P2 | Program.cs:65 | File.Copy 不带 overwrite，目标文件已存在即抛异常并中断整批复制 | 未复核 |
| I-7 | P3 | InstavatorShaftBuilder.cs:631-650, 656 | TryStartBuild 不校验起点是否在世界内，越界任务空跑并产出误导性汇总 | 未复核 |
| I-8 | P3 | InstavatorShaftBuilder.cs:684, 694 | 每格 PlaceWall/PlaceTile 均以 mute=false 播放音效，建造期间音效刷屏 | 未复核 |
| I-9 | P3 | InstavatorShaftBuilder.cs:23-26, 264-277；InstavatorUseGate.cs；InstavatorMod.cs:16 | 多处公共 API/类为死代码；_announced 不随退世界复位 | 未复核 |
| I-10 | P3 | InstaVisual.cs:75-79, 103-105 | 预览渲染空 catch 吞异常；_pixelTexture 静态缓存不随卸载释放 | 未复核 |
| I-11 | P3 | InstavatorShaftBuilder.cs:600-626 | 兜底掉落丢失词缀、超物品槽上限时相互覆盖；硬编码 40 槽 | 未复核 |
| I-12 | P3 | InstavatorShaftBuilder.cs:96-151 | 跨井边的多格物块（箱/梳妆台）只清井内部分，残留半截物块 | 未复核 |
| I-13 | P3 | InstavatorShaftBuilder.cs:183-244 | 每格新建 2-3 个 bool[Main.maxItems] 数组，GC 压力 | 未复核 |
| Q-2 | P3 | QuickButton.cs:50-58, 75-77 | Add/GetContainsKey/GetAllKey 无 dedServ 与空引用防护 | 未复核 |
| Q-3 | P3 | Setting.cs:92-97 | 滑块切换预设未调用 SetPos 重定位，注释声称"立即生效"与行为不符 | 未复核 |
| Q-4 | P3 | UIKeyOrder.cs:112-125 | 拖拽悬停取 20px 内最后匹配项，重叠时目标不确定 | 未复核 |
| S-2 | P3 | KeyOrderSetting.cs:22-27 | OnAddItem 未置 NeedSave，新增条目的顺序表不落盘 | 未复核 |
| S-3 | P3 | QuickSetting.cs:37-46 | SwitchOpenOrClose/AddItem 无 dedServ 防护，服务器上被调用将 NRE | 未复核 |
| S-4 | P3 | SettingKeyBind.cs:13-29；UIKeyBind.cs:16, 36 | keyBind.json 只写不读（冗余持久化）；Lang.menu[195] 魔法索引 | 未复核 |
| B-2 | P3 | SpawnConfig.cs:44-47 | 配置解析失败时用默认配置（C:\）覆写原文件，可能丢失手改配置 | 未复核 |
| B-3 | P3 | SpawnConfig.cs:18-23；Program.cs:12 | Check 不校验 mods 元素与目录存在性；命名空间拼写 BatchSapwn | 未复核 |

计数：P0 = 0，P1 = 1，P2 = 6，P3 = 17（含 2026-08-30 复核调整）。

## 问题详情

### I-1 收纳箱部署强清 2x2 区域，可静默毁掉玩家已有箱子及其内物品

- 严重度：P1（确定的数据丢失路径，触发条件明确但属罕见位置重合）
- 位置：`Instavator/Instavator/Content/Logic/InstavatorShaftBuilder.cs:561-571`（另及 551-558 底座放置）

```csharp
for (int cx = chestLeftX; cx <= chestLeftX + 1; cx++)
{
    for (int cy = chestTopY; cy <= chestTopY + 1; cy++)
    {
        Tile cur = Framing.GetTileSafely(cx, cy);
        if (cur.active())
        {
            WorldGen.KillTile(cx, cy, false, false, true);   // noItem=true
            cur.ClearEverything();                            // 无条件强制清格
        }
    }
}
int chestIndex = WorldGen.PlaceChest(chestLeftX, chestTopY, (ushort)TileID.Containers, false, 44);
```

- 问题分析：部署收纳箱前，先对 20 个候选位（玩家脚下两侧 3~31 格，InstavatorShaftBuilder.cs:536）逐一"清理杂物"。若候选位恰有玩家放置且装有物品的箱子，原版 `KillTile` 会因 `Chest.DestroyChest` 失败（箱子非空，Chest.cs:619）而拒绝破坏；但随后 `ClearEverything()` 无条件把物块抹掉。结果是箱子物块消失，而 `Main.chest` 中的箱子数据连同全部物品仍残留（变成不可访问的幽灵箱），玩家的箱内物品实际丢失；且 `noItem=true` 抑制了任何掉落。底座铺设 `WorldGen.PlaceTile(..., forced: true, ...)`（556 行）同样可 forced 覆压多格物块。
- 影响：特定条件下玩家箱子被静默清空（数据丢失）；残留箱子数据还会占用 `Main.chest` 槽位。
- 修复建议：清理前检查目标格是否为容器类（`TileID.Containers/Containers2/Dressers`），是则跳过该候选位；或先走与 `HandleChestAt` 一致的"提取→DestroyChest→KillTile"流程。

### I-2 液体未在放置前清除，含水井段火把必放置失败，且放置计数不校验结果

- 严重度：P2（边界条件：水体/岩浆区、海洋边缘点击时必现）
- 位置：`InstavatorShaftBuilder.cs:667-699`（ProcessCell 放置）、`168-246`（SafeClearTileAndCollect 不处理液体）、`759-776`（DrainResidualLiquidsPass）、`696-698`（计数）

```csharp
if (desiredTile > 0 && (!tile.active() || tile.type != desiredTile))
{
    WorldGen.PlaceTile(x, y, desiredTile, false, false, job.PlayerWhoAmI, 0);
    changed = changed || (tile.active() && tile.type == desiredTile);
    if (desiredTile == TileID.Rope) job.PlacedRopes++;      // 不校验是否放置成功
    else if (desiredTile == TileID.Torches) job.PlacedTorches++;
    else if (desiredTile == TileID.ObsidianBrick) job.PlacedBricks++;
}
```

- 问题分析：ProcessCell 遇 `tile.liquid > 0` 只累加 `DrainedLiquids` 并调用 SafeClearTileAndCollect，而后者完全不动液体；随后立即 `PlaceTile`。已查证原版 `PlaceTile` 在 `tile.liquid > 0` 时对火把（`num == 4` 非 style 8/11/17）直接返回 false（WorldGen.cs:59954-59961）。井道内含水/岩浆的格子（挖到含水层、地下湖、海洋边缘）火把全部放置失败；绳索与实体砖虽不被液体阻断，但被玩家/NPC 身位占用的格子也会被 `Collision.EmptyTile` 拒绝。液体要到任务末尾 `DrainResidualLiquidsPass`（6 遍，仅直接删液体）才清除，此后不会再回头补放。同时 696-698 行计数无条件递增，`PlacedRopes/PlacedTorches/PlacedBricks` 统计虚增（与 `PlacedWalls` 校验后计数的行为不一致，684-689 行）。
- 影响：含水井段照明缺失；建造汇总统计不可信。
- 修复建议：ProcessCell 在放置前直接置 `tile.liquid = 0`（或先入 drain 队列）；放置后按返回值/物块状态计数；DrainPass 结束后对未达标格子补放一轮。

### I-3 多人模式下清除物块/墙、删除液体、部署底座均无网络同步

- 严重度：P2（兼容隐患；单人/主机模式无影响）
- 位置：`InstavatorShaftBuilder.cs:701-704`（唯一的同步点）、`168-246`（清格无同步）、`759-776`（删液体无同步）、`551-558`（部署底座 PlaceTile 无同步）、`Instavator.cs:58-65`（消耗品手动扣减无背包同步）

```csharp
if (changed && Main.netMode == 2)
{
    NetMessage.SendTileSquare(-1, x, y, 1, 1, TileChangeType.None);
}
```

- 问题分析：代码有 `Main.netMode == 2` 的服务端分支意图（HandleChestAt、DeployLoot 有 SendData 34/32），但只有"放置成功"的格子会 SendTileSquare；SafeClearTileAndCollect 清除的物块/墙、DrainResidualLiquidsPass 的液体删除、部署底座的 PlaceTile 均不同步。服务器与客户端世界状态漂移：客户端看到的井道内仍有旧物块/液体。另外 `UseItem` 内 `Item.stack--` 走原版背包数据但未发背包同步包（消息 5），多人下客户端物品数不同步。
- 影响：多人游戏世界不一致；消耗品数量显示错误。
- 修复建议：清格/清墙/删液体后统一 SendTileSquare；消耗品改走带同步的消耗路径或补发背包同步；或明确限制仅单人使用并在多人禁用（info.json 声明）。

### I-4 建造中断（退世界/异常）时已提取的宝箱战利品静默丢失

- 严重度：P2（罕见路径数据丢失 + 吞异常后状态不一致）
- 位置：`InstavatorShaftBuilder.cs:279-285`（gameMenu 直接丢弃）、`327-331`（异常捕获后丢弃）、`127-150`（HandleChestAt 已清空宝箱）

```csharp
if (Main.gameMenu)
{
    _activeJob = null;   // CollectedItems 一并丢弃，宝箱内容此前已被 TurnToAir
    return;
}
...
catch (Exception ex)
{
    Console.WriteLine($"[Instavator] 分帧建造异常，已停止当前任务: {ex}");
    _activeJob = null;
}
```

- 问题分析：`HandleChestAt` 在挖掘过程中即时提取宝箱物品（Clone 进 `job.CollectedItems` 并将原物品 `TurnToAir`），物资要到 `FinishJob` 才落袋。若中途退出世界或任意一格处理抛异常，任务与已收集物品一并丢弃——宝箱内容既不在世界也不在玩家手上。异常路径只 Console 输出，无任何玩家可见提示。
- 影响：玩家战利品丢失且无感知；异常路径静默。
- 修复建议：中断时把 CollectedItems 兜底掉落在任务起点（或直接在提取时就地掉落由磁石/玩家拾取）；异常路径改用 Logger.Error 并向玩家发提示。

### I-5 使用 Console.WriteLine 而非 TPML 统一日志（规范违例）

- 严重度：P2（项目规范违例）
- 位置：`InstavatorShaftBuilder.cs:329, 378`；`InstavatorPrepatcher.cs:26, 30`

```csharp
Console.WriteLine($"[Instavator] 建造完成: 类型={job.Variant}, ...");
```

- 问题分析：项目规范要求 Mod 类用内置 `Logger`，非 Mod 类用 `LogManager.GetLogger("Name")`。静态类 `InstavatorShaftBuilder` 与 Prepatcher 直接 Console.WriteLine，绕过了统一日志的级别/落盘体系。
- 影响：日志散落、无法统一检索与分级。
- 修复建议：`InstavatorShaftBuilder` 内建 `private static readonly ILogger Logger = LogManager.GetLogger("Instavator");`；Prepatcher 若运行早于日志系统则保留 Console 可接受，建议注明。

### I-6 预修补全局关闭 Item.SetDefaults/netDefaults 内联与优化

- 严重度：P3（影响全游戏物品初始化路径）
- 位置：`Instavator/Instavator/InstavatorPrepatcher.cs:20-24`

```csharp
foreach (var method in itemType.Methods.Where(m => m.Name == "SetDefaults" || m.Name == "netDefaults"))
{
    method.NoInlining = true;
    method.NoOptimization = true;
}
```

- 问题分析：这是全局性 Cecil 预修补（所有原版物品的 SetDefaults/netDefaults 都被关掉内联与优化），注释称"确保 Harmony 拦截 100% 生效"，但本模组（及 TPML.Content 的 ContentHookDispatcher）并未对 `Item.SetDefaults` 打 Harmony 补丁。不排除是为 TPML 引擎其它补丁兜底，但在 Instavator 内看不出收益，却带来全局性能成本。
- 不确定点：若 TPML.Content 引擎（ItemLoader 注册流程）依赖该方法不被内联，则本补丁是框架兜底，应移到框架而非 Instavator。
- 修复建议：确认无依赖后删除；若有依赖，迁移至 TPML.Content 引擎自身的预修补，避免挂在内容模组上。

> **【2026-08-30 复核】结论：调整（P2 → P3）。**依赖关系确认：TPML.Content 引擎确对 `Item.SetDefaults(int, ItemVariant)` 与 `Item.netDefaults(int)` 打了 Harmony Prefix（ContentHookDispatcher.cs:141-167），Mod 物品注册依赖该拦截，但预修补本身冗余——Harmony 2.x 在 patch 应用时会对目标方法自动执行 MakeMethodNoInline（阻止 patch 之后 JIT 的调用点内联绕过 detour），且 `Item.SetDefaults` 是数千行的巨型 switch，Windows JIT 的内联阈值本就决定其不会被内联；`netDefaults` 的理论内联风险仅覆盖"patch 应用前已被 JIT 且内联了 netDefaults 的调用点"，启动期此类调用点几乎不存在，预修补至多是"patch 前窗口"的双保险。性能代价真实但轻微：`NoOptimization` 使全游戏每次物品初始化（ContentSamples 构建、读档、生成）都走未优化机器码——低频路径、无每帧影响、无正确性风险。归属错位属实：引擎级全局 IL 修改挂在内容模组而非框架，Instavator 自身并未 patch SetDefaults，模组作者无法感知其全局影响。

### Q-1 拖动/拖动指示混用屏幕坐标与 UI 坐标，UI 缩放非 100% 时错位

- 严重度：P2（UI 缩放 ≠ 100% 时功能错误；默认 1080p/缩放 100% 下无感）
- 位置：`QuickButton/QuickButton/QuickButton/QuickButton/UIQuickButton.cs:44-48`（记录偏移用 UI 空间 `e.MousePosition`）与 `91-111`（拖动/钳制用屏幕空间 `Main.mouseX/Y、Main.screenWidth`）；`UIKeyOrder.cs:101`（UI 缩放绘制层内用 `Main.mouseX` 定位指示符）；`QuickSetting/QuickSetting/QuickSetting/QuickSetting/UIQuickSetting.cs:74, 88-99`（同类）

```csharp
btn.OnRightMouseDown += (e, s) =>
{
    isMove = true;
    moveOff = e.MousePosition - new Vector2(Left.Pixels, Top.Pixels);  // UI 空间
};
...
if (isMove)
{
    Left.Pixels = Main.mouseX - moveOff.X;   // 屏幕空间，UI 缩放≠1 时不等价
    Top.Pixels = Main.mouseY - moveOff.Y;
}
```

- 问题分析：原版 UserInterface 会把鼠标坐标按 UI 缩放逆变换到 UI 空间后再派发事件，`UIElement.Left/Top.Pixels` 也是 UI 空间量；而 `Main.mouseX/Y`、`Main.screenWidth/Height` 是原始屏幕空间。两套坐标系混用后，在 UI 缩放 150%/200%（大分辨率常见）下拖动位置跳变、边界钳制失效；UIKeyOrder/UIQuickSetting 的拖拽指示符绘制同理错位。
- 影响：高 UI 缩放下悬浮按钮拖动无法对准鼠标、可被钳到错误位置；排序拖拽指示符偏移。
- 修复建议：统一用事件参数中的 UI 空间坐标（`e.MousePosition`）并在 Update 中跟踪当前帧的 UI 空间鼠标位置（或自行乘 `Main.UIScale` 逆矩阵）；钳制边界换算为 UI 空间尺寸。

### S-1 通过反射调用 QuickButton.Add（规范灰区）

- 严重度：P3（规范灰区；跨模组可选依赖的现实约束需权衡）
- 位置：`QuickSetting/QuickSetting/QuickSetting/ModLinkage/ModQuickButton.cs:26-46`

```csharp
Type type = mo.assembly.GetType("QuickButton.QuickButton.QuickButton");
...
System.Reflection.MethodInfo mi = type.GetMethod("Add", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
...
mi.Invoke(null, new object[] { "QuickSetting.SwitchOpenOrClose", ui_img });
```

- 问题分析：项目规范"严禁使用反射（如 FieldInfo、MethodInfo、Invoke 等）访问原版成员"，本处反射的是另一个模组的静态方法，严格说不在规范字面范围内，且是"QuickButton 可能未安装"这一可选依赖的常见实现手段。但仓库内 QuickButton 与 QuickSetting 是同一方维护的配套模组，规范精神是强类型直连。
- 不确定点：跨模组可选依赖是否豁免于零反射规范。
- 修复建议：优先在 tContentPatch 增加跨模组服务注册/查询 API（如 ModLoader.GetModInstance + 接口），或把该 linkage 移入 QuickButton 自身（安装 QuickSetting 时自动注册），消除字符串级耦合（"QuickButton.QuickButton.QuickButton" 类型路径改名即静默失效，且无编译期检查）。

> **【2026-08-30 复核】结论：调整（P2 → P3）。**`QuickButton.Add` 确为 `public static void Add(string key, UIElement uie)`（QuickButton.cs:50-58），但 `QuickSetting.csproj` 的引用清单仅有 System.Net.Http/XNA/Terraria/ReLogic/tContentPatch.csproj（Private=false），并无 QuickButton 的项目或程序集引用——TPML 各模组经独立 `Assembly.Load` 加载，强类型直连必须先建立编译期引用，即形成硬依赖，与代码中"QuickButton 未安装则 `mo == null return`"的可选联动设计（ModQuickButton.cs:23-24）直接矛盾。在"可选安装 + 无编译期依赖"的现状下反射是必要的实现手段，"反射完全多余"不成立。项目规范 §4.1 禁止的是反射访问**原版成员**，跨模组可选依赖的反射属规范字面之外的灰区，降为灰区提示；真实短板是字符串契约硬编码（`"QuickButton.QuickButton.QuickButton"`/`"Add"`）与失败静默，属维护性问题而非规范违例。

### B-1 File.Copy 不带 overwrite，目标文件已存在即抛异常并中断整批复制

- 严重度：P2（功能错误：工具重复执行必然失败）
- 位置：`批量生成/批量生成/Program.cs:65`（Spawn 39-53 调用链）

```csharp
File.Copy(form, to);   // 目标已存在 → IOException，向上冒泡中断整批
```

- 问题分析：`File.Copy(string, string)` 在目标存在时抛 IOException；异常沿 `CopyFile → Spawn → config.For(mods.ForEach) → Main` 冒泡，被 Main 的 catch 捕获后整个批次终止。第二次运行工具时（目标目录已有上次产物）第一份已存在文件即中断全部后续复制。
- 影响：工具无法幂等重跑，批量发布流程中断。
- 修复建议：`File.Copy(form, to, overwrite: true)`，或在 CopyFile 内 catch 后打印跳过并继续。

### I-7 TryStartBuild 不校验起点是否在世界内，越界任务空跑并产出误导性汇总

- 严重度：P3（边界条件，罕见路径）
- 位置：`InstavatorShaftBuilder.cs:631-650`（TryStartBuild）、`656`（ProcessCell 逐格丢弃）

```csharp
int startX = (int)(mouseWorld.X / 16f);
int startY = (int)(mouseWorld.Y / 16f);
var plan = new InstavatorBuildPlan(startX, startY, endY, minOffset, maxOffset);
```

- 问题分析：仅在逐格处理时按 `x < 10 || x >= maxTilesX - 10 ...` 丢弃（656 行），任务本身照常启动、播放音效、扣物品（UseItem 在 TryStart 返回 true 时扣减）、跑满全部帧数并生成 `LastBuildSummary`/完成提示。鼠标位于世界边缘外（放大视野可达）时产生"空任务"。
- 影响：白白消耗一个物品并弹出"建造完成"提示，统计误导。
- 修复建议：TryStartBuild 内先校验 `startX/startY` 位于 [10, maxTiles-10)，否则返回 false。

### I-8 每格 PlaceWall/PlaceTile 均以 mute=false 播放音效，建造期间音效刷屏

- 严重度：P3（性能/体验）
- 位置：`InstavatorShaftBuilder.cs:684, 694`

```csharp
WorldGen.PlaceWall(x, y, desiredWall, false);
...
WorldGen.PlaceTile(x, y, desiredTile, false, false, job.PlayerWhoAmI, 0);
```

- 问题分析：全井道（Full 约 7×1200 ≈ 8400 格）每格放置墙/砖/绳/火把都会触发原版音效播放，分帧后仍有每帧数十次播放，造成声音堆积与无谓开销。
- 修复建议：传 `mute: true`，任务完成时统一播放一次提示音。

### I-9 多处公共 API/类为死代码；_announced 不随退世界复位

- 严重度：P3（可维护性）
- 位置：`InstavatorShaftBuilder.cs:23-26`（IsInputLocked/PendingCellCount/LastBuildSummary 无消费者）、`264-277`（BuildFullInstavator 等三个包装无调用方）、`InstavatorUseGate.cs`（整类无引用）、`InstavatorMod.cs:16`（ModInstance 只赋值不使用）、`InstavatorMod.cs:46-57`（`_announced` 永不复位）

```csharp
private bool _announced = false;
public override void UpdatePrefix(Player This, int playerI)
{
    if (!_announced && This.whoAmI == Main.myPlayer && !Main.gameMenu) { _announced = true; ... }
}
```

- 问题分析：InstavatorUseGate 等设计的"防连按"机制从未接线；公告 `_announced` 在会话期内置位后不随退世界复位，换世界不再提示（无功能性危害）。
- 修复建议：删除死代码或接线 UseGate；公告改由 OnEnterWorld 钩子驱动并按世界重置。

### I-10 预览渲染空 catch 吞异常；_pixelTexture 静态缓存不随卸载释放

- 严重度：P3（异常处理/资源）
- 位置：`Instavator/Instavator/Content/Systems/InstaVisual.cs:75-79, 103-105`

```csharp
catch
{
}
```

- 问题分析：DrawAreaPreview 捕获所有异常且不记录，纹理创建/绘制失败将无感失效；静态 `_pixelTexture` 在模组卸载时未 Dispose（有 `IsDisposed` 重建逻辑，泄漏规模为单张 1x1 纹理，轻微）。
- 修复建议：至少 `catch (Exception ex) { Logger.Error(...); }` 一次后置标志停用预览；模组 Unload 时释放纹理。

### I-11 兜底掉落丢失词缀、超物品槽上限时相互覆盖；硬编码 40 槽

- 严重度：P3（罕见路径）
- 位置：`InstavatorShaftBuilder.cs:600-626`、`536`（20 个候选位 × 40 槽 = 800 件上限）

```csharp
for (int slot = 0; slot < 40 && itemCursor < items.Count; slot++)
{
    chest.item[slot] = items[itemCursor++].Clone();
}
...
Item.NewItem(null, player.Center, leftover.type, leftover.stack);   // 词缀信息未传入
```

- 问题分析：超出 20 箱容量的物资走 `Item.NewItem` 掉落兜底：带词缀的不可堆叠物资（原 Clone 保留词缀）在这里只按 `type/stack` 生成，词缀丢失；单帧大量生成超过 `Main.item` 槽位（400）上限时会复用/覆盖槽位造成丢失。另 `slot < 40` 硬编码，未用 `chest.item.Length`。
- 修复建议：兜底改用 `Item` 克隆直接设置进世界物品槽或 NewItem 的 prefix 参数；`chest.item.Length` 替代 40。

### I-12 跨井边的多格物块只清井内部分，残留半截物块

- 严重度：P3（边界条件）
- 位置：`InstavatorShaftBuilder.cs:96-151`（HandleChestAt）、`168-246`

- 问题分析：宝箱 2x2/梳妆台 3x2 若横跨井道边缘，只有井内格子被处理：数据层面整箱被提取/注销（按左上角坐标），但井外列的物块格不会被 KillTile，残留无数据的"半截箱"贴图，破坏时不再掉箱本体。反向情况（HandleChestAt 因目标格在井边而触发时）会把井外部分一并注销物块数据，属于视觉残留而非数据损坏。
- 修复建议：处理容器时按 frame 推导完整占用矩形，全部格一并 KillTile，或至少对井外残格调用 SquareTileFrame 修正。

### I-13 每格新建 2-3 个 bool[Main.maxItems] 数组，GC 压力

- 严重度：P3（性能，建造期）
- 位置：`InstavatorShaftBuilder.cs:183-244`

```csharp
bool[] itemActiveBefore = new bool[Main.maxItems];
```

- 问题分析：每处理一个活跃格分配最多 3 个 400 长度 bool 数组（约 1.2KB×3），每帧 128 格下约 0.5MB/帧的临时分配，建造约 70 帧累计 ~35MB Gen0 分配量。
- 修复建议：复用 BuildJob 内的两个预分配缓冲（CaptureItemSnapshot/CollectNewItems）。

### Q-2 Add/GetContainsKey/GetAllKey 无 dedServ 与空引用防护

- 严重度：P3（罕见路径 NRE）
- 位置：`QuickButton/QuickButton/QuickButton/QuickButton/QuickButton.cs:50-58, 75-77`

```csharp
public static void Add(string key, UIElement uie)
{
    if (key == null || uie == null) return;
    if (keys.Contains(key) == false) keys.Add(key);   // dedServ 下 keys == null
    ui_qb.Add(key, uie);                              // dedServ 下 ui_qb == null
}
```

- 问题分析：`Load()` 在 `Main.dedServ` 时提前返回，`keys`/`ui_qb` 保持 null；其它模组若在服务器上调用 `Add/GetContainsKey/GetAllKey`（未自行判 dedServ）将 NRE。SetPos/SetMovePos/Initialize_Key 均有防护，唯独这三个最可能被外部调用的 API 没有。
- 修复建议：与 SetPos 一致补充 `if (Main.dedServ || ui_qb == null) return;`。

### Q-3 滑块切换预设未调用 SetPos 重定位，注释声称"立即生效"与行为不符

- 严重度：P3（功能小缺陷）
- 位置：`QuickButton/QuickButton/QuickButton/QuickButton/Setting.cs:92-97`（对比复位按钮 72-78 行有 SetPos）

```csharp
item_vs.OnValUpdate += v =>
{
    data.btnPos = (int)v;
    data.btnMoveX = data.btnMoveY = null; // 切换预设时清除自定义位置，确保预设立即生效
    NeedSave = true;
};
```

- 问题分析：清除了持久化的自定义位置数据，但按钮当前的 Left/Top（仍是旧自定义位置）没有被 `QuickButton.SetPos(data.btnPos)` 重置，界面上按钮原地不动，直到下次启动/Setting.Load 才生效；而"按钮复位"按钮则即时生效，两处行为不一致。
- 修复建议：OnValUpdate 中追加 `QuickButton.SetPos(data.btnPos);`。

### Q-4 拖拽悬停取 20px 内最后匹配项，重叠时目标不确定

- 严重度：P3（轻微逻辑缺陷）
- 位置：`QuickButton/QuickButton/QuickButton/QuickButton/UIKeyOrder.cs:112-125`

```csharp
for (int i = 0; i < kis.Count; ++i)
{
    ...
    if (d > 20) continue;
    kis[i].isLight = true;
    move2 = kis[i];   // 后者覆盖前者
}
```

- 问题分析：鼠标与多个项中心距离均 <20px 时 `move2` 取遍历序最后者，且多个项同时高亮；应取距离最小者。
- 修复建议：记录最小距离项并只高亮该项。

### S-2 OnAddItem 未置 NeedSave，新增条目的顺序表不落盘

- 严重度：P3（影响轻微：默认顺序即注册顺序）
- 位置：`QuickSetting/QuickSetting/QuickSetting/QuickSetting/KeyOrderSetting.cs:22-27`

```csharp
QuickSetting.OnAddItem = s =>
{
    if (data.Contains(s) == false) data.Add(s);
    QuickSetting.SetKeyOrder(data);   // 未设 NeedSave
};
```

- 问题分析：新条目加入内存顺序表但不标记保存；只有发生交换（OnSwitchItem 内 `NeedSave = true; Save()`）或关闭设置窗口时其它 Dirty 设置连带写盘（KeyOrderSetting 无 UI，窗口关闭时的 `SaveAllDirty` 只保存 `NeedSave==true` 的项）。进程退出时 ProcessExit 的 SaveAllDirty 同样跳过。由于未保存时下次按注册顺序重建，实际观感一致，仅在"已保存过旧顺序 + 新增条目"场景下新条目位置可能不稳定。
- 修复建议：OnAddItem 中补 `NeedSave = true;`。

### S-3 SwitchOpenOrClose/AddItem 无 dedServ 防护

- 严重度：P3（罕见路径 NRE）
- 位置：`QuickSetting/QuickSetting/QuickSetting/QuickSetting/QuickSetting.cs:37-46`

```csharp
public static void SwitchOpenOrClose()
{
    if (ui_qs.IsOpen) ui_qs.Close();   // dedServ 下 ui_qs == null
    else ui_qs.Open(ModifyInterfaceLayers.ui_state);
}
```

- 问题分析：与 QuickButton 同类问题：`ui_qs` 仅在客户端创建，服务器上被外部模组调用 `AddItem`/`SwitchOpenOrClose` 会 NRE。当前内部调用链（按键/按钮）仅客户端触发，风险来自公开 API。
- 修复建议：两个静态方法加 `if (ui_qs == null) return;`。

### S-4 keyBind.json 只写不读；Lang.menu[195] 魔法索引

- 严重度：P3（冗余持久化 + 轻微兼容隐患）
- 位置：`QuickSetting/QuickSetting/QuickSetting/KeyBind/SettingKeyBind.cs:13-29`；`UIKeyBind.cs:16, 36`

```csharp
public override Type DataType => typeof(string);
public override void Load(object v)
{
    // 统一由 KeybindLoader 从 input profiles.json 进行持久化恢复
    QuickSettingKeybind.Initialize();   // v 被忽略
}
public override object GetSaveData() => QuickSettingKeybind.GetCurrentBoundKey();  // 每次设置界面保存都写 keyBind.json
```

- 问题分析：设置项每次保存都会写 keyBind.json，但 Load 有意忽略读回值（注释声明持久化由 KeybindLoader 统一负责），形成只写不读的冗余外置文件；按键实际绑定由统一 KeybindLoader 的 input profiles 管理，此处 `GetSaveData` 可删。另 `Terraria.Lang.menu[195]` 为魔法索引，其文本语义（用作"未绑定"占位）未能在本地化文件中核实，若 1.4.5 调整索引将显示无关文案。
- 修复建议：SettingKeyBind 改为 `HasUI` 展示 + 不落盘（或 FilePath => null，框架对 null 不保存）；Lang.menu 索引换成具名键。

> **【2026-08-30 复核】结论：维持 P3。**keyBind.json"读回值被有意忽略"属实：框架侧 `ModSetting.Read()` 确按 FilePath 读文件并将值传入 `Load(object v)`（tContentPatch/ModLoad/Inheritance/ModSetting.cs:128-137），而 `SettingKeyBind.Load` 有意忽略 `v`、仅调 `QuickSettingKeybind.Initialize()`（SettingKeyBind.cs:16-20，注释声明持久化由 KeybindLoader input profiles 负责），`GetSaveData` 却每次保存写 keyBind.json（SettingKeyBind.cs:29），属冗余持久化。Lang.menu[195] 语义正确：`Lang.cs:483-485` 的 `menu[j] = Language.GetText("LegacyMenu." + j)` 使 menu[195] = LegacyMenu.195，原版按键绑定设置列表在绑定键为空时的占位文案正是该键（UIKeybindingListItem.cs:103-105），且同文件相邻索引均为控件名（162=MouseLeft、148=Up、152=Jump 等）——QuickSetting 的"未绑定"占位与原版用法完全一致，"显示无关文案"风险解除，仅余魔法数字可读性问题。

### B-2 配置解析失败时用默认配置（C:\）覆写原文件

- 严重度：P3（工具数据丢失风险）
- 位置：`批量生成/批量生成/SpawnConfig.cs:44-47`

```csharp
try
{
    Save(new SpawnConfig(), FilePath1, true);   // form/to 默认 "C:\\"
}
```

- 问题分析：Get2 解析失败（含 JSON 语法错误）后，TryLoad 用 `form/to = "C:\\"` 的默认配置覆写用户的"生成配置.txt"——若用户只是手改时少了个逗号，原配置被无提示覆盖，排错线索与内容一并丢失。
- 修复建议：解析失败时仅提示并退出，不覆写；或先备份原文件。

### B-3 Check 不校验 mods 元素与目录存在性；命名空间拼写 BatchSapwn

- 严重度：P3（健壮性/命名）
- 位置：`批量生成/批量生成/SpawnConfig.cs:18-23`；`Program.cs:4`（namespace BatchSapwn）

```csharp
public void Check()
{
    if (form == null) throw new Exception($"{nameof(form)}为null");
    ...
    // 未校验 mods 内元素 null/空串、form/to 目录是否存在
}
```

- 问题分析：mods 含 null 元素时 `Path.Combine(form, null)` 抛 ArgumentNullException（被 Main 捕获后整批终止，报错信息不友好）；源目录不存在时逐文件打印"文件不存在"后才暴露配置错误。命名空间/程序集名 `BatchSapwn` 为 Spawn 拼写错误。
- 修复建议：Check 中逐项校验并给出带序号的明确错误；Directory.Exists 前置检查；更名 BatchSpawn。

## 排除的疑点（已查证非问题）

1. **消耗品双重消耗**：三件 Instavator 物品 `Item.consumable = true` 且在 `UseItem` 内手动 `Item.stack--`。经查原版 consumable 自动消耗仅发生在 `ApplyItemTime`（放物块/工具路径）与 `ItemCheck_Shoot`（有 shoot 的投掷物）设置的 `itemTime` 条件下（Player.cs:43610、54319）；本物品 `shoot=0、createTile=-1、useStyle=Swing` 不进入任何自动消耗路径，手动扣减是唯一且必要的消耗逻辑。无双重消耗。
2. **GetCell 除零**：`InstavatorBuildPlan.GetCell` 中 `index / Height`，当 `CellCount > 0` 时 `Height > 0`；`CellCount == 0` 时越界检查先行抛出，除零不可达；`TryStartBuild` 也在 `plan.CellCount == 0` 时提前返回（起点深于终点）。
3. **Main.tile 空引用**：`clearWorld` 对全图逐格 `new Tile()` 兜底（WorldGen.cs:7109-7116），世界内 `Main.tile[x,y]` 非空，ProcessCell 不判空可接受。
4. **PlaceChest style 44**：黑曜石箱 placeStyle = 41 + 2618 - 2615 = 44（Item.cs case 2618），合法。
5. **Item.NewItem(null, ...)**：1.4.5 原版函数体不解引用 source，null 安全（但见 I-11 词缀丢失）。
6. **WorldItem 失活**：`active => type != 0`，`wi.type = 0` 即失活，无幽灵物品。
7. **UIKeyOrder/UIQuickSetting KeyOrder 排序算法**：选择交换排序实现正确，未在 keyOrder 中的键自然沉底。
8. **UserInterface.Draw 空状态**：原版对 `_currentState == null` 有保护，gameMenu 下 SetState(null) 不炸。
9. **ModSetting/Mod 生命周期顺序**：`Mod.Load → ModSetting.Load → Mod.Loaded`（Initialize.cs:25-37），QuickSetting 的联动开关读取先于链接注册，持久化禁用可正确生效。
10. **ModSetting 使用合规**：QuickButton/QuickSetting 的全局偏好均走 `ModSetting`（buttonSet.json/setting.json/KeyOrder.json），符合"全局偏好用 ModSetting"规范；无零散文件、无旧日志（tContentPatch.Utils.Log 等）、无 Sidecar 违规（两者不涉及随存档数据）。

## 总体评价

**代码质量印象**：四个模组整体结构清晰、注释充分，Instavator 的"分帧建造 + 计划不可变 + 保护清单"设计意图明确，QuickButton/QuickSetting 的事件订阅均有先 `-=` 后 `+=` 的防重复意识，`TryStartBuild` 的任务互斥门使重复进入 `UseItem`（TPML 的 ItemCheck 前缀与 StartActualUse 后缀会各调用一次 UseItem）不会产生副作用。核心风险集中在**世界修改的边界与一致性**上：对原版"放置/破坏失败时保持原状"的契约信任不足（ClearEverything 强清、计数不校验、液体滞后处理），以及多人同步只做了"半套"。

**共性风险**：
1. **世界修改缺回滚/校验**：PlaceTile/PlaceWall/KillTile 失败后被无差别强制覆盖（I-1、I-2、I-12），建议统一"先判定、后修改、按结果计数"的模式。
2. **异常与中断路径的状态收尾**：任务被吞异常/退世界打断后只有"清空现场"没有"善后处理"（I-4、I-10），建议提取一个统一的 `AbortJob(reason)` 收尾。
3. **UI 坐标系混用**：QuickButton/QuickSetting 共享同一套拖动实现模式，修一处应同步另一处（Q-1）。
4. **公开 API 防御不足**：两个 Mod 的静态入口方法对 dedServ/未初始化状态假设过强（Q-2、S-3）。
5. **日志规范执行不彻底**：Instavator 部分绕过统一日志（I-5）。
