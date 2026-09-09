# Cirno9TerrariaPlainMods 项目指南与开发规范

本文档为 **Cirno9TerrariaPlainMods (TPML)** 仓库的架构约定与 AI Agent 开发指南。
- **默认作者**：`Author: SaintCirno9` | **语言规范**：中文沟通、中文代码注释与文档。

---

## 1. 架构定位与环境要求

- **定位**：面向官方原版 Terraria (`Terraria.exe` 1.4.4+ / 1.4.5+) 的轻量级原生模组加载器、公有化预处理（Publicizer）、Prepatcher 动态注入引擎与统一内容库生态；
- **运行环境**：.NET Framework 4.7.2 (x86) / Windows (32位/64位兼容运行)；
- **核心组件**：
  - 启动引导器（`tPlainModLoader.Launcher`，输出 `tPlainModLoader.exe`）
  - 统一核心类库（`tPlainModLoader`，输出 `TPML.dll`，整合 Core/Content/Runtime）
  - HookGen 强类型钩子门面（`TPML.TerrariaHooks`，输出 `TerrariaHooks.dll`）
  - 动态注入器（`tPlainModLoaderInjector`）、钩子生成器（`TPML.HookGen`）、Win32 加速库（`FastWin32`）与命令行支持（`CommandHelp`）
  - 14+ 原生实用模组矩阵（`Mods/`，含 OptimizeAndTool, WandsTool, FargoItems, TPMLBridge 等）

---

## 2. 目录结构全景

```
Cirno9TerrariaPlainMods/
├── AGENTS.md / README.md / USAGE.md   # 开发规范、项目介绍与用户使用手册
├── Directory.Build.props              # MSBuild 全局构建配置（自动分发 TPML 核心库与 TerrariaHooks）
├── Directory.Build.props.user         # 本机路径覆盖（TerrariaDir 等，不入库）
├── Libs/                              # 预编译依赖（ReLogic.dll 等）
├── docs/                              # 架构设计、迁移路线、接口清单与 CodeReview
│   ├── CodeReview/                    # 历史全模块 CodeReview 诊断文档集
│   ├── MOD_PORTING_GUIDE.md           # tML 模组移植避坑指南
│   ├── TML_PATCH_EXTENSION_ARCHITECTURE.md # Patch 扩展层架构与方法体改写
│   ├── GABP_AUTOMATION_GUIDE.md       # GABS 自动化测试与桥接指南
│   └── TML_API_MANIFEST.md / .csv    # tML 公开 API 差异清单
├── Scripts/                           # 测试与逆向探针工具集
│   ├── inspect_il.ps1                 # IL 指令流式快速探针（Mono.Cecil 毫秒级提取）
│   ├── inventory_tml_patches.py       # tML Patch 公开 API 扫描器
│   ├── audit_vanilla_fixed_arrays.py  # 原版定长数组越界审计扫描器
│   ├── test_tpml_*.py                 # GABS 实机自动化测试套件
│   ├── FargoItems.Tests/              # 独立逻辑单元测试工程
│   ├── decompile_game_source.py       # 游戏与加载器源码反编译工具
│   └── extract_terraria_resources.py  # 原版 Terraria 嵌入资源提取工具
├── GameSource/ / TModSource/          # Windows 目录联接（Junction，链接至共享反编译源码）
├── tPlainModLoader/                   # 核心工程与解决方案
│   ├── tPlainModLoader.sln            # 23 工程全量解决方案
│   ├── tPlainModLoader.Launcher/      # 引导器工程
│   ├── tPlainModLoader/               # 统一核心库工程
│   ├── TPML.TerrariaHooks/            # 强类型钩子门面工程
│   ├── TPML.HookGen/                  # 钩子生成器
│   └── tPlainModLoaderInjector/       # 动态注入器
└── Mods/                              # 原生模组矩阵
    ├── TPMLBridge/                    # GABS/GABP 自动化测试桥接模组
    ├── OptimizeAndTool/               # 大背包与实用优化工具
    ├── FargoItems/                    # 地狱直通车与地形改造工具
    ├── WandsTool/                     # 建筑魔杖工具
    └── ...                            # 其它原生模组
```

---

## 3. 构建与部署规范

- **全量多核极速构建**：
  ```bash
  dotnet build tPlainModLoader/tPlainModLoader.sln -c Release -m /graph
  ```
  ~4s 完成 20+ 个工程的并发评估构建与自动化热部署；
- **单模组开发调试**：直接构建对应的子工程即可，构建后 Target `DeployToGameDir` 会自动增量复制 DLL 与元数据至 `$(TerrariaDir)\tPlainModLoader\Mods\<ModName>\`；
- **4GB 虚拟内存感知 (LargeAddressAware)**：构建流水线自动为生成的 PE 注入 `IMAGE_FILE_LARGE_ADDRESS_AWARE` 标志；
- **调试符号内嵌**：全局开启 `<DebugType>embedded</DebugType>`，消除外部 `.pdb` 散落。

---

## 4. 核心代码规范与开发范式

1. **强类型、公有化与运行时边界规范**：
   - **原版 `Terraria.exe`（全生命周期公有化）**：启动引导器通过 Cecil 在运行时已全量将类型与成员转为 `public`。**严禁使用反射（如 `FieldInfo`、`MethodInfo`、`GetValue`、`Invoke` 等）访问原版成员**，必须直接以强类型语法直连访问；Harmony 方法名优先使用 `nameof(...)`；
   - **只读字段（`readonly`）赋值范式**：原版 `readonly` 字段（如 `SceneMetrics._tileCounts`）即便被公有化，C# 编译器仍阻止直接左值赋值（CS0191）。修改原版只读静态或实例数组/引用统一使用 `Unsafe.AsRef(in ...)` 强类型直写，严禁使用反射 `SetValue`；
   - **外部依赖 `ReLogic.dll`（仅编译期公有化，运行时保持封装）**：`ReLogic.dll` 运行时未被 Cecil 改写，其 `Asset<T>..ctor` 为 `internal`，属性 setter 为 `private`。**跨程序集直接调用必抛 `MethodAccessException`**！合成或包装内存中的 `Asset<Texture2D>` 实例**必须统一使用 `TPML.Content.Assets.AssetFactory.CreateLoaded(...)`**，严禁使用 `new Asset<Texture2D>()`；
   - **静态数组扩容规范**：对原版 `Sets` 数组（如 `ItemID.Sets`、`TileID.Sets`、`NPCID.Sets` 等）的递归动态扩容，统一调用公用工具 `TPML.Content.ArrayResizer.ResizeSets(...)`，严禁在各个 Loader 中私自复制反射遍历样板。
2. **`TPML.TerrariaHooks` 与 `tPlainModLoader` 核心库全局自动分发**：
   - 全仓库 `TPML.TerrariaHooks.csproj`（15,606 个 HookGen 强类型 `On_` / `IL_` 门面）与 `tPlainModLoader.csproj`（统一核心类库）已由根目录 `Directory.Build.props` 全局自动注入，**严禁在子模组工程 `.csproj` 中手工重复添加引用**；
   - 模组与系统拦截全面优先使用强类型 `On_` 门控（如 `On_Player.AdjTiles`、`On_Recipe.CollectItemsToCraftWithFrom`），淘汰旧版 Harmony 反射拦截与动态 Detour。
3. **Prepatcher 动态字段注入**：
   - 挂载玩家/物品自定义数据优先使用 `[PrepatcherField]` 声明，启动期通过 Cecil 注入原生字段与访问器 IL，替代字典映射；底层字节码修改使用 `IPrepatcher`。
4. **`tPlainModLoader` 原生内容加载引擎与背包融合 (Fusion)**：
   - 标准化物品、配方（`RecipeLoader`）与生命周期注册；模组无需显式引用核心库（props 自动注入）；
   - 外部容器实现 `IFusionItemSource` 向 `InventoryFusionManager` 注册，由框架统一 Patch 单点拦截消耗与魔杖/蓝图穿透扣料。
5. **`TPML.Core.Logging` 企业级统一日志系统**：
   - 内置于 `TPML.dll`。模组统一继承自 `Mod`，直接调用内置 `Logger.Info` / `Warn` / `Error` / `Fatal`；非 Mod 类使用 `LogManager.GetLogger("Name")`；性能分析使用 `ScopedTimer`；
   - **严禁引入或使用旧版日志**（`tContentPatch.Utils.Log`、`DualWriter`、`Log.Add`、`Log.SetPath`、`Log.SaveTry`、`InfoList.Files.Log` 均已彻底废弃删除）。
6. **持久化与伴随存档（Sidecar）规范**：
   - 角色/世界级自定义数据与扩展容器**默认必须使用 TPML Sidecar 伴随存档系统**（`TPML.Content.IO.ModItemSidecarEngine` / `SidecarSaveManager`，即 `Player_<name>.tpml_data` 与 `World_<name>_<id>.tpml_data`），严禁随意生成零散外置持久化文件；
   - 只有跨角色、跨世界的全局玩家偏好/模组开关才使用 `ModSetting` / `setting.json`。
7. **tML 模组移植与 Patch 扩展层**：
   - 工程避坑见 [`docs/MOD_PORTING_GUIDE.md`](docs/MOD_PORTING_GUIDE.md)；架构边界与方法体改写手段见 [`docs/TML_PATCH_EXTENSION_ARCHITECTURE.md`](docs/TML_PATCH_EXTENSION_ARCHITECTURE.md)；
   - **没有具体待移植模组时，禁止按 Manifest 预做扩展 API**（会变成死代码）。有模组时：扫其调用点 → 对照 Manifest → 只补挡住编译的条目；
   - `Player.HasItem` / `CountItem` 是原版方法（Fusion 已 `On_` 拦截）；`GetModPlayer<T>` 已在 `ModPlayerExtensions`。**禁止再写同名扩展**；
   - 扩展方法只覆盖方法调用；属性/字段（如 `item.ModItem`）必须 Prepatcher，做不到就用 `GetModItem()`。`DamageClass` / `CountsAsClass` 是独立子系统，禁止塞进扩展层；
   - 刷新清单：`uv run python Scripts/inventory_tml_patches.py`。
8. **模组配置与 `loadConfig.json` 部署规范**：
   - 每个原生模组根目录下必须具备 `loadConfig.json`（声明 `key`、`version`、`isEnable`、`dllPath`、`frontModKeys`）和 `info.json`、`ico.png`；
   - 缺失 `loadConfig.json` 将导致运行时 ModLoader（`LoadConfig.cs`）跳过扫描，使模组在游戏列表中无法被识别。
9. **tML 属性语法糖与方法体转换最佳实践**：
   - tML 属性语法糖（如 `tile.TileType`、`tile.HasTile` 等）通过 AST / 批量脚本映射为原版强类型字段/方法（`tile.type`、`tile.active()` 等），杜绝因给扩展方法赋值而导致的左值编译报错；
   - 配方统一使用静态 `ModRecipe.Create(int, int)` 门面，避免实例方法与类型转换二义性；
   - 随机对话列表使用原版强类型索引 `dialogue[Main.rand.Next(dialogue.Count)]`。

---

## 5. GABS 实机自动化测试与 Bridge 规范

- **触发准则（小任务免测）**：普通功能微调、UI/按键修复、文档调整等小任务**严禁/无需启动 GABS 实机测试**，`dotnet build` 编译通过即可交付；仅在重大架构重构或核心高风险场景按需实机回归；
- **存档保护铁律**：
  - 测试统一默认使用名为 `Test` 的人物与世界（`playerName: "Test"`, `worldName: "Test"`）；
  - 测试期间**绝对严禁保存/覆盖玩家世界**，`TPMLBridge` 会通过 Harmony 拦截所有 `WorldFile.SaveWorld` 调用，退出时重置状态不写盘；
- **TPMLBridge 扩展与主线程调度**：
  - 断言工具不足时，直接在 `TPMLBridge/TerrariaTools.cs` 中增加 Bridge 工具（Publicizer 直连访问）；
  - 所有涉及游戏状态/UI/背包的操作必须通过 `MainThreadQueue.EnqueueAsync(...)` 在主线程安全执行。

---

## 6. 代码探索与架构查证规范（CodeGraph 强制优先）

- **全量索引常驻**：本仓库通过 `codegraph.json` 纳入了 `GameSource/**` 与 `TModSource/**` 联接目录；
- **第一入口铁律**：任何涉及类、方法、字段、生命周期、跨程序集调用的代码查证与排查，**必须强制优先调用 CodeGraph**（优先使用 MCP `codegraph_explore`，或 CLI `codegraph explore "<query>"`）；
- **反编译深水区（GameSource / TModSource）检索指引**：
  - `codegraph.json` 将 `GameSource/**` 与 `TModSource/**` 设为了 `deprioritize`（降权以防止海量反编译代码冲淡主项目代码）；
  - 探查原版或外部模组具体实现时，**Query 必须显式携带路径限定**（如 `"GameSource WorldGen GrowTree"` 或带具体文件名/类名），并视需要调高 `maxFiles`（如 20）；
- **纯文本/常量深挖降级规范（穿透 .gitignore）**：
  - `GameSource/` 与 `TModSource/` 属于 `.gitignore` 忽略目录；
  - 当需要精确定位大文件深处的魔数/随机数区间（如 `genRand.Next(5, 17)`）、具体行号或极特殊纯文本时，必须使用带 `--no-ignore` 的显式定向指令（如 `rg --no-ignore -F "genRand.Next(" "GameSource/Terraria/Terraria/WorldGen.cs"`）进行靶向穿透查证；
- **底层 IL 字节码与 Hook 位点探针规范**：
  - 必须统一使用标准化探针脚本 [`Scripts/inspect_il.ps1`](Scripts/inspect_il.ps1)：
    - 操作数/模式高亮检索：`pwsh -File Scripts/inspect_il.ps1 Terraria.Main DrawInventory -Match talkNPC -Context 2`
    - 指令序号区间截取：`pwsh -File Scripts/inspect_il.ps1 Terraria.Main DrawInventory -Start 2165 -End 2185`
    - 指定外部模组或程序集：`pwsh -File Scripts/inspect_il.ps1 -AssemblyPath <Path> <Type> <Method>`
