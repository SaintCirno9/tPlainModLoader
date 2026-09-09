# 引导器/注入器/CommandHelp 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）；日期：2026-08-29
- 审查方式：只读静态审查，交叉查证 `tContentPatch`、`TPML.Core`、`FastWin32-master` 与 `GameSource/`（原版反编译源码）中的相关语义。

## 审查范围与规模

| 模块 | 路径 | 文件数 | 行数 |
|---|---|---|---|
| 启动引导器与 Cecil 预修补引擎 | `tPlainModLoader/tPlainModLoader/tPlainModLoader/`（Program.cs、LaunchGame.cs、LauncherConfig.cs、Prepatcher/ModScanner.cs、Prepatcher/PrepatcherEngine.cs） | 5 (.cs) + 1 (.csproj) | 1053 |
| 注入器 | `tPlainModLoader/tPlainModLoader/tPlainModLoaderInjector/`（Program.cs、Injector.cs、InjectorGame.cs、CommandTCP.cs、ProcessUtils.cs、LauncherConfig.cs） | 6 (.cs) + 1 (.csproj) | 480 |
| CommandHelp 指令解析库 | `tPlainModLoader/tPlainModLoader/CommandHelp/`（ParseCommand.cs、RunCommand.cs、CommandObject.cs、CommandMethod.cs、CommandValue(s).cs、CommandKeyVal.cs、CommandVal.cs、CommandeEnum.cs、CommandPrintList.cs、Exceptions.cs） | 10 (.cs) + 1 (.csproj) | 690 |
| 合计 | | 22 (.cs) | ~2223 |

排除项：`bin/`、`obj/`。`FastWin32-master/` 默认跳过，仅查证了其 `Injector.InjectManaged` 的签名与句柄管理（`SafeNativeHandle` + `using`，无句柄泄漏；x86/x64 由 `Process32.Is64BitProcessInternal` 检查，未见致命问题）。

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| B1 | P1 | tPlainModLoader/LaunchGame.cs:42-48 | 自动探测启动文件缺 `break`，多版本共存时选中数组中最后一个（最旧版本） | 已落地 |
| B2 | P2 | tPlainModLoader/Program.cs:113 | 等待游戏初始化为无 Sleep、无超时的纯自旋忙等 | 已落地 |
| B3 | P2 | tPlainModLoader/Program.cs:82 | 随机标题 `Next(0, Length-1)` off-by-one，最后一个彩蛋永不显示 | 未复核 |
| B4 | P2 | tPlainModLoaderInjector/Injector.cs:17 | FastWin32 `InjectManaged` 的 bool 返回值被丢弃，注入失败原因不透明 | 未复核 |
| B5 | P3 | tPlainModLoaderInjector/InjectorGame.cs:25-43 | InjectorAction 方法体 JIT 依赖解析早于 AssemblyResolve 注册，注入裸进程可能直接失败 | 未复核 |
| B6 | P2 | tPlainModLoader/Prepatcher/PrepatcherEngine.cs:115-123 | 同一 mod 程序集被加载两个实例（早期补丁阶段 + 运行时 LoadAssembly），静态状态分裂 | 未复核 |
| B7 | P3 | tPlainModLoader/Prepatcher/PrepatcherEngine.cs:327-330 | `extern`/无方法体访问器触发 NRE；部分失败后字段残留、访问器保持原语义 | 未复核 |
| B8 | P2 | tPlainModLoader/Prepatcher/PrepatcherEngine.cs:311-324 | 自定义字段名冲突时未校验字段类型一致性，可生成 IL 验证失败的访问器 | 未复核 |
| B9 | P2 | CommandHelp/CommandValues.cs:29-42,96-98 | 可变多参命令复用实例时 `_args` 残留，第二次空指令复用旧参数而非默认值 | 已落地 |
| B10 | P2 | CommandHelp/CommandKeyVal.cs:23-28,38-41 | 可变 CommandKeyVal 空解析把 `_val` 覆盖为 null，丢失构造时传入的值 | 已落地 |
| B11 | P2 | CommandHelp/CommandVal.cs:17,26 | `int.Parse`/`float.Parse` 未指定 InvariantCulture，区域敏感 | 已落地 |
| B12 | P2 | tPlainModLoaderInjector/ProcessUtils.cs:60-61 | stdin 关闭（重定向/EOF）时 `ReadLine` 返回 null 导致无限死循环 | 已落地 |
| B13 | P2 | tPlainModLoaderInjector/CommandTCP.cs:41-42 | `Console.InputEncoding = Encoding.Unicode` 疑似非法/异常，且赋值在 try 保护之外 | 已落地 |
| B14 | P2 | tPlainModLoader/Prepatcher/PrepatcherEngine.cs:130,150 | Cecil 嵌套类型 FullName（`/`）与反射名（`+`）不一致，嵌套 IPrepatcher/FreePatch 被静默跳过 | 未复核 |
| B15 | P3 | CommandHelp/Exceptions/Exceptions.cs:7 | `CommandException.Message` 不含自定义 exceptionmessage，异常自述信息丢失 | 未复核 |
| B16 | P3 | tPlainModLoaderInjector/ProcessUtils.cs:14-18 | `Process.GetProcesses()` 与筛选结果均未 Dispose，进程句柄泄漏 | 未复核 |
| B17 | P3 | tPlainModLoader/Program.cs:138-149、LaunchGame.cs:73,80 | FullName 严格比较的 AssemblyResolve 处理器基本无效；`Assembly.LoadFile` 无上下文加载 | 未复核 |
| B18 | P3 | tPlainModLoaderInjector/Injector.cs:27-33、Program.cs:80-92 | `isStart` 未在成功返回端口时置位；`state==1` 时 stateString 为 null | 未复核 |
| B19 | P3 | tPlainModLoader/LaunchGame.cs:193-202 | Cecil 写回不处理强名签名，若目标程序集带强名将加载失败 | 未复核 |
| B20 | P3 | tPlainModLoaderInjector/Program.cs:136、Injector.cs:9 | 注入目标硬编码自身 exe 文件名；参数名 `tID` 实为 PID（易误导）；`MsgCommand.Prot` 疑为 Port 拼写 | 未复核 |
| B21 | P3 | tPlainModLoaderInjector/CommandTCP.cs:26-36 | 后台连接任务 `catch { }` 吞异常且 `tcpc = null` 与主循环存在竞态 | 未复核 |
| B22 | P3 | LaunchGame.cs:122-147、PrepatcherEngine.cs:495-508,285,296、ModScanner.cs:70-83 | Cecil 解析 fallback 不缓存重复读盘；Prepatcher 用 Console.WriteLine 而非 Logger；ModScanner 把未识别依赖 dll 也当主程序集 | 未复核 |

计数：P0 = 0，P1 = 1，P2 = 11，P3 = 10（含 2026-08-30 复核调整）。

## 问题详情

### B1. 自动探测启动文件缺 break，多版本共存时选中错误版本
- 严重度：P1
- 位置：`tPlainModLoader/tPlainModLoader/LaunchGame.cs:42-48`
```csharp
string[] fileNames = { "Terraria.exe", "Terraria_v1.4.5.8.exe", "Terraria_v1.4.5.7.exe", "Terraria_v1.4.5.exe" };
foreach (string i in fileNames)
{
    string s = Path.Combine(dir, i);
    if (File.Exists(s) == false) continue;
    file = s;          // 无 break，后面的匹配覆盖前面的
}
```
- 问题分析：数组顺序暗示优先级（`Terraria.exe` 最优先，随后 1.4.5.8 → 1.4.5.7 → 1.4.5），但循环缺少 `break`，最终 `file` 是**数组顺序中最后一个存在**的文件。当目录同时存在 `Terraria.exe` 与任一版本别名文件时，会启动 `Terraria_v1.4.5.exe`（最旧别名）；四个都存在时同样选中最旧的 `Terraria_v1.4.5.exe`。无论意图是"优先泛名文件"还是"优先最新版本"，当前行为都与数组书写顺序相悖。
- 影响：多版本共存的游戏目录会启动与预期不符的 exe；用户在 launchConfig.json 显式配置路径时不受影响。
- 修复建议：命中后立即 `break`（按数组优先级），或按"新版本在前"重排数组并保留"最后一个生效"的隐式语义并加注释。

### B2. 等待游戏初始化为纯自旋忙等
- 严重度：P2
- 位置：`tPlainModLoader/tPlainModLoader/Program.cs:113`
```csharp
while (cp.CanInitialize() == false) ;
```
- 问题分析：`CanInitialize()`（tContentPatch）在客户端模式下要求 `Main.instance != null` 且 `Main.inRun == true`。该循环无 `Thread.Sleep`、无超时。若游戏窗口创建受阻（显卡初始化失败、Main.instance 长期为 null），主线程将单核满载死循环且无日志；注入器侧对应代码（InjectorGame.cs:43）有 `Sleep(1)` 但同样无超时，且发生在 FastWin32 注入的远程线程上，配合 `WaitForSingleObject(INFINITE)` 会使注入器永久挂起。
- 影响：异常场景下 CPU 空转 / 注入器卡死，且无任何诊断输出。
- 修复建议：循环内加 `Thread.Sleep(1)`，并加超时上限（超时记 Error 并降级返回 false）。

### B3. 随机标题 off-by-one
- 严重度：P2
- 位置：`tPlainModLoader/tPlainModLoader/Program.cs:82`
```csharp
Console.Title = titles[new Random().Next(0, titles.Length - 1)];
```
- 问题分析：`Random.Next(min, max)` 上界排他。数组共 18 项（索引 0-17），`Next(0, 17)` 产出 0-16，最后一项 `"哈!哈!你发现了彩蛋!"`（索引 17）永远不会被选中。
- 影响：轻微功能错误（彩蛋失效），无崩溃风险。
- 修复建议：改为 `titles[new Random().Next(titles.Length)]`。

### B4. FastWin32 注入返回值未检查
- 严重度：P2
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoaderInjector/Injector.cs:17`
```csharp
_ = FastWin32.Diagnostics.Injector.InjectManaged(tID, dllPath, namespaceAclass, method, args, out int returnV);
```
- 问题分析：FastWin32 的 `InjectManaged(uint processId, ..., out int returnValue)` 返回 `bool` 表示注入操作本身是否成功（`OpenProcessInjecting` 失败时 `returnValue = 0; return false`，见 FastWin32-master/FastWin32/Diagnostics/Injector.cs:118-132）。此处返回值被 `_ =` 丢弃：打开进程失败、写 shellcode 失败、远程线程创建失败等都会退化为 `returnV == 0` → 上层显示笼统的"注入失败"，无法区分真实原因（权限、位数不匹配、CLR 启动失败等）。
- 影响：注入失败时排障困难；错误码语义被压缩。
- 修复建议：接收 bool 返回值，false 时记录 Windows 最后错误并给出明确失败分类。

### B5. InjectorAction 的 JIT 依赖解析早于 AssemblyResolve 注册
- 严重度：P3
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoaderInjector/InjectorGame.cs:25-43`
```csharp
private static int InjectorAction(string args)
{
    Program.ProgramPath = args;
    LogManager.Initialize(Program.ProgramPath, "tpml.log", LogLevel.Info);   // 依赖 TPML.Core
    ...
    if (ContentPatch.Initialized) return GetMsgCommandPort(-3);              // 依赖 tContentPatch
    Initialize_AssemblyResolveEvent();                                       // 此时才注册解析兜底
```
- 问题分析：FastWin32 通过 `ICLRRuntimeHost::ExecuteInDefaultAppDomain`（Injector.cs:501 等）在目标进程默认 AppDomain 中调用 `InjectorGame.InjectorAction(string)`。CLR 按方法粒度 JIT，首次调用该方法即需解析方法体引用的 `TPML.Core`、`tContentPatch` 程序集；而 AssemblyResolve 兜底（`Initialize_AssemblyResolveEvent_AutoAdd` 按 `args` 目录找 dll）要等方法体执行到第 4 行才注册。目标进程为裸 Terraria.exe 时，其 AppBase 不包含 `tPlainModLoader\` 子目录，Fusion 探测失败且无人处理 Resolve 事件，`FileNotFoundException` → ExecuteInDefaultAppDomain 失败。
- 不确定点：若项目约定注入器只附加到"由 tPlainModLoader 引导器启动的游戏进程"（此时 TPML.Core/tContentPatch 已加载，JIT 直接命中已加载程序集），则当前代码可正常工作，本条仅在"注入未引导的裸进程"场景成立；无法从代码确认实际使用边界。
- 影响：裸进程注入场景下功能失效，且失败表现为 FastWin32 负值 HRESULT → 上层"未知状态"。
- 修复建议：将入口拆为不含任何 TPML 依赖引用的 stub 方法，先注册 AssemblyResolve 再调用实际逻辑；或在文档中明确"仅可附加到引导器启动的进程"。

> **【2026-08-30 复核】结论：调整（P2 → P3）。** JIT 时序机制属实：`InjectorGame.InjectorAction`（InjectorGame.cs:25-43）方法体直接引用 `LogManager`（TPML.Core，第 28 行）与 `ContentPatch.Initialized`（tContentPatch，第 34 行），FastWin32 经 `ICLRRuntimeHost::ExecuteInDefaultAppDomain` 在目标进程内调用该方法时即触发整方法 JIT，而 `Initialize_AssemblyResolveEvent` 到第 36 行才注册。但"裸进程注入"在架构上本就不可成功：`tContentPatch.Initialize` 依赖启动期 Cecil 公有化（LaunchGame.cs:151-203 `LoadAndPublicizeAssembly` 仅在引导器路径执行）与 PrepatcherStorage 字节缓存，裸 Terraria.exe 未公有化，tContentPatch/模组代码访问原版私有成员必抛 `FieldAccessException`——即使把 AssemblyResolve 提前注册，裸进程注入依然失败。设计场景（附加引导器进程）下引导器主进程已加载 TPML.Core 与 tContentPatch，JIT 直接命中已加载程序集，注入正常工作（`if (ContentPatch.Initialized) return GetMsgCommandPort(-3)` 正是为此场景设计）。因此不存在"本可成功却被 JIT 顺序破坏"的损失面。

### B6. mod 程序集被加载两个实例，静态状态分裂
- 严重度：P2
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoader/Prepatcher/PrepatcherEngine.cs:115-123` 与 `tContentPatch/ModLoad/LoadAssembly/LoadAssembly.cs:75-80`
```csharp
// PrepatcherEngine 阶段2（启动早期）
if (PrepatcherStorage.TryGetPatchedBytes(modItem.DllPath, out byte[] patchedBytes))
    modReflectionAsm = Assembly.Load(patchedBytes);
else
    modReflectionAsm = Assembly.LoadFrom(modItem.DllPath);
...
// 运行时 LoadAssembly（ContentPatch.Initialize 内）
if (!Prepatcher.PrepatcherStorage.TryGetPatchedBytes(filePath, out asmBytes))
    asmBytes = File.ReadAllBytes(filePath);
mo.assembly = Assembly.Load(asmBytes);
```
- 问题分析：对"同时声明了 PrepatcherField/早期补丁"的 mod，Prepatcher 阶段 2 与运行时 LoadAssembly 会用相同字节各执行一次 `Assembly.Load(byte[])`。无上下文加载不做去重，得到两个完全独立的程序集实例：内存翻倍，且早期补丁阶段初始化的任何静态字段/缓存不会出现在运行时实例中（反之亦然）。无早期补丁的 mod（阶段 2 `continue`）不受影响。
- 影响：内存浪费；对依赖"EarlyPatch 中预热静态状态"的 mod 产生隐蔽的行为分裂。
- 修复建议：PrepatcherStorage 增加 `Assembly` 实例缓存（或运行时优先复用阶段 2 已加载实例），保证同一 DLL 全生命周期单实例。

### B7. extern/无方法体访问器导致 NRE，且部分失败后状态不一致
- 严重度：P3
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoader/Prepatcher/PrepatcherEngine.cs:327-330`
```csharp
accessor.ImplAttributes &= ~MethodImplAttributes.InternalCall;
accessor.Body.Instructions.Clear();      // accessor.Body == null 时 NRE
```
- 问题分析：`PrepatcherFieldAttribute` 文档（tContentPatch/Prepatcher/PrepatcherFieldAttribute.cs）只要求"静态方法 + 首参数为宿主类型"，未禁止 `extern` 声明。若 mod 作者按 tModLoader 习惯写 `static extern ref T Accessor(this Player p)`，Cecil 读入的 `accessor.Body` 为 null，`Instructions.Clear()` 抛 NRE，被外层 catch 记日志，该访问器失效。另外，若同一 mod 多个访问器中某个中途失败，已注入字段保留在 terrariaAssembly 中、失败访问器保持原始方法体（如 `return default;`），后续调用返回默认值而非真实数据——静默语义错误而非崩溃。
- 不确定点：当前仓库 Mods/ 下未找到 PrepatcherField 的实际使用样例（rg 无匹配），无法确认真实 mod 是否会用 extern 写法。
- 修复建议：重写前判空 `if (accessor.Body == null) accessor.Body = new MethodBody(accessor);`；失败时回滚该 mod 已注入的字段或至少在日志中给出"访问器未生效"的明确警告。

> **【2026-08-30 复核】结论：调整（P2 → P3）。** extern 访问器不会 NRE，关键在代码顺序与 Mono.Cecil `MethodDefinition.Body` getter 语义：getter 无缓存时先判 `HasBody`（其排除 InternalCall/PInvokeImpl/abstract 等标记），PrepatcherEngine.cs:327 **先**执行 `~MethodImplAttributes.InternalCall` 清除 InternalCall、第 328 行才访问 Body——C# 纯 `static extern`（无 DllImport）编译为 InternalCall、rva==0，清除后 HasBody 重新为 true，Cecil 对 rva==0 的方法惰性 `new MethodBody` 返回空体（非 null），`Instructions.Clear()` 为 no-op，随后 332-348 行正常重写为 ldflda/ldfld + ret，extern 访问器被完整支持。真正 Body==null 的只有 PInvokeImpl（DllImport）或 abstract 声明，PrepatcherField 访问器场景下此类写法不现实（rg 确认 Mods/ 下当前无任何 PrepatcherField 使用样例）。"部分失败状态残留"属实但触发面极窄：字段注入（312-324 行）成功后仅 ImportReference 环节可能失败，异常被 per-accessor catch 记录 `Logger.Error`（有留痕，非静默），字段以 Public 留在 terrariaAssembly 中成为无访问者的死数据。

### B8. 自定义字段名冲突未校验类型一致性
- 严重度：P2
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoader/Prepatcher/PrepatcherEngine.cs:311-324`（生成）与 `336-337`（引用）
```csharp
FieldDefinition existingField = targetTypeDef.Fields.FirstOrDefault(f => f.Name == fieldName);
if (existingField == null) { ... targetTypeDef.Fields.Add(newField); ... }
...
FieldReference fieldRef = new FieldReference(fieldName, importedFieldTypeInMod, importedTargetType);
```
- 问题分析：命中同名已有字段时直接复用，不比较 `existingField.FieldType` 与本次访问器返回类型。两个 mod（或同一 mod 的两个访问器）使用相同自定义 `FieldName` 但类型不同时，后处理的访问器 IL 会对着不匹配的字段类型做 `ldfld/ldflda`，运行时触发 `InvalidProgramException`/验证失败（或读出错误内存语义），且报错远离根因。自动生成的字段名含 mod 名 + RID，不会冲突；仅自定义名路径有此缺口。
- 影响：字段名撞名 + 类型不一致时，访问器调用点崩溃且难以定位。
- 修复建议：命中同名字段时校验 `existingField.FieldType.FullName` 与 `fieldType.FullName` 是否一致，不一致则抛出明确异常（"字段已被其他类型占用"）。

### B9. 可变多参命令复用实例时 `_args` 残留
- 严重度：P2
- 位置：`CommandHelp/CommandValues.cs:29-42` 与 `96-98`
```csharp
public override CommandObject Parse(string command)
{
    if (_args == null) ParseFormat(command);   // 仅当 _args 为 null 才重解析
    ...
    if (_args == null) { IsDefault = true; ... value[i] = GetDefault(); ... }   // 默认值分支
```
```csharp
if (i == 0)
{
    if (IsVariable) return ("", cmdParse);   // 未把 _args 重置为 null
```
- 问题分析：命令表通常为静态复用实例。第一次执行带参指令后 `_args` 保留旧值；第二次执行空指令（可变参数应取默认值）时，`ParseFormat` 走 `IsVariable` 提前返回而不重置 `_args`，`Parse` 中 `_args != null` 直接用**旧参数**转换并赋给 `_rValue`，默认值分支永远不会走到。对比单值版 `CommandValue<T>.Parse`（CommandValue.cs:43-48）每次显式判断 `command == ""` 重置，行为正确。
- 影响：形如 `cmd <a> <b>?` 的指令第二次缺省调用时静默复用上一次的参数值。
- 修复建议：`ParseFormat` 的 `IsVariable` 提前返回分支与"缺少参数"抛异常路径中显式 `_args = null;`；或 `Parse` 改为总是调用 `ParseFormat` 并以返回值判断缺省。

### B10. 可变 CommandKeyVal 空解析覆盖 `_val` 为 null
- 严重度：P2
- 位置：`CommandHelp/CommandKeyVal.cs:23-28` 与 `38-41`
```csharp
public override CommandObject Parse(string command)
{
    if (command == "" && IsVariable)
    {
        IsDefault = true;
        _val = GetDefault();    // GetDefault() 返回 null
        return this;
    }
    return Text == command ? this : null;
}
```
- 问题分析：`CommandKeyVal(key, val, isVariable: true)` 的语义应是"未写时取默认"，但空解析会把构造时传入的 `val` 直接覆盖为 `GetDefault()`（硬编码 null）。复用实例时，第一次空解析后该 key 的值永久变为 null，直到再次显式解析到该 key。
- 影响：可变开关型参数（如 `cmd true?`）缺省调用时得到 null 而非期望值。
- 修复建议：保存构造传入的 `val` 作为默认值，空解析时 `_val = _defaultVal`；或与 B9 一并重构"缺省值"语义。

### B11. 数值解析区域敏感
- 严重度：P2
- 位置：`CommandHelp/CommandVal.cs:17,26`
```csharp
protected override int ArgConvertThrow(string arg) => int.Parse(arg);
protected override float ArgConvertThrow(string arg) => float.Parse(arg);
```
- 问题分析：未指定 `CultureInfo.InvariantCulture`。系统区域为小数点非 `.` 的文化（如 de-DE、ru-RU）时，`float.Parse("1.5")` 要么解析为 15（thousands 分组）要么抛异常；千位分隔符规则也会引入歧义。
- 影响：非中/英区域系统上指令数值参数行为错误（中文区域默认行为正常，故日常难察觉）。
- 修复建议：`float.Parse(arg, CultureInfo.InvariantCulture)`（int 同理）。

### B12. stdin 关闭时 PID 选择死循环
- 严重度：P2
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoaderInjector/ProcessUtils.cs:60-61`
```csharp
string s = Console.ReadLine();
if (s == null) continue;      // EOF 时永远 null，无限循环
```
- 问题分析：stdin 被重定向或控制台 EOF 时 `Console.ReadLine()` 立即返回 null，`continue` 回到循环顶部执行 `Console.Clear()` + 打印 + 再 ReadLine，无退出条件，CPU 忙转刷屏。`CommandTCP.Run`（CommandTCP.cs:50-51）有同样结构但每轮有 `Thread.Sleep(1)` 降速，且其后 `tcpc?.SendToServer` 对 null 输入无副作用，危害较小。
- 影响：罕见路径（重定向启动注入器）下注入器卡死。
- 修复建议：`s == null` 时视为退出条件（return -1 或取唯一匹配进程直接注入）。

### B13. Console.InputEncoding = Encoding.Unicode
- 严重度：P2
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoaderInjector/CommandTCP.cs:41-42`
```csharp
Console.InputEncoding = Encoding.Unicode;//为啥是这格式啊
Console.OutputEncoding = Encoding.Unicode;
```
- 问题分析：Windows 控制台 API 不支持将输入代码页设为 UTF-16（1200），.NET Framework 下 `Console.InputEncoding = Encoding.Unicode` 在部分环境会抛 `IOException`/`ArgumentException`，不抛时也会导致 `ReadLine` 读入乱码/空串。作者注释"为啥是这格式啊"表明该行为并非有意设计。且该赋值位于 `Run()` 的 try 块之外（try 仅包裹 while 循环体），一旦抛异常将直接终结注入器主线程。
- 不确定点：具体抛异常与否取决于 .NET Framework 版本与控制台环境（是否重定向），未实机验证。
- 影响：注入器指令输入通道不可用或主线程崩溃（此时游戏已注入成功，仅影响远程指令功能）。
- 修复建议：移除这两行或改用 `Encoding.UTF8`，并纳入 try 保护。

> **【2026-08-30 复核】结论：维持 P2（"待确认"解除）。** .NET Framework 的 `Console.InputEncoding` setter 将编码 CodePage 传给 Win32 `SetConsoleCP`，失败即抛 IOException；Windows 控制台 `SetConsoleCP` 的有效代码页不含 UTF-16（1200），返回 `ERROR_INVALID_PARAMETER`，故交互式控制台（注入器的正常使用场景）下该赋值必抛 `IOException`——"取决于版本/环境"的不确定点解除。CommandTCP.cs:41-42 两个赋值位于 `Run()` 的 try 之外（try 仅包裹第 44-59 行的 while 循环体），`Run()` 由 Program.cs:107 调用且不在任何 try 内 → 未处理异常 → 注入器主线程崩溃。此时注入本身已完成（Initialize_ModLoader/Injector 已执行），仅 CommandTCP 建立的远程指令通道随进程退出完全失效。

### B14. 嵌套类型的 IPrepatcher/FreePatch 被静默跳过
- 严重度：P2
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoader/Prepatcher/PrepatcherEngine.cs:130`、`150`
```csharp
Type type = modReflectionAsm.GetType(typeDef.FullName, false);   // Cecil FullName 用 '/' 分隔嵌套
...
MethodInfo method = type?.GetMethod(methodDef.Name, ...);
```
- 问题分析：Mono.Cecil 的 `TypeDefinition.FullName` 对嵌套类型使用 `Ns.Outer/Inner` 格式，而 `Assembly.GetType` 需要 `Ns.Outer+Inner`。声明为嵌套类的 `IPrepatcher` 实现或 `[FreePatch]` 方法会导致 `GetType` 返回 null，静默跳过（无日志）。
- 影响：嵌套声明的早期补丁不生效且无任何诊断信息。
- 修复建议：`typeDef.FullName.Replace('/', '+')` 后再 `GetType`；跳过时补 Warn 日志。

### B15. CommandException.Message 不含自定义描述
- 严重度：P3
- 位置：`CommandHelp/Exceptions/Exceptions.cs:7`
```csharp
public CommandException(int line = -1, string exceptionCommand = null, string exceptionmessage = null, Exception ex = null)
    : base(ex?.Message, ex)
```
- 问题分析：`exceptionmessage` 仅存入自定义属性 `_exceptionMessage`，`Exception.Message` 取的是内层异常消息（无内层时为 null）。任何按惯例打印 `ex.Message` / `ex.ToString()` 的调用方都看不到"参数[xxx]类型不为<int>"这类最有用的上下文。
- 影响：错误提示信息弱化，不影响执行流。
- 修复建议：`base(exceptionmessage ?? ex?.Message, ex)`。

### B16. Process 句柄未释放
- 严重度：P3
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoaderInjector/ProcessUtils.cs:14-18`
```csharp
Process[] processes = Process.GetProcesses();
List<Process> ids = processes.Where(i => name.Contains(i.ProcessName) && i.Id != -1).ToList();
```
- 问题分析：`Process` 实现 `IDisposable`，`GetProcesses()` 打开的进程句柄从未释放；筛选结果 `ids` 在 `SwitchPID` 结束后同样未 Dispose。另外 `i.Id != -1` 恒为真（枚举出的进程 Id 不会是 -1），属无效条件。注入器每次运行泄漏几十个句柄，进程退出即回收，危害有限。
- 修复建议：遍历后统一 Dispose，或只保留 `Process.GetProcessesByName` 路径。

### B17. 无效的 FullName 严格匹配解析器 + LoadFile 无上下文加载
- 严重度：P3
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoader/Program.cs:138-149`、`LaunchGame.cs:73,80`
```csharp
// Program.cs —— e.Name 常为部分名，与 FullName 全等基本不可能命中
if (e.Name == assemblies[i].FullName) return assemblies[i];
```
```csharp
// LaunchGame.cs —— 无上下文加载，依赖不进入默认解析上下文
if (File.Exists(filePath)) return Assembly.LoadFile(filePath);
```
- 问题分析：Program 中注册的处理器用 `e.Name == FullName` 精确比较，而 `AssemblyResolve` 事件的 `e.Name` 常为部分名或不同格式，该处理器实际几乎不生效（LaunchGame.cs:61-85 中的同名实现按 `AssemblyName.Name` 比较，才是有效版本）。`Assembly.LoadFile` 不解析依赖且同路径重复加载会产生多实例，语义上 `LoadFrom` 更合适（当前靠"先查已加载集合"规避了重复加载）。
- 影响：冗余处理器、边界场景的依赖解析脆弱；无直接故障。
- 修复建议：统一两个处理器逻辑并删除无效版本；`LoadFile` 改 `LoadFrom`。

### B18. 注入状态机小缺口
- 严重度：P3
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoaderInjector/Injector.cs:27-33`、`Program.cs:80-92`
```csharp
case -3: isStart = true; return -3;      // 仅 -3 置位
default: return returnV;                 // 成功端口>1 时 isStart 仍为 false
```
```csharp
// Program.cs：case 1/2 被注释，state==1 时 stateString 保持 null
default: stateString = $"未知状态[{state}]"; break;
```
- 问题分析：`isStart` 防重复注入标志只在返回 -3 时置位，成功返回端口（>1）时未置位——单线程 Main 仅调用一次故无实害，但若未来复用 `InjectManaged` 会重复注入。`state == 1`（FastWin32 语义上注入成功但方法无返回值等场景）会走到 `Logger.Info(null)` 与"未知状态"之外，stateString 为 null。
- 修复建议：`returnV > 1` 时也置位 `isStart`；为 state==1 补充文案。

### B19. Cecil 写回不处理强名签名
- 严重度：P3
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoader/LaunchGame.cs:193-202`
```csharp
assemblyDef.Write(ms);
assemblyBytes = ms.ToArray();
...
return Assembly.Load(assemblyBytes);
```
- 问题分析：公有化会修改几乎所有方法可见性位，若目标程序集带强名签名，写回后签名 hash 失效，`Assembly.Load` 将抛 `FileLoadException`（强名验证）。当前 Terraria.exe 无强名，因此不触发；但这是版本兼容隐患（类似 tModLoader 公有化流程会显式剥离签名）。
- 修复建议：加载后防御性地 `assemblyDef.Name.HasPublicKey = false; assemblyDef.Name.PublicKey = Empty<byte>.Array;`（Cecil 惯用做法），成本极低。

### B20. 命名与硬编码问题
- 严重度：P3
- 位置：`tPlainModLoaderInjector/Program.cs:136`、`Injector.cs:9`、`tContentPatch/Command/MsgCommand.cs:25`
```csharp
InjectDllFilePath = Path.Combine(ProgramPath, "tPlainModLoaderInjector.exe");   // 硬编码自身文件名
public static int InjectManaged(uint tID, ...)                                   // tID 实为 processId
public static int Prot => tcps?.ListenerPort ?? -1;                              // Prot 疑为 Port
```
- 问题分析：注入目标硬编码自身 exe 名，重命名发布即注入失败（FastWin32 `File.Exists` 校验会拦截并抛 FileNotFoundException）；`tID` 命名暗示线程 ID 而实参是 PID（InjectorGame.cs:22 传 `(uint)pid`）；`Prot`/`GetMsgCommandPort` 中 "Port" 拼写为 "Prot"，增加阅读成本。
- 修复建议：用 `Assembly.GetExecutingAssembly().Location` 取自身路径；统一命名。

### B21. CommandTCP 后台任务吞异常与竞态
- 严重度：P3
- 位置：`tPlainModLoader/tPlainModLoader/tPlainModLoaderInjector/CommandTCP.cs:26-36`
```csharp
_ = Task.Run(() =>
{
    try { tcpc.Start("127.0.0.1", port); }
    catch { }                       // 真实失败原因丢失
    tcpc = null;                    // 与主循环 tcpc?.SendToServer 竞态
    Console.WriteLine("指令接收断开连接,现在无法发送和接收消息");
});
```
- 问题分析：连接失败的真实异常被吞掉，只打印固定文案；`tcpc = null` 在后台线程执行，与 UI 线程 `tcpc?.SendToServer(s)`（CommandTCP.cs:53）存在数据竞态（null 检查与调用之间可能被置空）。另外连带发现范围外问题：`tContentPatch/Utils/TCPUtils/TCPC.cs:24-45` 的 `Start` 方法在 try 正常完成后 `finally { Stop(); }` 会**关闭刚建立的连接**（范围外附带一提），疑似使本指令通道建立即断开——建议专项排查 TCPC。
- 修复建议：记录异常详情；将 tcpc 引用收敛到单线程或使用局部变量传递；排查 TCPC.Start 的 finally 语义。

### B22. 启动期杂项（性能与一致性）
- 严重度：P3
- 位置：`LaunchGame.cs:122-147`（CustomAssemblyResolver fallback 每次 `AssemblyDefinition.ReadAssembly` 无缓存）；`PrepatcherEngine.cs:495-508`（同类问题）；`PrepatcherEngine.cs:285,296`（用 `Console.WriteLine` 而非项目统一的 `Logger`）；`ModScanner.cs:70-83`（目录内未识别的依赖 dll 也会被当主程序集加入扫描并执行 Prepatcher 处理，仅靠 4 个硬编码白名单排除）。
- 问题分析：fallback 解析无缓存会在依赖较多时重复读盘解析（DefaultAssemblyResolver 自身有缓存，仅 catch 后的手动路径无缓存）；日志通道不一致导致日志文件缺失 Prepatcher 关键诊断；依赖 dll 被误当 mod 扫描浪费启动时间且可能触发其内部特性的意外处理。
- 修复建议：fallback 结果缓存进字典；统一改 Logger；ModScanner 白名单改为"读取 mod 配置声明的主 dll"优先。

## 项目规范符合性（P2 维度专项）

审查范围内**未发现**用反射访问原版（Terraria）成员的规范违例。出现的反射均属合理底层机制，逐项说明：
- `LaunchGame.Initialize_Microsoft_Xna_Framework_TitleLocation`（LaunchGame.cs:98）反射 XNA `TitleLocation._titleLocation` —— 第三方库（XNA）私有字段，属环境适配 hack，非原版成员，不算违例（换 FNA/MonoGame 时会 NRE，被 Main 的 try 捕获，可接受）。
- `InjectorGame.Initialize_AssemblyResolveEvent_Repeat`（InjectorGame.cs:80）反射 BCL `AppDomain._AssemblyResolve` —— 调整事件顺序的底层手段，不算违例。
- `LaunchGame.LoadAndPublicizeAssembly`/`PrepatcherEngine` 全部通过 Mono.Cecil 强类型 API 操作 IL —— 启动期预修补的既定底层机制，符合规范。
- `Program.Initialize_tContentPatch` 用 `Activator.CreateInstance(type, true)` 创建自家 `ContentPatch`（私有构造）—— 自家生态代码，不算违例（但直接提供公开工厂方法会更清晰）。

Harmony 维度：三个目录内无 Harmony Patch 代码；Cecil 静态织入点均已对照原版源码验证——`Terraria.Main..ctor`（GameSource/Terraria/Terraria/Main.cs:6526）、`Main.ClientInitialize`（Main.cs:10791）、`Platform.Current.InitializeClientServices(base.Window.Handle)`（Main.cs:10803，IntPtr 参数与 `Dup` 复制的栈顶一致）、`GameWindowDarkener.ApplyFromGame(object)` 与 `ImeContextBootstrap.EnsureAssociated(IntPtr)` 签名均匹配，栈平衡正确。

## 总体评价

代码质量印象：整体架构清晰（引导器 Cecil 公有化 + Prepatcher 注入 + 运行时 tContentPatch 加载的三段式），关键工程决策有注释佐证（x86/LargeAddressAware/IncludeVirtualMembers 对齐），Prepatcher 的字节流缓存（PrepatcherStorage → LoadAssembly）设计保证了访问器重写与运行时加载的一致性，这是最容易出错的一环，实现是正确的。原版文件从不被写回磁盘（全程内存流），不存在损坏 Terraria.exe 的风险。

共性风险：
1. **失败路径普遍缺乏超时与诊断**——忙等无超时（B2/B5）、吞异常不记原因（B4/B21/B13）、静默跳过（B14），一旦出问题用户侧只能看到"未知状态"，排障成本高。建议统一"失败必须留痕"的原则。
2. **可复用对象的可变状态**——CommandHelp 的命令对象按静态复用设计，但 Parse/ParseFormat 的字段状态机在缺省参数场景存在残留（B9/B10），单次使用正确、复用出错，是最典型的隐性 bug 模式。
3. **启动期健壮性依赖巧合**——文件探测循环（B1）、字段名冲突（B8）、强名假设（B19）等目前都能工作，但对环境变化（多版本共存、mod 写法、未来版本）缺乏防御。
4. 注入器侧与引导器侧存在两套功能重叠但实现不一致的 AssemblyResolve 处理器与 LauncherConfig 副本，建议收敛为单一共享实现。

优先修复建议：B1（一行 break）、B9/B10（缺省值语义）、B2（加 Sleep 与超时）、B4（检查返回值）均为低风险高收益修改。
