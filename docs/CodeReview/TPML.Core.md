# TPML.Core 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）；日期：2026-08-29
- 审查范围：`tPlainModLoader/tPlainModLoader/TPML.Core/`（排除 bin/、obj/）
- 规模：17 个 .cs 文件，约 1679 行（Logging 异步日志子系统约 624 行、Pinyin 拼音搜索约 530 行、Diagnostics 性能剖析约 331 行、Config/Json/ObjectCopy 其余）
- 审查方式：全文件逐行精读 + 生态内调用方交叉查证（`tPlainModLoader/Program.cs`、`tPlainModLoaderInjector/InjectorGame.cs`、`tContentPatch/Utils/ConfigHelp.cs` 等）
- 总体结论：**P0 = 0，P1 = 2，P2 = 6，P3 = 10**（含 2026-08-30 复核调整）

---

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|------|--------|------|------|------|
| 1 | P1 | Logging/Sinks/AsyncFileLogSink.cs:41,59-75 + InjectorGame.cs:28 | 引导进程与注入游戏进程双进程同时写同一 tpml.log，互相截断覆盖 | 已落地 |
| 2 | P1 | Logging/Sinks/AsyncFileLogSink.cs:115-155 | 后台写盘线程遇到单次 IO 异常即永久退出，日志静默丢失且队列无界增长 | 已落地 |
| 3 | P3 | Logging/Sinks/ConsoleLogSink.cs:20 | 无控制台/重定向环境下每条日志抛 IOException，控制台日志全失效 | 未复核 |
| 4 | P2 | Configuration/ConfigStore.cs:30-42 | UpdateConfig 全吞异常：配置损坏时 Config=null 且不自愈，下游 NRE | 已落地 |
| 5 | P2 | Json/JsonHelper.cs:53-72 | Save 非原子写盘（WriteAllText 直接覆盖），崩溃可产生截断损坏的配置 | 已落地 |
| 6 | P2 | Pinyin/PinyinHelper.cs:20-21,65 | _cache 静态缓存只增不减，长期运行内存无上限增长 | 未复核 |
| 7 | P2 | Logging/Sinks/AsyncFileLogSink.cs:15 | BlockingCollection 无界容量，磁盘卡顿时内存增长无上限 | 未复核 |
| 8 | P2 | Diagnostics/ScopedTimer.cs:25-28 | Profile 的 warnThresholdMs 参数被完全忽略，承诺的阈值告警未实现 | 未复核 |
| 9 | P2 | Logging/Sinks/AsyncFileLogSink.cs:59-75 | RollOldLog 硬编码 tpml_old.log 且仅保留一代，自定义文件名时归档错配 | 未复核 |
| 10 | P3 | Logging/LogEntry.cs:16,28,47-52 | ThreadId 每条都采集但从不输出（includeThread 默认 false 且文件 sink 不传） | 未复核 |
| 11 | P3 | Logging/Logger.cs:53-59 等 | ILogger 缺少 Warn/Info/Debug/Trace 的 (string, Exception) 重载，误用即静默丢失异常信息 | 未复核 |
| 12 | P3 | Diagnostics/PerformanceProfiler.cs:33,125,48-53 | 并发细节：ElapsedSeconds TOCTOU、_totalFrames 非原子、静态事件不退订泄漏 | 未复核 |
| 13 | P3 | Pinyin/PinyinMatch.cs:23-57 | 拼音命中返回音节序号而非字符索引，与直接命中路径语义不一致（当前无外部调用方） | 未复核 |
| 14 | P3 | Pinyin/PinyinConvert.cs:196,222-224 | 大小写转换混用 ToLower()（区域敏感）与 ToLowerInvariant()（土耳其语 I 问题） | 未复核 |
| 15 | P3 | Pinyin/PinyinConvert.cs:25-28,40-80 | 静态构造加载 3.4 万行资源首用卡顿；加载异常将反复抛 TypeInitializationException | 未复核 |
| 16 | P3 | Diagnostics/ScopedTimer.cs:38 | Dispose 未判 IsEnabled 即插值分配字符串，过滤关闭时热路径仍有分配 | 未复核 |
| 17 | P3 | Json/JsonHelper.cs:25-29,67-71；Reflection/ObjectCopy.cs:18 | 异常重包装丢失堆栈；GetFields() 默认含公共静态字段（复制静态字段语义混乱） | 未复核 |
| 18 | P3 | Logging/LogManager.cs:110-143；Sinks/AsyncFileLogSink.cs:166 | Emit/Flush 空吞所有 sink 异常（磁盘满无感知）；Dispose Join(500) 上限 | 未复核 |

---

## 问题详情

### 1. 双进程同时写同一 tpml.log，互相截断覆盖
- **严重度**：P1
- **位置**：`tPlainModLoader/tPlainModLoader/TPML.Core/Logging/Sinks/AsyncFileLogSink.cs:41`、`AsyncFileLogSink.cs:59-75`；调用方 `tPlainModLoader/tPlainModLoaderInjector/InjectorGame.cs:28`、`tPlainModLoader/tPlainModLoader/Program.cs:30`
- **代码摘录**：
  ```csharp
  // AsyncFileLogSink 构造函数
  FileStream fs = new FileStream(_logPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
  ```
  ```csharp
  // InjectorGame.InjectorAction（运行在注入的游戏进程内）
  Program.ProgramPath = args;   // = 引导器目录
  LogManager.Initialize(Program.ProgramPath, "tpml.log", LogLevel.Info);
  ```
- **问题分析**：引导进程（`tPlainModLoader/Program.cs:30`）先以 `ProgramPath`（加载器目录）+ `"tpml.log"` 初始化日志；随后游戏进程被注入 DLL，`InjectorAction` 再次以**同目录、同文件名**调用 `LogManager.Initialize`。游戏进程内 `AsyncFileLogSink` 构造时：
  1. `RollOldLog` 尝试 `File.Move(tpml.log, tpml_old.log)`，但引导进程的 FileStream 以 `FileShare.ReadWrite` 打开（**不含 FileShare.Delete**），Windows 下重命名被占用文件会抛 IOException，被 `RollOldLog` 的空 catch 静默吞掉，归档失败；
  2. 接着以 `FileMode.Create` 打开同一文件——**将引导进程正在写的日志截断为 0**；
  3. 此后两个进程各持独立句柄、独立写入位置写同一文件，内容互相覆盖，文件出现空洞/NUL 填充与乱序混合内容。
- **影响**：每次正常启动必然触发。崩溃排查最关键的引导期日志（Prepatcher/Cecil 注入阶段）被游戏进程日志覆盖，日志文件损坏且不可靠；tpml_old.log 归档也失效。
- **修复建议**：按进程区分文件名（如 `tpml_loader.log` / `tpml_game.log`，或 PID 后缀）；`RollOldLog` 前用独占打开探测文件是否被占用，占用时轮换文件名而非 Move；FileShare 增加 `FileShare.Delete` 仅能缓解重命名，不解决双写。

### 2. 后台写盘线程遇单次 IO 异常即永久退出，日志静默丢失且队列无界增长
- **严重度**：P1
- **位置**：`TPML.Core/Logging/Sinks/AsyncFileLogSink.cs:115-155`（关键 119、127、131-137、147、153）
- **代码摘录**：
  ```csharp
  private void ProcessQueue()
  {
      try
      {
          while (!_cts.Token.IsCancellationRequested)      // 整个 while 在同一个 try 内
          {
              if (_queue.TryTake(out LogEntry entry, 100, _cts.Token))
              {
                  lock (_syncLock)
                  {
                      if (_writer != null)
                      {
                          _writer.WriteLine(entry.Format());   // 未单独捕获 IOException
                          ...
                          _writer.Flush();
                      }
                  }
              }
          }
      }
      catch (Exception ex) { Console.WriteLine(...); }   // 捕获后线程直接走 finally 退出循环
      finally { Flush(); }
  }
  ```
- **问题分析**：`_writer.WriteLine/Flush` 抛出任何 IOException（磁盘满、杀软/日志查看器以不兼容共享模式锁定文件、盘线脱落），异常会跳出整个 `while` 循环——`ProcessQueue` **永久结束且无任何重启/降级机制**。此后 `Emit`（77-89 行）只检查 `_disposed` 和 `IsAddingCompleted`，继续向无界队列投递条目。
- **影响**：一次瞬态写盘失败 = 本次会话文件日志全灭 + 队列无限堆积（内存持续增长），用户毫无感知；崩溃排查时日志缺失。finally 中的一次性 Flush 只能带走线程死亡时已入队的条目。
- **修复建议**：把写盘逻辑放入 try/catch 循环内层，写失败时退避重试或降级停用文件 sink（置 `_writer = null` 停止堆积），绝不退出消费者线程；`Emit` 侧在 sink 失效时直接丢弃。

### 3. 无控制台/重定向环境下每条日志抛 IOException，控制台日志全失效
- **严重度**：P3（2026-08-30 复核由 P1 降级，详见本节末复核段）
- **位置**：`TPML.Core/Logging/Sinks/ConsoleLogSink.cs:18-30`
- **代码摘录**：
  ```csharp
  lock (ConsoleLock)
  {
      ConsoleColor originalColor = Console.ForegroundColor;   // 在 try 之外
      try { Console.ForegroundColor = ...; Console.WriteLine(formatted); }
      finally { Console.ForegroundColor = originalColor; }
  }
  ```
- **问题分析**：.NET Framework 下，stdout 被重定向或进程没有附加控制台时，`Console.ForegroundColor` getter 会因 `GetConsoleScreenBufferInfo` 拿到无效句柄而抛 `IOException("The handle is invalid")`。注入的游戏进程是 WinExe（Terraria.exe 无控制台子系统），而 `LogManager` 静态构造无条件挂载 `ConsoleLogSink`（LogManager.cs:31），注入路径也确认在游戏进程内执行（InjectorGame.cs:28-32）。每条日志都会在 20 行抛异常、向上传到 `LogManager.Emit` 的空 catch（LogManager.cs:122）被吞掉。
- **影响**：游戏进程内控制台日志 100% 静默失效，且**每条日志承担一次异常抛出/捕获开销**（热路径下每条数十微秒级）；若宿主 stdout 接 GABS/管道且读取缓慢，`Console.WriteLine` 阻塞还会持有 `LogManager.SyncLock`，拖慢全局所有线程的日志调用（加重项，罕见路径）。
- **待确认**：若 GABS/启动链为游戏进程 AttachConsole 或注入前重定向了可用控制台句柄，则 getter 不抛错——但"每条日志一次 Win32 调用 + 无守卫"的问题仍在。
- **修复建议**：构造/首次 Emit 时探测 `Console.OutputEncoding`/句柄有效性并缓存"支持颜色"标志；把 getter 移入 try；不支持颜色时退化为纯 `Console.WriteLine` 或直接 no-op。

> **【2026-08-30 复核】结论：调整（P1 → P3）。** 原判定前提错误：游戏并非独立 Terraria.exe（WinExe）进程，而是被引导器以 `Assembly.Load(公有化字节)` 载入 tPlainModLoader.exe 进程内、在新线程上执行 `Terraria.WindowsLaunch.Main`（LaunchGame.cs:255-282；tPlainModLoader.csproj:5 `OutputType=Exe`；docs/WALKTHROUGH.md:40）。引导器本身是控制台 Exe 且大量使用 Console（Program.cs:57-58,82），全库 rg `AttachConsole|AllocConsole|SetStdHandle|FreeConsole` 零命中，不存在"注入前重定向/附加控制台"的启动链路径——正常部署下游戏进程拥有真实控制台，`Console.ForegroundColor` getter 不抛，ConsoleLogSink 工作正常。仅当宿主被外部工具以重定向 stdout/剥离控制台方式启动时，getter（ConsoleLogSink.cs:20，位于 try 外）每条日志抛 IOException 并被 `LogManager.Emit` 空 catch 吞掉，控制台日志降级失效（GABS 走 GABP/TCP 通道不依赖 stdout，文件日志不受影响）。

### 4. ConfigStore.UpdateConfig 全吞异常：配置损坏时 Config=null 且不自愈
- **严重度**：P2
- **位置**：`TPML.Core/Configuration/ConfigStore.cs:30-42`
- **代码摘录**：
  ```csharp
  public void UpdateConfig(Func<T> repair = null)
  {
      try
      {
          if (!System.IO.File.Exists(_filePath) && repair != null)
              JsonHelper.Save(repair.Invoke(), _filePath);
          Config = JsonHelper.Get2<T>(_filePath);
      }
      catch { }        // 吞掉一切
  }
  ```
- **问题分析**：`repair` 仅在"文件不存在"时触发。若文件存在但 JSON 损坏（截断/手改出错，见问题 5 非原子写加剧此风险），`Get2<T>` 抛异常 → 被 `catch { }` 吞掉 → `Config` 保持 `default`（引用类型即 null），损坏文件永远不会被重建。
- **影响**：调用方（`tContentPatch/Utils/ConfigHelp.cs` 及各 Mod 配置）拿到 null 配置，后续使用处 NRE；且损坏持续存在，重启也无法自愈，用户只看到"莫名崩溃"。属配置数据（非官方存档），不计 P0。
- **修复建议**：catch 中记入 `LogManager`（TPML.Core 自身即可用）；解析失败时将损坏文件改名备份（`*.bad`）并走 repair 重建；或 `Config ??= repair()`。

### 5. JsonHelper.Save 非原子写盘，崩溃可产生截断损坏的配置
- **严重度**：P2
- **位置**：`TPML.Core/Json/JsonHelper.cs:53-72`
- **代码摘录**：
  ```csharp
  string directory = Path.GetDirectoryName(filePath);
  if (!Directory.Exists(directory)) throw new Exception($"目录不存在:{directory}");
  ...
  File.WriteAllText(filePath, text, Encoding.UTF8);
  ```
- **问题分析**：直接覆盖原文件，无"写临时文件 + File.Replace/Move"两阶段提交。进程在写入中途被杀/断电，文件只剩半截内容——与问题 4 叠加后配置永久损坏且无法自愈。另外：目录不存在时直接抛异常而不是创建（`ConfigStore.UpdateConfig` 的 repair 路径若目录缺失会静默失败）；`Path.GetDirectoryName` 对无目录的相对路径返回空串，同样触发"目录不存在"。
- **影响**：配置文件（launchConfig.json、Mod 设置等）在异常断电/崩溃场景下有截断损坏风险；repair 首次建档在目录未创建时无声失败。
- **修复建议**：改为 `path.tmp` 写入 + `File.Replace`（或 Move 覆盖）原子替换；Save 内 `Directory.CreateDirectory`；repair 路径预创建目录。

### 6. PinyinHelper._cache 静态缓存只增不减
- **严重度**：P2
- **位置**：`TPML.Core/Pinyin/PinyinHelper.cs:20-21,65`
- **代码摘录**：
  ```csharp
  private static readonly ConcurrentDictionary<string, PinyinCacheEntry> _cache =
      new ConcurrentDictionary<string, PinyinCacheEntry>(StringComparer.Ordinal);
  ...
  _cache.TryAdd(sourceText, entry);   // 无任何淘汰/容量上限
  ```
- **问题分析**：缓存以**完整源文本**（物品名、NPC 名、描述等）为键且永不清理。该 API 被 RecipeBrowser、OptimizeAndTool、MapAtlasTool、WandsTool 等 8+ 个模组的搜索 UI 调用（rg 查证）。带前缀/修饰语的物品名（"传奇钻石镐" × 前缀全集）会让键空间按乘积膨胀，长会话（挂机/长开服）中持续增长。
- **影响**：长期运行内存缓慢增长，无上限；单条目含 4 个字符串，数万键时可达数十 MB 量级（估算）。
- **修复建议**：限定缓存容量（达到上限清空或换 LRU）；或仅对"去前缀后的基础名"建缓存。

### 7. BlockingCollection 无界容量，磁盘卡顿时内存增长无上限
- **严重度**：P2
- **位置**：`TPML.Core/Logging/Sinks/AsyncFileLogSink.cs:15`
- **代码摘录**：
  ```csharp
  private readonly BlockingCollection<LogEntry> _queue =
      new BlockingCollection<LogEntry>(new ConcurrentQueue<LogEntry>());   // 未传 boundedCapacity
  ```
- **问题分析**：`Emit` 在调用线程上 `_queue.Add`，因无界永不阻塞——正常路径零等待是优点；但写盘线程被磁盘卡死（网络盘、杀软扫描、问题 2 的线程死亡）时，生产速率不受任何反压约束。
- **影响**：异常盘速场景下内存随日志量线性增长直至 OOM 或会话结束；与问题 2 叠加为确定性泄漏。
- **修复建议**：设置有界容量（如 10 万条）并在满时丢弃+计数（可周期性输出"已丢弃 N 条"告警），保证主线程永不因日志阻塞。

### 8. ScopedTimer.Profile 的 warnThresholdMs 参数被完全忽略
- **严重度**：P2
- **位置**：`TPML.Core/Diagnostics/ScopedTimer.cs:25-28`
- **代码摘录**：
  ```csharp
  public static ScopedTimer Profile(ILogger logger, string operationName, float warnThresholdMs = 0f)
  {
      return new ScopedTimer(operationName, logger, LogLevel.Debug);   // warnThresholdMs 从未使用
  }
  ```
- **问题分析**：签名承诺"超过阈值告警"，实现里既未存储也未比较，Dispose 无条件以 Debug 级输出。调用方设了阈值也不会有任何 Warn 行为，且**先于功能验证的参数会让使用者误以为已有告警**。
- **影响**：功能缺失 + API 误导（当前 rg 未发现生态内实际调用方，属埋雷）。
- **修复建议**：实现阈值判断（Dispose 中超阈值改用 `Warn` 输出），或删除该参数。

### 9. RollOldLog 硬编码 tpml_old.log 且仅保留一代，自定义文件名时归档错配
- **严重度**：P2
- **位置**：`TPML.Core/Logging/Sinks/AsyncFileLogSink.cs:59-75`
- **代码摘录**：
  ```csharp
  string oldLogPath = Path.Combine(dir, "tpml_old.log");   // 与 logFileName 无关，硬编码
  if (File.Exists(oldLogPath)) File.Delete(oldLogPath);
  File.Move(currentLogPath, oldLogPath);
  ```
- **问题分析**：无论 `logFileName` 是什么，旧日志一律归档为 `tpml_old.log`。若同目录存在多个不同名的 `AsyncFileLogSink`（公开构造允许），会互相删除/覆盖对方的归档；`File.Move` 失败（文件被占用，见问题 1）时空 catch 静默吞掉，随后 `FileMode.Create` 截断 → 历史日志彻底丢失。每次启动仅保留一代备份也是数据保留策略上的弱点。
- **影响**：历史日志意外丢失不可知；多 sink 场景归档互踩。
- **修复建议**：归档名跟随 `logFileName`（`xxx_old.log`）；Move 失败时改用带时间戳的备选名；按需保留 N 代。

### 10. ThreadId 每条采集但从不输出
- **严重度**：P3
- **位置**：`TPML.Core/Logging/LogEntry.cs:16,28,47-52`
- **代码摘录**：`public string Format(bool includeThread = false)`，而 `AsyncFileLogSink`/`ConsoleLogSink` 调用 `entry.Format()` 均不传参。
- **问题分析/影响**：异步日志的核心诊断价值之一是线程归属（主线程 vs 后台线程），当前 ThreadId 白白采集、永不落盘，排查主线程/后台线程交错问题时缺关键信息。
- **修复建议**：文件 sink 默认 `includeThread: true`，或全局配置开关。

### 11. ILogger 缺少 Warn/Info/Debug/Trace 的 (string, Exception) 重载，误用即静默丢失异常
- **严重度**：P3
- **位置**：`TPML.Core/Logging/Logger.cs:29-59`、`Logging/ILogger.cs:25-39`
- **代码摘录**：仅 `Error`/`Fatal` 有 `(string message, Exception exception = null)`；`Warn(string format, params object[] args)` 存在。调用 `logger.Warn("初始化失败", ex)` 时绑定到 params 重载，`string.Format("初始化失败", ex)` **无占位符则异常对象被完全丢弃**。
- **问题分析/影响**：API 陷阱——开发者很自然地写 `Warn("...", ex)`，编译通过但异常细节（堆栈）静默蒸发，只在 Error/Fatal 上生效，排查时误导。
- **修复建议**：为 Warn/Info/Debug 补齐 `(string, Exception)` 重载；或让 params 版本在 args 含 Exception 时附加输出。

### 12. PerformanceProfiler 并发细节
- **严重度**：P3
- **位置**：`TPML.Core/Diagnostics/PerformanceProfiler.cs:33,125,48-53`
- **代码摘录**：
  ```csharp
  public static float ElapsedSeconds => _sessionStopwatch != null ? (float)_sessionStopwatch.Elapsed.TotalSeconds : 0f; // TOCTOU：StopAndReport 可在判空与访问之间置 null
  _totalFrames++;   // 非原子；Update 亦无锁读写 _remainingSeconds
  public static event Action<bool, float> OnStateChanged;   // 静态事件，订阅方不退订则进程级泄漏
  ```
- **问题分析/影响**：按注释约定 `Update` 由主循环调用，故多数竞态仅是理论问题；但 `ElapsedSeconds`/`Stop` 若被其他线程调用仍可能 NRE 或计数错乱。静态事件挂在静态类上，Mod 订阅后不退订即永久持有引用（TPML 模组通常不卸载，影响有限）。
- **修复建议**：`ElapsedSeconds` 用局部变量快照 stopwatch 引用；`_totalFrames` 用 `Interlocked.Increment` 或文档化"仅主线程"；文档标注事件需退订。

### 13. PinyinMatch 拼音命中返回音节序号，与直接命中语义不一致（当前无外部调用方）
- **严重度**：P3
- **位置**：`TPML.Core/Pinyin/PinyinMatch.cs:23-57,104-108`
- **代码摘录**：
  ```csharp
  int iStart = m_strText.IndexOf(strInput, StringComparison.Ordinal);   // 路径A：返回原文字符索引
  ...
  iStart = num2;                       // 路径B（拼音命中）：返回音节（'|'段）序号
  iLength = num4 - num2 + 1;
  ```
- **问题分析**：同一个 `IndexOf` 两种返回语义。对纯 CJK 文本两者恰好 1:1，但混合文本（如 "Iron镐" → "I|r|o|n|gao"）下音节序号不等于字符偏移，调用方若用于原文高亮定位会错位。`Match` 内部对 `IndexOf('|')+1 == 0`、`m_strPinyin` 为空等边界处理正确（已逐分支验证）。
- **影响**：当前 rg 确认 TPML.Core 外无调用方（属未接线公共工具），风险为潜在误导。
- **修复建议**：文档明确语义或增加 `MatchInOriginalText` 返回字符区间；确认不用则考虑移除以免维护负担。

### 14. 大小写转换混用 ToLower()（区域敏感）与 ToLowerInvariant()
- **严重度**：P3
- **位置**：`TPML.Core/Pinyin/PinyinConvert.cs:196,222-224`；`PinyinMatch.cs:19,20,26,43`（对比 `PinyinHelper.CleanString` 用 `ToLowerInvariant()`）
- **代码摘录**：`return $"{firstLetters} {fullPinyin} {strChinese}".ToLower();`
- **问题分析/影响**：土耳其语区域下 `"I".ToLower()` 得到 "ı"（无点 i），拼音首字母缩写/英文物品名匹配在该区域下行为漂移；同一链路上 PinyinHelper 用 Invariant、PinyinConvert 用区域敏感，跨类比较时可能不一致。TPML 面向中文用户，实际触发概率极低。
- **修复建议**：统一为 `ToLowerInvariant()`。

### 15. PinyinConvert 静态构造一次性加载 3.4 万行资源；加载异常将永久化
- **严重度：**P3
- **位置**：`TPML.Core/Pinyin/PinyinConvert.cs:25-28,40-80,82-106`
- **代码摘录**：`static PinyinConvert() { EnsureLoaded(); }`，资源 `PinyinResource.txt` 实测 34691 行（内嵌资源存在，csproj `EmbeddedResource` 已确认）。
- **问题分析/影响**：首次调用（大概率是主线程第一次打开搜索框）需解析 3.4 万行建 Trie，一次性数十至数百毫秒卡顿；若内嵌资源缺失且备用文件读取抛异常（文件被占用等），静态构造失败将以 `TypeInitializationException` 在每次调用时反复抛出——但资源已内嵌，属罕见路径。
- **修复建议**：首次调用提前到加载器启动后台线程预热；`Load()` 包 try/catch 降级为空字典避免类型初始化永久失败。

### 16. ScopedTimer.Dispose 未判 IsEnabled 即分配字符串
- **严重度**：P3
- **位置**：`TPML.Core/Diagnostics/ScopedTimer.cs:38`
- **代码摘录**：
  ```csharp
  _logger.Log(_level, $"{_operationName} 完成，耗时: {...}ms ({ticks} ticks)");
  ```
- **问题分析/影响**：`Log` 内部才做 `IsEnabled` 过滤，插值字符串在过滤前无条件分配——Debug 级通常被过滤，等于每次 using 都白造一个字符串（`Stopwatch` 每实例分配同理）。若在每帧热路径使用即成稳定分配源。
- **修复建议**：Dispose 先 `if (!_logger.IsEnabled(_level) && !PerformanceProfiler.IsEnabled) return;`。

### 17. JsonHelper 异常重包装丢失堆栈；ObjectCopy.GetFields() 含公共静态字段
- **严重度**：P3
- **位置**：`TPML.Core/Json/JsonHelper.cs:25-29,67-71`；`TPML.Core/Reflection/ObjectCopy.cs:18-24`
- **代码摘录**：
  ```csharp
  catch (Exception ex) { ... throw new Exception($"{mb?.Name}:{ex.Message}"); }   // 丢堆栈与原类型
  FieldInfo[] fis = typeof(T).GetFields();   // 默认含 Public|Instance|Static
  ```
- **问题分析/影响**：重包装仅保留 Message，排障信息缩水（在 ConfigStore 的空 catch 下更是全灭，见问题 4）。`GetFields()` 默认含静态字段，`fi.SetValue(robj, ...)` 对静态字段实为共享赋值（无实际效果但语义混乱、掩盖意图）。ObjectCopy 仅用于 TPML 自有类（ModObject/ModInfo/ModConfig），不违反"禁反射访问原版成员"规范。
- **修复建议**：`GetFields(BindingFlags.Public | BindingFlags.Instance)`；重包装时带 `innerException`。

### 18. Emit/Flush 空吞所有 sink 异常；Dispose Join(500) 上限
- **严重度**：P3
- **位置**：`TPML.Core/Logging/LogManager.cs:110-143`；`TPML.Core/Logging/Sinks/AsyncFileLogSink.cs:166`
- **代码摘录**：
  ```csharp
  try { Sinks[i].Emit(entry); } catch { }    // 任何 sink 失效均无感知
  _workerThread.Join(500);
  ```
- **问题分析/影响**：日志系统"绝不抛出"的设计取向正确，但连磁盘满、写线程已死（问题 2）都无任何一次性告警，问题会静默累积。`Join(500)` 超时后靠 Dispose 内同步 Flush 兜底排空（已验证 writer 置 null 与 _queue.Dispose 的顺序可避免 finally-Flush 访问已释放队列，无崩溃风险），仅在日志风暴退出时会拖长关机时间。
- **修复建议**：catch 中对每类失败做一次性 Console 计数告警（避免刷屏）。

---

## 总体评价

**代码质量印象**：TPML.Core 整体设计意图清晰——`LogManager`/`AsyncFileLogSink` 的"锁分层（SyncLock → _syncLock，无交叉嵌套死锁）"、"崩溃钩子 + ProcessExit 兜底"、"finally Flush 双保险排空"、"writer 置 null 后队列访问自守"等细节均经过思考，Pinyin Trie 最长匹配与 `PinyinMatch.Match` 的边界处理（`IndexOf('|')+1==0`、空串、句中越界）逐分支验证无逻辑错误。规范层面：TPML.Core 内**无反射访问原版成员**（ObjectCopy 仅作用于自有类），**无任何废弃旧日志引用**（`tContentPatch.Utils.Log`/`DualWriter`/`Log.Add` 均未出现），符合项目铁律。

**共性风险**：
1. **"空 catch 静默降级"用得过宽**（RollOldLog、UpdateConfig、Emit、LogManager.Emit）——单点看是健壮性设计，叠加后形成"故障链不可见"：配置损坏不自愈（P2-4/5）、日志归档失败即丢失（P2-9）、写线程死亡无人知（P1-2）。建议统一引入"一次性告警"模式。
2. **进程级生命周期假设不严**：日志子系统按"单进程单文件"设计，而实际部署是引导器+注入游戏双进程（P1-1 的根因）；TPML.Core 的公开 API 未对多进程/多 sink 场景设防。
3. **无界集合偏多**：日志队列、PinyinHelper 缓存、Profiler 指标表均为只增不减，短会话无碍、长会话（常驻/挂机）是慢性内存风险。
4. 未发现 P0 级问题：TPML.Core 不接触角色/世界存档与 Sidecar 数据，最坏影响是日志/配置/搜索体验，不构成存档损坏路径。
