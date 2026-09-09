# tPlainModLoader (TPML) 开发者指南与架构手册

> **文档版本**：v2.2　**更新日期**：2026-08-27　**作者**：`SaintCirno9`  
> **适用环境**：.NET Framework 4.7.2 / Terraria 1.4.4.9+ & 1.4.5+

---

## 1. 架构总览与启动生命周期

`tPlainModLoader` (TPML) 的核心理念是 **“直接运行于原版游戏环境，通过内存预修补与轻量运行时扩展赋予原版 Mod 支持能力”**。

### 1.1 核心执行管线 (Execution Pipeline)

```
[1] tPlainModLoader.exe (Launcher 引导器) 启动
        │
        ├─► 初始化 LogManager (异步日志框架)
        ├─► 读取 launchConfig.json 定位目标 Terraria.exe
        ├─► 扫描 Mods/ 目录获取已启用模组列表 (ModScanner)
        │
[2] Mono.Cecil 内存预修补阶段 (CLR 载入前)
        │
        ├─► [Phase 1] Publicizer: 全量公有化原版类、方法与字段
        ├─► [Phase 2] Prepatcher Engine:
        │       ├─► 扫描各 Mod 的 [PrepatcherField]
        │       ├─► 向原版目标类 (Player/Item/NPC...) 注入 FieldDefinition
        │       ├─► 重写 Mod 扩展方法体 IL (ldarg.0 + ldflda / ldfld + ret)
        │       ├─► 缓存修补后的 Mod 程序集字节流 (PrepatcherStorage)
        │       ├─► 织入窗口早期黑化防闪烁拦截 (GameWindowDarkener)
        │       └─► 执行各 Mod 的 IPrepatcher.EarlyPatch / [FreePatch]
        │
[3] CLR 运行期阶段
        │
        ├─► Assembly.Load(modifiedTerrariaBytes) 载入公有化与扩容后的游戏程序集
        ├─► 启动 Terraria.WindowsLaunch.Main() 进入原版游戏循环
        ├─► tPlainModLoader.dll (统一核心库) 接入游戏生命周期
        │       ├─► 挂载原生按键注入 (Patch_UIManageControls / KeybindLoader)
        │       ├─► 挂载原生主菜单模组管理入口
        │       └─► 依次加载启用的 Mod 并分发生命周期
        ├─► ContentHost 统一内容模组生命周期
        │       ├─► 自动扫描已加载程序集中的 TPML.Content.Mod (继承自 Mod)
        │       ├─► 注册并触发 Load
        │       ├─► 所有模组完成后调用 CompleteLoading 统一构建配方
        │       └─► 卸载时逆序 Unload 并清理 ItemLoader/RecipeLoader/ModContent/Hook
        └─► tPlainModLoader.dll 提供标准化物品/配方/玩家/系统与背包融合 (Fusion)
```

---

## 2. 模组快速起步

### 2.1 创建工程文件 (`.csproj`)
在 `tPlainModLoader/Mods/<YourModName>/` 下创建子工程，推荐配置如下：

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>Library</OutputType>
    <RootNamespace>YourModName</RootNamespace>
    <AssemblyName>YourModName</AssemblyName>
    <TargetFramework>net472</TargetFramework>
    <DebugType Condition="'$(Configuration)' == 'Release'">pdbonly</DebugType>
  </PropertyGroup>

  <ItemGroup>
    <!-- 统一引用 TPML 单核心类库（包含 Core 日志/诊断、Content 模组引擎、Runtime 运行时装载器） -->
    <ProjectReference Include="..\..\..\tPlainModLoader\tPlainModLoader\tPlainModLoader.csproj" Private="false" />
  </ItemGroup>

  <!-- 构建后自动热部署到游戏目录 -->
  <Target Name="DeployToGameDir" AfterTargets="Build" Condition="'$(Configuration)' == 'Release' and '$(TerrariaDir)' != ''">
    <PropertyGroup>
      <ModDeployDir>$(TerrariaDir)\tPlainModLoader\Mods\$(ProjectName)</ModDeployDir>
    </PropertyGroup>
    <MakeDir Directories="$(ModDeployDir)" />
    <ItemGroup>
      <DeployDll Include="$(TargetPath);$(TargetDir)$(TargetName).pdb" />
      <DeployConfig Include="$(ProjectDir)info.json;$(ProjectDir)loadConfig.json;$(ProjectDir)ico.png" Condition="Exists('%(FullPath)')" />
    </ItemGroup>
    <Copy SourceFiles="@(DeployDll);@(DeployConfig)" DestinationFolder="$(ModDeployDir)" SkipUnchangedFiles="true" />
  </Target>

</Project>
```

### 2.2 编写模组主类 (`Mod.cs`)

内容模组继承 `TPML.Content.Mod`，由 `TPML.Runtime` 加载器通过 `ContentHost` 自动发现、注册并触发生命周期，不需要再写旧版手工双注册胶水：

```csharp
using TPML.Content;

namespace YourModName
{
    public class YourMod : Mod
    {
        public static YourMod Instance { get; private set; }

        public override void Load()
        {
            Instance = this;
            // 模组被实例化，Logger 已自动绑定就绪
            Logger.Info("内容模组初始化完成");

            // 注册 ModItem、ModSystem、ModPlayer、GlobalItem 等
            AddContent(new YourItem());
            AddContent(new YourSystem());
        }

        public override void PostSetupContent()
        {
            // 所有内容加载完成后调用
        }

        public override void Unload()
        {
            // 模组卸载，清理资源与静态引用
            Logger.Info("内容模组正在卸载");
            Instance = null;
        }
    }
}
```

旧式 `tContentPatch.Mod` 入口保留用于 Harmony 主循环补丁、`ModSetting`、`PatchMain` 等旧引擎能力；内容生命周期统一由 `ContentHost` 管理，生命周期阶段为 `RegisterFromAssembly -> Load -> CompleteLoading(配方) -> Unload -> UnloadAll(清理)`。

### 2.3 配置文件定义

#### `loadConfig.json`（加载器行为）
```json
{
  "key": "YourModName",
  "dllPath": "YourModName.dll",
  "isLoad": true,
  "frontModKeys": []
}
```

#### `info.json`（模组元数据）
```json
{
  "name": "模组中文显示名称",
  "version": "1.0.0",
  "author": "SaintCirno9",
  "description": "模组功能详细描述..."
}
```

---

## 3. 统一日志与诊断体系 (TPML.Core)

TPML 核心提供了全套解耦、无阻塞的高性能日志与性能分析工具：

### 3.1 强类型日志记录 (`ILogger`)
- **模组主类**：直接使用 `Logger.Info("...")` / `Logger.Warn("...")` / `Logger.Error("...", ex)`；
- **静态辅助类**：使用 `LogManager.GetLogger("CategoryName")` 获取；
- **特性**：
  - 线程安全彩色控制台高亮区分级别；
  - 后台非阻塞 `BlockingCollection` 异步批量刷盘；
  - 启动自动归档（`tpml.log` -> `tpml_old.log`）；
  - 全局未捕获异常自动抓取与退出排空保护。

### 3.2 作用域性能分析 (`ScopedTimer`)
```csharp
using TPML.Core.Diagnostics;

public void ProcessLargeData()
{
    using (ScopedTimer.Profile(Logger, "图格扫描重构", warnThresholdMs: 5.0f))
    {
        // 耗时逻辑
    }
}
```

---

## 4. 高阶 Prepatcher 特性实践

### 4.1 零开销自由字段注入 (Free Fields)
在原版 `Player` / `NPC` / `Item` / `Projectile` 上挂载自定义状态时，使用 `[PrepatcherField]` 声明扩展方法：

```csharp
using tContentPatch.Prepatcher;
using Terraria;

namespace YourModName
{
    // 1. 定义数据载体结构
    public class BuffTracker
    {
        public int ComboCount;
        public float PowerMultiplier = 1.0f;
    }

    // 2. 声明静态扩展方法（方法体直接调用 Prepatcher.UnsafeRef）
    public static class PlayerBuffExtensions
    {
        [PrepatcherField]
        public static ref BuffTracker GetBuffTracker(this Player player) => ref Prepatcher.UnsafeRef<BuffTracker>();
    }
}
```

**底层机制**：
- 启动器在启动阶段自动在 `Terraria.Player` 中添加字段 `public BuffTracker _pp_YourModName_GetBuffTracker_xxx;`；
- 该扩展方法体被自动重写为单条 IL 指令：`ldarg.0` -> `ldflda` -> `ret`；
- 运行时 `player.GetBuffTracker().ComboCount++` 的寻址开销与原版原生字段完全相同。

### 4.2 早期 Cecil 预补丁 (IPrepatcher / FreePatch)
若需要直接改写原版字节码（如修改常量、扩容静态数组或注入通用接口）：

```csharp
using Mono.Cecil;
using Mono.Cecil.Cil;
using tContentPatch.Prepatcher;

namespace YourModName
{
    public class ArrayExpanderPatcher : IPrepatcher
    {
        public void EarlyPatch(AssemblyDefinition terrariaAssembly)
        {
            // 直接遍历 terrariaAssembly.MainModule 进行底层 IL 织入与类型重塑
        }
    }
}
```

---

## 5. 统一快捷键框架接入 (KeybindLoader)

TPML 提供了无缝接入原版按键设置界面的统一框架：

```csharp
using Microsoft.Xna.Framework.Input;
using tContentPatch.Input;

public static class MyKeybinds
{
    public static ModKeybind ToggleFeatureKeybind { get; private set; }

    public static void Register(object mod)
    {
        ToggleFeatureKeybind = KeybindLoader.RegisterKeybind(
            mod: mod,
            name: "ToggleMyFeature",
            defaultBinding: "V",
            displayName: "开关核心功能"
        );
    }
}
```

**状态监听**：
- `ToggleFeatureKeybind.JustPressed`：当前帧按下（边缘触发）；
- `ToggleFeatureKeybind.Current`：持续按住；
- `ToggleFeatureKeybind.JustReleased`：按键释放。

> **特性**：在玩家打字聊天、编辑告示牌或箱子时，按键框架自动静默，无需各个模组手动编写 `Main.drawingPlayerChat` 判定。

---

## 6. TerrariaHooks 与 MonoMod 强类型门控规范

### 6.1 全局自动分发与零反射原则
- 全仓库由根目录 `Directory.Build.props` 全局自动注入 `TerrariaHooks.csproj`（15,605 个 HookGen 强类型 `On_` / `IL_` 门面）；
- 模组无需在子工程 `.csproj` 中单独引用 `TerrariaHooks`，也无需引入 `HarmonyX`；
- 原版与 ReLogic 所有私有/公有成员均通过 `Krafs.Publicizer` 公开，**严禁使用反射（如 `FieldInfo.GetValue`、`MethodInfo.Invoke`）**；
- 模组与系统拦截全面优先使用强类型 `On_` 门控（如 `On_Player.Update`、`On_Recipe.CollectItemsToCraftWithFrom`），提供标准化的 `RegisterAll()` / `UnregisterAll()` 生命周期管理：

```csharp
using Terraria;

public static class PlayerUpdateHooks
{
    private static bool _registered = false;

    public static void RegisterAll()
    {
        if (_registered) return;
        On_Player.Update += Hook_Update;
        _registered = true;
    }

    public static void UnregisterAll()
    {
        if (!_registered) return;
        On_Player.Update -= Hook_Update;
        _registered = false;
    }

    private static void Hook_Update(On_Player.orig_Update orig, Player self, int i)
    {
        orig(self, i);

        if (self.whoAmI == Main.myPlayer)
        {
            // 客户端主玩家逻辑
        }
    }
}
```

---

## 7. 构建与部署工作流

### 7.1 一键全量编译部署
```bash
dotnet build tPlainModLoader/tPlainModLoader/tPlainModLoader.sln -c Release -m /graph
```
- 利用 MSBuild 静态图拓扑评估与多核并行，约 **5 秒** 完成 19 个项目的编译与全自动热部署。

### 7.2 单模组极速开发模式
```bash
dotnet build tPlainModLoader/Mods/<ModName>/<ModName>.csproj -c Release
```
- 耗时仅需 **~0.8 秒**，修改代码后保存并执行即可在游戏重启后即时生效。

---

## 8. UI 体系与模组配置持久化规范

### 8.1 统一单行文本输入控件 (`UITextBox`)
- **位置**：`tContentPatch.Content.UI.UITextBox`；
- **特性**：
  - 完整 Windows IME 输入法拼音合成串内联渲染与闪烁光标；
  - 自动管理 `Main.blockInput` 与 `PlayerInput.WritingText` 焦点生命周期，彻底杜绝打字时误触发快捷栏（1~9, 0）与人物移动；
  - 超长文本平滑视口滚动、防误失焦与回车（`OnSubmit`）/Esc 快捷响应。

### 8.2 模组设置与自动持久化 (`ModSetting`)
- **位置**：`tContentPatch.ModSetting`；
- **生命周期与自动落盘**：
  - 继承 `ModSetting` 并在配置项修改时标记 `NeedSave = true`；
  - 框架提供 `ModSetting.SaveAllDirty()`，在**快速设置菜单关闭 (`UIQuickSetting.Close`)**、**玩家离开世界**、**退回主菜单**及**进程退出 (`ProcessExit`)** 时全自动执行持久化落盘，确保游戏内调参 100% 实时生效且重启不丢失。

---

## 9. 原生存储容器与背包融合矩阵

### 9.1 随身饰品袋 (`AccessoryBag`)
- **定位**：独立实体物品（ModItem ID: 6205），拥有专属 `BagID` 与伴随 TagCompound 序列化支持；
- **核心特性**：
  - **被动属性与词缀挂载**：袋内饰品的基础属性（防御、效果）与词缀加成直接对玩家生效；
  - **槽位独立外观显隐**：每个槽位右上角自带眼睛图标，可随时独立切换/隐藏对应饰品外观；
  - **防重复机制**：支持袋内同种饰品去重与玩家已装备饰品互斥防重；
  - **背包融合无缝合成**：实现 `IFusionItemSource`，袋内所有材料饰品可直接被原版工作台配方识别与合成扣除；
  - **快捷交互**：支持右键/中键开闭面板、手持饰品点击直接存入、悬停快捷转移键（默认 `]`）与防误丢垃圾桶安全保护。

### 9.2 通用收纳数据契约 (`IBagInventory`)
- **位置**：`OptimizeAndTool.Content.Storage.Core.IBagInventory`；
- **核心契约**：
  - 规定容量、标题、存储数组、准入与查重检查（`MeetEntryCriteria`）、一键存入/快速堆叠/全部取出/智能排序等标准化接口；
  - `ShowFilterBar`：分类与搜索工具栏开关契约（默认开启）；
  - **扩展接口**：
    - `IVisualToggleable`：外观显隐状态契约，支持 10x10 眼睛角标与一键全显隐；
    - `IToolbarCustomActions`：自定义工具栏插槽，支持向窗口顶部注入个性化开关按钮（如被动属性、自动收纳、自动堆叠等）。

### 9.3 统一表现层体系 (`UniversalBagWindow` & `UniversalBagSlot`)
- **统一视觉规格**：
  - **原版官方材质**：槽位采用 `TextureAssets.InventoryBack` 底图与 `TextureAssets.InventoryBack19` 金色收藏锁定框；
  - **双行控制栏**：
    - **顶部操作栏**：一键存入、快速堆叠、一键取出、智能整理、外观显隐与统计；
    - **分类与搜索栏**：
      - **11 大实用分类图标**：全部、武器、防具、饰品、工具、药水食物、弹药、鱼饵、物块建筑、合成素材、杂项与家具（支持悬停提示与金色选中高亮）；
      - **多维拼音与词条检索**：直连 `TPML.Core.Pinyin.PinyinHelper`，支持物品中文名、全拼、拼音首字母（如 `mj` -> `魔镜`）、纯数字 ID、英文名及 Tooltip 属性词条（如“暴击”、“飞行”等）；
      - **双重快速清空**：支持右键点击搜索框或点击微型 `×` 按钮一键清空重置；
      - **输入防抖优化**：2 帧防抖平滑驱动，打字 60FPS 丝滑不卡顿；
  - **动态紧凑排版**：无筛选显示完整槽位（含空格），筛选时动态收拢紧凑排列命中项，每个格子直连底层槽位，取放/拆分/收藏精确一致；
  - **黄金比例缩放**：物品贴图以 0.65f 居中等比缩放渲染，支持完整动画帧与阴影堆叠文字；
  - **智能侧边栏**：内置 `ModIconSidebar`，多 Mod 来源时自动展开筛选栏，单一来源自动收拢；
  - **完整交互支持**：左键取放/交换、右键单放/半取、Shift 快速提取（带防重入保护）、Alt/Favorite 收藏锁定（悬停展示原版金色星星光标）；
  - **极简扩展性**：未来任何新收纳包只需继承 `ItemContainerItem`（或实现 `IBagInventory`），无需编写任何 UI 代码即可自动拥有全套窗口功能。

### 9.4 药水袋 (`PotionBagItem`) 与旗帜盒 (`BannerChestItem`)
- 继承自 `ItemContainerItem`，分别限制药水与旗帜准入，支持背包融合无缝饮用/增益穿透与拾取自动吸入。

### 9.5 巨大背包 (`BigBag`)
- 通过 `BigBagInventoryAdapter` 接入 `IBagInventory`，与角色存档深度绑定，享有原版材质自适应窗口与 Mod 来源智能筛选；
- **智能拾取流向**：
  - **拾取自动堆叠 (`AutoStackOnPickup`)**：拾取物品时若巨大背包已有同类物品，优先自动堆叠存入大背包；
  - **满包自动溢出 (`PickupOverflowToBigBag`)**：当本体背包（0~49 格）已满时，拾取的物品（含钱币、弹药与常规物品）自动溢出并存入巨大背包空格中；
  - **吸附预检与虚空袋协同**：通过 `Player.ItemSpace` 钩子确保本体满包时掉落物正常被吸附拉向玩家，且大背包溢出优先级高于原版虚空袋（`本体背包 -> 大背包 -> 虚空袋`）。
