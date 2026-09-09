# PREPATCHER_TODO — tpml 轻量级 Prepatcher 系统待办与技术储备

> **状态**：**已全量实现并落地 (Completed)**  
> **作者**：`SaintCirno9`  
> **目标**：在 tpml 启动流的 Mono.Cecil 管道中扩展 Prepatcher 子系统，为大型内容模组与翻译层提供 **零开销自由字段注入（Free Fields）** 与 **早期 Cecil 预补丁（Early Patching）** 能力。

---

## 1. 概念与价值定位

### 1.1 什么是 Prepatcher？
Prepatcher 是 RimWorld 模组社区中用于解决**“任意原版类无法高效挂载自定义状态”**的底层预处理框架。它在游戏被 CLR 载入（`Assembly.Load`）之前，直接通过 Mono.Cecil 修改原版类型的内存布局与 IL 字节码。

### 1.2 解决的痛点
- **替代低效的弱引用与字典**：
  - 传统方式：`ConditionalWeakTable<Entity, ModData>` 或 `Dictionary<int, ModData>`，在高频热点循环（如每帧 Update/Draw、弹幕追踪、密集粒子碰撞）中有明显的哈希计算、GC 压力与并发同步损耗。
  - Prepatcher 方式：在 `Player` / `NPC` / `Item` / `Projectile` 中**直接注入真正的原生实例字段**，并通过单条原生 IL 指令（`ldarg.0` + `ldflda` / `ldfld`）直接访问，**享受 100% 原生内存读写性能、零哈希查找、零 GC 损耗**。
- **底层架构改造（Early Cecil Patching）**：
  - 允许模组在 Harmony 介入之前，对游戏程序集进行类型继承结构修改、接口注入或常量重写。

---

## 2. 激活条件（When to Implement）

| 场景 | 当前状态 | 是否需要 Prepatcher |
| :--- | :--- | :--- |
| **现有 12 个 QoL / 工具模组**（如 OptimizeAndTool, AccessoryBox, QuickButton 等） | 客户端主玩家单例驱动 / 扁平固定数组 `MyData[256]` 寻址 | 兼容（保持原生高性能） |
| **大型 RPG / 内容扩展模组**（需要为每个 NPC/弹幕/物品挂载独立复杂状态机且实体数量动态不可控） | 已就绪 | ✅ **Prepatcher 零开销字段已提供** |
| **深层底层 Hook / 接口注入**（需让原版类型实现 Mod 自定义接口） | 已就绪 | ✅ **通过 IPrepatcher 早期补丁接入** |

---

## 3. 技术架构设计

### 3.1 启动流时序
```
tPlainModLoader.exe 启动
    ↓
扫描 Mods/ 下已启用的模组程序集 (*.dll)
    ↓
Mono.Cecil 读取 Terraria.exe 为 AssemblyDefinition
    ↓
[Phase 1] Publicizer: 全量元数据公有化 (已落地)
    ↓
[Phase 2] Prepatcher Engine:
    ├── 扫描各 Mod 中的 [PrepatcherField] 特性
    ├── 在目标 Type (Player/NPC/Item/...) 中动态注入 FieldDefinition
    ├── 将 Mod 访问器方法体改写为原生直接访问 IL (ldarg.0 + ldflda / ldfld + ret)
    ├── 缓存修改后的 Mod 程序集字节流至 PrepatcherStorage
    └── 执行各 Mod 注册的 IPrepatcher.EarlyPatch(AssemblyDefinition) 与 [FreePatch]
    ↓
Mono.Cecil Write 输出修补后的内存字节流
    ↓
Assembly.Load(byte[]) 注入 AppDomain
    ↓
启动 Terraria.WindowsLaunch.Main() 进入游戏
```

### 3.2 Mod 端使用范例（人体工程学）

#### 自由字段声明（Free Fields）
```csharp
// 1. 定义数据载体
public class MyBuffData
{
    public int Cooldown = 0;
    public float Multiplier = 1.5f;
}

// 2. 声明扩展访问器
public static class MyModPlayerExtensions
{
    // Prepatcher 会在 Terraria.Player 中注入原生字段 _pp_MyMod_GetBuffData
    // 并将该方法体改写为 ldarg.0 -> ldflda 直接返回内部字段引用
    [PrepatcherField]
    public static ref MyBuffData GetBuffData(this Player player) => ref Prepatcher.UnsafeRef<MyBuffData>();
}

// 3. 业务调用处（零字典开销，纯原生直接访问）
player.GetBuffData().Cooldown = 60;
```

#### 早期 Cecil 预补丁（Early Patching）
```csharp
public class MyEarlyPatcher : IPrepatcher
{
    public void EarlyPatch(AssemblyDefinition terrariaAssembly)
    {
        // 直接操作 Mono.Cecil 进行底层类型改写、常量扩容与 IL 织入
    }
}
```

---

## 4. 实施清单（Checklist）

- [x] **Phase 1: 接口与特性定义 (`tContentPatch`)**
  - [x] 新建 `PrepatcherFieldAttribute.cs`（标记目标扩展方法）
  - [x] 新建 `IPrepatcher.cs`（早期 Cecil 补丁接口与 `[FreePatch]`）
  - [x] 新建 `Prepatcher.cs`（提供编译期占位存根 `Prepatcher.UnsafeRef<T>()` 与 `UnsafeVal<T>()`）
  - [x] 新建 `PrepatcherStorage.cs`（修补后程序集内存字节流共享缓存）
  - [x] 改造 `LoadAssembly.cs`（优先从 PrepatcherStorage 加载修补后的程序集）
- [x] **Phase 2: 核心引擎实现 (`tPlainModLoader`)**
  - [x] 新建 `PrepatcherEngine.cs`
  - [x] 新建 `ModScanner.cs`：解析已启用 Mod 程序集中的 `[PrepatcherField]`
  - [x] 实现字段注入逻辑：`targetType.Fields.Add(new FieldDefinition(...))`
  - [x] 实现 IL 重写器：将原方法体清空并注入 `ldarg.0` + `ldflda` / `ldfld` + `ret`
  - [x] 实现 `IPrepatcher` 与 `[FreePatch]` 调度器：实例化并执行 `EarlyPatch`
- [x] **Phase 3: 启动流集成 (`LaunchGame.cs`)**
  - [x] 在 `LoadAndPublicizeAssembly` 的 `PublicizeType` 后串联 `PrepatcherEngine.Process(assemblyDef, gameDir, hostDir)`
- [x] **Phase 4: 全量回归与测试**
  - [x] 确保总工程 `dotnet build -c Release -m /graph` 20 个项目全量构建 0 警告 0 错误并自动热部署。
