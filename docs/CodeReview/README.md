# TPML 及其模组体系全量代码审查总览

- **审查人**：SaintCirno9（AI 辅助审查，17 个并行子代理分工）
- **日期**：2026-08-29 ~ 2026-08-30
- **审查方式**：只读静态审查。每条问题均附 `file:line` 与代码依据；Harmony 签名、关键 API 语义已对照 `GameSource/`（原版 1.4.4/1.4.5 反编译源码）逐一核验。未运行实机测试（本次为纯审查任务）。
- **审查对象**：tPlainModLoader (TPML) 全部 6 个核心工程 + 14 个原生模组，合计约 627 个 C# 文件、约 8.7 万行代码。

---

## 一、总体统计

原始审查共收录 355 条问题；2026-08-30 对全部 25 条"待确认"项完成复核（详见第五节），误报剔除 4 条、确认新增 1 条、严重度调整 8 条，复核后口径为 **352 条**：

| 严重度 | 定义 | 原始 | 复核后 |
|---|---|---|---|
| **P0** | 崩溃 / 存档损坏 / 数据永久丢失 | 1 | **1** |
| **P1** | 功能错误 / 逻辑 bug / 确定的线程安全问题 / 内存泄漏 | 46 | **45** |
| **P2** | 边界条件 / 性能 / 罕见路径 / 兼容隐患 / 规范违例 | 158 | **149** |
| **P3** | 轻微质量问题 | 150 | **157** |
| 合计 | | 355 | **352** |

各分报告计数：

| 分报告 | 覆盖范围 | P0 | P1 | P2 | P3 |
|---|---|---|---|---|---|
| [TPML.Content](TPML.Content.md) | 内容引擎 + 背包融合 + Sidecar 存档（25 文件） | 1 | 3 | 14 | 6 |
| [TPML.Core](TPML.Core.md) | 日志/配置核心库（17 文件） | 0 | 3 | 6 | 9 |
| [tContentPatch](tContentPatch.md) | 运行时 Mod 引擎 + KeybindLoader（122 文件） | 0 | 6 | 14 | 10 |
| [Bootstrapper-Injector-CommandHelp](Bootstrapper-Injector-CommandHelp.md) | 引导器 / 注入器 / 命令行（25 文件） | 0 | 1 | 13 | 8 |
| [TPMLBridge](TPMLBridge.md) | 自动化测试桥（15 文件） | 0 | 4 | 10 | 10 |
| [OptimizeAndTool-QoL](OptimizeAndTool-QoL.md) | QoL 子系统（46 文件） | 0 | 3 | 14 | 11 |
| [OptimizeAndTool-Cheat](OptimizeAndTool-Cheat.md) | Cheat 子系统（41 文件） | 0 | 3 | 10 | 8 |
| [OptimizeAndTool-Storage](OptimizeAndTool-Storage.md) | 存储/大背包子系统（31 文件） | 0 | 4 | 11 | 8 |
| [OptimizeAndTool-Misc](OptimizeAndTool-Misc.md) | UI/服务器列表/creative 等其余（52 文件） | 0 | 1 | 5 | 12 |
| [RecipeBrowser-Core](RecipeBrowser-Core.md) | 配方浏览器核心（30 文件） | 0 | 4 | 7 | 5 |
| [RecipeBrowser-UI](RecipeBrowser-UI.md) | 配方浏览器 UIElements（19 文件） | 0 | 2 | 10 | 7 |
| [WandsTool](WandsTool.md) | 魔杖/蓝图工具（29 文件） | 0 | 2 | 9 | 10 |
| [Skil](Skil.md) | 技能系统（41 文件） | 0 | 3 | 8 | 8 |
| [MapAtlasTool](MapAtlasTool.md) | 地图图鉴（13 文件） | 0 | 1 | 4 | 6 |
| [FishingMachine-PixelArt](FishingMachine-PixelArt.md) | 钓鱼机 + 像素画（41 文件） | 0 | 2 | 6 | 9 |
| [ChatAi-SuspiciousPlayer](ChatAi-SuspiciousPlayer.md) | 聊天 AI + 可疑玩家检测（51 文件） | 0 | 3 | 9 | 8 |
| [Instavator-QuickMods](Instavator-QuickMods.md) | 快速电梯 + 快捷按钮/设置 + 批量生成（28 文件） | 0 | 1 | 8 | 15 |
| **合计** | | **1** | **46** | **158** | **150** |

> 注：分报告计数为原始审查口径，未随复核调整（复核带来的增删与严重度调整见第五节）。另：个别子代理最终回复中的计数与报告内汇总表略有出入（收尾归纳差异），以报告内汇总表为准。

---

## 二、唯一的 P0：Sidecar 伴随存档数据可永久丢失

**[P0-1] `TPML.Content/IO/ModItemSidecarEngine.cs:267-290, 447-459, 596-604, 921-930` — Sidecar 写盘非原子 + 损坏文件被空数据覆盖重建**

三条主保存路径全部使用 `File.WriteAllText` 直接覆盖目标 `.tpml_data` 文件：写一半崩溃/断电即产生损坏文件；而读取端检测到损坏后用空数据重建并再次写盘，形成"一次崩溃 → 数据永久清零"的链条。所有依赖 Sidecar 的模组（饰品袋、随身容器、技能数据等）都会被放大该风险（OptimizeAndTool-Storage 报告确认其读改写还伴随同文件双写，进一步扩大损坏窗口）。

**修复建议**：改为"写临时文件 → `File.Replace`/`File.Move` 原子替换"的通用写盘原语；损坏时先备份原文件（`*.corrupt`）再重建，绝不静默覆盖。

---

## 三、P1 重点问题清单（复核后 45 条，按子系统分组）

### 框架核心

| 位置 | 问题 |
|---|---|
| `tContentPatch` 加载生命周期（`ContentPatch_Initialize.cs` / `Menu.cs` / `ModLoadException.cs` / `ModManager.cs`） | Mod 加载/卸载的全部 UI 转场与游戏状态写入（`SetState`/`menuMode`/异常菜单）都在后台线程执行，与主线程并发操作 UIState 与游戏全局状态 |
| `tContentPatch/Input/KeybindLoader.cs:160-230` | 后台线程写原版 `PlayerInput` 集合，与主线程每帧 `UpdateInput` 竞态 |
| `tContentPatch/Input/KeybindLoader.cs:252-255` | Unload 只清 `_keybinds`，不反注入 `PlayerInput`，按键条目只增不减 |
| `tContentPatch/Content/Menus/ModManager/UIModItem.cs:245-256` | 后台线程创建 `Texture2D` 并改 UI，且纹理永不释放（GPU 显存泄漏，长期运行崩溃风险） |
| `tContentPatch/ModLoadException.cs:30-33` 等 | 多处无 `volatile` 忙等自旋（`WaitMenuClose`/`CancelLoad`），存在死等与 CPU 空转风险 |
| `tContentPatch/LoaderControl.cs:124-131` | 单个 Mod 的 Unload 抛异常直接 `Environment.Exit(0)` 杀进程；Load 异常拖垮全部剩余模组 |
| `TPML.Content/IO/SidecarSaveManager.cs:45-78` | 以玩家名/世界名作存档键：同名角色（含大小写变体）数据交叉污染，重命名后数据孤儿化 |
| `TPML.Content/Fusion/Patch_UnifiedInventoryFusion.cs:149-188` | 经典魔杖外部源扣料状态捕获时序错位：背包最后一个材料被原版消耗后，外部源被多扣 1 个 |
| `TPML.Content/Engine/ContentHookDispatcher.cs:298-315` | `CanUseItem` 触发条件在常规使用路径恒不成立，`ModItem.CanUseItem` 钩子基本失效 |
| `TPML.Core/Logging/Sinks/AsyncFileLogSink.cs:41,59-75` + `InjectorGame.cs:28` | 引导进程与游戏进程双进程同时写同一 `tpml.log`（`FileMode.Create`），归档因缺 `FileShare.Delete` 失败被空吞，日志互相截断 |
| `TPML.Core/Logging/Sinks/AsyncFileLogSink.cs:115-155` | 后台写盘线程遇单次 IO 异常即永久退出：日志静默全灭 + 无界队列持续堆积 |
| `tPlainModLoader/LaunchGame.cs:42-48` | 自动探测启动文件缺 `break`，多版本共存时选中数组中最后一个（最旧版本）的 `Terraria_v*.exe` |

> 注：原 P1 条目 `ConsoleLogSink`（无控制台环境每条日志抛 IOException）经复核降级为 P3——游戏实际运行在控制台 Exe 引导器进程内，正常部署不受影响。

### OptimizeAndTool

| 位置 | 问题 |
|---|---|
| `Content/Storage/Patch_ItemContainerInteractions.cs:161-215`、`Patch_BigBagPickup.cs:12-58` | `Player.GetItem` 全局拦截过宽：从原版箱子/虚空袋取物被自动吸回药水袋/大背包 |
| `Content/Storage/Patch_ItemContainerInteractions.cs:161`、`Patch_BigBagPickup.cs:15` | 两个无优先级的 Prefix patch 打在同一 `Player.GetItem`，执行顺序不确定且互相吞掉 |
| `Content/Storage/AccessoryBagItem.cs:579,631,660` | `LoadData` 忽略存档 `totalSlots`：缩减容量配置后读档，超界物品静默丢失 |
| `Content/Storage/AccessoryBagDuplicateCleaner.cs:39-47` | 重复 BagID 袋子被 `TurnToAir` 直接删除，袋内饰品无掉落补偿 |
| `Content/QoL/TownNPCOptimization.cs:185-197` | Patch 打在共享底层 `TileReachCheckSettings.GetRanges`，全屏挖矿/放置 + 制作站扫描热路径 13 倍 |
| `Content/QoL/KeepBuffsOnDeath.cs:41-65` | 死亡保 Buff 用静态快照，联机多玩家 `UpdateDead` 交错执行时 Buff 串号 |
| `Content/QoL/PipetteEngine.cs:263-297` | 吸管归还大背包无越界守卫、忽略 `DepositItem` 返回值并吞异常，异常时静默丢物品 |
| `Content/Cheat/QoL/MinionMemoryTracker.cs:89-108` | `IsMinionSummonItem` 把所有带 buff 的物品（药水等）误判为召唤物品，污染映射表并使"主动驱散清空记忆"永久失效 |
| `Content/Cheat/Function2/Function_displayInfected.cs:60-118` | 后台线程直接调 `Main.NewText`/`Main.Pings`，且 `GameUpdateCount` 窗口期 ping 洪泛 |
| `Content/Cheat/Function2/Function_mapRevealer.cs:82-170` | 多人路径后台线程改玩家坐标/发包/解锁地图；单人路径单帧 2000 万次 `UnlockMapSection` 卡死主线程 |
| `Content/EnhancedTooltips/EnhancedTooltipPatch.cs:203` | 对模组物品调用 `ItemID.Search.GetName` 抛 `KeyNotFoundException`，每帧刷异常并中断同帧其余 tooltip 处理器 |

### 其他模组

| 位置 | 问题 |
|---|---|
| `RecipeBrowser/RecipePath.cs:53,119` 等 | "可挖掘/捕虫网"扩展合成缓存永不构建（原版惰性 `PrepareGetCraftPaths`，移植版仅 Load 调一次），两个选项静默失效 |
| `RecipeBrowser/RecipePath.cs:106,159-186` | NPC 商店可购买缓存构建于 Load 时（主菜单），条件商品永久缺失且整局不刷新 |
| `RecipeBrowser/RecipePath.cs:188-245` | 扩展合成路径在后台线程读背包/图鉴等主状态并写回 UI 字段，数据竞争 |
| `RecipeBrowser/RecipeBrowserUI.cs:566-591` | 收藏面板每次重建向 `additionalDragTargets` 追加元素且永不清理，无界内存泄漏 |
| `RecipeBrowser/UIElements/NewUITextBox.cs:66-95` | 文本框聚焦泄漏：热键关闭 RB 时未 Unfocus，`Main.blockInput` 永久残留锁死玩家输入 |
| `RecipeBrowser/UIElements/UIRecipeSlots.cs:196-201` | 后台 craft-path Task 跨线程写 UI 状态并读 `Main.recipe`，无同步 |
| `WandsTool/Content/Wands/WandHistory.cs:106,236,266` | 撤销快照丢失 `halfBrick`（半砖）状态：还原错误且 `IsDifferent` 检测失效导致操作记录被丢弃 |
| `WandsTool/Content/Wands/WandAction.cs:666-695` 等 | 电线框选铺设/拆除零扣料，直线模式却走原版 `MassWireOperation` 扣线，扣料口径分裂 |
| `Skil/Content/Utils.cs:162-197` | `aimAdvance` 用"到原点模长差"代替两点距离做收敛判据，预瞄功能整体失准（技能 2/8/9） |
| `Skil/Content/action_skil12.cs:68-70` | 技能 12 死亡/失活重置缺 `return`，同帧被覆盖，死亡期间持续生成伤害射弹 |
| `Skil/Utils/BindUIAVal.cs:24-30` | 设置页每次打开重建 UI 并向静态 `GetSetReset.OnValUpdate` 累积订阅，UI 树内存泄漏 |
| `MapAtlasTool/Content/StructureMarker.cs:124-156,417-424` | 切世界时 `TriggerRescan` 被 `_isScanning` 去抖直接丢弃，新世界可能永不自动扫描；后台扫描与 tile 数据竞态 |
| `FishingMachine/FishingMachineTile.cs:77,83,234-250` | 用原版铁砧瓦片（frame-important 2x1）冒充 2x2 机器，原版校验失败触发 KillTile → Prefix 拦截转 DestroyMachine，机器放置即自毁 |
| `PixelArt/PixelArt.cs:209-259` | 文件对话框线程/`Task.ContinueWith` 后台线程直接调 `Main.NewText` 并经绑定改 UI 元素 |
| `ChatAi/ChatAI.cs:35,49` 等 | AI 响应回调在 ThreadPool 直接调 `Main.NewText`/`SendToServer`（跨线程访问聊天与网络） |
| `SuspiciousPlayer/Patch/PatchNPC.cs:17-36` | 拦截 `NPC.NewNPC` 的 Prefix 返回 false 未设 `__result`，调用者拿到 0 并写入 `Main.npc[0]` |
| `SuspiciousPlayer/Content/Event1/Event.cs:150-160` | 事件目标选择 `index` 每帧重置，"最近玩家"逻辑失效，攻击目标基本错误 |
| `Instavator/InstavatorShaftBuilder.cs:561-571` | 收纳箱部署强清 2x2 区域，可静默毁掉玩家已有箱子及其内物品 |
| `TPMLBridge/GABP/MainThreadQueue.cs:22,40` | TCS 未设 `RunContinuationsAsynchronously`，await 续体内联到主线程执行（响应序列化上主线程、潜在死锁） |
| `TPMLBridge/Tools/AccessoryBagTools.cs:244-264` | 测试覆盖饰品袋槽位 1~3 前未备份原物品且无 try/finally，测试即删数据 |
| `TPMLBridge/TPMLBridge.cs:46-54`、`LifecycleTools.cs:272-273` | 存档保护只拦 `WorldFile.SaveWorld`，`Player.SavePlayer` 玩家文件路径未覆盖，可能覆盖真实玩家存档 |
| `TPMLBridge/LifecycleTools.cs:258-261,296-299` | load_world 失败/会话中断后保护标志残留 ON，后续手动游玩的世界保存被静默吞掉（"假保存"） |

---

## 四、跨项目共性问题（修复时应统一处理）

1. **主线程纪律大面积失守（最高频，约 15 处 P1）**：后台线程直接读写游戏状态/UI。集中在 tContentPatch 加载与 Keybind、ChatAi 网络回调、SuspiciousPlayer、PixelArt 文件导入、OptimizeAndTool 的 `displayInfected`/`mapRevealer`、RecipeBrowser 后台合成路径计算、Skil UI 绑定。建议统一收敛到 `MainThreadQueue.EnqueueAsync` 一类调度原语，并在文档中把"回调必须回主线程"写成硬性规范。
2. **Sidecar 持久化风险链（P0 + 3 条 P1 + 模组侧放大）**：非原子写盘 + 损坏覆盖重建 + 以名字作键 + Bridge 保护缺口。这是整套体系最值得优先修复的一组，修好一处原语即可同时消除多个下游风险。
3. **"只增不减"内存泄漏群**：`UIModItem` 纹理、RecipeBrowser `additionalDragTargets`、Skil `OnValUpdate` 订阅、KeybindLoader `PlayerInput` 残留、PinyinHelper._cache、ModQuickSetting 静态事件、DiscoveredItemTracker 等。共性是"重建 UI / 重复注册时未做对称清理"。
4. **Harmony Prefix 语义错误**：`NPC.NewNPC` Prefix 未设 `__result`、`Player.GetItem` 双 Prefix 互吞、`remixWorld` 恢复应使用 Finalizer、Patch 目标选在共享底层方法（`GetRanges`）造成全局副作用。
5. **吞异常与静默失败**：Pipette 吞异常丢物、`ConfigStore` 全吞、注入器丢弃 Win32 返回值、AsyncFileLogSink 静默退出等。与项目"严禁空 catch"规范直接相关。
6. **每帧热路径浪费**：EnhancedTooltip 每帧异常、`GetClippingRectangle` 每元素每帧 `GetRenderTargets()`、图钉 tooltip 每帧构建、蓝图悬停每帧 25 万格扫描、`SetDefaults` 全量重建等。
7. **联机（多人）路径普遍薄弱**：FishingMachine 机器/宝箱零同步（复制/回档风险）、Instavator 世界修改无网络同步、WandsTool `SendTileSquare` 超 255 格损坏、死亡保 Buff 联机串号。若目标含多人，需专项回归。
8. **规范违例（P2）**：反射访问原版/已引用程序集成员（TPML.Content ItemLoader/SafeLayer、TPMLBridge `CreativeInventoryTools`、Skil `ModQuickSetting` 等）；绕过 Sidecar 写独立 json（`DiscoveredItemTracker`）；绕过统一日志（Instavator `Console.WriteLine`）。

---

## 五、复核结果与勘误（2026-08-30）

原始审查中全部 25 条"待确认"项已完成复核，**无一条需要留待实机验证**（框架引擎侧 12 条：维持 5、调整 4、误报 3；模组玩法侧 13 条：维持 5、调整 4、误报 4）。复核结论与关键证据已合并回各分报告对应条目的"【2026-08-30 复核】"标注块（误报条目见"复核剔除"注记），独立复核文档已移除。

**复核确认的关键架构事实**（多个结论的前提）：游戏并非以独立 Terraria.exe 进程运行，而是被引导器以 `Assembly.Load(公有化字节)` 载入 tPlainModLoader.exe 进程内新线程执行（`LaunchGame.cs:255-282`）。

**误报剔除（整条 4 条 + 子点 3 条）**：
- TPML.Content P2-12：服务器（netMode=2）从不调用 `Player.SavePlayer`，"模组物品按原样写入 .plr"的场景不存在，属死代码差异
- OptimizeAndTool-QoL P2-12：`ItemLoader.EnsureArraySizes` 每次 Register 都将 `ItemID.Sets` 全部数组扩容到 type+64，ExtractinatorMode 越界不可达
- OptimizeAndTool-QoL P2-6：原版 `Main.TrySyncingMyPlayer` 每 tick 对全部 4 个 bank 差量同步（Main.cs:17786），本地重排一帧内即推送服务器，无漂移
- PixelArt PA-6：原报告算术错误，`(32+4)*2+8=80`（非 104），采样矩形落在合法墙变体内部，无越界
- 子点误报：Storage P2-10 的"Effect 累积副作用"不成立（原版契约即每帧调用且帧内幂等，主体维持 P2）；Skil 技能 10 取 25=ShimmerArrow 为有意高光（TwoPi 截断维持 P3）；ChatAi C8 的"模组重载重复订阅"前提不成立（TPML 重载后程序集为新实例、静态事件字段随之重置；其"每次打开设置页累积订阅"的同型问题仍以 Skil S-03 为准）

**严重度调整（8 条，全部降级）**：
- TPML.Core #3 `ConsoleLogSink`：P1→P3 —— 游戏运行在控制台 Exe 引导器进程内，启动链无 AttachConsole/重定向，正常部署下控制台日志工作正常
- B5（InjectorAction JIT 时序：裸进程注入本就不可成功）、B7（extern 访问器不会 NRE，Cecil 惰性建体）、I-6（Instavator 预修补冗余：Harmony 自身 noinline + 巨型方法不被 JIT 内联）：P2→P3
- OptimizeAndTool-Cheat P2-04（useTime 负值仅致物品暂不可用，可切物品自恢复，无除零崩溃）、P2-09（越界枚举在无 default 的 switch 中静默无效）、Skil S-08（部分嵌入无窒息、有原版脱困路径，软锁不成立）、Instavator S-1（反射调用非多余，降为规范灰区提示）：P2→P3

**维持且认知强化**：
- B13：`Console.InputEncoding = Encoding.Unicode` 必抛 IOException（Win32 SetConsoleCP 不支持 1200），且赋值在 try 外 → 注入器主线程崩溃、远程指令通道必失效
- RB-C-09：影响面扩大——模组配方在 `ContentHost.CompleteLoading` 才注入，晚于 RecipeBrowser 的 Load 快照，缺失的是**全部**模组配方而非"晚注册模组的"
- TPML.Content P2-11：触发链修正——真实路径是 Prefix 自身裸露异常与原版 SavePlayer 异常，且后果可升级为 Sidecar 空数据覆盖（与 P0 同链）
- WandsTool 残余交互：确认为真实 P2（新增计入统计）——Harmony 2.4.1 同优先级按应用顺序执行，TPML 前缀必先于 WandsTool 前缀执行，"幻影扣 1"的危险顺序是确定的

**其余勘误**：
- TCPC "finally Stop 关闭新连接"（Bootstrapper 报告附带发现）已被 tContentPatch 报告勘误：`TCPC.Start` 实为同步阻塞循环，且该类无任何调用方，属死代码，实际不构成 P1。
- `ItemID.Sets` 扩容新槽位默认 0 而非 -1（OptimizeAndTool-Misc 发现微光提示误显示，根因在 TPML.Content）：属独立待修问题，与上述 EnsureArraySizes 的容量保护并不冲突。

## 六、修复优先级建议

1. **第一优先（数据安全）**：P0 Sidecar 原子写 + 损坏备份；存档键改为稳定 ID；TPMLBridge 存档保护补 `Player.SavePlayer` 路径与保护标志复位。
2. **第二优先（稳定性）**：tContentPatch 加载流程主线程化 + `Texture2D` 释放 + Unload 异常不再杀进程；TPML.Core 双进程日志与 AsyncFileLogSink 自愈；`Main.blockInput` 泄漏。
3. **第三优先（功能正确性）**：P1 清单中直接破坏核心玩法的条目（GetItem 误吸、饰品袋读档丢物、钓鱼机自毁、魔杖扣料多扣、RecipeBrowser 缓存永不构建、Skil 预瞄/技能 12、SuspiciousPlayer `NewNPC`）。
4. **第四优先**：性能热路径、多人同步专项、规范违例清理（反射/Sidecar/日志统一）。

---

## 七、2026-08-31 对照当前代码的落地状态

审查文档仍是 08-29/30 的 Harmony 快照；此后已迁 `On_`。本轮按 README §二–§三 核对后，**P0 与清单内 P1 已在当前树落地或因机制消失作废**，不再按报告里的旧 `file:line` 当现存缺陷。分报告正文未逐条改写；各分报告汇总表已加「状态」列（已作废 / 已落地 / 仍有效 / 未复核），正文仍是审查快照。

### 已作废（机制已不存在）

| 原条目 | 说明 |
|---|---|
| FM-1 铁砧 2x2 自毁 | 已是原生 `ModTile` + `TileObjectData.Style2x2` |
| SuspiciousPlayer `NPC.NewNPC` Prefix 未设 `__result` | Harmony Prefix 已撤，现为 `On_NPC.NewNPC` 返回 `-1` |
| Storage 双 Harmony Prefix 互吞 | 已改为 `On_Player.GetItem` 包装链 |
| WT-22 Fusion/WandsTool Harmony 前缀幻影扣 1 | Harmony 前缀链已不存在 |

### 已落地（当前代码已改掉原缺陷模式）

- **P0-1**：Sidecar 主写路径走 `AtomicFile.WriteAllText`（临时文件 + Replace/Move）；损坏文件先 `*.corrupt` 备份，不再空数据原地覆盖。
- **存档键**：角色伴随文件优先用 `.plr` 文件名，并兼容旧 `Player_{name}.tpml_data`。
- **TPMLBridge**：拦截 `Player.SavePlayer`；`load_world` 找不到角色/世界时复位保护标志；TCS 使用 `RunContinuationsAsynchronously`。
- **主线程**：`tContentPatch.Threading.MainThreadDispatcher`；加载菜单、Keybind 注入、ChatAi/PixelArt/`displayInfected`/`mapRevealer` 文本与坐标写入均回主线程。点亮全图按 section 分帧 `UnlockMapSection`，不再单帧扫整张 `WorldMap`。
- **Keybind Unload**：对称移除 `PlayerInput` 条目；Unload 异常不再 `Environment.Exit(0)`。
- **日志**：`AsyncFileLogSink` 追加共享写盘，IO 失败后重建 writer，不再一次异常永久退出。
- **玩法 P1**：Fusion 魔杖在 `orig` 后比较背包计数再扣外部源；`CanUseItem` 挂在 `ItemCheck_CheckCanUse_Inner`；GetItem 对 `settings.NoText`（箱子/槽位回退）放行；饰品袋 `LoadData` 按存档 `totalSlots` 扩容；重复袋先掉落内容；RecipeBrowser 勾选可挖掘/捕虫网/商店时重建缓存，进世界刷新配方字典；关 UI 时 Unfocus/`blockInput`；技能 12/13 死亡后 `return`；`aimAdvance` 用两点距离；Instavator 已有箱子则跳过。
- **WandsTool WT-01/02**：半砖用 slope=5 编解码；框选铺线在「消耗物品」开启时扣 `Wire`/`Actuator`（含 Fusion）。

### 本轮顺手的 P2（2026-08-31 第一批）

- `OnEnterWorldPrefix` 更名为 `OnLeaveWorld`（实际是离开世界）。
- 单模组 Load 失败不再中止其余模组；`LoaderControl.Load` 有重入保护。
- MapAtlas 离开世界清空图钉/箱子索引/搜索态。

### 2026-08-31 第二批：仍有效的正确性 P2

- **RB-C-08**：`ConcurrentTaskHandler` 单次异常只记日志，循环继续，不再永久停摆。
- **RB-C-05 / P2-10**：模组过滤器 `FormatText` 写回按钮 hoverText；原版 UI 无中键分发，`RecipeBrowserTool` 自行落到 `MiddleClick`。
- **RB-C-10**：进世界后重建 `LootCacheManager` 掉落缓存。
- **RecipeBrowser-UI P2-2**：查询槽归还走 `QuickSpawnItem(Item)`，保留词缀。
- **tContentPatch P2-05/06/14**：`ModSetting.Save` 失败不清 `NeedSave`；`LoadConfig` 记日志不再空吞；`OutputException` 走 `LogManager`。
- **CommandHelp B9/B10/B11**：可变多参每次解析重置 `_args`；缺省 `CommandKeyVal` 保留构造值；`int`/`float` 用 `InvariantCulture`。
- **OptimizeAndTool**：clearBuff 扫满槽；填箱 Deprecated 用物品 id；单人伤害走本地 `Hurt`；localAI 显示真实字段；钱币倍率不再 `(int)` 截成 0；专家 Debuff 还原保留 resistCold；穿甲改为 `+=`；useTime/useAnimation 下限 1；粒子枚举钳制到 Count-1 且零向量不 Normalize；垃圾变现按 100 堆拆钱币；物品 ID 提示防重复注册。
- **PA-3 / PA-2**：最近色从索引 0 比较；图片边长上限 2048。
- **C11 / S-05 / B2**：猩红之心心跳 `% 180`；技能 1 `Count=0` 不再除零；引导器等待初始化 `Sleep(1)`。

### 仍未按 352 条全量清完的部分

大量 **P2/P3**（性能热路径、联机同步、反射规范、死代码/拼写等）仍在分报告中。不要把 Harmony 时代的 Prefix/`__result` 再实现回去。

验证：`dotnet build tPlainModLoader/tPlainModLoader/tPlainModLoader.sln -c Release -m /graph` → 0 警告、0 错误。

---

*本总览仅汇总；每条问题的代码摘录、分析与修复建议见对应分报告。历史条目的 file:line 以第七节落地状态为准。*
