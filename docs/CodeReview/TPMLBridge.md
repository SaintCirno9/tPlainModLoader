# TPMLBridge 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）；日期：2026-08-29
- 审查范围：`tPlainModLoader/Mods/TPMLBridge/TPMLBridge/`（排除 bin/、obj/）
- 规模：15 个 .cs 文件，共 5125 行（GABPServer 290 / MainThreadQueue 75 / TPMLBridge 89 / TerrariaTools 73 / GABPModels 73 / Tools 共 4325 行）
- 查证方式：对原版反编译源码（`GameSource/Terraria/`，含 `WorldFile.cs`、`WorldGen.cs`、`Main.cs`、`Player.cs`、`Chest.cs`）与 tContentPatch/TPML.Content 框架源码做了只读交叉验证；未修改任何源码。

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| BR-01 | P1 | GABP/MainThreadQueue.cs:22,40 | TCS 未设 RunContinuationsAsynchronously，await 续体在主线程内联执行 | 已落地 |
| BR-02 | P1 | Tools/AccessoryBagTools.cs:244-264 | 测试覆盖饰品袋槽位 1~3 前未备份原物品，测试后原内容丢失，且无 try/finally | 未复核 |
| BR-03 | P1 | TPMLBridge.cs:46-54；LifecycleTools.cs:272-273 | 存档保护只拦截 WorldFile.SaveWorld，Player.SavePlayer 玩家文件路径未覆盖，可能覆盖真实玩家存档 | 已落地 |
| BR-04 | P1 | LifecycleTools.cs:258-261,296-299 | load_world 失败/测试中断后保护标志残留为 ON，后续手动游玩的世界保存被静默吞掉（"假保存"） | 已落地 |
| BR-05 | P2 | GABP/GABPServer.cs:226-229 | Token 校验形同虚设：不一致仍握手成功，token 为空则完全无鉴权 | 未复核 |
| BR-06 | P2 | Tools/CreativeInventoryTools.cs（全文件）、InstavatorTools.cs:219-243、PlayerInventoryTools.cs:850-851 | 反射规范违例：对已被项目引用的 OptimizeAndTool 成员使用反射，且每次调用全程序集扫描 | 未复核 |
| BR-07 | P2 | Tools/RecipeBrowserTools.cs:475-482,540-547 | 标记 read-only 的诊断工具强制打开 RecipeBrowser UI（标签语义违例） | 未复核 |
| BR-08 | P2 | Tools/LifecycleTools.cs:301-303 | LoadWorld 无在位状态防护，世界中重复调用导致 playWorld 重入 | 未复核 |
| BR-09 | P2 | Tools/LifecycleTools.cs:328-331 | LeaveWorld 绕过原版 SaveAndQuit 清理流程（缺 StopPlayTimer/SetTempToOngoing/menuMode=10 过渡） | 未复核 |
| BR-10 | P2 | Tools/ScreenCaptureTools.cs:142-158 | 主线程 Thread.Sleep(120) 阻塞、SW_RESTORE 改变窗口状态、AttachThreadInput 异常时不分离 | 未复核 |
| BR-11 | P2 | Tools/SidecarTools.cs:571-585 | save_player 动作直接 Player.SavePlayer 写真实玩家文件，不受世界存档保护约束 | 未复核 |
| BR-12 | P2 | Tools/PlayerInventoryTools.cs:756-772 | TeleportPlayer 未校验世界边界，可传送至未加载/越界坐标 | 未复核 |
| BR-13 | P2 | Tools/RecipeBrowserTools.cs:378-381 | allowMissingStations 全局标志异常时不恢复；GetCraftPaths 主线程递归无深度/超时保护 | 未复核 |
| BR-14 | P2 | Tools/ItemContainerTools.cs:500-505,564-576 | ManageItemContainer：open 在容器为空时仍返回 success=true；未知 action 落入 get_status | 未复核 |
| BR-15 | P3 | Tools/CreativeInventoryTools.cs:86 | "tpml_toggle_inventory" 别名永不可达（被 PlayerInventoryTools 先行路由） | 未复核 |
| BR-16 | P3 | Tools/RecipeBrowserTools.cs:567 | HandleAsync default 抛异常而非返回 null，与其余 handler 协定不一致（当前为死代码） | 未复核 |
| BR-17 | P3 | GABP/GABPServer.cs:185-207 | 逐字节读取行、无行长度上限 | 未复核 |
| BR-18 | P3 | GABP/GABPServer.cs:175-180 | 请求处理异常直接断连且不回错误响应，客户端可能挂起等待 | 未复核 |
| BR-19 | P3 | TPMLBridge.cs:15,46-54 | WorldSaveProtectionEnabled 跨线程读写未用 volatile/屏障 | 已落地 |
| BR-20 | P3 | TPMLBridge.cs:25-35,56-59 | Unload 不解除 Harmony 补丁，Harmony 实例未保存 | 已作废 |
| BR-21 | P3 | Tools/PlayerInventoryTools.cs:23,692-697 | IsManualUsingItem 死字段；holdFrames 无上限 | 未复核 |
| BR-22 | P3 | Tools/AccessoryBagTools.cs:268-298,393-407 | success 恒 true 不反映断言结果；窗口未打开时操作静默 no-op 仍报成功 | 未复核 |
| BR-23 | P3 | Tools/SidecarTools.cs:507-512 | 自动建箱放在玩家脚下坐标，无图格占用校验，可产生孤儿箱子实体 | 未复核 |
| BR-24 | P3 | Tools/LifecycleTools.cs:225,241；SidecarTools.cs:247,259 | 主线程同步磁盘 IO（列存档、读 sidecar JSON） | 未复核 |

严重度统计：P0=0，P1=4，P2=10，P3=10。

## 问题详情

### BR-01 MainThreadQueue：TCS 未设 RunContinuationsAsynchronously，await 续体内联到主线程
- 严重度：P1（确定的线程调度语义问题 + 潜在死锁隐患）
- 位置：`tPlainModLoader/Mods/TPMLBridge/TPMLBridge/GABP/MainThreadQueue.cs:20-54`

```csharp
public static Task<T> EnqueueAsync<T>(Func<T> func)
{
    var tcs = new TaskCompletionSource<T>();   // ← 未传 TaskCreationOptions.RunContinuationsAsynchronously
    ...
}
public static Task EnqueueAsync(Action action)
{
    var tcs = new TaskCompletionSource<bool>(); // ← 同上
    ...
}
```

- 问题分析：`SetResult` 在主线程 `Update()` 内执行。.NET 下 await 一个 TaskCompletionSource 任务时，若无同步上下文，续体会**同步内联在完成线程（即游戏主线程）上执行**。调用链 `HandleClientAsync → ProcessRequestAsync → CallToolAsync → *Tools.HandleAsync → EnqueueAsync` 的全部续体（含 JSON 序列化 `SerializeObject`、`stream.WriteAsync` 发起、以及 `CallToolAsync` 中对下一个 handler 的路由）都会搬上主线程。已确认代码中无 `.Result/.Wait()` 阻塞调用，因此当前不必然死锁，但：
  1. 大结果（get_inventory、craft path 等）的序列化在主线程执行，造成帧卡顿；
  2. 后续任何人在续体里加入同步等待（或在主线程任务中等待另一个 EnqueueAsync 的 `.Result`）将立即死锁；
  3. `Update()` 的 `maxPerFrame=50` 限流下，主线程续体若再入队，同一帧内可能耗尽配额，任务延迟到下一帧（无死锁但时序不确定）。
- 影响：帧率抖动、异步语义失真、潜在死锁。
- 修复建议：两处 TCS 均改为 `new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously)`；续体代价（序列化等）回到 TCP 线程。

### BR-02 TestAccessoryBag 覆盖槽位 1~3 未备份原物品，异常时状态残留
- 严重度：P1（测试工具破坏被测对象数据；保护关闭时将随保存永久化）
- 位置：`tPlainModLoader/Mods/TPMLBridge/TPMLBridge/GABP/Tools/AccessoryBagTools.cs:199-267`

```csharp
// 仅备份了 slot 0：
Item origSlot0 = carriedBag.personalInventory[0] != null ? carriedBag.personalInventory[0].Clone() : new Item();
bool origVis0 = ... hideVisuals[0] : false;
...
carriedBag.personalInventory[1] = chloroHead;   // 244
carriedBag.personalInventory[2] = chloroBody;   // 245
carriedBag.personalInventory[3] = chloroLegs;   // 246
...
// "恢复"时直接置空，不是恢复原值：
carriedBag.personalInventory[1] = new Item();   // 262
carriedBag.personalInventory[2] = new Item();   // 263
carriedBag.personalInventory[3] = new Item();   // 264
```

- 问题分析：`EnsurePlayerHasAccessoryBag` 取的是"玩家实际携带的饰品袋"（无袋时会向背包塞一个新的）。槽位 1~3 的原有饰品**没有任何备份**，测试结束后被 `new Item()` 覆盖，等于直接删除。此外整段测试没有 try/finally：若中间抛异常（由 `MainThreadQueue.Update` 捕获吞掉，见 MainThreadQueue.cs:64-71），叶绿套+钴护盾会残留在真实袋子中，原物品永久丢失。
- 影响：玩家/测试饰品袋内容丢失（会话内确定丢失；若保护关闭且随后正常保存，则永久丢失）；异常后状态残留影响后续测试。
- 修复建议：测试前 Clone 备份槽位 1~3（与 slot 0 一致），finally 中统一还原并 `TriggerSlotsChanged()`。

### BR-03 存档保护缺口：玩家文件保存路径未被拦截
- 严重度：P1（存档保护铁律覆盖不全）
- 位置：`tPlainModLoader/Mods/TPMLBridge/TPMLBridge/TPMLBridge.cs:26-34,46-54`；`LifecycleTools.cs:272-273`；原版 `GameSource/Terraria/Terraria/WorldGen.cs:6618`

```csharp
// TPMLBridge.cs — 只对 WorldFile.SaveWorld 挂 Prefix
foreach (var method in targetMethods)
    if (method.Name == "SaveWorld")
        harmony.Patch(method, prefix: prefixMethod);
...
// LifecycleTools.cs:272-273 — 找不到 "Test" 时回退到最近游玩角色
player = Main.PlayerList.FirstOrDefault(p => p.Name.Equals("Test", ...))
         ?? Main.PlayerList.OrderByDescending(p => p.LastPlayed).FirstOrDefault();
```

- 问题分析：Harmony 前缀已验证完整覆盖 `WorldFile.SaveWorld`（原版所有世界写盘均经此方法：`WorldGen.SaveAndQuit`、`saveAndPlay`、DedServ 退出保存、CLI save、重命名世界等，见 WorldGen.cs:6623/6694/6802、Main.cs:5951/6116）。但原版退出流程 `SaveAndQuitCallBack`（WorldGen.cs:6618，线程池线程）还会执行 `Player.SavePlayer(Main.ActivePlayerFileData)`，另有 `saveToonWhilePlaying`（WorldGen.cs:6813）路径——**玩家文件写盘不受保护**。当 `tpml/load_world` 未找到 "Test" 角色而回退到"最近游玩的真实角色"时，自动化测试对生命/背包/难度的改动会在退出世界（原版菜单 Save & Quit）时写入该真实玩家的 .plr 文件。
- 影响：违反"测试期间绝对严禁保存/覆盖玩家世界"铁律的玩家侧；真实玩家存档被测试数据污染。
- 修复建议：为 `Player.SavePlayer` 增加同类保护前缀（保护开启时跳过），或在 load_world 回退选择非 "Test" 角色时拒绝执行并明确报错。

### BR-04 保护标志残留导致后续手动游玩"假保存"
- 严重度：P1（静默数据丢失风险）
- 位置：`tPlainModLoader/Mods/TPMLBridge/TPMLBridge/GABP/Tools/LifecycleTools.cs:258-261,277-279,296-299,337-338`

```csharp
public static object LoadWorld(string playerName, string worldName, bool protectSave = true)
{
    if (protectSave)
    {
        TPMLBridgeMod.WorldSaveProtectionEnabled = true;   // ← 先置位
    }
    ...
    if (world == null)
    {
        return new { success = false, message = "未找到可用的世界存档..." };  // ← 提前返回，标志仍为 true
    }
```

- 问题分析：保护标志开启后仅在三处复位：模组 `Load()`（仅启动时）、`leave_world`、`set_save_protection(false)`。若 load_world 因找不到存档而提前返回、或 GABS 客户端/自动化会话异常中断（游戏进程仍在世界内运行），标志保持 ON。此后用户在同一进程内手动游玩，退出时原版 `SaveAndQuitCallBack` 的 `WorldFile.SaveWorld` 被前缀静默跳过（Player.SavePlayer 正常执行），无任何 UI 提示——用户以为已保存，世界进度实际丢失。
- 影响：自动化会话失败后的残留状态会把静默吞保存带进正常游玩，属"测试失败后状态残留影响后续使用"的最严重形态。
- 修复建议：load_world 失败路径复位标志；或给保护状态加游戏内可见提示（`Main.NewText`）；或记录"保护开启时间 + 仅对由 GABP 接管的世界生效"。

### BR-05 GABPServer Token 校验形同虚设
- 严重度：P2（安全；监听 127.0.0.1，风险限定本机进程）
- 位置：`tPlainModLoader/Mods/TPMLBridge/TPMLBridge/GABP/GABPServer.cs:226-229`

```csharp
if (!string.IsNullOrEmpty(_token) && !string.IsNullOrEmpty(clientToken) && clientToken != _token)
{
    Console.WriteLine($"[GABP] 警告: 客户端 Token ({clientToken}) 与服务器 Token ({_token}) 不一致，本地连接仍予以握手成功");
}
```

- 问题分析：Token 不一致只打印警告，握手照样成功；客户端不带 token、或服务端未配置 `GABP_TOKEN` 时同样直接放行。而工具面包含任意路径写文件（`tpml/capture_screenshot` 的 outputPath）、执行聊天指令、写银行/宝箱/容器、`save_player` 直写玩家文件等写操作。本机任意进程可连上 49153 端口完全操纵游戏与存档。
- 影响：违背鉴权设计初衷；结合 BR-11 可写玩家存档。
- 修复建议：配置了 token 时强制校验（不一致返回 error 并断开）；未配置 token 时可仅提供只读工具。

### BR-06 反射规范违例 + 全程序集扫描性能
- 严重度：P2（规范违例；每次调用在主线程遍历全部程序集）
- 位置：
  - `Tools/CreativeInventoryTools.cs:112-132,142-172,197-203,223-241,262-281`（整文件基于反射访问 `OptimizeAndTool.Content.Creative.CreativeInventory`）
  - `Tools/InstavatorTools.cs:219-243`（`AppDomain...GetAssemblies()` + `GetProperty/GetValue` 访问 `InstavatorShaftBuilder`）
  - `Tools/PlayerInventoryTools.cs:850-851`（`typeof(Player.SelectedItemState).GetFields/GetMethods`）

```csharp
// ItemContainerTools.cs 同仓库已有强类型直连先例：
using OptimizeAndTool.Content.Storage.ItemContainer;   // ← 项目已引用 OptimizeAndTool（见 TPMLBridge.csproj ProjectReference）
// 而 CreativeInventoryTools 却全部走反射：
var isOpenProp = type.GetProperty("IsOpen", ...BindingFlags.Static);
bool isOpen = (bool)(isOpenProp?.GetValue(null) ?? false);
```

- 问题分析：项目规范（AGENTS.md 第 4.1 条）明确"严禁使用反射访问原版成员，必须强类型直连"。`OptimizeAndTool` 是 TPMLBridge 的编译期引用（ItemContainerTools/AccessoryBagTools/SidecarTools 都在直接 `using`），CreativeInventoryTools 却整文件反射，属规范违例且失去编译期校验。`GetCreativeInventoryType`/`GetLastBuildResult` 每次工具调用都执行 `asm.GetTypes()` 全程序集反射扫描（可能抛 ReflectionTypeLoadException，被空 catch 吞掉）——在主线程执行。`GetScrollState` 的反射仅枚举成员名作诊断输出，危害较小但同样是反射用法。
- 影响：主线程性能开销；运行期才发现签名漂移；规范违例。
- 修复建议：改为对 OptimizeAndTool 强类型引用直连；Instavator 未被引用而确需动态探测的，至少缓存 Type 与 PropertyInfo 委托，避免每次全扫描。

### BR-07 "read-only" 诊断工具强制打开 UI
- 严重度：P2（工具语义违例，影响被测状态）
- 位置：`Tools/RecipeBrowserTools.cs:475-482,540-547`

```csharp
case "tpml/recipe_browser_get_item_catalogue_state":   // 描述 Tags = { "read-only", "ui", "diagnostic" }
    ...
    if (RecipeBrowserUI.instance != null)
    {
        RecipeBrowserUI.instance.ShowRecipeBrowser = true;            // ← 强制打开主面板
        if (...CurrentPanel != 2 ...) ... tabController.SetPanel(2);  // ← 强制切 Tab
    }
```

- 问题分析：`get_item_catalogue_state` 与 `set_item_catalogue_filter` 都无条件 `ShowRecipeBrowser = true` 并切到 Items 面板；前者声明为 read-only。自动化脚本若先调用该"只读"诊断再测其它 UI 状态，会得到被污染的状态。
- 修复建议：诊断工具只读状态；需要打开面板的意图拆分为显式 toggle 工具。

### BR-08 LoadWorld 无在位状态防护
- 严重度：P2（边界条件）
- 位置：`Tools/LifecycleTools.cs:256-312`

```csharp
Main.ActiveWorldFileData = world;
Main.menuMode = 10;
WorldGen.playWorld();
```

- 问题分析：未校验当前是否已在世界中（`Main.gameMenu == false`）。若在游戏进行中再次调用 `tpml/load_world`，将直接 `WorldGen.playWorld()` 重入加载，与正在运行的世界状态/服务器线程冲突，行为未定义（原版该入口只存在于主菜单 UI）。另外 `Main.ActiveWorldFileData = world` 直接赋值，绕过原版 `WorldFileData.SetAsActive()`（待确认其副作用是否仅赋值）。
- 修复建议：`LoadWorld` 开头检查 `if (!Main.gameMenu) return new { success=false, message="当前已在世界中，请先 leave_world" };`。

### BR-09 LeaveWorld 绕过原版 SaveAndQuit 清理流程
- 严重度：P2（罕见路径行为偏差，待确认）
- 位置：`Tools/LifecycleTools.cs:328-334`；对照原版 `WorldGen.SaveAndQuit`（WorldGen.cs:6588-6605）

```csharp
Netplay.Disconnect = true;
Main.netMode = 0;
Main.menuMode = 0;      // 原版是 menuMode=10（存档界面）再由回调置 0
Main.gameMenu = true;
ModItemSidecarEngine.ResetContainers();
```

- 问题分析：手工复刻了原版 SaveAndQuit 的四个标志位，但省略了 `Main.ActivePlayerFileData.StopPlayTimer()`、`WorldFile.SetTempToOngoing()`、`SoundEngine.StopTrackedSounds()`、`CaptureInterface.ResetFocus()`、`Main.UpdateTimeRate()`、temp swap 与 `menuMode=10` 过渡。保护开启时省略 SetTempToOngoing 无写盘后果；但保护关闭且 save=true 时是先 `WorldFile.SaveWorld()`（useTemps=false 内部会 SetTempToOngoing）再断开，时序成立。主要不确定点：直接 `menuMode=0` 跳过"Saving World..."界面，`Main.Update` 中依赖 menuMode 的状态机与后台断开竞态是否完全无害需实机确认（存档本身已被 Harmony 保护，无写盘风险）。
- 修复建议：优先调用原版 `WorldGen.SaveAndQuit(callback)` 并在其中依赖 Harmony 保护完成"零写盘退出"，减少手工复刻面。

### BR-10 截图工具主线程阻塞与窗口状态副作用
- 严重度：P2（主线程阻塞 + 环境副作用）
- 位置：`Tools/ScreenCaptureTools.cs:140-158`

```csharp
if (foreThread != curThread)
{
    AttachThreadInput(curThread, foreThread, true);  // 异常时无 finally 分离
    ...
}
SetWindowPos(hWnd, HWND_TOPMOST, ...);
Thread.Sleep(120);                                   // 主线程整帧冻结 ≥120ms
SetWindowPos(hWnd, HWND_NOTOPMOST, ...);
```

- 问题分析：捕获在主线程执行：`Thread.Sleep(120)` 冻结游戏一整帧以上；`ShowWindow(hWnd, SW_RESTORE)` 会把最大化的窗口还原为窗口化、改变用户窗口状态；`AttachThreadInput(..., true)` 之后若中途抛异常（外层 catch 捕获），`AttachThreadInput(..., false)` 永不执行，线程输入保持附着。
- 修复建议：SW_RESTORE 仅在窗口最小化（`IsIconic`）时调用；AttachThreadInput 用 try/finally 配对；可考虑在后台线程做 AttachThreadInput+CopyFromScreen（GDI 捕获不需主线程）。

### BR-11 save_player 直写真实玩家文件
- 严重度：P2（与 BR-03 相关的独立暴露面）
- 位置：`Tools/SidecarTools.cs:571-585`

```csharp
case "save_player":
    if (Main.LocalPlayer != null && Main.ActivePlayerFileData != null)
    {
        Player.SavePlayer(Main.ActivePlayerFileData, false);   // 不检查 WorldSaveProtectionEnabled
    }
```

- 问题分析：世界保护只拦 `WorldFile.SaveWorld`，该工具可随时把当前玩家（包括 BR-03 回退选中的真实玩家）连同测试会话状态写入 .plr。与保护模式的语义冲突：世界"保护中"却允许写玩家文件。
- 修复建议：保护开启时拒绝 `save_player`（或在返回值中显式警告）。

### BR-12 TeleportPlayer 未校验世界边界
- 严重度：P2（边界条件）
- 位置：`Tools/PlayerInventoryTools.cs:756-772`

```csharp
var p = Main.LocalPlayer;
p.Teleport(new Vector2(tileX * 16f, tileY * 16f), 1);
return new { success = true, ... };
```

- 问题分析：tileX/tileY 无 `WorldGen.InWorld` 校验。负值或超出 `maxTilesX/maxTilesY` 的坐标会把玩家放进未加载区，后续帧内图格读取/物理结算行为未定义（同文件 `InspectShaft` 做了完整的 InWorld 防护，此处缺失）。
- 修复建议：仿照 InspectShaft 增加 `WorldGen.InWorld(tileX, tileY, 10)` 校验并 clamp。

### BR-13 合成树递归分析：全局标志不还原 + 主线程无界递归
- 严重度：P2（异常残留 + 性能）
- 位置：`Tools/RecipeBrowserTools.cs:378-381`

```csharp
bool prevMissingStations = RecipePath.allowMissingStations;
RecipePath.allowMissingStations = true;
List<CraftPath> paths = RecipePath.GetCraftPaths(targetRecipe, CancellationToken.None, single: false);
RecipePath.allowMissingStations = prevMissingStations;   // GetCraftPaths 抛异常时不执行
```

- 问题分析：无 try/finally，`GetCraftPaths` 抛异常时 `allowMissingStations` 永久残留为 true，改变后续 RecipeBrowser 原生行为。同时该工具在主线程（经 EnqueueAsync）执行深层次多级合成树递归，深度物品（如含大量模组中间材料的配方）可能冻结游戏数秒，且传入 `CancellationToken.None` 使取消机制形同虚设。
- 修复建议：try/finally 还原标志；评估 RecipePath 对取消令牌的支持点并接入超时。

### BR-14 ManageItemContainer：误导性 success 与未知 action 吞没
- 严重度：P2（功能语义错误）
- 位置：`Tools/ItemContainerTools.cs:500-505,564-576`

```csharp
case "open":
    if (container != null && ModifyInterfaceLayers.ui_state != null)
    {
        ItemContainerWindow.Instance.Open(container, ModifyInterfaceLayers.ui_state);
    }
    return new { success = true, isOpen = ItemContainerWindow.IsOpen, ... };  // 容器为 null 仍 success=true
...
case "get_status":
default:   // 未知 action 静默当作 get_status
```

- 问题分析：`open` 在 `container == null`（玩家身上没有该容器）时什么都不做却返回 `success=true`，自动化脚本无法据此判断失败。拼错的 action 落入 default 被当作 get_status 而非报错（对照 AccessoryBagTools.cs:456-457 的正确做法是显式报"未知 action"）。另注：`toggle` 分支不判空直接 `PotionBagWindow.Toggle(container)`，经查 `Toggle(null)` 内部会回退到 `FindCarriedContainer`（ItemContainerWindow.cs:17-33），无 NRE，不算 bug。
- 修复建议：open 补判空返回失败；default 显式报未知 action。

### BR-15 CreativeInventoryTools 的 "tpml_toggle_inventory" 别名永不可达
- 严重度：P3（死代码/易误导）
- 位置：`Tools/CreativeInventoryTools.cs:85-87`

```csharp
case "tpml/toggle_creative_inventory":
case "tpml_toggle_inventory":      // ← 与 PlayerInventoryTools.cs:216-217 的 case 完全同名
case "tpml_toggle_creative_inventory":
```

- 问题分析：`TerrariaTools.CallToolAsync` 按 Lifecycle → PlayerInventory → Creative 顺序路由，`tpml_toggle_inventory` 在 PlayerInventoryTools 已命中并返回，Creative 侧的该 case 永不可达；实际语义是"切换玩家背包"而非"切换创造浏览器"。若未来调整路由顺序，行为会突变。
- 修复建议：删除该 case。

### BR-16 RecipeBrowserTools.HandleAsync default 抛异常，协定不一致
- 严重度：P3
- 位置：`Tools/RecipeBrowserTools.cs:566-568`

```csharp
default:
    throw new ArgumentException($"未知的 GABP 工具: {name}");
```

- 问题分析：其余 8 个 handler 的 default 均返回 null（由 `TerrariaTools.CallToolAsync` 统一抛 `KeyNotFoundException`）。当前 RecipeBrowserTools 是最后一个 handler，该 throw 实际不可达（死代码）；但若未来在它之后追加工具文件，未知名会先命中此处抛出 `ArgumentException`，与 CallToolAsync 末尾的 `KeyNotFoundException` 语义分裂。
- 修复建议：改为 `return null;` 保持协定一致。

### BR-17 逐字节读行且无长度上限
- 严重度：P3（性能/内存健壮性）
- 位置：`GABP/GABPServer.cs:185-207`

```csharp
byte[] buf = new byte[1];
while (true)
{
    int read = await stream.ReadAsync(buf, 0, 1, ct);
    ...
    bytes.Add(b);
```

- 问题分析：每请求行按 1 字节一次 `ReadAsync`，一个 1KB 请求即 1024 次异步调用；恶意/异常客户端发送无换行的超长数据会无限占用内存（`List<byte>` 无上限）。仅监听 loopback，风险有限。
- 修复建议：改用带缓冲的 `StreamReader`/管道读取，并加行长度上限（如 1MB）。

### BR-18 请求处理异常直接断连且无错误响应
- 严重度：P3
- 位置：`GABP/GABPServer.cs:175-180`

```csharp
catch (Exception ex)
{
    if (ct.IsCancellationRequested) break;
    Console.WriteLine($"[GABP] 处理客户端请求异常: {ex.Message}");
    break;   // 该请求没有 error response，客户端按超时处理
}
```

- 问题分析：`tools/call` 内部异常有 error 响应（GABPServer.cs:277-280），但 JSON 反序列化失败、响应写盘前异常等场景直接 break 断连，正在等待响应的客户端只能靠超时重试。
- 修复建议：在 break 前尽力回写一个通用 error 响应。

### BR-19 保护标志跨线程读写未加同步
- 严重度：P3（理论可见性）
- 位置：`TPMLBridge.cs:15,46-54`；写方 `LifecycleTools.cs:260,318,338,356`

```csharp
public static bool WorldSaveProtectionEnabled = false;   // 主线程写；SaveAndQuitCallBack 线程池线程读
```

- 问题分析：前缀在任意调用线程（原版存档回调在线程池线程，WorldGen.cs:6597 `ThreadPool.QueueUserWorkItem(SaveAndQuitCallBack, ...)`）读取主线程写入的静态 bool，无 volatile/锁。x86/x64 强内存模型下实际风险极低（且存档 IO 路径自带 Monitor 屏障），仅 ECMA 内存模型下的理论问题。
- 修复建议：声明为 `volatile bool` 或用 `Interlocked`/`Volatile.Read` 统一语义。

### BR-20 Unload 不解除 Harmony 补丁
- 严重度：P3（受生态限制）
- 位置：`TPMLBridge.cs:25-35,56-59`

```csharp
var harmony = new Harmony("saintcirno9.tpmlbridge.saveprotection");  // 局部变量，未保存
...
public override void Unload()
{
    GABPServer.Instance?.Stop();   // 仅停服务器，不 unpatch
}
```

- 问题分析：`SaveWorldPrefix` 仍挂在 `WorldFile.SaveWorld` 上且引用本程序集静态类；模组重载时即命中 tContentPatch.Mod 基类文档明确警告的场景（"重新加载模组时，修补到目标方法上的方法可能会是已卸载的模组上的方法…建议直接重启 tPlainModLoader"，ModLoad/Inheritance/Mod.cs）。当前生态不支持热卸载，影响有限。
- 修复建议：将 Harmony 实例存为静态字段，Unload 中 `harmony.UnpatchSelf()`，与官方建议双保险。

### BR-21 死字段与 holdFrames 无上限
- 严重度：P3
- 位置：`Tools/PlayerInventoryTools.cs:23,692-697`；`TPMLBridge.cs:67-75`

```csharp
public static bool IsManualUsingItem = false;   // 全仓库无读写
...
int frames = holdFrames.HasValue && holdFrames.Value > 1 ? holdFrames.Value : 1;
if (frames > 1)
{
    TerrariaTools.PendingHoldUseFrames = frames - 1;   // 传入 100000 → 持续按住约 27 分钟
```

- 问题分析：`IsManualUsingItem` 为死字段；`holdFrames` 无上限钳制，超大值会使 `UpdatePrefix` 长时间每帧强制 `controlUseItem = true`（期间真实鼠标输入被覆盖），且中断测试后该状态仅在回到 `gameMenu` 或帧数耗尽时结束。
- 修复建议：删除死字段；对 holdFrames 设上限（如 ≤ 3600）。

### BR-22 AccessoryBag 工具的 success 语义失真
- 严重度：P3
- 位置：`Tools/AccessoryBagTools.cs:268-298,393-407`

```csharp
return new { success = true, ..., tests = new { serializationPassed, passiveDefensePassed, ... } };
//  ↑ 无论断言是否通过，success 恒为 true（仅 in-world 有袋子分支）
...
case "deposit_all":
    AccessoryBagWindow.Instance.DepositAll();   // CurrentBag 为 null 时静默 no-op（AccessoryBagWindow.cs:59）
    return new { success = true, ... };
```

- 问题分析：诊断工具 `success` 不反映断言结果（依赖调用方读取子字段，易误判）；`deposit_all/quick_stack/loot_all/sort` 在窗口从未打开（`CurrentBag == null`）时是 no-op 却报成功。对照 `ItemContainerTools.ManageItemContainer` 的 collect 等分支都有 `container != null` 判定。
- 修复建议：success 反映断言结果；操作前校验 `AccessoryBagWindow` 的 CurrentBag 非空。

### BR-23 自动建箱无图格校验
- 严重度：P3
- 位置：`Tools/SidecarTools.cs:507-512`；原版 `Chest.CreateWorldChest`（Chest.cs:98-105）不校验坐标

```csharp
if (chestIndex >= 0 && chestIndex < Main.chest.Length && Main.chest[chestIndex] == null)
{
    int cx = (int)(Main.LocalPlayer?.Center.X / 16f ?? 100);
    int cy = (int)(Main.LocalPlayer?.Center.Y / 16f ?? 100);
    Chest.CreateWorldChest(chestIndex, cx, cy);
}
```

- 问题分析：直接在玩家脚下坐标创建宝箱实体，不检查图格是否可放置/是否已被其它实体占用；`Chest.Assign` 会覆盖 `_chestsByCoords` 中同坐标映射，可能造成坐标映射不一致。保护开启时不落盘；保护关闭且随后保存世界时，可能写入无对应图格的孤儿箱子。
- 修复建议：建箱前用 `WorldGen.InWorld` + 图格检查（复用原版 `Chest.CreateChest` 的图格放置逻辑）。

### BR-24 主线程同步磁盘 IO
- 严重度：P3（性能）
- 位置：`Tools/LifecycleTools.cs:225,241`（每次调用 `Main.LoadPlayers/LoadWorlds` 全量重扫）；`Tools/SidecarTools.cs:247,259`（主线程读 JSON 并反序列化）；`SidecarTools.cs:385`（`SaveNow`）

- 问题分析：这些操作都经 `MainThreadQueue.EnqueueAsync` 在主线程执行，存档目录大（云存档/多存档）时每次工具调用造成可感知卡顿。作为测试桥可接受，但 `tpml/test_sidecar_status` 声明 read-only 却做整文件反序列化。
- 修复建议：低频调用无碍；如需优化可将 List/Status 类查询移到线程池（仅读文件，不触游戏状态），或缓存 LoadPlayers/LoadWorlds 结果。

## 已核实无问题的重点项（误报控制说明）

- **WorldFile.SaveWorld 拦截覆盖度**：原版全部世界写盘（`SaveAndQuit`→线程池回调、`saveAndPlay`、DedServ `SaveOnServerExit`、CLI save、世界重命名）均收敛于唯一公共入口 `WorldFile.SaveWorld(bool,bool,bool)`（WorldFile.cs:860），Harmony 按方法名前缀拦截与调用线程无关，覆盖成立；`_SaveWorld`/`InternalSaveWorld`/`SaveWorld_Version2` 无外部直接调用者。
- **inventory[58]**：本版本 `Player.inventory = new Item[59]`（Player.cs:1559），索引 58（垃圾桶）访问合法，`SelectInventorySlot`/`SwapInventorySlots` 中 `inventory[58] = new Item()` 无越界。
- **GetItem 两参重载**：`Player.GetItem(Item, GetItemSettings)` 存在（Player.cs:39638），`GetItemSettings.QuickTransferFromSlot` 存在（GetItemSettings.cs:15），用法与原版 TEDisplayDoll 一致。
- **Tooltip 数组尺寸**：原版内部数组即 30（Main.cs:2438-2440），桥接侧 30/60 的传参不会比原版更小，无越界风险（`MouseText_DrawItemTooltip_GetLinesInfo` 的 `toolTipLine[0]` 硬编码首行，numLines 传 0 也不会产生 -1 索引）。
- **PotionBagWindow.Toggle(null)**：内部回退 `FindCarriedContainer`，无 NRE。
- **Chest.CreateWorldChest 存在**（Chest.cs:98）。
- **MainThreadQueue.Update 异常隔离**：每任务 try/catch，且 EnqueueAsync 的异常经 TCS 正常传播到调用方，不存在吞断言异常的问题；主线程调用点 `Patch_Main.UpdatePrefix` 亦有 try/catch 兜底（tContentPatch/ModPatch/Patch_Main.cs:28-56）。
- **断言工具超时**：审查范围内无自定义超时逻辑；等待全部由 GABS 客户端侧负责，GABPServer 每连接串行处理，未见服务端死等路径。

## 总体评价

**代码质量印象**：整体工程化程度较高。路由总线（TerrariaTools → 各 Tool 类）结构清晰、命名规范；对原版 API 的强类型直连使用基本正确（重点核实了 GetItem、inventory[59]、Tooltip 数组、Chest.CreateWorldChest 等易错点均无误用）；MainThreadQueue 的任务异常隔离、GABPServer 的 LSP/行式双协议兼容、以及 `TestInventoryFusion` 的"备份-改写-还原"模式都体现了对游戏线程模型的理解。守卫式返回（success/message 对象）风格统一。

**共性风险**：
1. **存档保护是"方法级白名单"而非"写盘级防线"**：只拦 `WorldFile.SaveWorld` 是当前铁律的实现口径，但玩家文件（`Player.SavePlayer`）与 sidecar 工具的直写路径游离在保护之外；且保护标志缺少生命周期管理（失败路径不复位、无超时、无 UI 提示），一旦残留即把"静默不保存"带进正常游玩。建议后续把保护收敛为"仅当 ActiveWorldFileData 由 GABP 接管时生效"的状态机。
2. **测试式"改写-还原"缺乏 finally 纪律**：TestAccessoryBag（BR-02）与 RecipePath 标志（BR-13）同属此类——只要有一处异常，残留状态会污染被测对象与后续测试。所有备份/还原都应强制 try/finally。
3. **反射与强类型混用**：同一仓库内 ItemContainerTools 全强类型、CreativeInventoryTools 全反射，规范执行不一致；反射路径还把全程序集扫描搬上了主线程。
4. **主线程纪律**：截屏 Sleep、合成树递归、磁盘 IO 都会在主线程造成卡顿；`RunContinuationsAsynchronously` 缺失（BR-01）又使响应序列化等续体意外搬上主线程。主线程只应执行必须的游戏状态变更。
