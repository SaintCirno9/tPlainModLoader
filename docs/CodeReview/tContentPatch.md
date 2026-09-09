# tContentPatch 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）；日期：2026-08-29
- 审查范围：`tPlainModLoader/tPlainModLoader/tContentPatch/`（排除 bin/obj）
- 审查规模：**122 个 .cs 文件，约 9755 行**（运行时 Mod 引擎、生命周期加载链、Harmony Patch 矩阵、KeybindLoader 按键总线、菜单/UI 组件、网络模块、TCP 工具）
- 审查方式：只读人工审查 + 对照 `GameSource/` 原版 1.4.5 反编译源码逐签名核验（所有 Harmony 补丁目标方法的签名、字段名均已核验，未发现签名绑定错误）

---

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| P1-01 | P1 | ContentPatch_Initialize.cs / Menu.cs / ModLoadException.cs / ModManager.cs | 加载生命周期回调全部在后台线程创建/切换 UIState 与改写游戏状态 | 已落地 |
| P1-02 | P1 | ModLoadException.cs:30-33、ModLoader_IModLoader.cs:64 等 | 无 volatile 的忙等自旋（WaitMenuClose / CancelLoad），存在死等风险与 CPU 空转 | 已落地 |
| P1-03 | P1 | Input/KeybindLoader.cs:160-230 | 后台线程写原版 PlayerInput 集合，与主线程每帧 UpdateInput 竞态 | 已落地 |
| P1-04 | P1 | Input/KeybindLoader.cs:252-255 | Unload 只清空 _keybinds，PlayerInput 中残留条目只增不减 | 已落地 |
| P1-05 | P1 | Content/Menus/ModManager/UIModItem.cs:245-256 | 后台线程创建 Texture2D 并改 UI，且纹理永不释放（GPU 泄漏） | 已落地 |
| P1-06 | P1 | LoaderControl.cs:124-131 + ContentPatch_Initialize.cs:89-92 | 单个 Mod 的 Unload 抛异常直接 Environment.Exit(0) 杀进程 | 已落地 |
| P2-01 | P2 | ModLoad/Utils.cs:36-46 + Initialize.cs:116-125 | 单个 Mod Load 抛异常中止全部剩余模组的加载 | 已落地 |
| P2-02 | P2 | Patch_Main.cs:76-83 vs Inheritance/PatchMain.cs:22-23 | OnEnterWorldPrefix 实际在"离开世界"时触发，与文档语义相反 | 已落地 |
| P2-03 | P2 | ModPatch/*.cs（ListCopy 静态 mod 列表） | 加载线程 AddRange/Clear 与主线程每帧迭代竞态 | 未复核 |
| P2-04 | P2 | Content/Network/ModNetworkPacket.cs:17 | Register 重复 key 抛异常中止加载；Deserialize 无异常隔离且无锁 | 未复核 |
| P2-05 | P2 | ModLoad/Inheritance/ModSetting.cs:109-115 | Save 无视保存失败仍清除 NeedSave，静默丢失设置修改 | 已落地 |
| P2-06 | P2 | LoadConfig.cs:57-60、107 | 裸 catch{} 吞掉模组配置异常，无任何日志 | 已落地 |
| P2-07 | P2 | Menus/ModManager/ModManager.cs:208-219、44-69 | ReadModConfig 自旋+并发 NRE（mosRead 为 null 时 RefreshModList 崩） | 未复核 |
| P2-08 | P2 | ModPatch/Patch_Player.cs:107-189 | AdjTilesPrefix 全量替换原版实现：硬编码 693（TileID.Count=754）、逐帧 Warn 日志洪水、版本漂移风险 | 未复核 |
| P2-09 | P2 | Patch_Player.cs:88-98、192-208 | OnPlayerLoaded 疑似双重调用（LoadPlayerPostfix + SetAsActivePostfix） | 未复核 |
| P2-10 | P2 | ContentPatch_Initialize.cs:180-196 | 控制台线程 while(true) 轮询不退出；指令在非主线程执行 | 未复核 |
| P2-11 | P2 | ContentPatch.cs:53-59、Utils/GameWindowDarkener.cs:63-68 | 反射访问 FNA 成员（规范违例边缘）+ inRun 字段缺失时 NRE | 未复核 |
| P2-12 | P2 | ModSetSwitch/Patch.cs:19-34、Patch_UIWorkshopHub/Patch.cs:56-76 | 硬编码原版 UI 布局常量/树结构，版本漂移脆弱；`Count() < 0` 恒假死守卫 | 未复核 |
| P2-13 | P2 | LoaderControl.cs:46-97 | Load 无重入保护，双击"重新加载模组"触发竞态与假异常菜单 | 已落地 |
| P2-14 | P2 | Utils/OutputDebug.cs:8-16 | OutputException 只写 Debug 输出且 ReflectedType 可能为 null：Release 下模组每帧异常完全静默 | 已落地 |
| P3-01 | P3 | Utils/TCPUtils/TCPC.cs | 全类死代码；Start 为同步阻塞循环，finally Stop 不构成"关闭刚建立的连接"（对已知问题作更正） | 未复核 |
| P3-02 | P3 | Utils/TCPUtils/TCPS.cs:32-76 | RemoteClient task 生命周期竞态：Dispose 运行中任务抛异常/旧引用阻止新读取循环 | 未复核 |
| P3-03 | P3 | Command/MsgCommand.cs:46-57 | 接收端启动失败静默；CanJoin 依赖 cmd.exe netstat 解析 | 未复核 |
| P3-04 | P3 | Menus/ModInfo/ModInfo.cs:20-24、UIModInfo.cs:129 | 每次打开都 new UIState（null 检查为死代码）；描述换行用未计算的宽度 | 未复核 |
| P3-05 | P3 | Patch_Main.cs:230-236、Patch_RemadeChatMonitor.cs:37、Patch_TileLightScanner.cs:25 | 整循环单 try-catch，一个模组异常跳过其余模组 | 未复核 |
| P3-06 | P3 | UI/ModSet/UIItemValueSlider.cs:52、90 | min==max 时 proportion=0 导致除零 NaN | 未复核 |
| P3-07 | P3 | Input/ModKeybind.cs:26 | FullName 每次插值分配，Current/JustPressed 每帧热路径分配 | 未复核 |
| P3-08 | P3 | UI/UITextBox.cs:155-159 | 裸 Escape 检测绕过 UnfocusOnEscape=false 设置 | 未复核 |
| P3-09 | P3 | UI/UIRadioButton.cs:123-129 | 用 PLINQ AsParallel().ForAll 反查兄弟控件：小集合开销 + 跨线程写 | 未复核 |
| P3-10 | P3 | 多处 | 命名与死代码：ClearPathc、EnableColorBoredr、Directorys、Prot、LoadAssembly.cs:71 死代码、Pipe.cs 全注释文件 | 未复核 |

P0：0 条；P1：6 条；P2：14 条；P3：10 条。

---

## 问题详情

### P1-01 加载生命周期回调全部在后台线程创建/切换 UIState 与改写游戏状态

- **严重度**：P1（确定的线程安全问题）
- **位置**：
  - `tContentPatch/ModLoad/LoaderControl.cs:62-96`（Task.Run 内触发全部事件）
  - `tContentPatch/ContentPatch_Initialize.cs:68-92`（事件处理器）
  - `tContentPatch/Content/MenuUI/Menu.cs:21-22`（`Main.menuMode = 888; Main.MenuUI.SetState(uistate);`）
  - `tContentPatch/Content/Menus/ModLoadException/ModLoadException.cs:14-28`（后台线程构造 UIState）
  - `tContentPatch/Content/Menus/ModManager/ModManager.cs:24-69`（后台线程刷新模组列表 UI）
- **代码摘录**：
  ```csharp
  // LoaderControl.cs —— 全部事件在 Task.Run 内触发
  Task.Run(() => {
      ...
      OnModLoad_Ok?.Invoke();          // 内部 Main.menuMode = MenuID.Title
      ...
      OnModLoad_Exception?.Invoke(ex); // 内部创建 UIState 并 SetState
  });
  // ContentPatch_Initialize.cs
  LoaderControl.OnModLoad_Exception += (e) => {
      ModLoadException.OpenModLoadExceptionMenu(e);  // new UIModLoadException + Menu.OpenMenu
      ModLoadException.WaitMenuClose();              // 阻塞后台线程
      ModManager.OpenModManagerMenu(null);           // 后台线程 SetState
  };
  ```
- **问题分析**：模组加载运行在 `Task.Run` 后台线程，而加载成功/取消/失败的所有 UI 转场（`OpenLoadMenu`、`OpenModLoadExceptionMenu`、`OpenModManagerMenu`、`Main.menuMode` 赋值）都在该后台线程执行。Terraria 是单线程 UI，主线程的 `Main.Draw`/`UIState.Update` 与后台线程的 `SetState`（内部触发 OnActivate/OnDeactivate、遍历修改 Children）并发；在后台线程首次 `new UIModLoadException()` / `new UIModManager()` 还会执行大量 UIElement 构造。`Main.menuMode` 的 int 写入虽原子，但与 `SetState` 非原子组合时序不受控。
- **影响**：竞态窗口内的 UI 树损坏、元素重复激活、偶发崩溃（InvalidOperationException/集合已修改），且无法稳定复现。
- **修复建议**：将所有 `Menu.OpenMenu`/`Main.menuMode` 写入通过 `Main.QueueMainThreadAction`（或自建 MainThreadQueue）调度到主线程；后台事件只负责准备数据。

### P1-02 无 volatile 的忙等自旋（WaitMenuClose / CancelLoad）

- **严重度**：P1（潜在死等 + 确定的 CPU 空转）
- **位置**：
  - `tContentPatch/Content/Menus/ModLoadException/ModLoadException.cs:30-33`
  - `tContentPatch/ModLoad/ModLoader/ModLoader_IModLoader.cs:58-68`、`LoadInstance/LoadInstance_IModLoader.cs:48-58`、`LoadAssembly/LoadAssembly_IModLoader.cs:54-64`、`LoadConfig/LoadConfig_IModLoader.cs:38-47`
- **代码摘录**：
  ```csharp
  private static bool menuIsClose = true;              // 非 volatile
  public static void WaitMenuClose()
  {
      while (menuIsClose == false) ;                   // 空 CPU 自旋
  }
  // ModLoader.CancelLoad
  isCancel = true;                                     // 非 volatile
  while (state == LoadState.Loading) ;                 // 空 CPU 自旋
  ```
- **问题分析**：`menuIsClose` 在主线程（点击"确认"回调）写 true，后台线程忙等读取；`state`/`isCancel` 同样跨线程读写。字段均未标 `volatile`，.NET Framework JIT 在简单自旋循环中允许提升字段读取（经典 `while(flag);` 死循环案例），存在"用户已点确认但后台线程永远看不到"的理论死等。即使不被提升，自旋也占满一个核心。
- **影响**：加载失败菜单期间 CPU 100% 空转；最坏情况后台加载线程永久卡死，模组系统无法再加载。
- **修复建议**：`menuIsClose`/`state`/`isCancel` 标 `volatile` 或改用 `ManualResetEventSlim`/`SpinWait`；自旋处加 `Thread.Yield()`。

### P1-03 后台线程写原版 PlayerInput 集合，与主线程每帧 UpdateInput 竞态

- **严重度**：P1（确定的线程安全问题）
- **位置**：`tContentPatch/Input/KeybindLoader.cs:44-58（RegisterKeybind → SyncKeybindWithPlayerInput）, 76-85, 160-230`
- **代码摘录**：
  ```csharp
  public static ModKeybind RegisterKeybind(...)
  {
      ...
      _keybinds[keybind.FullName] = keybind;
      // 如果此时游戏已处于运行阶段，立即执行增量同步
      SyncKeybindWithPlayerInput(keybind);   // 模组 Load 在后台 Task 线程调用
  }
  private static void SyncKeybindWithPlayerInput(ModKeybind keybind)
  {
      PlayerInput.KnownTriggers.Add(keybind.FullName);          // List<string>
      foreach (var profile in PlayerInput.Profiles.Values)      // Dictionary
          InjectKeybindToProfile(profile, keybind, ...);        // 写 KeyStatus 字典
      EnsureTriggerKey(PlayerInput.Triggers.Current, keybind.FullName); // 写 TriggersSet.KeyStatus
      ... Old / JustPressed / JustReleased 同样写入
  }
  ```
- **问题分析**：模组 `Mod.Load()` 在加载后台线程执行；`LoaderControl.OnModLoad_Ok += () => Input.KeybindLoader.SyncWithPlayerInput();`（ContentPatch_Initialize.cs:72）同样在后台线程。而原版 `Main.Update`（GameSource/Terraria/Terraria/Main.cs:18600）每帧在主线程调用 `PlayerInput.UpdateInput()` → `Triggers.Reset()`、`KeyboardInput()` 等遍历/读取 `Triggers.Current.KeyStatus`、`CurrentProfile.InputModes[..].KeyStatus`。后台线程向这些 `Dictionary<string,...>`/`List` 写入与主线程枚举并发，可能抛 `InvalidOperationException` 或损坏字典内部结构。
- **影响**：加载期间偶发主线程崩溃（竞态窗口小但真实存在，模组越多越久）。
- **修复建议**：同步动作统一调度到主线程（MainThreadQueue）；或先在后台完成收集、在主线程提交注入。

### P1-04 Unload 只清空 _keybinds，PlayerInput 中残留条目只增不减

- **严重度**：P1（残留/泄漏 + UI 错乱）
- **位置**：`tContentPatch/Input/KeybindLoader.cs:252-255`
- **代码摘录**：
  ```csharp
  public static void Unload()
  {
      _keybinds.Clear();
  }
  ```
- **问题分析**：注册时向 `PlayerInput.KnownTriggers`、所有 `Profiles`/`OriginalProfiles` 的 `KeyStatus`、`Triggers.Current/Old/JustPressed/JustReleased.KeyStatus` 注入了条目（见 P1-03），但 Unload 只清空自己的字典，不做任何反注入。卸载/重载模组后：已删除或改名的 keybind 在原版集合中永久残留；`Patch_UIKeybindingListItem`（TryGetKeybind 失败回落原版）会把残留项显示为原始 `"ModName/OldName"`；重复注册同名时 `_keybinds[FullName] = keybind` 静默覆盖旧实例，此前分发出去的旧 ModKeybind 对象状态不再被维护，也无按键冲突检测。
- **影响**：静态集合只增不减；多次重载后控件设置页残留垃圾条目；重复/同名注册行为未定义。
- **修复建议**：Unload 时按 `_keybinds` 快照反注入（移除 KnownTriggers 与各 KeyStatus 条目）；注册重复 FullName 时至少告警或返回失败。

### P1-05 后台线程创建 Texture2D 并改 UI，且纹理永不释放（GPU 泄漏）

- **严重度**：P1（确定的线程安全 + 内存泄漏）
- **位置**：`tContentPatch/Content/Menus/ModManager/UIModItem.cs:242-256`
- **代码摘录**：
  ```csharp
  if (modIcoOneLoad == false) return;
  modIcoOneLoad = false;
  Task.Run(() =>
  {
      ...
      using (FileStream fs = new FileStream(modIcoPath, FileMode.Open, FileAccess.Read))
      {
          Texture2D ico = Texture2D.FromStream(Main.graphics.GraphicsDevice, fs); // 后台线程创建 GPU 资源
          if (ico == null) return;
          ui_ico.SetImage(ico);                                                   // 跨线程改 UI
      }
  });
  ```
- **问题分析**：FNA3D 图形设备非线程安全，`Texture2D.FromStream` 必须在主线程调用（原版自身用 `Main.QueueMainThreadAction` 处理此类场景）。多个 `UIModItem` 在同一帧首次绘制时会在多个线程池线程上并发创建纹理。另外 `ModManager.RefreshModList` → `ui_sv.ClearChild()` 销毁旧列表项时，已加载的 ico `Texture2D` 无任何 `Dispose()` 调用，原生 GPU 内存只能等 finalizer（进程生命周期内反复刷新模组列表会持续累积）。
- **影响**：后台创建纹理可导致驱动级崩溃或纹理内容损坏；反复刷新列表造成 GPU 内存泄漏。
- **修复建议**：改用 `Main.QueueMainThreadAction` 创建并 SetImage；UIState 复用时显式 `ico.Dispose()`（或缓存纹理字典统一管理）。

### P1-06 单个 Mod 的 Unload 抛异常直接 Environment.Exit(0) 杀进程

- **严重度**：P1（崩溃/潜在数据丢失）
- **位置**：`tContentPatch/ModLoad/LoaderControl.cs:108-133` + `tContentPatch/ContentPatch_Initialize.cs:89-92` + `tContentPatch/ModLoad/Utils.cs:36-47`
- **代码摘录**：
  ```csharp
  // ModLoad/Utils.ForHelp —— 首个异常直接抛出，后续模组不再执行
  catch (Exception ex) { throw new Exception(mess?.Invoke(ex), ex); }

  // LoaderControl.Unload
  catch (Exception ex)
  {
      ...
      OnModUnload_Exception?.Invoke(ex);
      return false;
  }
  // ContentPatch_Initialize.cs
  LoaderControl.OnModUnload_Exception += (e) => { Environment.Exit(0); };
  ```
- **问题分析**：卸载时逐个调用 `mo.inheritance_mod[].Unload()`，任何一个模组的 Unload 抛异常（哪怕仅是日志代码 NRE）→ `ForHelp` 立即向上抛 → `Unload()` catch → 事件处理器直接 `Environment.Exit(0)`。其余模组的 Unload 被跳过，进程立即终止；若此刻有未保存的设置/侧车数据即丢失。
- **影响**：一个质量差的模组即可让整个游戏在卸载/重载时"闪退"，且无提示、无日志落盘（仅 Logger.Error 先行输出）。
- **修复建议**：卸载阶段应逐项隔离异常（改用逐项 try-catch 而非 ForHelp 的立即抛出），汇总后显示错误菜单；`Environment.Exit` 仅作最终兜底并先提示用户。

---

### P2-01 单个 Mod Load 抛异常中止全部剩余模组的加载

- **严重度**：P2（设计缺陷/容错不足）
- **位置**：`tContentPatch/ModLoad/Utils.cs:36-46` + `tContentPatch/ModLoad/ModLoader/Initialize.cs:116-125`
- **代码摘录**：
  ```csharp
  foreach (Action<ModObject> i in action)
  {
      CheckLoadCancel();
      foreach (ModObject mo in mods)
      {
          i(mo);      // ForHelp 内首个异常直接抛出
          ++progressV;
      }
  }
  ```
- **问题分析**：`Initialize_Mod` 按阶段×模组双重循环，任一模组的 Load/Loaded/设置加载/补丁注册抛异常即向上传播终止整个 `Load()`，剩余全部健康模组不再初始化。虽有 `OnModLoad_Exception` 异常菜单兜底，但用户体验是"一个坏模组拖垮全部"。
- **影响**：可定位（stateText 提示哪个模组失败）但恢复成本高（需用户手动禁用后重载）。
- **修复建议**：逐模组隔离异常并收集失败列表，全部阶段跑完后统一展示（对齐 tML 行为）；当前注释暗示这是有意的 fail-fast，若保留请在模组开发文档中明示。

### P2-02 OnEnterWorldPrefix 实际在"离开世界"时触发，与文档语义相反

- **严重度**：P2（公开 API 契约错误）
- **位置**：`tContentPatch/ModPatch/Patch_Main.cs:76-83` vs `tContentPatch/ModPatch/Inheritance/PatchMain.cs:22-23`
- **代码摘录**：
  ```csharp
  // PatchMain.cs 文档: "进入世界前, 仅在单人和客户端有效"
  public virtual void OnEnterWorldPrefix() { }

  // Patch_Main.cs 实现: 在 CanUpdateGameplay true->false（离开世界）时调用
  else if (_UpdatePrefix_CanUpdateGameplay_old && Main.CanUpdateGameplay == false)
  {
      mod.ForTry(item => item.OnEnterWorldPrefix());
      ModItemSidecarEngine.ResetContainers();
      ModSetting.SaveAllDirty();
  }
  ```
- **问题分析**：`CanUpdateGameplay` 由原版 `Player.EnterWorld`→`ToggleGameplayUpdates(true)`、退出/断线→`ToggleGameplayUpdates(false)` 驱动（已核验 GameSource）。false→true 调 `OnEnterWorld()` 正确；true→false 却调用名为 "OnEnterWorldPrefix" 的回调——按文档模组会以为这是"进入世界前"。另外 `ToggleGameplayUpdates(false)` 也会在 `WorldGen.RenameWorldCallBack`（游戏中改名世界）等路径触发，会误执行"离开世界"清理逻辑。
- **影响**：模组开发者按文档实现必然得到相反行为；改名世界路径误触发容器重置。
- **修复建议**：改名为 `OnExitWorld`（保留旧名一个版本周期作兼容），文档同步更正；必要时对改名路径做过滤。

### P2-03 加载线程 AddRange/Clear 与主线程每帧迭代静态 mod 列表竞态

- **严重度**：P2
- **位置**：`tContentPatch/ModPatch/Utils.cs:7-30`（ListCopy 持有静态 List）+ 各 `Patch_*.cs`（如 Patch_Main.cs:20,52）
- **代码摘录**：
  ```csharp
  private static List<PatchMain> mod = new List<PatchMain>();   // 加载线程 AddRange/Clear
  ...
  mod.ForTry(item => item.UpdatePrefix(gameTime));              // 主线程每帧迭代
  ```
- **问题分析**：`typePatch.Get<PatchMain>().AddRange(...)`（加载线程）与 `ClearAllPatch()`（卸载线程）操作的是主线程每帧遍历的同一 `List<T>`。并发修改会使枚举器抛异常，虽然 `ForTry` 的 try-catch 会吞掉，但该帧剩余模组回调被静默跳过；`Clear` 后立即 `AddRange` 还存在读到部分新列表的窗口。
- **影响**：重载瞬间个别帧回调丢失/重复，异常被完全吞掉（见 P2-14）难以察觉。
- **修复建议**：用不可变快照交换（构建新 List 后 `Interchanged` 引用替换）或加读写锁。

### P2-04 Register 重复 key 抛异常中止加载；Deserialize 无异常隔离且无锁

- **严重度**：P2
- **位置**：`tContentPatch/Content/Network/ModNetworkPacket.cs:15-38` + `ModLoad/ModLoader/Initialize.cs:71-84`
- **代码摘录**：
  ```csharp
  public static void Register(List<ModNetPacket> mod)
  {
      mod?.ForEach(i => kv.Add(i.key, i));   // 重复 key 抛 ArgumentException
  }
  public static void Deserialize(BinaryReader reader, int userId)
  {
      string key = reader.ReadString();
      if (kv.ContainsKey(key) == false) return;
      kv[key].Deserialize(reader, userId);   // 模组异常直接抛回原版网络线程
  }
  ```
- **问题分析**：key 为 `GetType().FullName`，两个模组若同全名类型（同名模组不同目录）即抛异常并中止整个加载；`Deserialize` 运行在原版网络接收线程，模组实现抛出的异常无任何隔离，直接沿 `NetTPMLModule.Deserialize` 抛回原版网络栈，可能导致连接崩溃；`kv` 与网络线程（Deserialize）、加载线程（Register/Clear）并发访问且无锁。
- **影响**：加载失败/网络线程崩溃风险。
- **修复建议**：Register 改 TryAdd 并告警；Deserialize 外层 try-catch 记日志；kv 换 ConcurrentDictionary 或加锁。

### P2-05 Save 无视保存失败仍清除 NeedSave，静默丢失设置修改

- **严重度**：P2
- **位置**：`tContentPatch/ModLoad/Inheritance/ModSetting.cs:102-116`
- **代码摘录**：
  ```csharp
  public virtual void Save()
  {
      if (NeedSave == false) return;
      ...
      ModFile.SaveFileTry(FilePath, file => { ... return true; }, mo);  // 返回值被忽略
      NeedSave = false;                                                  // 失败也清除
  }
  ```
- **问题分析**：`ModFile.SaveFileTry` 失败（磁盘错误/目录不可写）返回 false 且内部吞异常，`Save()` 不检查返回值就 `NeedSave = false`。用户的设置修改从此不会再被 `SaveAllDirty` 重试。
- **影响**：静默数据丢失（用户设置）。
- **修复建议**：仅当 SaveFileTry 返回 true 时清除 NeedSave；失败时向 UI 提示。

### P2-06 裸 catch{} 吞掉模组配置异常，无任何日志

- **严重度**：P2（异常处理）
- **位置**：`tContentPatch/ModLoad/LoadConfig/LoadConfig.cs:57-60（per-mod）、68-107（enabled.json 块）`
- **代码摘录**：
  ```csharp
  catch
  {
      addProgress = false;   // 完全无日志，坏配置静默消失
  }
  ...
  catch { }                  // enabled.json 解析/写入整体吞掉
  ```
- **问题分析**：模组 `loadConfig.json` 反序列化失败时该模组被静默跳过，用户"模组文件夹里有模组但列表没有"时无从排查；enabled.json 处理整块吞异常后所有模组 `isEnable` 保持默认 false，行为难以诊断。
- **影响**：可支持性差，问题难以定位。
- **修复建议**：至少 `Logger.Warn` 记录目录名与异常消息。

### P2-07 ReadModConfig 自旋+并发 NRE

- **严重度**：P2
- **位置**：`tContentPatch/Content/Menus/ModManager/ModManager.cs:208-219、44-69`
- **代码摘录**：
  ```csharp
  private static List<ModObject> ReadModConfig()
  {
      try
      {
          while (loadConfig.IsLoading()) ;   // 非 volatile 自旋
          return loadConfig.Load();
      }
      catch { return null; }                 // 失败返回 null
  }
  // RefreshModList
  foreach (ModObject moR in mosRead)         // mosRead == null → NRE
  ```
- **问题分析**：`OpenModManagerMenu` 既有主线程入口（按钮）也有后台线程入口（`OnModLoad_Canceled`/`OnModLoad_Exception`，见 P1-01）。两个入口并发时，第二个 `loadConfig.Load()` 抛"加载中不可再次加载"→ catch 返回 null → `RefreshModList` 对 null foreach 抛 NRE（无外层捕获，事件在后台线程中直接崩线程）。`IsLoading()` 自旋同样存在可见性问题。
- **影响**：加载失败/取消后的自动打开模组管理器流程存在崩溃路径。
- **修复建议**：`OpenModManagerMenu` 加一次性调度到主线程并加防重入标志；ReadModConfig 返回空列表而非 null。

### P2-08 AdjTilesPrefix 全量替换原版实现

- **严重度**：P2（兼容隐患 + 性能/日志）
- **位置**：`tContentPatch/ModPatch/Patch_Player.cs:107-189`
- **代码摘录**：
  ```csharp
  if (__instance.adjTile == null || __instance.adjTile.Length < 693)
      __instance.adjTile = new bool[693];        // 硬编码；TileID.Count 实为 754 (1.4.5)
  ...
  if (nullTileCount > 0)
      LogManager.GetLogger("PlayerPatch").Warn($"[AdjTiles 诊断] ... 发现 {nullTileCount} 个 null 空图格 ..."); // 每帧触发
  catch (System.Exception ex) { ...Error...; return false; }  // 每帧异常即每帧日志
  ```
- **问题分析**：
  1. 该 Prefix `return false` 完全接管原版 `Player.AdjTiles`（已逐行对照 GameSource 1.4.5 原版实现，当前逻辑一致、`SafeSetAdjTileWithEquivalents` 有越界保护，**现阶段无功能差异**），但硬编码 `693`（原版 `adjTile = new bool[TileID.Count]`，1.4.5 中 `TileID.Count = 754`）作为兜底重建尺寸：一旦兜底生效（adjTile 被其它代码置 null），数组比原版小 61 个槽位，ID≥693 的制作站（含 699 炼药桌，原版 SetAdjTile 显式引用）静默失效。
  2. 世界边缘/未加载区块正常存在 null tile，诊断 Warn 无去重限频，玩家站在区块边缘会每帧（约 60/s）刷日志。
  3. 异常时 `return false` 使该帧 adjTile 全空（玩家瞬间"找不到制作站"一帧），且逐帧刷 Error。
- **影响**：日志洪水稀释真实问题；版本漂移需人工同步整个实现。
- **修复建议**：兜底尺寸改用 `TileID.Count`；诊断日志加限频/去重（如首次或每 N 秒一次）；考虑 Prefix 只做 null 保护、扫描逻辑交还原版（或最小化替换范围）。

### P2-09 OnPlayerLoaded 疑似双重调用

- **严重度**：P2（待确认）
- **位置**：`tContentPatch/ModPatch/Patch_Player.cs:88-98、192-208`
- **代码摘录**：
  ```csharp
  [HarmonyPatch("LoadPlayer")] [HarmonyPostfix]
  public static void LoadPlayerPostfix(PlayerFileData __result)
  {
      if (__result?.Player != null) { ModItemSidecarEngine.OnPlayerLoaded(__result.Player); ... }
  }
  // 另有 Patch_PlayerFileData.SetAsActivePostfix → ResetContainers + OnPlayerLoaded
  ```
- **问题分析**：原版载入角色流程为 `Player.LoadPlayer(...)` 后对返回的 `PlayerFileData` 调用 `SetAsActive()`（Main.LoadPlayers 路径），两个 Postfix 都会触发 `OnPlayerLoaded`。已核验原版 `Player.LoadPlayer` 内部不调用 SetAsActive，因此正常进入角色时 **两次调用都会发生**（中间夹一次 ResetContainers）。若 `ModItemSidecarEngine.OnPlayerLoaded` 非幂等（重复注册容器/重复加载侧车），会引发双重数据。
- **影响**：待确认——需结合 TPML.Content 的 `OnPlayerLoaded` 实现判断；幂等则无实际危害。
- **修复建议**：二选一保留（推荐仅 SetAsActivePostfix），或在 OnPlayerLoaded 内做 Player 实例去重。

### P2-10 控制台线程 while(true) 轮询不退出；指令在非主线程执行

- **严重度**：P2
- **位置**：`tContentPatch/ContentPatch_Initialize.cs:180-196`
- **代码摘录**：
  ```csharp
  _ = Task.Run(() =>
  {
      while (true)
      {
          try
          {
              System.Threading.Thread.Sleep(1);
              string s = Console.ReadLine();   // 注入的无控制台时直接返回 null
              if (s == null) continue;         // → 1ms 轮询永久空转
              RunCommand(s);                   // 指令在控制台/后台线程执行
          }
          ...
      }
  });
  ```
- **问题分析**：无控制台宿主（注入启动）下 `ReadLine` 立即返回 null，循环以 ~1000 次/秒永久轮询；无退出机制。更关键的是 `RunCommand` → 模组 `GetCommands`/指令回调在后台线程执行，而框架未提供主线程调度——模组在指令里操作游戏状态/UI 即违反主线程纪律（框架级缺口，模组易踩坑）。
- **影响**：后台线程常驻空转；模组指令跨线程访问游戏状态的风险敞口。
- **修复建议**：ReadLine 返回 null 后退避（如 Sleep(500)）或终止线程；在指令入口文档强制要求通过 MainThreadQueue 执行游戏操作，或框架代为调度。

### P2-11 反射访问 FNA 成员（规范违例边缘）+ inRun 缺失时 NRE

- **严重度**：P2（项目规范 P2）
- **位置**：`tContentPatch/ContentPatch.cs:53-59`、`tContentPatch/Utils/GameWindowDarkener.cs:57-80、109-123`
- **代码摘录**：
  ```csharp
  // ContentPatch.CanInitialize
  Type type = typeof(Main).BaseType;                       // FNA Game
  reflection_Terraria_Main_inRun = type.GetField("inRun", BindingFlags.NonPublic | BindingFlags.Instance);
  bool inRun = (bool)reflection_Terraria_Main_inRun.GetValue(Main.instance);  // 字段缺失时 NRE
  // GameWindowDarkener.ApplyFromGame
  PropertyInfo windowProp = game.GetType().GetProperty("Window", ...);
  object windowObj = windowProp?.GetValue(game, null);
  ```
- **问题分析**：项目规范禁止反射访问原版成员。此处目标是 FNA 的 `Game.inRun` / `Game.Window.Handle`——FNA 未纳入 Krafs 公有化范围（公有化仅 Terraria/ReLogic），反射有一定现实原因，但属规范边缘违例。且 `GetField` 结果未校验 null 即 `GetValue`，FNA 版本变动导致字段缺失时 `CanInitialize`（每帧被启动器轮询）持续 NRE。
- **影响**：规范一致性；FNA 升级时脆弱。
- **修复建议**：对 FNA 程序集补充公有化（Publicize FNA）后改为强类型直连；短期至少对 FieldInfo/PropertyInfo 判空并降级日志。

### P2-12 硬编码原版 UI 布局常量/树结构，版本漂移脆弱

- **严重度**：P2（兼容隐患）
- **位置**：`tContentPatch/Content/Menus/ModSetSwitch/Patch.cs:25-34`、`tContentPatch/Content/Menus/Patch_UIWorkshopHub/Patch.cs:56-76`
- **代码摘录**：
  ```csharp
  int num8 = 5 + num7 + 1 + 2;                       // 复刻原版 IngameOptions 行数常量
  if (i != 5 || txt == "模组设置") return;            // 锚定原版第 5 项
  // Patch_UIWorkshopHub
  if (__instance.Children?.Count() < 0) return;      // 恒假（应为 == 0），死守卫
  UIElement uIElement = __instance.Children.First(); // 依赖原版 UI 树第一层结构
  UIElement uIElement2 = uIPanel.Children.Last();
  ```
- **问题分析**：两处均通过复刻/遍历原版 UI 内部结构注入"模组设置"入口，原版选项数量、控件层级在 1.4.5 后续版本变化即错位或抛 `InvalidOperationException`（`First()` 空集合）。`Children?.Count() < 0` 恒为 false，防御形同虚设。
- **影响**：游戏版本升级后入口消失/错位/异常。
- **修复建议**：修正 `== 0` 守卫；结构探测失败时静默跳过并记录日志（当前 try 缺失）；布局常量集中定义并标注原版版本。

### P2-13 Load 无重入保护

- **严重度**：P2
- **位置**：`tContentPatch/ModLoad/LoaderControl.cs:46-97`
- **代码摘录**：
  ```csharp
  internal static void Load()
  {
      ...
      OnModLoad_Start?.Invoke(modLoader);
      Task.Run(() =>
      {
          if (loadedMod != null)
              if (Unload() == false) return;
          loadedMod = null;
          _ = modLoader.Load();   // 无"加载进行中"标记，可重入
  ```
- **问题分析**：UI 按钮（UIModManager "重新加载模组"、`AgainLoadMod`）可连续点击；两次 `Load()` 的后台任务并发执行，存在双双通过 `loadedMod != null` 检查后并发 `Unload()` 的窗口（各层 state 检查只能部分缓解）；第二次 `Load()` 大多抛"加载中不可再次加载"走异常菜单，用户看到假"加载失败"。
- **影响**：双击重载出现假错误菜单或卸载竞态。
- **修复建议**：`LoaderControl` 增加 `Interlocked` 进行中标志，进行中直接拒绝并提示。

### P2-14 OutputException 只写 Debug 输出且 ReflectedType 可能为 null

- **严重度**：P2（异常处理/诊断黑洞）
- **位置**：`tContentPatch/Utils/OutputDebug.cs:8-16`
- **代码摘录**：
  ```csharp
  public static void OutputException(Exception ex, int stackTrace = 1)
  {
      StackTrace st = new StackTrace();
      StackFrame sf = st.GetFrame(stackTrace) ?? st.GetFrame(1);
      MethodBase method = sf.GetMethod();
      Debug.WriteLine($"{method.ReflectedType.Name}.{method.Name}异常:{ex.Message}");  // ReflectedType 可为 null
  }
  ```
- **问题分析**：这是 `ForTry` 捕获的**所有**模组每帧回调异常的唯一出口（Patch_Main/Patch_Player/Patch_NPC 等全部热路径），但只输出到 `Debug.WriteLine`——Release 构建、无调试器附加时等于完全静默。此外动态方法/泛型场景 `ReflectedType` 可为 null、`sf` 可为 null，处理器自身 NRE 会把"被吞的异常"升级为真崩溃。
- **影响**：模组每帧抛异常时游戏表现异常却零日志，排障几乎不可能；处理器自身崩溃风险。
- **修复建议**：改用 `LogManager.GetLogger(...).Warn/Error`（TPML 统一日志）；对 sf/ReflectedType 判空。

---

### P3-01 TCPC 全类死代码；Start 为同步阻塞循环（对已知问题更正）

- **严重度**：P3
- **位置**：`tContentPatch/Utils/TCPUtils/TCPC.cs:24-42`
- **代码摘录**：
  ```csharp
  public void Start(string ip, int port)
  {
      try { Stop(); Client = new TcpClient(); Client.Connect(ip, port); ... StartListener(Client); }
      catch { }
      finally { Stop(); }
  }
  ```
- **问题分析**：**对既有审查结论的更正/补充**：`StartListener` 在 `try` 内同步自旋阻塞（`while (client == Client)` 永真，只能靠远端断开抛异常退出），因此正常路径下 `finally` 的 `Stop()` 只在连接**已经死亡后**才执行，并不会"关闭刚建立的连接"；真正的缺陷是：Start() 永久阻塞调用线程、连接失败被 `catch {}` 完全吞掉、`task` 字段从未赋值（死代码）、`Stop()` 不置空 `Client`。另外经全仓检索 `TCPC` 在 tContentPatch 内**无任何调用方**（Pipe.cs 亦为全注释死文件），实际影响为零。
- **修复建议**：整类连同 `Command/Pipe.cs` 注释文件删除；若将来启用需改为异步接收。

### P3-02 TCPS.RemoteClient task 生命周期竞态

- **严重度**：P3
- **位置**：`tContentPatch/Utils/TCPUtils/TCPS.cs:32-76`
- **代码摘录**：
  ```csharp
  public void Reset(TcpClient c = null)
  {
      try {
          task?.Dispose();          // 对运行中的 Task 抛 InvalidOperationException
          writer = null; Client?.Close();
          Client = c;
          if (Connected == false) return;
          writer = new BinaryWriter(Client.GetStream());
          if (task == null) StartGot();   // 旧 task 引用未清 → 可能跳过 StartGot
      }
      catch { Client?.Close(); Client = null; }  // 新连接被误杀
  }
  ```
- **问题分析**：读取任务在自身 catch 里 `task = null`（与外层赋值竞态）；若旧任务仍阻塞在 ReadString 时 Reset 新连接：`task?.Dispose()` 抛异常 → catch 关闭刚赋值的 Client（或旧 Client）并置空，新连接泄漏且消息循环未启动。受 `MsgCommand`（GABS 指令桥）使用，仅在旧连接异常中断的特定时序触发。
- **修复建议**：`task = null` 的语义放回外层（CancellationToken + ContinueWith 清引用）；Dispose 改为仅置空引用，靠关闭流唤醒任务自然退出。

### P3-03 MsgCommand 接收端启动失败静默；CanJoin 依赖 netstat 解析

- **严重度**：P3
- **位置**：`tContentPatch/Command/MsgCommand.cs:46-57、60-78、149-186`
- **代码摘录**：
  ```csharp
  _ = Task.Run(() => { try { tcps.Start(0); } catch { } tcps = null; ... });  // 失败无提示
  ```
- **问题分析**：端口绑定失败时吞异常并置 `tcps = null`，之后 `SendMsg` 静默无效，外部（启动器 GetMsgCommandPort）只会拿到 -1；`CanJoin` 每次连接都启动 cmd.exe 跑 `netstat -ano` 并正则解析（慢、依赖代码页 936/输出格式），`GB2312` 编码在非中文系统 GetEncoding 可能抛出（已有内层 catch）。
- **修复建议**：失败时 PrintTry 告知；可用 `TcpListener` 自身信息替代 netstat 解析 PID。

### P3-04 ModInfo 每次打开都 new UIState；描述换行用未计算的宽度

- **严重度**：P3
- **位置**：`tContentPatch/Content/Menus/ModInfo/ModInfo.cs:20-24`、`UIModInfo.cs:129-141`
- **代码摘录**：
  ```csharp
  if (uistate == null) { uistate = new UIModInfo(); }
  uistate = new UIModInfo();          // 上一行永远无效
  ...
  int widthMax = (int)ui_sv.GetInnerDimensions().Width - 40;  // 刚构造未 Recalculate → 0 - 40
  ```
- **问题分析**：null 检查分支为死代码，每次打开都重建整个 UIState（轻微 GC 压力，疑似本意是复用）；`InitializeInfoText` 在未经过一次布局的控件上取 `InnerDimensions`（宽 0），`widthMax = -40` 传入 `WordwrapString`，长描述换行异常（逐字符断行或视觉错乱）。
- **修复建议**：恢复复用语义；换行计算推迟到首次 Draw/Recalculate 后，或用固定安全宽度。

### P3-05 整循环单 try-catch，一个模组异常跳过其余模组

- **严重度**：P3
- **位置**：`tContentPatch/ModPatch/Patch_Main.cs:228-237`、`Patch_RemadeChatMonitor.cs:31-43`、`Patch_TileLightScanner.cs:21-31`
- **代码摘录**：
  ```csharp
  try { foreach (PatchMain i in mod) i.MouseText_DrawItemTooltip_GetLinesInfoPostfix(...); }
  catch (Exception ex) { OutputDebug.OutputException(ex); }   // 异常后剩余模组全部跳过
  ```
- **问题分析**：与同文件其他补丁使用的 `ForTry`（逐项隔离）不一致；提示绘制/聊天/光照逐 tile 热路径中一个模组的持续异常会屏蔽其余模组的同名回调。
- **修复建议**：统一改用 `mod.ForTry(...)`。

### P3-06 min==max 时 proportion=0 导致除零 NaN

- **严重度**：P3
- **位置**：`tContentPatch/Content/UI/ModSet/UIItemValueSlider.cs:52、83-101`
- **代码摘录**：
  ```csharp
  proportion = Math.Abs(max - min) / 1;   // max==min → 0
  ...
  v /= proportion;                        // → NaN
  ```
- **问题分析**：构造函数未校验 `min == max`，后续 `SetVal`/`GetVal` 产生 NaN 并经 `OnValUpdate` 传给模组。
- **修复建议**：构造时 `proportion = Math.Max(Math.Abs(max - min), float.Epsilon)` 或直接禁用滑条。

### P3-07 FullName 每次插值分配（每帧热路径）

- **严重度**：P3（性能）
- **位置**：`tContentPatch/Input/ModKeybind.cs:26`
- **代码摘录**：`public string FullName => $"{ModName}/{Name}";`
- **问题分析**：`Current`/`JustPressed`/`JustReleased` 由模组每帧多次调用，每次都做字符串插值分配。
- **修复建议**：构造时缓存为只读字段。

### P3-08 裸 Escape 检测绕过 UnfocusOnEscape 设置

- **严重度**：P3
- **位置**：`tContentPatch/Content/UI/UITextBox.cs:155-159`
- **代码摘录**：
  ```csharp
  if (Main.drawingPlayerChat || Main.ingameOptionsWindow ||
      (!isComposing && Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape)))
  { Focus = false; return; }   // 不检查 UnfocusOnEscape，也不触发 OnCancel
  ```
- **问题分析**：`UnfocusOnEscape = false` 的语义被硬编码 Escape 分支绕过，且该路径不触发 `OnCancel`，与下方 `inputTextEscape` 分支行为不一致。
- **修复建议**：统一走 `inputTextEscape` 分支，或该分支同样尊重 `UnfocusOnEscape` 并触发 OnCancel。

### P3-09 用 PLINQ 反查兄弟控件

- **严重度**：P3
- **位置**：`tContentPatch/Content/UI/UIRadioButton.cs:121-132`
- **代码摘录**：`Parent?.Children?.AsParallel()?.ForAll((ui) => { ... rb.IsChecked = false; });`
- **问题分析**：对个位数子控件集合并行化（开销大于收益），且 `ForAll` 委托可能在线程池线程执行跨线程写 UI 字段（本例仅为 bool，实践中无害）；也无法处理嵌套容器中的兄弟项。
- **修复建议**：普通 foreach 即可。

### P3-10 命名与死代码杂项

- **严重度**：P3
- **位置/说明**：
  - `tContentPatch/Patch/PatchUtil.cs:58`：`ClearPathc` 拼写（ClearPatch）。
  - `tContentPatch/Content/UI/UIButton1.cs:26,30`：`EnableColorBoredr/NoEnableColorBoredr`（Border）。
  - `tContentPatch/InfoList.cs:8`：`Directorys`（Directories）；`Command/MsgCommand.cs:25`：属性名 `Prot`（Port）。
  - `tContentPatch/ModPatch/Patch_Chest.cs:16`：SetupShop 补丁方法命名为 `UpdateNPCPostfix`（复制粘贴残留，误导维护）。
  - `tContentPatch/ModLoad/LoadAssembly/LoadAssembly.cs:71`：`if (mo.config.dllPath == null)` 在第 67 行已 continue，恒假死代码。
  - `tContentPatch/Command/Pipe.cs`：全文件注释代码。
  - `tContentPatch/ContentPatch_Initialize.cs:74`：`if (Main.netMode != 0 && Main.netMode != 1) return;` 等价于 `netMode == 2`，可读性差（建议 `Main.dedServ` 语义化）。
- **修复建议**：随下次重构统一清理，均不影响行为。

---

## 总体评价

**代码质量印象**：整体架构分层清晰（LoadConfig→LoadAssembly→LoadInstance→ModLoader 的责任链 + Intercept 事件切面），Harmony 补丁矩阵的签名、字段名、方法重载选择经与原版 1.4.5 源码逐一核验**全部正确**（含 `Item.NewItem`/`Projectile.NewProjectile` 显式重载、`ItemFilters.BySearch` 四个私有字段、`MessageBuffer.GetData` 的 out 参数等易错点），大量对原版调用的防御性判空体现了对"原版随时可能为 null"的清醒认知。KeybindLoader 对打字/聊天/告示牌焦点的全局静默处理、UITextBox 的 IME 支持完成度较高。

**共性风险**：
1. **线程模型是最大短板**：模组加载/卸载全程在后台 Task，而所有 UI 转场、原版 PlayerInput 注入、纹理创建都直接在该线程执行，Terraria 单线程假设被系统性突破（P1-01/03/05）。建议确立"后台只算数据、主线程碰一切游戏/UI/图形资源"的铁律并统一走 MainThreadQueue。
2. **跨线程可见性**：多处跨线程标志（isCancel、state、menuIsClose）无 volatile 的忙等自旋（P1-02），属 .NET Framework 上的经典隐患，应全仓清查。
3. **异常策略不统一**：有的逐项隔离（ForTry）、有的整循环中断（P3-05）、有的 fail-fast 拖垮全部（P2-01/P1-06）、有的完全静默（P2-06/P2-14），且统一日志（TPML.Core）尚未覆盖所有路径，模组异常的可观测性不足。
4. **对原版内部结构的复刻锚点**（AdjTiles 全量替换、IngameOptions 布局常量、WorkshopHub UI 树遍历）缺少版本漂移防护，建议在 1.4.5 后续版本更新时作为重点回归项。
5. 未发现 P0 级问题：无存档写路径的直接损坏风险（Sidecar 删除仅在明确删除角色/世界时触发且有边界检查），无反射访问已公有化原版成员的规范违例（仅 FNA 边缘两处，P2-11）。
