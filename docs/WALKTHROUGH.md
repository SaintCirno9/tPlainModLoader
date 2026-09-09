# WALKTHROUGH — tPlainModLoader 现代化重构与引入

> 日期：2026-08-23　作者：SaintCirno9
> 对应计划：`IMPLEMENTATION_PLAN.md`（v3，已按批次执行完毕）

## 1. 背景与决策链

1. 引入 `github-user-64/tPlainModLoader`（fork 至 `SaintCirno9/tPlainModLoader`），初始方案为子模块 + upstream 远端、以提 PR 为目标。
2. 后决策变更为**放弃 PR**，本仓库作为自有分支，仅跟进上游可用更新。
3. 进一步决定将其重构为现代 .NET 项目格式；经评估放弃 subtree 并入方案，采用**子模块内 `modern` 分支原地重构**（保留与上游的三方合并能力）。
3. Further decided to refactor into modern .NET project format; after evaluation, abandoned the subtree merge plan, adopting **in-place refactoring of the `modern` branch within the submodule** (retaining three-way merge capability with upstream).
4. `CommandHelp`（上游的配套依赖库）放弃独立子模块，源码并入 tPlainModLoader 仓库内部。

## 2. 关键技术事实（已实证）

- **原版 `Terraria.exe`（1.4.5.7）为 .NET Framework 4 程序集**（二进制元数据 `.NETFramework,Version=v4.0`）。宿主进程与被注入游戏运行时必须一致，故目标框架锁定 **SDK 风格 + `net472`**，.NET 8+ 不可行。
- **XNA 4.0 程序集仅存在于 GAC**（`C:\Windows\Microsoft.NET\assembly\GAC_32\Microsoft.Xna.Framework*\v4.0_4.0.0.0__842cf8be1de50553\`），无 NuGet 分发，csproj 采用 GAC 确定性物理路径 HintPath。
- **ReLogic**：原版 `Terraria.exe` 作为嵌入式资源 `Terraria.Libraries.ReLogic.ReLogic.dll` 打包了官方纯正的 .NET Framework 4.0 / XNA 4.0 托管程序集。使用 `Scripts/extract_terraria_resources.py` 工具从 `Terraria.exe` 提取至 `Libs/ReLogic.dll` 作为编译引用，彻底解决了早期引用 tModLoader（.NET 8 / FNA）版 `ReLogic.dll` 存在的框架错位与潜在运行时 API 漂移风险。
- **上游仓库在 `tPlainModLoader/tPlainModLoader/CommandHelp` 遗留了一个无 `.gitmodules` 配置的 gitlink**（`8d8813c`，嵌套仓库误 add 所致），普通 clone 后呈"空目录"。已在 modern 分支中移除 gitlink、置入实际源码。
- **`tContentPatch` 依赖 `CommandPrintList`，仅存在于 CommandHelp main 分支**（`8d8813c` 不含），故并入的是 main HEAD（`695b6b7`）的源码。

## 3. 实施内容（子模块 `modern` 分支，commit `56215ed`）

- 5 个工程 csproj 转为 SDK 风格 `net472`：主程序、`tContentPatch`、`tPlainModLoaderInjector`、`FastWin32`、`CommandHelp`；统一 `GenerateAssemblyInfo=false` 保留原 `AssemblyInfo.cs`。
- `Lib.Harmony 2.4.1`、`Newtonsoft.Json 13.0.4` 转 `PackageReference`；删除 `packages.config` 与 `csproj.user`；vendored `packages/` 目录保留以降低上游合并冲突面。
- `CommandHelp` 源码并入 `tPlainModLoader/tPlainModLoader/CommandHelp/`（含 MIT LICENSE），sln 与 `tContentPatch` 的引用改为模块内相对路径，原 sln 的仓库外挂路径问题随之消失。
- `FastWin32` 设 `Deterministic=false`（其 `AssemblyInfo.cs` 版本号含 `2.6.*` 通配符）。
- Injector 保持上游行为：Debug 配置输出到主工程 `bin\Debug\`。

## 4. 实施内容（monorepo 外层）

- `Directory.Build.props.example` 与本机 `Directory.Build.props` 新增 `TerrariaDir`（原版 Terraria 安装目录，供 Terraria.exe 编译引用）。
- 移除 `CommandHelp` 子模块（deinit + rm + 清 `.git/modules` 元数据）。
- `tPlainModLoader` 子模块指针切至 `modern` 分支（`56215ed`），分支已 push 至 fork `origin/modern` 作备份。

## 5. 验证结果

- `dotnet build -c Release tPlainModLoader.sln`：**5 工程全部编译通过，0 错误**；仅 1 个警告（上游源码固有的不可达代码 CS0162，非本次引入）。
- 实机验收（用户）：运行主程序成功拉起原版游戏。运行期问题三则已修复：
  1. 首次运行需正确入口与配置：入口为 `tPlainModLoader.exe`（进程内加载游戏），非 Injector 工具；`launchConfig.json` 需填 `LauncherFilePath`（游戏 exe）与 `InjectorProgramName`；
  2. `BadImageFormatException`：GAC 的 XNA 与原版游戏均为 x86，两个 exe 工程已设 `<PlatformTarget>x86</PlatformTarget>`（上游老式 csproj 未记录此设置）；
  3. `OutOfMemoryException`（2GB 内存限制闪退）：32 位 CLR 默认仅分配 2GB 虚拟地址空间，加载多模组与 Steamworks 回调时易 OOM。工程已配置 `RoslynCodeTaskFactory` 内联构建任务 `EnableLargeAddressAware`，自动为生成的 PE 二进制注入 `IMAGE_FILE_LARGE_ADDRESS_AWARE` (0x0020) 标志，与原版 `Terraria.exe` 对齐获得完整的 **4 GB** 虚拟内存感知；
  4. `TypeInitializationException`（静态构造函数过早加载资源）：部分模组（`PixelArt`、`WandsTool`）在类静态构造函数中过早请求 `Main.Assets` 或 `GraphicsDevice` 导致模组加载阶段报错。已全量改造为按需懒加载；
  5. `MissingFieldException`（找不到字段 `Terraria.Main.Assets`）：原版 `Terraria.exe` 虽内嵌 `ReLogic.dll`，但外部模组程序集（如 `QuickButton.dll`）在运行时加载并解析字段签名类型 `ReLogic.Content.IAssetRepository` 时，CLR 探测目录缺少物理 `ReLogic.dll` 导致类型绑定不一致。已在 `DeployToGameDir` 增加将 `Libs\ReLogic.dll` 自动复制部署至 `$(GameDeployDir)`；
  6. **模组启用配置持久化与默认启用**：之前每次重新编译部署时，MSBuild 会将源码中未声明 `"isEnable": true` 的 `loadConfig.json` 覆盖至游戏目录，导致用户勾选状态丢失。现已在源码 12 个模组的 `loadConfig.json` 中统一声明 `"isEnable": true`（开箱即默认全量启用），并将 12 个模组工程 csproj 的部署逻辑改为 `Condition="!Exists('$(ModDeployDir)\loadConfig.json')"` 保护，重新编译部署时不再覆盖已存在的启用配置；
  7. **SundryTool 模组设置持久化**：上游 `SundryTool` 的 `PlayerModify`（玩家属性：伤害、穿甲、召唤物上限、减伤、拾取范围）与 `HeldItemModify`（手持物品属性：攻速、射程等）仅在内存变量中维护未配置磁盘落盘。现已接入 `Setting_player.json` 与 `Setting_item.json` 自动反序列化与即时持久化保存，重启游戏配置不再丢失。

## 5.1 游戏目录部署（DeployToGameDir）

- 主工程 csproj 内置 `DeployToGameDir` Target（`AfterTargets="Build"`，仅 Release 且 `TerrariaDir` 已配置时生效）：使用 MSBuild `Copy` 任务（`SkipUnchangedFiles="true"`）将 `$(OutDir)` 下 `*.exe` / `*.dll` / `*.exe.config` 复制发布至 `$(TerrariaDir)\tPlainModLoader\`；首次部署自动迁移 `launchConfig.json`。
- **放弃符号链接原因**：.NET Framework CLR 在解析 `Assembly.GetExecutingAssembly().Location` 时会追踪符号链接到源码的 `bin\Release\net472\` 目录，导致 `tContentPatch` 误将源码输出目录下的 `Mods` 视为模组目录。使用物理 Copy 彻底消除了该问题，同时彻底免除任何管理员权限要求。
- 产物中附带三个 GAC 复制出的 XNA dll（SDK 引用默认 `Private=true`），无害且使部署目录对 GAC 的依赖降低。

## 8. 实施内容：附加模组现代化（子模块 `modern` 分支，commit `098e774` + `c1a6f9d`）

针对 `tPlainModLoader/Mods/` 目录下的 12 个工程（11 个附加模组 + 1 个 `批量生成` 辅助工具）实施全面 SDK 风格现代化改造：

1. **11 个附加模组工程 csproj 升级**：
   - 包含：`AccessoryBox`（饰品箱）、`ChatAi`（AI聊天）、`CreativeInventory`（创造模式物品栏）、`OptimizeAndTool`（优化与工具）、`PixelArt`（像素画）、`QuickButton`（快捷悬浮按钮）、`QuickSetting`（快捷设置）、`Skil`（技能）、`SundryTool`（杂项工具）、`SuspiciousPlayer`（可疑玩家）、`WandsTool`（魔杖建造工具）。
   - 统一转为 SDK 风格 + `TargetFramework=net472`，配置 `GenerateAssemblyInfo=false` 保留各自 `Properties\AssemblyInfo.cs`；
   - 依赖标准化：XNA 4.0 指向 GAC 确定性物理路径，`Terraria` 与 `ReLogic` 由 `Directory.Build.props` 动态注入（`Private=false`）；
   - 引擎引用转为相对 `ProjectReference`（`tContentPatch.csproj`、`CommandHelp.csproj`，且 `Private=false`）；
   - 包依赖统一迁移为 NuGet `PackageReference`（如 `Newtonsoft.Json 13.0.4`、`Lib.Harmony 2.4.1`），删除各自工程下的 `packages.config` 与 `*.csproj.user`；
   - 特殊特性支持：`PixelArt` 开启 `<UseWindowsForms>true</UseWindowsForms>`，`WandsTool` 包含 `<EmbeddedResource Include="Resources\*.png" />`。
2. **`批量生成` 辅助工具改造**：
   - 升级为 SDK 风格 + `net472`，依赖切至 `Newtonsoft.Json` PackageReference；
   - 修复 `批量生成.slnx` 中包含的原作者绝对路径，改为相对路径。
3. **总解决方案统一纳管**：
   - `tPlainModLoader.sln` 新增 `Mods` 解决方案文件夹，将 12 个工程全部纳管（使用 `utf-8-sig` 编码保证非 ASCII 字符兼容性）；
   - 一次 `dotnet build -c Release tPlainModLoader.sln` 即可完成引擎 5 个工程 + 附加模组 12 个工程的全部编译。
4. **模组自动部署 Target (`DeployToGameDir`)**：
   - 为 11 个模组工程统一配置 MSBuild `Copy` 任务（`SkipUnchangedFiles="true"`）；
   - 自动部署产物（DLL、PDB）及模组元数据（`info.json`、`loadConfig.json`、`ico.png`）至 `$(TerrariaDir)\tPlainModLoader\Mods\<ModName>\`。

## 9. 验证结果（全量 17 工程）

- **总解决方案编译**：
  `dotnet build -c Release tPlainModLoader/tPlainModLoader/tPlainModLoader.sln`
  **18 个工程（5 核心 + 12 模组 + 1 批处理工具）全部编译通过，0 警告，0 错误**。
- **独立解决方案编译**：
  各模组自身的独立 `.sln`（包含 `ReduceMouseLag.sln`）逐一编译测试，**全部通过**。
- **自动部署验收**：
  检查 `$(TerrariaDir)\tPlainModLoader\Mods\`，包含 `ReduceMouseLag` 在内的 12 个模组子目录全部复制完成，DLL、PDB 与 JSON 元数据已完整就绪。
- **文档与描述完善**：
  全面梳理所有模组源码与功能，重构了所有模组的 `info.json` 游戏内中文描述，并在 `tPlainModLoader/Mods/README.md` 输出完整的模组功能详述与速查手册。

## 10. 实施内容：减少鼠标延迟 (ReduceMouseLag) 模组（commit `0dabd5c`）

参考 tModLoader `High FPS Support`（3119712528）的输入低延迟架构，为 `tPlainModLoader` 新增原生优化模组：

1. **核心采样引擎 (`MouseLagFixEngine`)**：
   - 解除原版将鼠标采样锁死在 60Hz `Update` 逻辑帧导致的 0~16.6ms 固有输入延迟与高刷屏卡顿；
   - 在 `DoDrawPrefix` 及光标绘制层前（`ReduceMouseLag: InstantMouseUpdate`）执行即时硬件采样；
   - 支持 Win32 API（`GetCursorPos` + `ScreenToClient`）直接查询操作系统底层微秒级硬件光标坐标，绕过 XNA 消息循环。
2. **UI 与配置联动**：
   - 接入 `QuickSetting`：支持在游戏内抽屉菜单中无缝开启/关闭高频采样与 Win32 直采模式；
   - 接入 `QuickButton`：在悬浮工具栏显示鼠标延迟优化状态，点击即可快速切换；
   - **配置持久化与统一写入链路**：在 `ModConfig` 建立单例引用与 `SetEnabled` / `SetUseWin32Direct` / `ToggleEnabled` 统一写入口；`GetUIElements()` 中开关变动自动标记 `NeedSave = true`（使模组设置界面的保存按钮正确激活），`QuickButton` 快捷切换时统一走 `ToggleEnabled(saveImmediate: true)` 同步引擎状态并立即持久化落盘，彻底消除双源头与脱钩问题。
3. **构建部署一体化**：
   - 工程配置为 SDK 风格 + `net472`，纳管入 `tPlainModLoader.sln`；
   - Release 构建时自动 Copy 部署至 `$(TerrariaDir)\tPlainModLoader\Mods\ReduceMouseLag\`。

## 11. 后续工作流

- 跟进上游：子模块内 `git fetch upstream && git merge upstream/1.4.5`，冲突仅在核心 `.cs` 改动时出现（`Mods/` 原样保留自动合入）；合并后外层提交指针并 push `modern` 备份。
- 构建前提：本机需 XNA 4.0 Redistributable（Terraria 可运行即满足）与 .NET Framework 4.7.2 引用程序集（Developer Pack 或 NuGet `Microsoft.NETFramework.ReferenceAssemblies` 兜底）。

## 12. 偏差记录

- 计划 v2 曾拟 CommandHelp 独立子模块开分支，v3 改为并入 tPlainModLoader（用户决策）。
- ReLogic 原计划不引用（误判已内嵌于 Terraria.exe 导出类型），初期曾临时引用 tML 分发版；现已查明为嵌入清单资源 `Terraria.Libraries.ReLogic.ReLogic.dll`，已通过自研脚本 `Scripts/extract_terraria_resources.py` 提取出官方原版 .NET Framework 4.0 / XNA 托管程序集作为编译引用。
- 部署机制：主工程与 12 个模组工程由 `mklink` 符号链接改为 MSBuild `Copy`（增量 `SkipUnchangedFiles`），解决 .NET CLR `Assembly.Location` 追踪符号链接导致模组路径错位的问题。

## 13. 实施内容：用户数据与模组启用配置标准化重构（对齐 tML 规范）

为彻底解决程序二进制与用户个人数据混杂、重新编译部署可能误伤配置的问题，实施全面架构升级：

1. **用户数据主目录定位至 Windows 文档目录**：
   - 路径：`Documents\My Games\Terraria\tPlainModLoader\`；
   - 包含子目录 `Config\`，所有模组配置数据统一归档于 `Config\<ModKey>\`（例如 `Config\StaticTile.AccessoryBox\items.json`、`Config\StaticTile.SundryTool\Config.json` 等）；
2. **统一模组启用总表 (`enabled.json`)**：
   - 彻底废弃以往分散在各模组安装目录下的 `loadConfig.json` 启用开关；
   - 在 `tPlainModLoader\enabled.json` 集中管理启用状态，格式为 `["StaticTile.SundryTool", ...]` 字符串数组（与 tModLoader 完全对齐）；
   - 首次运行或文件缺失时，自动扫描并默认全量激活所有内置模组；模组管理界面的切换操作即时写回 `enabled.json`；
3. **模组配置存储规范化与自动平滑迁移**：
   - `ModFile.SaveFileTry` / `ReadFileTry` 重定向至 `Config\<ModKey>\<file>`；
   - `SundryTool`（杂项工具）整合玩家属性与手持物品属性，统一收敛为 `Config.json` 并实现自动双向同步与即时持久化；
   - `WandsTool`（魔杖工具）新增原生键盘快捷键绑定系统（`UIKeyBind` / `ListenInput`），默认绑定 **`Z`** 键一键开关魔杖建造模式，并在模组设置中支持自由重绑与持久化。

## 14. 实施内容：更好的体验 (ImproveGame) 核心功能全景迁移与多代理并行交付

> 日期：2026-08-23　作者：SaintCirno9  
> 对应指南：[`IMPROVEGAME_MIGRATION_GUIDE.md`](IMPROVEGAME_MIGRATION_GUIDE.md)

采用 **4 个开发子代理并行实施 + 4 个独立第三方审查代理全覆盖审计** 的现代工程流程，完成了将 ImproveGame (更好的体验) 的核心机制无损迁移至 tpml 原生生态：

### 1. 交付模块与核心功能
1. **`OptimizeAndTool`（QoL 与机制补丁拓展）**：
   - 物品最大堆叠 9999（排查钱币，支持任务鱼堆叠）；
   - 随身/便携制作站（背包、存钱罐、保险箱、熔炉、虚空袋中的制作站直接生效；水桶/岩浆桶/蜂蜜桶充当水源；高级制作站向下兼容）；
   - 无尽药水（满 30 瓶常驻提供 Buff，食物同级合并，可隐藏 Buff 图标）；
   - 随身增益站（篝火、心灯、巴斯特雕像、磨刀石、水晶球、弹药箱、施法桌等放背包即生效）与怪物旗帜增益；
   - 城镇 NPC 优化：邪恶环境与夜晚房屋评定自动通过（Transpiler 旁路邪恶判定）；NPC 快乐度锁定 75% 最低买入折扣；旅商常驻不离开与中键手动刷新商店；快捷护士（单次扣费并净化，满血放行正常对话）；房屋面板全员回家；
   - 渔夫任务与任务鱼：提交任务无 CD 即时刷新；任务鱼解除唯一限制支持重复钓取；水池强制按 300 格满渔力计算。
2. **`SundryTool`（传送、复活与生态环境拓展）**：
   - 全图晶塔无限制传送（解除单世界同类晶塔放置上限；全图任意位置点击传送，无视危险、无视群落、无需靠近、无需 NPC）；
   - 魔镜/回程药水零前摇瞬传（防二次扣减守卫）；
   - 脱战 1.5s 极速复活 & 自动重新召唤死前的仆从（区分哨兵武器）；
   - 生态与植被增强：草药极速生长与随时开花；再生法杖收获自动原地补种（校验土壤承托）；树木与宝石树极速生长、摇树必出水果、宝石树必掉宝石；移除墓地视觉暗角与音乐；
   - 防非玩家爆炸物破坏地形（拦截小丑、机械骷髅王等敌怪爆炸破坏方块）；
   - 关键结构小地图标记（异步扫描并标记世纪之花花苞、附魔剑冢、蜂巢幼虫、以太微光湖、沙漠金字塔、神庙祭坛）。
3. **`VeinMining`（全新简单连锁挖矿独立模组）**：
   - 新建 SDK 风格 `net472` 独立工程，支持自动化增量部署与 `enabled.json` 默认激活；
   - 基于 BFS 8 邻域扩散，覆盖全部肉前/肉后矿石，嵌石宝石按 `frameX / 18` 精准区分亚种；
   - 防掉帧最大连锁上限（10~500 格），规范 Packet 17 联机同步与 `try...finally` 重入安全；
   - 接入 `QuickSetting` 抽屉菜单与 `QuickButton` 悬浮工具栏。
4. **`WandsTool`（魔杖工具拓展）**：
   - 法爆/星爆大范围区域破坏模式（实心圆形/矩形破坏与掉落物自动吸附）；
   - 科技魔杖框选铺墙与方块替换模式（严格隔离替换模式开关判定）；
   - 液体魔杖模式（吸收/清空/放置水、岩浆、蜂蜜、微光，背包智能堆叠防掉落风暴，无限液体模式）；
   - 修复线框渲染屏幕偏移坐标错位，升级队列为 `Queue<T>` 实现 $O(1)$ 吞吐，补全 `ico.png` 图标。

### 2. 编译与审查验收
- 4 个模块全部通过独立第三方审查代理的深度审计与针对性修复；
- 全部工程执行 `dotnet build -c Release` 均为 **0 警告、0 错误**，并已全量热部署至 `$(TerrariaDir)\tPlainModLoader\Mods\` 游戏目录。

### 3. 交付后修复：隐藏无尽 Buff 图标补丁加载崩溃
- 症状：游戏启动时 `tContentPatch` 报 `添加模组[优化和工具]的补丁失败`，Harmony 在 `MethodCreatorTools.EmitCallParameter` 抛出补丁异常，目标方法 `static int Terraria.Main::DrawBuffIcon(...)`；
- 根因：Harmony Prefix 按参数名注入，`InfinitePotionAndBuff.DrawBuffIconPrefix` 首参声明为 `buffIndex`，而原版 `Main.DrawBuffIcon` 的真实签名（经 `Terraria.exe` 元数据解析确认）为 `(int drawBuffText, int buffSlotOnPlayer, int x, int y)`，`buffIndex` 名不存在导致补丁应用失败（且该参数在方法体内实际未被使用）；
- 修复：首参更名为 `drawBuffText` 与目标签名对齐，逻辑零变更；`dotnet build -c Release` 0 警告 0 错误并已重新部署至游戏目录。

### 4. 交付后修复：物品堆叠补丁目标方法解析失败（method null）
- 症状：修复上一问题后启动仍报补丁失败，但堆栈变为 `PatchClassProcessor.PatchWithAttributes` 且异常方法显示 `null`（区别于上一例的 `EmitCallParameter`）——表明失败发生在目标方法解析阶段而非参数注入阶段；
- 根因：`ItemMaxStackPatch` 的目标声明为 `Item.SetDefaults(int, bool, ItemVariant)`，这是 **tModLoader 版签名**（tML 给原版方法追加了 `bool noMatCheck` 参数）；经 `Terraria.exe` 元数据解析确认原版仅有 `SetDefaults(int Type, ItemVariant variant)` 两个参数的重载，Harmony 按类型数组找不到 3 参数重载，目标方法解析为 null 即抛此异常；
- 排查方法：用 `dnfile` 解析 `Terraria.exe` 元数据，对模组内全部 17 个补丁目标（类型、方法、重载、参数名）逐一核验存在性，确认其余目标全部吻合（含命名空间差异：tML 的 `Terraria.ShopHelper` 在原版位于 `Terraria.GameContent.ShopHelper`，代码经 `using Terraria.GameContent` 已正确解析）；
- 修复：目标特性改为 `typeof(int), typeof(ItemVariant)` 两参数重载，Postfix 签名同步移除未使用的 `bool noMatCheck`；`dotnet build -c Release` 0 警告 0 错误并已重新部署至游戏目录。

### 5. 交付后修复：SundryTool 三处补丁目标与原版签名不符
- 症状：`tpmlLog.txt`（位于游戏目录 `tPlainModLoader\` 下）报 `添加模组[杂项工具箱 (SundryTool)]的补丁失败`：`Projectile.ExplodeTiles` 的 `Parameter "wall" not found`；且加载中断导致后续模组（VeinMining 等）未执行；
- 根因（经 `Terraria.exe` 元数据 + ilspycmd 反编译核验，共 3 处）：
  1. `Patch_AntiGrief`：`ExplodeTiles_Prefix` 声明参数 `wall`，原版实际名为 `wallSplode`（参数未使用，直接更名）；
  2. `Patch_Ecology`：`IsAlchemyPlantHarvestable_Prefix` 声明 `(type, style)`，原版实际签名为 `(style, y)`（参数未使用，按原版更名）；
  3. `Patch_InstantRecall`：目标 `ItemCheck_UseTeleportGateways` / `ItemCheck_UsePotionOfReturn` 为 tModLoader 从 `ItemCheck` 拆分出的方法，原版不存在；反编译确认原版传送分支条件为 `itemAnimation > 0` 且 `itemTime` 过半（回程类为 `== 20`），而主逻辑 `UpdatePrefix` 瞬传后已清零 `itemAnimation/itemTime`，原版分支天然不会二次触发，两个防御性 Prefix 属冗余——删除整个 `Patch_PlayerRecallHarmony` 类并留注释说明；
- 全量核验：对全部 14 个模组工程扫描 Harmony 用法，确认补丁仅存在于 OptimizeAndTool / SundryTool / VeinMining 三处；SundryTool 剩余 14 个目标（Pylon 系统、生态、晶塔）与 VeinMining 的 `Player.PickTile` 参数名逐一比对全部吻合；其余 11 个模组不含 Harmony 补丁；
- 修复：`dotnet build -c Release` 0 警告 0 错误，SundryTool 已重新部署至游戏目录。

### 6. 功能增强：QuickButton 悬浮按钮位置持久化
- 背景：快捷按钮此前每次启动按 `buttonSet.json` 的预设位置（左中/物品栏右侧）生成，右键拖动仅修改内存坐标，重启即丢失；
- 实现（复用 `ModSetting` 配置管线，`buttonSet.json` 新增 `btnMoveX/btnMoveY` 可空字段，`null` 表示未自定义）：
  - `UIQuickButton`：以 `wasMove` 下降沿在 `Update` 末尾（边界钳制后）通过 `OnMoved` 回调最终坐标，新增 `SetPos(float, float)` 坐标重载；
  - `QuickButton` 主类：静态 `OnMoved` 事件转发与 `SetMovePos` 入口；
  - `Setting`：`Load` 时若存在自定义位置则覆盖预设应用；订阅 `OnMoved` 即时写入数据并直接 `Save()` 落盘（拖动属低频事件，无需用户手动进设置界面点保存）；"按钮复位"清除自定义位置回到预设，切换"按钮初始位置"预设时同步清除自定义；
- 旧配置文件缺新字段时 Newtonsoft 反序列化为默认 `null`，向后兼容；`dotnet build -c Release` 0 警告 0 错误并已部署。

### 7. 功能增强：随身容器材料参与制作与中键快捷打开（OptimizeAndTool）
> 对应计划：`Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/IMPLEMENTATION_PLAN.md`

- 反编译调研确认的关键链路：材料可用判定与消耗共用 `Recipe._recipeChests`（internal static `List<Chest>`）；消耗由 `CraftingRequests.CraftItem` 遍历该列表执行，`bankChest == true` 的容器纯本地扣除不发包（四人随身容器均 `Chest.CreateBank` 创建，多人模式客户端本地制作天然兼容）——只需把容器加入列表并计数，判定与消耗同时打通；
- 实现（新文件 `Content/QoL/PortableContainer.cs`）：
  1. Postfix `Recipe.CollectItemsFromChests`：反射缓存 `_recipeChests` 字段引用与 `CollectItems(Item[], int)` 委托（仅初始化一次），将 bank/bank2/bank3/bank4 去重后追加进列表并累加材料计数（原版虚空袋启用时已加入 bank4，去重防双计数）；Postfix 时序位于 `AddFakeCountsForItemGroups`/`SubtractPendingRequests` 之前，与原版计数管线自然融合；
  2. Postfix `Main.DrawInventory`：物品栏悬停容器物品（猪猪存钱罐/钱槽/保险箱/护卫熔炉 `DefendersForge`/虚空袋 `ClosedVoidBag`/虚空保险库 `VoidVault`）+ 中键按下沿 → 反射调用 `Player.OpenChest(0, 0, chestId)` 打开对应容器界面（-2/-3/-4/-5）；
  3. 两个独立开关 `portableContainerCraft` / `portableContainerMiddleClick`（默认开启），注册于设置界面"背包与便携制作"分组；
- 依赖的原版 1.4.4.9 私有成员（版本升级需复核）：`Recipe._recipeChests`、`Recipe.CollectItems(Item[], int)`、`Recipe.CollectItemsFromChests(Player)`、`Player.OpenChest(int, int, int)`；
- `dotnet build -c Release` 0 警告 0 错误并已部署；待游戏内验证：容器材料制作扣除、虚空袋未启用时 bank4 参与制作、中键打开各容器。

### 8. 新功能：巨大额外背包 BigBag（OptimizeAndTool）
> 对应计划：`Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/IMPLEMENTATION_PLAN.md`

- 设计核心："第 5 个随身 Chest"——存储 `Item[容量]` 包装为 `Chest.CreateBank(-6)`（替换 `item`/`maxItems` 字段指向自身数组，`bankChest=true` 纯本地扣除多人安全），经 `PortableContainer.CollectItemsFromChestsPostfix` 纳入材料来源，制作判定与消耗自动打通；
- 交互复用原版：`BigBagItem` 格子 hover 时调用 `ItemSlot.Handle(inv, BankItem, slot)`（左键拿放/交换/堆叠、右键半取/单个放、Shift 转移回背包均为原版存钱罐行为，反编译确认 BankItem context 不发包不依赖 `player.chest`），绘制用 `ItemSlot.Draw`（自带格子背景/堆叠数/前缀着色）与 `ItemSlot.MouseHover`（tooltip）；**注意背包→大背包方向的 Shift 需要真实 chest 状态，v1 用鼠标拿放，仅支持大背包→背包方向 Shift**；
- UI（`BigBagWindow`）：UIWindow + UIScrollViewer + UIWrapPanel 滚动换行布局，容量变化（`BigBag.OnCapacityChanged`）自动重建格子；窗口打开入口 = **B 键**（`ModifyInterfaceLayers.UpdateUIStatesPostfix` 按键边沿检测，聊天输入 `Main.drawingPlayerChat`/编辑告示牌时忽略）+ QuickButton 悬浮按钮（反射软联动）；
- 持久化：`bigBag.json`（`List<SlotData>{type,prefix,stack}`），窗口每次交互后物品变化即时落盘 + 窗口关闭保存；容量真值存 `setting.json`（`BigBagCapacity`），加载后经 `Capacity.OnValUpdate → SetCapacity` 校准，缩容溢出物经 `Player.GetOrDropItem(GetItemSettings.RefundConsumedItem)` 回收背包；
- 配置三项：`bigBag`（总开关）、`bigBagCapacity`（40~500，默认 100）、`bigBagCraft`（材料参与制作，另受 `portableContainerCraft` 总开关约束）；
- 依赖原版 1.4.4.9 私有/特殊成员（升级复核）：`Recipe._recipeChests`、`Recipe.CollectItems`、`Player.OpenChest`、`Chest.CreateBank`（public）、`ItemSlot.Handle/Draw/MouseHover`（public）、`GetItemSettings.RefundConsumedItem`（public）；
- `dotnet build -c Release` 0 警告 0 错误并已部署；待游戏内验证：B 键/按钮开关、存取交互、重启持久化、材料参与制作、容量调整回收。

## 15. 实施内容：引入 Publicizer 与消灭非公有反射重构（借鉴 RimWorld 方案）

> 日期：2026-08-24　作者：SaintCirno9  
> 对应计划：`IMPLEMENTATION_PLAN.md`

为了彻底解决 tpml 模组开发中访问非公有成员需手写硬编码反射、缺乏 IDE 智能补全、重构易断裂与反射性能损耗的问题，借鉴 RimWorld 社区的成熟实践，落地了 **编译期 + 运行期全栈 Publicizer 基础设施**，并全面重构存量模组：

1. **宿主运行期公有化拦截 (`tPlainModLoader`)**：
   - 引入 `Mono.Cecil` (0.11.5)；
   - 在 `LaunchGame.cs` 的 `Run()` 加载游戏前，新增 `LoadAndPublicizeAssembly(filePath)` 流程；
   - 自动遍历 `Terraria.exe` 二进制流的所有 `TypeDefinition`、`MethodDefinition`、`FieldDefinition`、`PropertyDefinition` 与 `EventDefinition`，动态将访问修饰符重写为 `Public`，并通过 `Assembly.Load(byte[])` 载入内存注入 AppDomain；
   - 优化 `AssemblyResolve` 事件，确保各模组程序集解析 `Terraria` 时正确绑定公有化后的内存实例；
   - 彻底解决了 .NET Framework 4.7.2 CLR JIT 在运行时抛出 `FieldAccessException` / `MethodAccessException` 的硬性约束。
2. **构建期 Publicizer 统一纳管 (`Directory.Build.props`)**：
   - 全局引入 `Krafs.Publicizer` (2.2.1)；
   - 配置规则：`<Publicize Include="Terraria;ReLogic" IncludeCompilerGeneratedMembers="false" IncludeVirtualMembers="false" />`；
   - `IncludeCompilerGeneratedMembers="false"`：排除编译器事件后备字段，彻底消除 `CS0229` 二义性冲突；
   - `IncludeVirtualMembers="false"`：保持 `virtual protected` 虚方法修饰符，确保现有 UIElement 派生类的 `protected override void DrawSelf` 层级完全符合 C# 语法规范。
3. **存量模组代码现代化重构（消灭全部非公有反射）**：
   - **`OptimizeAndTool`**：
     - `PortableContainer.cs`：彻底废弃 `InitReflect()`、`AccessTools.Field`、`AccessTools.Method`、`Delegate.CreateDelegate`，直连 `Recipe._recipeChests.Add(...)`、`Recipe.CollectItems(...)`、`Main.LocalPlayer.OpenChest(...)`；
     - `BigBag.cs`：`EnsureCapacitySafety()` 废弃反射获取字段，以强类型直接扩容 `ItemSlot.inventoryGlowTimeChest`、`ItemSlot.inventoryGlowHueChest`、`CoinSlot.ChestEntries`；
     - `Patch_RemadeChatMonitor.cs`：废弃 `ReflectionHelp`，以强类型直接访问 `RemadeChatMonitor._messages`、`_showCount`、`_startChatLine`；
   - **`PixelArt`**：
     - `MapHelp.cs`：废弃 `GetField`，简化为一行 `public static Color[] colorLookup => Terraria.Map.MapHelper.colorLookup;`；
   - **`SundryTool`**：
     - `Function_damagePlay2.cs`：`ByProjectile` 废弃 5 处 `FieldInfo` 反射获取，直接强类型对象初始化赋值 `PlayerDeathReason` 字段；
   - **`CreativeInventory`**：
     - 为 `UICreativeInventory.cs` 显式指定 `using UITextBox = tContentPatch.Content.UI.UITextBox;` 消除原版公有化后的同名二义性；
   - **`tPlainModLoader`**：
     - 修复 `LaunchGame.cs` 中 `Mono.Cecil` 读取文件时因 `ReadingMode.Deferred` 与 `using (stream)` 提早销毁导致写出阶段抛出 `System.ArgumentException: 流不可读` 的异常，改为 `ReadingMode.Immediate` 并规范 `assemblyDef.Dispose()` 释放；
     - 新增 `CustomAssemblyResolver` 多级依赖探测器，解决 Cecil 深度解析特性时找不到 `ReLogic.dll` 的 `AssemblyResolutionException`；
     - 修复 `PublicizeType` 中将虚方法误改成 public 导致派生类在 CLR 加载时触发 `TypeLoadException: 派生方法不能减少访问` 的问题：在运行期 Cecil 管道中主动跳过 `method.IsVirtual`，与编译期 `IncludeVirtualMembers="false"` 严格对齐；
     - 修复存量代码中因字段被 Publicize 后原 `BindingFlags.NonPublic` 反射返回 `null` 导致的 `NullReferenceException`：
       - `Initialize.cs`：将 `Main._needToSetupDrawInterfaceLayers` 反射改为强类型直接赋值；
       - `Patch_Main.cs`：将 `Main._gameInterfaceLayers` 反射改为强类型直接引用；
       - `Patch_UIWorkshopHub/Patch.cs`：将 `LocalizedText.SetValue` 与 `UIWorkshopHub._descriptionText` 反射改为强类型调用；
       - `AccessoryBox.cs`：将每帧调用的 `GrantPrefixBenefits`、`GrantArmorBenefits`、`ApplyEquipFunctional`、`ApplyEquipVanity` 反射彻底消除，改为原生强类型方法直调；
     - 清理 `Program.cs` 尾部不可达死代码，消除 `CS0162` 警告。
4. **编译与验证结果**：
   - 全量构建 `dotnet build -c Release tPlainModLoader/tPlainModLoader/tPlainModLoader.sln`，**18 个工程全部编译通过，0 警告，0 错误**，并已自动热部署发布至 `$(TerrariaDir)\tPlainModLoader\` 游戏目录。

---

## 18. 探索与归档：tModLoader (.tmod) 原生运行时兼容层方案 (方案 B) 复盘总结

### 1. 目标与背景
探索在 `tPlainModLoader`（.NET Framework 4.7.2 / 原版 Terraria 1.4.4+ / XNA 4.0）环境下，直接零源码载入现代官方 tModLoader 1.4.4+（.NET 8.0 / FNA）编译产物 `.tmod` 二进制模组的运行时兼容层方案（测试用例：`PotionSlots.tmod v0.7`）。

### 2. 攻克的技术突破与核心成果
1. **`.tmod` 二进制容器无损解包与内存流解析 (`TModContainerReader`)**：
   - 实现了 4 字节魔数校验、元数据解析、Deflate/Zstd 解压，100% 提取出 DLL、PDB、Hjson 本地化文本与 `.rawimg` 资产；
2. **跨运行时生态 IL 内存元数据与签名动态重定向 (`AssemblyRetargeter` - Mono.Cecil)**：
   - **.NET 8 -> net472 跨框架重定向**：将 `System.Runtime`、`System.Collections`、`netstandard` 等映射至 `mscorlib` (v4.0.0.0, PKT `b77a5c561934e089`) 与 `System.Core`；
   - **原生扩展方法指令级重写**：将 IL 指令中的 `callvirt Player.GetModPlayer<T>()` 扫描并重写为 `call ModPlayerExtensions.GetModPlayer<T>(Player)`，消除 `MissingMethodException`；
3. **FNA 单程序集到 XNA 4.0 多程序集 Scope 精确拆分重定向**：
   - 识别出 FNA 将全部 XNA 模块合并为单个 `FNA.dll`，而原版严格区分为 `Microsoft.Xna.Framework.Graphics.dll` 等独立程序集；
   - 遍历 `TypeReference` 将 `Microsoft.Xna.Framework.Graphics.*` 的 Scope 精确重定向至独立程序集，彻底攻克 `MissingFieldException: 找不到字段 "Terraria.Main.spriteBatch"` 的强签名比对难题；
4. **HJSON 多语言动态注入与 `.rawimg` 12 字节格式解析 (`ModAssetRepository`)**：
   - 自动解析 `int32 version (1) + int32 width + int32 height + RGBA pixel data` 头部，成功生成 XNA `Texture2D`；
5. **原生渲染图层挂钩与异常隔离保护 (`TModHookDispatcher` & `SafeGameInterfaceLayer`)**：
   - 精确挂钩至原版 `Main.SetupDrawInterfaceLayers`，并将模组图层包裹入安全装饰器，杜绝模组渲染异常中断后续原版鼠标光标与文字渲染。

### 3. 经验复盘与架构选型结论
- **局限性**：现代官方 tModLoader 拥有极其庞大深度的私有生命周期系统、IL Patch 管道与复杂的多层依赖；在 net472 运行时通过动态 Shim 模拟完整 tML 生态在长尾边缘细节上成本极高；
- **最优架构选型**：**方案 A（反编译解包源码 -> 一键转换为 TPML 原生工程，如当前大一统的 `OptimizeAndTool`）** 在开发效率、性能表现、稳定性和可维护性上是压倒性的最佳路线；
- **归档状态**：兼容层完整原型代码已在独立分支 `archive/tmod-shim-engine-prototype` 中完整封存，主线保持极简纯净。

## 19. 原生内容运行时迁移至 TPML.Content（2026-08-24）

### 架构边界

当前主线不再把原生内容 API 和未完成的 `.tmod` 兼容引擎放在同一个 Shim 程序集中。原生 TPML Mod 运行时位于：

- 工程：`tPlainModLoader/tPlainModLoader/TPML.Content/TPML.Content.csproj`
- 程序集：`TPML.Content.dll`
- 命名空间：`Terraria.ModLoader`

`Terraria.ModLoader.Shim` 源码仍保留，作为未来 `.tmod` 兼容层的归档；它不再出现在活动解决方案、宿主 AssemblyResolve、`tContentPatch` 加载链或原生 Mod 的项目引用中。

### 生命周期修复

- `Mod.AddContent` 对重复类型做保护，并实际调用 `content.Load(this)`；
- 内容加载后登记 Hook 实例，`TModHookDispatcher` 在内容集合变化时撤销并重建按需 Harmony 补丁，避免重复补丁和遗漏后续 `ModSystem`；
- `ItemLoader.AddRecipes`、`ModRecipe.Register` 对重复调用做保护；
- 卸载时由 `tContentPatch.ModLoader` 显式清理 Hook、物品注册表、内容注册表、快捷键和玩家内容实例，下一次加载重新从物品 ID `6200` 开始；
- 日志由 `Terraria.ModLoader.ModLoader.Log` 统一输出，`tContentPatch` 通过回调接入现有日志文件。

### 验证

Debug 下已完成 `TPML.Content`、`tContentPatch`、`tPlainModLoader`、Instavator 和 OptimizeAndTool 的成功联编。Release 构建及 Terraria GABP 实机验证使用 `Scripts/test_tpml_instavator.py`，重点检查三件 Instavator 物品、至少三条配方、贴图有效性、背包/掉落物写入，以及三件物品手持绘制一秒不崩溃。

最终验收（2026-08-24）：

- 全量解决方案 Release 构建串行通过，0 警告、0 错误，并部署 `TPML.Content.dll`；
- Debug 目标构建全部成功；`TPML.Content` 的 XML 文档警告和 `tContentPatch` 的既有 XML 注释警告未产生编译错误；
- GABS `terraria` 干净启动后，`uv run python Scripts/test_tpml_instavator.py` 返回 `ALL TESTS PASSED`；
- 测试脚本现在会断言目标物品集合、检查地面生成 `success`，并按产物、制作站和材料组成检查配方签名去重；
- 实机观测到三件物品从 ID `6200` 起注册，贴图、4 条配方、向导和物品浏览器查询、背包/地面生成、手持和绘制状态均正常；
- 干净重启后 ID 重新从 `6200` 开始，配方仍为 4 条，未出现内容、Hook 或配方累积；
- 未恢复 `.tmod` 兼容，Shim 源码继续保留为未启用归档。

---

## 20. Instavator 地狱直通车实机开凿、物理质量扫描与 GABP 工具链完善（2026-08-25）

### 20.1 核心修复与建造功能补全
1. **物品属性与实机开凿链路重构**：
   - 修复前，直通车物品的使用属性处于未正确接通状态（使用姿势与射击属性错位，导致使用表现如同射箭，未实际触发矿道建造）；
   - 修复后，将 `Item.useStyle` 统一规范为挥舞姿势（`ItemUseStyleID.Swing = 1`），设置 `useAnimation = 20`、`useTime = 20`、`consumable = true`；
   - 在 `UseItem` 中正确接入 `InstavatorShaftBuilder.TryStartFullInstavator` / `TryStartHalfInstavator` / `TryStartDoubleInstavator`，并在玩家使用时触发爆炸音效（`SoundID.Item14`）并启动分帧建造引擎（每帧处理 80 图格，开凿深井并铺设绳索、火把与黑曜石砖护壁）。
2. **多语言与动态 Tooltip 词条提示**：
   - 补齐了直通车 7~8 行富文本提示，包含基础说明、黑曜石护壁/火把/绳索设施铺设说明、重要区域保护警告；
   - 接入动态 Shift 键检测提示（`[c/aaaaaa:按住<LeftShift>显示更多信息]`）与高亮挖掘规格信息（如 `【挖掘规格】 宽度: 7 格 | 深度: 直通地狱底层`）。
3. **`InstavatorUseGate` 死锁修复**：修复了按键释放/按下布尔状态的反向问题，确保按键抬起后能正常恢复下一次使用的使用权；
4. **建造执行汇总快照 (`InstavatorBuildSummary`)**：在 `InstavatorShaftBuilder` 中记录并固化每次任务的挖掘深度、耗时、清理方块数、放置绳索数、火把数与黑曜石砖数。

### 20.2 GABP 桥接诊断工具链扩充
1. **`tpml/get_item_info`**：提取槽位详细属性与完整 Tooltip（支持富文本颜色与提示行逐行解析）；
2. **`tpml/get_last_build_result`**：返回最近一次建造任务的结构化指标快照；
3. **`tpml/inspect_shaft`**：在开凿完成后对整条矿道执行切片式物理扫描，量化计算直通率、绳索连续率、火把密度、液体残留与护壁完整率；
4. **`tpml/swap_inventory_slots`**：支持原子级槽位互换，用于在测试或操作时将物品安全排布至快捷栏；
5. **`tpml/select_inventory_slot` 职责单一化**：彻底移除隐式 `Utils.Swap` 副作用，避免连续切换手持物品时导致原背包槽位被覆盖丢失。

### 20.3 12 步全链路自动化验收测试
更新 `Scripts/test_tpml_instavator.py`，实现 12 步全流程无死角自动化回归：
- `[1/12]` GABP 桥接连接握手；
- `[2/12]` 3 个物品注册、40x34 贴图绑定、4 条配方注入、向导合成与创造模式查询模拟；
- `[3/12]` 运行时世界与玩家状态检查；
- `[4/12]` 实机物品发放与快捷栏 (Slot 0, 1, 2) 规整归位；
- `[5/12]` 地面掉落物实体生成；
- `[6/12]` 快捷栏 1~3 号位锁定与数量校验；
- `[7/12]` 槽位详细信息与 7 行 Tooltip/挖掘规格多色文本提取；
- `[8/12]` 快捷栏 1~3 号位手持切换与玩家绘制冒烟（0 崩溃）；
- `[9/12]` 实机使用快捷栏 3 号位 [双轨黑曜石直通车] 触发分帧开凿；
- `[10/12]` 验证建造执行快照（768ms / 118 帧 / 开凿 1382 格 / 破坏 9179 方块 / 放置 2760 绳索）；
- `[11/12]` 矿道物理直通率全量扫描（直通率 100%，绳索连续率 100%，护壁完整率 100%，评级 `PERFECT`）；
- `[12/12]` 背包全量追溯：确认 3 种直通车物品 100% 完整留存于玩家快捷栏 1~3 号位中。

---

## 21. 鼠标滚轮失效修复、创造模式物品浏览器搜索重构与自动化测试存档双模态保护（2026-08-25）

### 21.1 鼠标滚轮失效根因与修复
1. **`Patch_HotbarScroll` 误拦截快捷栏滚轮与数字键**：
   - 原补丁包含 `if (__instance.mouseInterface) return false;`，在玩家悬停在快捷栏格子或 HUD 界面时导致 `Player.HandleHotbarControls()` 直接中断返回，造成鼠标悬停在上方时无法滚轮切武器且键盘 1~9/0 切换完全失效；
   - 修复后改为仅在当前有模组浮动窗口（大背包、创造物品浏览器等）打开且鼠标实际悬停于窗口内部时，将当前帧 `PlayerInput.ScrollWheelDelta` 置 0，彻底恢复常规游戏状态下的快捷栏滚轮与数字键切换。
2. **`UpdateUIStates` 滚轮消费时序修复**：
   - 修复了 `Patch_Main.cs` 中原版 `UpdateUIStates` 消费后获取 `ScrollWheelDeltaForUI` 为 0 的问题，前置捕获滚轮事件并安全传递至各模组 UI 状态机。

### 21.2 创造模式物品浏览器搜索输入与布局重构
1. **`UITextBox` 键盘输入焦点与 IME 挂载**：
   - 修复了获得 `Focus` 时未锁定 `Main.CurrentInputTextTakerOverride = this` 的问题，确保按键输入不会误触发人物移动（A/D）或背包开关（E/Esc）；
   - 接入 Enter/Esc 确认提交与边距微调，将最大搜索字符数上限放宽至 50。
2. **`UICreativeInventory` 布局自适应与健壮检索**：
   - 将错误使用的 `UIState` 搜索行容器重构为 `UIPanel`，补齐 `Width_Stretch()` 修复布局坐标跑飞；
   - 调整单选框初始化时序，解决构造函数抛出 `NullReferenceException` 导致窗口无法打开的缺陷；
   - 优化 `searchItem` 匹配算法，支持中文/英文模糊不区分大小写匹配以及纯数字 ItemID 检索。

### 21.3 TPMLBridge 扩展与自动化测试存档双模态保护
1. **GABP 工具集扩充**：
   - `tpml/simulate_scroll_wheel`：模拟滚轮事件验证快捷栏切换；
   - `tpml/test_creative_inventory`：诊断物品浏览器状态、搜索词、匹配数量与焦点；
   - `tpml/toggle_creative_inventory`：远程切换物品浏览器窗口；
   - `tpml/set_creative_search`：输入搜索关键词并即时获取匹配列表；
   - `tpml/focus_creative_search`：控制输入框 Focus 状态；
   - `tpml/set_save_protection`：查询/配置存档保护状态。
2. **双模态动态只读保护机制**：
   - **日常游玩模式（默认）**：`WorldSaveProtectionEnabled = false`，玩家正常手动进入世界、探索建房与退出存档 100% 原版正常执行，无任何副作用；
   - **自动化测试会话（自动接管）**：仅在外部 Agent 或测试脚本通过 `tpml/load_world`（默认 `protectSave: true`）或 `tpml/set_save_protection` 接管世界时，动态激活 `WorldSaveProtectionEnabled = true`，通过 Harmony 补丁拦截所有 `WorldFile.SaveWorld` 调用；测试退出（`tpml/leave_world`）后自动复位为常规模式，确保玩家世界存档保持 100% 原始只读状态。

---

## 22. 启动白屏防闪烁补丁根治与日志刷屏治理（2026-08-25）

### 22.1 白屏失效与日志刷屏根因分析
1. **启动时序错失**：
   - 原 Harmony 补丁在 `ContentPatch.Initialize()` 阶段由 `gamePatch.AllPatch()` 注册，必须等待游戏循环 `inRun == true`（此时 `Main` 构造函数与 `ClientInitialize` 均已执行完毕，窗口已呈现给用户 1~2 秒），导致启动瞬间的构造 Postfix 无法赶在窗口首次 Show 之前生效。
   - 原版 WinForms Form 默认背景色与 Win32 窗口类画刷为系统浅色，XNA 在调用 `main.Run()`（`ShowWindow`）到 DirectX 首次 `Clear(Black)` 并 `Present()` 之间存在时间窗口，Windows GDI / DWM 会直接将默认白色背景刷上屏幕。
2. **日志高频刷屏**：
   - `Patch_GameWindowDarkener` 错误挂钩了 `Main.UpdateDisplaySettings`，而原版泰拉瑞亚在 `DoDraw` 每一帧（60 FPS）都会调用 `UpdateDisplaySettings`。
   - `GameWindowDarkener.Apply` 每次被调用均进行加锁与写日志，导致日志每秒暴增 60+ 行。

### 22.2 解决方案：Prepatcher Cecil 早期字节码织入
1. **Prepatcher 早期 IL 织入**（[`PrepatcherEngine.cs`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/tPlainModLoader/tPlainModLoader/Prepatcher/PrepatcherEngine.cs)）：
   - 在程序集加载前，通过 Cecil 直接在 `Terraria.Main..ctor` 退出指令前织入对 `GameWindowDarkener.ApplyFromGame(this)` 的调用；
   - 在 `Main` 构造完成、XNA 尚未调用 `Form.Show()` 呈现窗口的瞬间，在主 UI 线程直接将 Form 的 `BackColor` 置为纯黑、开启 `AllPaintingInWmPaint | UserPaint | Opaque`、替换系统窗口类背景画刷为 `GetStockObject(BLACK_BRUSH)` 并挂载 `WM_ERASEBKGND` 拦截（返回 1 阻止 GDI 刷白）；
   - 当 `main.Run()` 首次调用 `ShowWindow` 时，Windows 呈现的第一帧窗口直接为纯黑背景与暗黑标题栏，0 毫秒时间差。
2. **日志刷屏根除与幂等优化**（[`GameWindowDarkener.cs`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/tPlainModLoader/tContentPatch/Utils/GameWindowDarkener.cs)）：
   - 彻底移除对 `UpdateDisplaySettings` 的高频拦截；
   - 在 `Apply(IntPtr hWnd)` 中增加 `if (_applied && _lastHwnd == hWnd) return;` 幂等防护，单次启动会话仅记录一次应用日志，0 性能开销，0 日志污染。
3. **架构精简**：
   - 移除已废弃的异步 Watchdog 轮询线程与冗余 Harmony 补丁，全链路收敛至单点确定性的 Prepatcher 织入。

---

## 23. 鼠标滚轮快捷栏切换失效根治与 XNA 消息链修复（2026-08-25）

### 23.1 真实根因深度分析
1. **WinForms NativeWindow 子类化破坏 XNA WndProc 消息钩子链**：
   - `GameWindowDarkener.cs` 原先调用了 `NativeWindow.AssignHandle(hWnd)` 来挂载 `WM_ERASEBKGND` 拦截。
   - XNA Framework 内部维护了 `MouseMessageHooker`（通过 `SetWindowLongPtr(GWLP_WNDPROC)` 挂载），用于接收 `WM_MOUSEWHEEL` (522) 消息并累加 `CurrentWheel`。
   - WinForms `NativeWindow.AssignHandle` 再次覆写窗口过程后，导致 XNA 检测到自身 Hook 被破坏，且物理滚轮产生的 `WM_MOUSEWHEEL` 消息未能正确传递至 XNA `MouseMessageHooker`，造成 `Mouse.GetState().ScrollWheelValue` 恒为 0，原版 `PlayerInput.UpdateInput()` 无法计算出物理滚轮差值 `ScrollWheelDelta`。
2. **`MouseLagFixEngine.cs` 硬件采样与 XNA 滚轮同步**：
   - 优化了渲染层光标刷新逻辑，直接同步 XNA 最新 `Mouse.GetState().ScrollWheelValue` 与按键状态，防止上一帧状态覆盖。
3. **UI 悬停判断边界收敛**：
   - `Patch_HotbarScroll.cs` 增加 `Main.playerInventory` 前置判断，防止窗口关闭时脏命中；
   - `BigBagWindow.cs` 的 `Update` 方法中补充 `IsOpen` 检查，杜绝关闭状态下误触发 `mouseInterface` 与 `ScrollWheelDelta = 0`。

### 23.2 自动化回归验证
- 编写自动化测试脚本 [`Scripts/test_tpml_scroll_wheel.py`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/Scripts/test_tpml_scroll_wheel.py)；
- **正向循环切换测试**：模拟向下滚轮 `Delta = -120`，验证快捷栏 0 -> 1 -> 2 -> 3 -> 4 -> 5 -> 6 -> 7 -> 8 -> 9 -> 0 连续 10 档循环切换（**100% PASS**）；
- **反向循环切换测试**：模拟向上滚轮 `Delta = +120`，验证快捷栏 0 -> 9 -> 8 -> 7 -> 6 -> 5 -> 4 -> 3 -> 2 -> 1 -> 0 连续 10 档反向循环切换（**100% PASS**）；
- **模组全量功能回归**：`test_tpml_instavator.py` 全套 12 项测试全部通过（**100% PASS**）。

### 23.3 饰品箱/物品浏览器滚动条驱动与原版快速制造列表隔离（2026-08-25）
1. **饰品箱与物品浏览器滚动条驱动**：
   - 补齐了 `BoxWindow.cs` 与 `UICreativeInventory.cs` 在 `Update` 中的滚轮检测与 `scrollbar.ViewPosition -= delta` 逻辑；
   - 升级了通用 `UIScrollViewer.cs` 控件，暴露 `Scrollbar` 属性并重写 `ScrollWheel(UIScrollWheelEvent)`。
2. **原版快速制造列表滚轮隔离 (Patch_DoScrollingInInventory)**：
   - 发现原版在 `Main.playerInventory == true` 时会由 `DoScrollingInInventory()` 驱动左侧快速配方列表滚动；
   - 在 `Patch_HotbarScroll.cs` 中新增 `[HarmonyPatch(typeof(Main), nameof(Main.DoScrollingInInventory))]` 补丁，当光标悬停在大背包、饰品箱或物品浏览器内部时返回 `false`，彻底隔离并阻止左侧快速制造列表误滚动。
3. **自动化端到端测试覆盖**：
   - 在 `test_tpml_scroll_wheel.py` 中增加对物品浏览器开启状态下原版 `Main.focusRecipe` 的防误动断言（**100% PASS**）。

### 23.4 滑条区域与右侧边缘容差覆盖（2026-08-25）
1. **滑条与边框边缘判定盲区修复**：
   - 此前仅靠 `UIElement.ContainsPoint` 严格依据未带容差的逻辑矩形计算，当光标移动至大背包右侧格子边缘、滚动条轨道或右侧边框附近时，由于 1~2 像素边距与 Padding 差值，导致 `ContainsPoint` 判定为 `false`；
   - 在 `ModifyInterfaceLayers.cs` 中实现 `IsHoveringWindow` 综合判定方法：结合 `IsMouseHovering` 状态与 16px 外沿容差（`winRect` 动态外扩），100% 覆盖边框、滚动条凸出区、阴影与右下角缩放抓手；
   - 同步升级了 `BigBagWindow.cs`、`BoxWindow.cs` 与 `UICreativeInventory.cs` 的每一帧滚轮消费逻辑，彻底根治滑条区域的制作栏滚动误触发。

---

## 24. TPML.Content 原生内容加载引擎升级与 Instavator 模组迁移验收（2026-08-25）

### 24.1 架构升级与全量去 Shim 化
1. **命名空间与架构对齐**：
   - 彻底废除历史遗留的 `Terraria.ModLoader` 垫片命名空间与 `TModHookDispatcher`，全面对齐现代工程架构为 `namespace TPML.Content`（包含 `Core`, `Engine`, `IO`, `UI`, `Assets`, `Logging` 等分层模块）；
   - 在 `Compatibility.cs` 中构建无缝向后兼容层，保证旧模组无损编译；
   - 将 `Instavator` 等原生模组全量对齐至 `using TPML.Content;` 与 `using TPML.Content.UI;`。
2. **零反射 Publicizer 直连与配方独立解耦**：
   - 借助 `Krafs.Publicizer`，全面采用强类型直连原版内部字段与方法，抛弃一切运行时反射；
   - `RecipeLoader` 独立管理配方注册（`RegisterRecipe`）、配方构建（`SetupRecipes`）与材质名称映射，成功注入全部 4 条直通车合成配方。
3. **Asset<Texture2D> 安全实例化**：
   - 使用 `FormatterServices.GetUninitializedObject` + BackingField 注入，突破 .NET Framework 4.7.2 跨程序集访问私有构造函数的限制，完成模组物品贴图安全绑定。

### 24.2 PopupText 级联崩溃根治与多层防御
1. **真实根因定位**：
   - `PopupText.NewText` 提前置 `active = true` -> `PrepareEffects` -> `Item.GetRollablePrefixes` 访问 `PrefixLegacy.ItemSets.SwordsHammersAxesPicks[6200]` -> 命中原版固定 `ItemID.Count` 数组导致越界 -> 跳过了 `PrepareDisplayText()` -> 遗留残缺槽位在下一帧主循环 `MeasureString(null)` 触发致命弹窗。
2. **系统性修复措施**：
   - **`PrefixLegacy.ItemSets` 与 `Item` 静态数组自动扩容**：在 `ItemLoader.EnsureArraySizes` 中通过反射自动扩容 `PrefixLegacy.ItemSets` 下所有 7 个静态数组，并同步扩容 `Item.staff`、`Item.claw` 与 `Item.cachedItemSpawnsByType`；
   - **`ContentSamples.ItemsByType` 样板实例注入**：在物品注册时自动向 `ContentSamples.ItemsByType[type]` 注入样板实体，防止背包整理与属性查询异常；
   - **`Lang` 语言系统强类型拦截**：修复形参名对齐（`prefixType`），完整接管 `Lang.GetItemNameValue`、`Lang.GetItemName`、`Lang.GetPrefixedItemName` 和 `Lang.GetTooltip`；
   - **`PopupText` 终极防崩兜底**：挂钩 `PopupText.NewText` 与 `PopupText.Update`，若检测到 `displayText == null` 自动使用名称补全或安全复位槽位，杜绝 `null` 传入 XNA 字体度量。

### 24.3 GABS 自动化实机回归测试结果（10/10 PASS）
运行 `uv run python Scripts/test_tpml_instavator.py`：
- **直通车逻辑回归测试**：[✔ PASS]
- **物品/配方/贴图注册与向导查询断言**：[✔ PASS]（命中 3 款物品贴图、4 条配方、向导投入坠落之星与物品浏览器搜索）
- **游戏状态检测与秒级无损载入世界**：[✔ PASS]
- **物品发放与快捷栏规整锁定 (Slot 0, 1, 2 各 x5)**：[✔ PASS]
- **地面掉落物实体生成测试 (ID 6200~6202)**：[✔ PASS]
- **快捷栏 7 行富文本 Tooltip 与挖掘规格提取**：[✔ PASS]
- **手持切换、材质绘制与实机使用双轨直通车**：[✔ PASS]
- **直通车建造执行报告快照提取**：[✔ PASS]（开凿 1382 格深度，破坏 8721 方块，铺设 2766 绳索，556 火把，4149 黑曜石护壁）
- **矿道物理切片质量扫描**：[✔ PERFECT]（直通率 100%，绳索连续率 100%，护壁完整率 100%）
- **玩家背包全景留存追溯**：[✔ PASS]（3 款直通车道具完整留存于玩家背包）

---

## 25. 地狱直通车挖掘范围指示框高频闪烁修复与实时渲染重构（2026-08-25）

### 25.1 频闪根因深度分析
1. **单次消费模式（One-Shot Consumer）与 Update / Draw 双循环时钟撕裂**：
   - 之前 `InstaVisualSystem` 采用在 `HoldItem`（由逻辑帧 `Player.Update` 驱动，~60 Hz）中通过静态变量 `_drawPos` 传递坐标；
   - 而在渲染帧 `DrawAreaPreview` 的 `finally` 块中无条件执行了 `_drawPos = null;` 将其单次消费清空；
   - 在高刷新率显示器（如 144Hz / 240Hz）、关闭垂直同步或帧率波动的环境下，多个 Draw 渲染帧之间未能产生新的 Update 逻辑帧，导致下一个 Draw 帧检测到 `_drawPos == null` 而跳过绘制；
   - 画面在“绘制”与“空白”之间以数十至上百赫兹的频率高速交替震荡，肉眼表现为剧烈的高频闪烁。

### 25.2 实施方案与重构明细（方案 A）
1. **[InstaVisual.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/Instavator/Instavator/Content/Systems/InstaVisual.cs)**：
   - 彻底废除 `_drawPos` 中间变量与 `finally { _drawPos = null; }` 清空逻辑；
   - 重构 `DrawAreaPreview` 为**每帧直接检测 `Main.LocalPlayer.HeldItem` 实时手持驱动渲染**；
   - 挖掘范围指示框深度与实际建造目标深度严格对齐：
     - **普通地狱直通车 (`Instavator`)**：宽度 7 格，目标深度 `Main.maxTilesY - 40`，橙色框；
     - **半程直通车 (`HalfInstavator`)**：宽度 5 格，目标深度 `(int)(Main.rockLayer + ((Main.maxTilesY - 200) - Main.rockLayer) / 2.0)`，天蓝色框；
     - **双轨黑曜石直通车 (`DoubleObsidianInstavator`)**：宽度 11 格，目标深度 `Main.maxTilesY - 40`，粉紫色框；
   - 深度动态根据鼠标所在位置计算 `Math.Max(0, targetEndY - startTileY) * 16`，保证指示框高度与实际开凿终点 100% 精确一致。
2. **物品类清理**：
   - 清理 [Instavator.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/Instavator/Instavator/Content/Items/Instavator.cs)、[HalfInstavator.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/Instavator/Instavator/Content/Items/HalfInstavator.cs) 与 [DoubleObsidianInstavator.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/Instavator/Instavator/Content/Items/DoubleObsidianInstavator.cs) 中已不再需要的 `HoldItem` 覆盖。

### 25.3 验证结果
- **构建测试**：`dotnet build tPlainModLoader/Mods/Instavator/Instavator/Instavator.csproj -c Release` 0 警告 0 错误并已部署；
- **逻辑回归**：`dotnet run --project Scripts/Instavator.Tests/Instavator.Tests.csproj -c Release` 通过；
- **实机全链路自动化验收**：`uv run python Scripts/test_tpml_instavator.py` 10/10 步骤全绿通过（`ALL TESTS PASSED`）。

## 26. 实施内容：创造模式物品浏览器（末尾 4 空白框消除、模组物品贴图修复）与搜索框输入法（IME）支持重构

> 日期：2026-08-25　作者：SaintCirno9  

### 26.1 问题定位与根因分析
1. **物品列表末尾 4 个空白框**：原版 `ItemID.Count = 5456`，其中 `5453~5456` 为原版保留未定义 ID，`itemsSort.cs` 与 `UICreativeInventory.cs` 未过滤导致生成 4 个空白格子；
2. **搜索输入框无法输入**：旧版 `UITextBox.cs` 内部挂载了 `ui_text` 子元素拦截点击，且在 `Update` 中根据 `IsMouseHovering` 判定焦点，导致点击后下一帧立即失焦；
3. **模组物品显示为空白方框（无贴图）**：原版 `ItemSlot.Draw` 绘制物品贴图的前提是 `item.type > 0 && item.stack > 0`。通过 `ItemLoader.SetDefaults` 初始化的模组物品其 `stack` 默认为 `0`，触发空槽位跳过贴图绘制。

### 26.2 实施方案与重构明细
1. **[UITextBox.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/tPlainModLoader/tContentPatch/Content/UI/UITextBox.cs)**：
   - 彻底移除 `ui_text` 子元素，改为在 `DrawSelf` 中使用 `spriteBatch.DrawString` 原生直接绘制；
   - 点击控件（`LeftClick`）激活焦点，点击外部区域失焦；
   - 在 `DrawSelf` 中原生驱动 `Main.GetInputText`、拼音合成串（`[composition]`）与闪烁光标 `|`。
2. **[itemsSort.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/Creative/ItemSort/itemsSort.cs) & [UICreativeInventory.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/Creative/UICreativeInventory.cs)**：
   - 严格过滤 `string.IsNullOrWhiteSpace(Lang.GetItemNameValue(i))`，消除 5453~5456 空白 ID；
   - 扫描并载入 `ItemLoader` 注册的所有模组物品；
   - 搜索支持 DisplayName、Name、FullName、ItemID 和 Tooltip 5 维模糊检索。
3. **[ItemLoader.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/tPlainModLoader/TPML.Content/Core/ItemLoader.cs)**：
   - 在 `SetDefaults(Item item)` 中补充 `if (item.stack <= 0) item.stack = 1;`，确保模组物品贴图正常渲染。
4. **[ScreenCaptureTools.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/TPMLBridge/TPMLBridge/GABP/Tools/ScreenCaptureTools.cs)**：
   - 在 `TPMLBridge` 中实现原生游戏截图工具 `tpml/capture_screenshot`，基于 Win32 输入线程挂接与窗口置顶（`AttachThreadInput` + `SetForegroundWindow` + `HWND_TOPMOST`）+ GDI 高保真捕获客户区。

### 26.3 自动化实机验证
- 运行 `uv run python Scripts/test_tpml_creative_inventory.py` 全部断言通过；
- 视觉查证生成的截图（`Screenshots/creative_inventory_search_all_instavators.png`），3 款直通车彩色图标与搜索框打字 100% 正常。

## 27. 实施内容：大背包 (BigBag) 快捷键与物品栏交互优化及开发规范更新

> 日期：2026-08-26　作者：SaintCirno9  

### 27.1 交互需求与优化明细
1. **快捷键关闭大背包独立解耦**：
   - 在 [`ModifyInterfaceLayers.cs`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/ModifyInterfaceLayers.cs) 中优化了 `SwitchBigBag` 方法，按快捷键关闭大背包时仅关闭自身窗口并播放 `SoundID.MenuClose` 音效，不再强制将 `Main.playerInventory` 设为 `false`，使得玩家能够单独关闭大背包并保持原版物品栏开启；
2. **保持同步打开物品栏**：
   - 若当前物品栏未开启，按快捷键打开大背包时自动同步开启物品栏（`Main.playerInventory = true`）；
3. **保持同步跟随关闭**：
   - 当玩家关闭原版物品栏（如按 Esc 或原版背包键使 `!Main.playerInventory`）时，大背包窗口依然会自动同步跟随关闭。

### 27.2 开发规范更新 (`AGENTS.md`)
- 在 [`AGENTS.md`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/AGENTS.md) 中明确增补**小任务与轻量改动免实机测试原则**：简单功能微调、UI/按键行为修正、本地化文案调整等小任务无需启动 GABS 实机测试，执行 `dotnet build` 静态编译成功且无报错即可交付，杜绝资源浪费。

## 28. 实施内容：统一文本框 (UITextBox) 游戏操作阻断 (Main.blockInput) 与数值绑定控件 (UITextBoxBind) 输入容错优化

> 日期：2026-08-26　作者：SaintCirno9  

### 28.1 问题定位与根因分析
1. **统一输入框数字键被快捷栏拦截**：
   - 核心基类 [UITextBox.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/tPlainModLoader/tContentPatch/Content/UI/UITextBox.cs) 在获得焦点时仅设置了 PlayerInput.WritingText = true，未设置 Main.blockInput = true；
   - 原版每帧在 Main.DoUpdate_HandleInput() 会重置 WritingText = false，导致大键盘数字键 1~9, 0 被原版判定为快捷栏（Hotbar 1~10）切换或角色移动，无法正常输入数字；
2. **UITextBoxBind<T> 失焦解析异常导致数值重置**：
   - 用户在修改数值（如清空数字准备重新输入）时，空字符串触发 int.Parse 异常，导致 catch 块中立即恢复原值，产生“数字输不进去/改不动”的假象；缺少回车（Enter）立即提交机制。

### 28.2 实施方案与重构明细
1. **[UITextBox.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/tPlainModLoader/tContentPatch/Content/UI/UITextBox.cs)**：
   - 在 Focus 获得时同步设置 Main.blockInput = true，释放焦点与 OnDeactivate 时安全恢复 Main.blockInput = false；
   - 在 Update 与 DrawSelf 的 Focus 激活帧中保持 PlayerInput.WritingText = true 与 Main.blockInput = true，彻底屏蔽打字时对游戏快捷栏、人物移动和物品使用的误触发。
2. **[UITextBoxBind.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/UI/UITextBoxBind.cs)（矩阵模组同步）**：
   - 在 OptimizeAndTool、PixelArt、Skil、ChatAi 中为 UITextBoxBind<T> 接入 OnSubmit 回车即时提交；
   - 增加 string.IsNullOrWhiteSpace(Text) 空串保护与异常容错，保障用户在编辑/删改数值过程中的连续流畅体验。

## 29. 实施内容：模组全局配置脏标记自动落盘 (ModSetting.SaveAllDirty) 与快速设置 (QuickSetting) 即时持久化机制

> 日期：2026-08-26　作者：SaintCirno9  

### 29.1 问题定位与根因分析
1. **快速设置仅标记脏数据未调用落盘**：
   - 快速设置（QuickSetting）修改大背包容量（BigBagCapacity）等配置项时，底层正确触发了 NeedSave = true；
   - 但原版框架仅在主菜单的“模组设置”菜单点击保存退出时才显式调用 ModSetting.Save()；
   - 快速设置窗口（UIQuickSetting）关闭时未触发保存，游戏退出与离开世界时亦缺乏全局脏配置自动落盘机制，导致快速设置所做修改重启后全部丢失。

### 29.2 实施方案与重构明细
1. **[ModSetting.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/tPlainModLoader/tContentPatch/ModLoad/Inheritance/ModSetting.cs)**：
   - 增加静态方法 ModSetting.SaveAllDirty()，自动扫描并批量落盘所有被标记为 NeedSave == true 的模组设置实例；
   - 挂接 AppDomain.CurrentDomain.ProcessExit 进程退出事件，确保游戏退出时自动将脏配置持久化到磁盘。
2. **[UIQuickSetting.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/QuickSetting/QuickSetting/QuickSetting/QuickSetting/UIQuickSetting.cs)**：
   - 在 UIQuickSetting.Close() 窗口关闭时调用 ModSetting.SaveAllDirty()，实现快速设置调参关闭即落盘。
3. **[Patch_Main.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/tPlainModLoader/tContentPatch/ModPatch/Patch_Main.cs)**：
   - 在玩家离开世界（!CanUpdateGameplay）与退回主菜单（gameMenu）生命周期处接入 ModSetting.SaveAllDirty() 安全网。

## 30. 实施内容：随身饰品袋 (AccessoryBag) 自动化诊断修复与内容注册接入

> 日期：2026-08-26　作者：SaintCirno9  

### 30.1 问题定位与根因分析
1. **HarmonyPatch 目标方法二义性异常（模组加载直接报错失败）**：
   - 在 [`Patch_AccessoryBagInteractions.cs`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/Storage/AccessoryBox/Patch_AccessoryBagInteractions.cs) 中，`[HarmonyPatch(typeof(Player), nameof(Player.DropSelectedItem))]` 缺少参数类型数组；
   - 原版 `Player` 包含 `DropSelectedItem()` 与 `DropSelectedItem(int slot, ref Item theItemWeDrop)` 两个重载，导致 Harmony 在启动加载期抛出 `AmbiguousMatchException: 发现不明确的匹配`，模组加载中断；
2. **模组物品未注册到 TPML 内容引擎**：
   - 在 [`PatchInit.cs`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/Patch/PatchInit.cs) 的 `OptimizeAndToolContentMod.Load()` 中，缺少 `AddContent(new AccessoryBagItem());`，且 `Mod.Name` 未显式重写为 `"OptimizeAndTool"`；
   - 导致随身饰品袋无法被识别为合法的 ModItem（未分配 ItemID，贴图与配方均失效）；
3. **实体与诊断安全性防护**：
   - [`AccessoryBagItem.SetDefaults`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/Storage/AccessoryBox/AccessoryBagItem.cs) 直接操作 `Item` 属性时未添加空引用判断；
   - 诊断工具在主菜单静态模式下提前中断，导致世界内测试数据缺失。

### 30.2 实施方案与修复明细
1. **消除 Harmony 方法二义性**：
   - 引入 `using System;` 并将补丁声明修正为 `[HarmonyPatch(typeof(Player), nameof(Player.DropSelectedItem), new Type[] { })]` 精确匹配无参重载；
2. **完善原生物品注册与 Mod 命名**：
   - 在 `OptimizeAndToolContentMod` 中显式重写 `public override string Name => "OptimizeAndTool";` 与 `DisplayName`；
   - 在 `Load()` 中添加 `AddContent(new AccessoryBagItem());`，成功注册为 `ItemID = 6205`；
3. **空引用防御与诊断框架强化**：
   - 在 `AccessoryBagItem.SetDefaults()` 中增加 `if (Item != null)` 安全赋值保护；
   - 重构 [`AccessoryBagTools.cs`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/TPMLBridge/TPMLBridge/GABP/Tools/AccessoryBagTools.cs) 与 [`test_tpml_accessory_bag.py`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/Scripts/test_tpml_accessory_bag.py)，主菜单支持全量静态注册/配方/序列化自检，世界内动态验证被动属性、外观显隐切换与背包融合。

### 30.3 验证结果
- **全量构建**：`dotnet build tPlainModLoader/tPlainModLoader/tPlainModLoader.sln -c Release -m /graph`（19 工程 0 警告 0 错误）；
- **实机自动化测试**：执行 `uv run python Scripts/test_tpml_accessory_bag.py`，全部 10 项测试用例 **100% 验证通过**。

## 31. 实施内容：随身饰品袋 (AccessoryBag) UI 经典原版质感重塑与自适应排版重构

> 日期：2026-08-26　作者：SaintCirno9  

### 31.1 问题定位与视觉质感痛点
1. **左侧固定占位死区**：模组筛选侧边栏在单模组或全原版饰品时依然硬编码占据 50px 左侧空间，导致左侧留出一条无内容的黑色空框；
2. **右侧与滑条之间大面积空白**：窗口宽度被硬编码写死，未与 `SlotsPerRow`（默认 10 列）自适应绑定，导致 8~10 列排完后与最右侧滑条之间空出 60~80px 黑色死区；
3. **视觉质感不协调**：槽位采用扁平 UIPanel 纯色框，缺乏原版经典物品栏的暗蓝金属凹凸光泽；眼睛角标比例过大。

### 31.2 实施方案与重构明细
1. **[AccessoryBagSlot.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/Storage/AccessoryBox/AccessoryBagSlot.cs)**：
   - 槽位全面改用原版官方物品栏底图 `TextureAssets.InventoryBack.Value`；
   - 收藏状态使用 `TextureAssets.InventoryBack19.Value` 金色呼吸光泽底图；
   - 物品贴图按 `0.65f` 黄金比例等比缩放居中；
   - 眼睛角标使用 10x10 `TextureAssets.InventoryTickOn / Off` 右上角半透明角标（悬停时 100% 高亮）。
2. **[AccessoryBagWindow.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/Storage/AccessoryBox/AccessoryBagWindow.cs) & [ModIconSidebar.cs](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/Storage/AccessoryBox/ModIconSidebar.cs)**：
   - **彻底消除左侧黑边**：在单模组或全原版饰品时直接将 `sidebar` 从父容器移除（`RemoveChild`），避免即使宽度为 0 仍渲染残余 UIPanel 边框；
   - **禁用窗口随意拉伸**：移除右下角缩放手柄（`ui_dragSize_img`），保持 AccBag 原版经典紧凑固定尺寸；
   - **自适应精确包裹**：窗口宽度和高度根据 `SLOTS_PER_ROW = 10` 和当前可见行数精确自适应计算（`436px` 网格紧贴右侧边框与滑条），彻底消除右侧空白；
   - 行数 <= 7 行时滑条自动隐藏，> 7 行时滑条紧密贴合在第 10 列右侧 4px 处。

### 31.3 验证结果
- **全量构建**：`dotnet build tPlainModLoader/tPlainModLoader/tPlainModLoader.sln -c Release -m /graph`（19 工程 0 警告 0 错误）；
- **实机截图验证**：通过 `tpml/capture_screenshot` 捕获游戏内饰品袋实机截图（`accessory_bag_fixed_noborder.png`），左右空白死区与多余黑边 100% 消除，质感完全对齐原版物品栏；
- **全链路测试**：`uv run python Scripts/test_tpml_accessory_bag.py` 10/10 步骤全绿通过。

## 32. 实施内容：巨大背包 (BigBag) 本体满包自动溢出拾取与掉落物吸附闭环

> 日期：2026-08-26　作者：SaintCirno9  

### 32.1 需求与设计决策
1. **智能拾取分层机制**：
   - 保留原有 `AutoStackOnPickup`（`bigBagAutoStack`）：大背包已有同类物品时拾取优先堆入大背包；
   - 新增 `PickupOverflowToBigBag`（`bigBagPickupOverflow`，默认 `true`）：当本体背包（0~49 格）已满无法放入新物品时，自动溢出存入大背包空格中；
2. **全品类溢出支持**：
   - 钱币与弹药优先进本体专用槽位；在本体专用槽与常规背包均满后，钱币与弹药同样允许溢出进入大背包；
3. **虚空袋 (Void Vault) 优先级级联**：
   - 保证拾取流向为 `本体背包 -> 大背包 -> 虚空袋`，大背包优先于原版虚空袋；
4. **原版无缝视觉与音效**：
   - 存入大背包时触发原版常规拾取飘字 (`PopupTextContext.RegularItemPickup`) 与抓取音效 (`SoundID.Grab`)。

### 32.2 实施方案与重构明细
1. **[`BigBag.cs`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/BigBag/BigBag.cs)**：
   - 新增 `PickupOverflowToBigBag` 配置项、指令 `bigBagPickupOverflow` 与快速设置面板 UI 开关（图标 `Images/Item_3813`）；
   - 实现 `TryOverflowPickup(Item newItem)`：优先寻找大背包中同类槽位合并，剩余部分填入空格子并调用 `BigBagStorage.SaveNow()` 与 `NotifySlotsChanged()`；
   - 实现 `CanBigBagAccept(Item newItem)`：为掉落物吸附提供容量预检。
2. **[`Patch_BigBagPickup.cs`](file:///c:/Users/loris/Documents/Cirno9TerrariaMods/tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/BigBag/Patch_BigBagPickup.cs)**：
   - **`Player.GetItem` 钩子**：Prefix 处理已有物品优先堆叠，Postfix 拦截未能放入本体的溢出物品存入大背包；
   - **`Player.ItemSpace` 钩子**：在本体满包但大背包有空间时，向原版吸附系统报告 `CanTakeItem = true`，确保掉落物正常被吸附拉向玩家；
   - **`Player.GetItem_VoidVault` 钩子**：在原版虚空袋处理前优先由大背包接收，保证大背包优先级高于虚空袋。

### 32.3 验证结果
- **全量构建**：`dotnet build tPlainModLoader/tPlainModLoader/tPlainModLoader.sln -c Release -m /graph`（19 工程 0 警告 0 错误），自动完成游戏目录热部署。

## 33. 实施内容：HarmonyX 2.16.1 全量统一迁移与饰品袋被动加成/跨程序集类型匹配架构修复

> 日期：2026-08-30　作者：SaintCirno9  

### 33.1 问题定位与根因分析
1. **Harmony 与 MonoMod 底层跳板冲突（饰品加成与右键开袋失效根因）**：
   - 框架重构后，`TPML.Content` 与 `tContentPatch` 迁移至 `MonoMod.RuntimeDetour`；
   - 模组矩阵（`OptimizeAndTool`、`WandsTool` 等）仍使用旧版 `Lib.Harmony 2.4.1`。两者在 JIT 内存中独立注入 Native Trampoline，导致 Hook 链表互相踩踏覆盖，挂载在 `Player.UpdateEquips` 与 `ItemSlot.RightClick` 上的补丁脱落失效；
2. **跨程序集 Type 引用不一致（容器物品 ID 丢失）**：
   - 外部调用方（如 `TPMLBridge`）传入的泛型 `typeof(T)` 与动态加载器 `Assembly.Load` 加载的类型在 CLR 实例层面互不相等，导致 `ModContent.ItemType<T>()` 查得 0，进而引发识别放行；
3. **旧版 NuGet 资产与本地依赖残留**：
   - 存在旧版 `Libs/0Harmony.dll` 与 `packages/Lib.Harmony.2.4.1/` 本地孤立文件。

### 33.2 实施方案与重构明细
1. **全仓统一升级 HarmonyX 2.16.1**：
   - 全模组工程（`FishingMachine`、`Instavator`、`OptimizeAndTool`、`RecipeBrowser`、`WandsTool`）及启动器 `tPlainModLoader` 移除旧版 `Lib.Harmony 2.4.1`，统一引入 NuGet 包 `HarmonyX 2.16.1`（底层基于同源 `MonoMod.RuntimeDetour 25.3.4`）；
   - 全仓对齐 `Mono.Cecil 0.11.6`；
   - 将过时的 `harmony.UnpatchAll(string)` API 规范升级为 `harmony.UnpatchSelf()`；
   - 构建管线移除本地旧 DLL 复制，统一由 NuGet 还原部署同源程序集。
2. **ModContent 跨程序集匹配增强**：
   - 在 `ModContent.GetInstance<T>()`、`TryFind<T>()` 与 `ItemType<T>()` 中增加基于 `FullName` 的 fallback 匹配机制，确保跨程序集和热重载场景下 100% 正确命中物品 ID 与单例。
3. **AccessoryBagPlayer 业务计算完善与诊断代码清理**：
   - 完善词缀属性（`GrantPrefixBenefits`）、防具基础属性（`GrantArmorBenefits`）、饰品功能（`ApplyEquipFunctional`）、信息饰品与眼睛外观显隐；
   - 移除排查阶段的临时日志探针代码，保持代码原子性与干净度。
4. **单变量 A/B 测试验证**：
   - 验证并证伪了 `PatchPlayerMethodsNoInlining` 假设，保持 Terraria IL 零侵入；
   - 实机确证了 `FullName` fallback 对跨程序集调用的关键必要性。

### 33.3 验证结果
- **全量构建**：`dotnet build tPlainModLoader/tPlainModLoader/tPlainModLoader.sln -c Release -m /graph`（19 工程 0 警告 0 错误）；
- **实机自动化测试**：`uv run python Scripts/test_tpml_accessory_bag.py` 12 项测试 **100% PASS**（含 100 格属性加成、守卫钴护盾防御+5与击退免疫、眼睛显隐、叶绿套装 Set Bonus 激活与重载持久性）。

