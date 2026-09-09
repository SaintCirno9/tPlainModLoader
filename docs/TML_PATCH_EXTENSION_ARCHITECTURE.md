# TPML - 基于 tML Git Patch 批量扩展方法 (Extensions) 与无缝移植架构方案

> **文档版本**: 1.1.0 | **创建日期**: 2026-08-31 | **作者**: `SaintCirno9`  
> **修订 (1.1.0)**: 补充四大分类适用边界与局限（§2.1）；新增 §5"修改原版方法体类补丁处理策略"；修正自动化管线定位为"声明脚手架 + 人工语义审计"。
> **适用模块**: `TPML.Content` / `tPlainModLoader` 原生模组加载器生态

---

## 1. 背景与核心愿景

在 **tPlainModLoader (Track B)** 生态中，模组开发与移植的核心痛点在于：
- tModLoader (tML) 官方对原版 `Terraria.exe` 源码应用了 **547 个 Git Patch**，新增了海量的便捷实例方法、属性、静态重载与 Sets 字典；
- 外部模组（如各种 QoL 工具、大型家具、自动机械等）深度依赖这些 API；
- **传统移植做法**：手动查找并改写为原版繁琐的循环或反射，工作量巨大且极易引入边界 Bug；
- **本方案核心愿景**：**“源码级零摩擦无缝移植（Drop-in Replacement）”** —— 通过解析 tML 官方 Git Patch，将 tML 新增的能力批量转译为现代 C# 扩展方法（Extension Methods）、静态门面与动态注入字段，实现 tML 模组代码“一字不改、复制即用”。

---

## 2. tML 547 个 Patch 的四大分类与 TPML 映射模型

通过对 `TModSource/tModLoader/patches/` 下全部 547 个补丁文件的语义分析，tML 的修改可收敛至四大类别。**注意：四大类别并非正交的"纯新增"，相当一部分 patch 是直接改写原版方法体**（处理策略见 §5）。下方映射模型仅对"新增成员"类 patch 提供**编译期源码兼容**；"修改原版方法体"类提供的是**运行行为兼容**，二者性质不同：

```
                    ┌──────────────────────────────────────────────────┐
                    │  tModLoader 547 个 Git Patch                     │
                    └────────────────────────┬─────────────────────────┘
                                             │
      ┌──────────────────────┬───────────────┴──────────────┬──────────────────────┐
      ▼                      ▼                              ▼                      ▼
【1. 实例扩展方法】    【2. 静态重载/默认参】          【3. 动态状态/字段】    【4. 流程拦截/插桩】
  (Player/Item/NPC)      (TileObject/WorldGen)          (ModItem/accMerman)     (KillTile/Draw/Update)
      │                      │                              │                      │
      ▼                      ▼                              ▼                      ▼
  C# `this` 扩展方法     静态门面 / 扩展类             [PrepatcherField]        TerrariaHooks (MonoMod)
  (PlayerExtensions)     (TileObjectExt)               (Cecil 物理注入)         (On_ / IL_ 强类型门控)
```

| Patch 改动类别 | tML 官方行为 | TPML 架构承载手段 | 移植兼容度 | 性能特征 |
| :--- | :--- | :--- | :--- | :--- |
| **1. 实例增强方法** | 直接在原版类加方法（如 `item.CountsAsClass()`、`player.HasItem()`） | **C# `this` 扩展方法** (`PlayerExtensions`, `ItemExtensions`) | **100% 源码一致** | 纯静态调用，JIT 彻底内联，0 额外开销 |
| **2. 静态签名扩展** | 修改原版静态签名（如 `TileObject.CanPlace(..., checkStay)`） | **静态兼容门面** (`TileObjectExt`, `WorldGenExt`) | **100% 源码兼容** | 纯 C# 算法，支持复杂多方块锚点判定 |
| **3. 动态字段注入** | 直接在原版类加字段（如 `Item.ModItem`、`Player.fishingSkill`） | **`[PrepatcherField]` Cecil 注入** | **100% 物理字段** | 零字典映射，零 GC 压力，极速内存读取 |
| **4. 生命周期插桩** | 在原版方法内部调用 Loader（如 `WorldGen.KillTile` 插入钩子） | **`TerrariaHooks` MonoMod `On_`** | **100% 强类型拦截** | 框架底层统一接管，不侵入原版主程序 |

### 2.1 适用边界与局限（重要）

"100% 源码一致 / 一字不改"**只对"纯方法调用 + 只读原版状态"这一窄子集成立**，逐类边界如下：

1. **实例扩展方法（类别 1）**：
   - 只覆盖**方法调用**语法；`Item.ModItem`、`Item.Mod`、`NPC.ModNPC` 等**属性/索引器/事件无法用扩展方法表达**（C# 没有扩展属性）；
   - 扩展方法不参与**反射**（`GetMethod`/`GetField`）、`nameof()` 与方法组转委托，此类用法的模组会失效；
   - 需 `using TPML.Content;` 或 **GlobalUsings** 引入，且要求模组在 TPML 构建链内编译。
2. **静态兼容门面（类别 2）**：
   - 只对 **tML 新增的静态方法/重载**有效；对"tML 修改了原版已有静态签名（加参数）"的场景，门面类型名不同（`TileObjectExt` vs `TileObject`），**调用点解析不到**，除非做同类型名 shim 或 Cecil 改写调用点 IL；
   - 门面方法体同样需人工实现 tML 语义（见 §5）。
3. **动态字段注入（类别 3）**：
   - `[PrepatcherField]` 只注入**字段**，注入不了**属性**；`Item.ModItem` 这类属性成员需另行注入访问器，或由门面承载；
   - 注入必须在**类型首次加载前**完成（.NET Framework 实例布局加载即固定），一旦 `Player` 等类型已被使用则无法追加字段。
4. **流程拦截（类别 4）**：
   - `On_` 只能包装**入口/出口**，表达不了"方法体**中间**改逻辑"（跳过某分支、中途插入调用）；后者需 `IL_` 或 Cecil 预修补（见 §5）。

---

## 3. 批量生成管线设计 (Automated Generation Pipeline)

> **现实定位修正**：自动化只能生成"**声明脚手架**"（方法签名 + 待实现骨架），**方法体无法自动转译**——tML 新增方法内部引用的是 tML 框架 API（`PlayerLoader`、`ModContent`、`GlobalItem`、`DamageClass`…），脱离 tML 框架无法直接编译。因此管线输出是"签名对齐 + 人工语义实现"的骨架，而非成品代码。自动化真正能落地的部分是**差异发现**（见 §5.3 Manifest），决策与实现仍是人工。

我们可通过自动化脚本（如 `Scripts/generate_tml_extensions.py` 或 Roslyn CLI）从 `TModSource/tModLoader/patches/` 批量抽取并生成 C# 扩展类**声明骨架**：

```
┌───────────────────────────────────────────────┐
│ 1. 扫描 tML patches/**/*.patch (547 个文件)   │
└───────────────────────┬───────────────────────┘
                        │
                        ▼ 正则与 AST 语法特征识别
┌─────────────────────────────────────────────────────────────────────────────┐
│ 2. 模式匹配：                                                                │
│    - 提取带有 `+ public [static] <RetType> <Method>(<Params>)` 的新增声明； │
│    - 过滤掉原版已有的重写方法，保留 tML 独有的公共扩展 API；                 │
│    - 自动转译：`public bool HasItem(...)` -> `public static bool HasItem(this Player self, ...)` │
└───────────────────────┬─────────────────────────────────────────────────────┘
                        │
                        ▼ 结构化代码生成
┌─────────────────────────────────────────────────────────────────────────────┐
│ 3. 输出至 `TPML.Content/Extensions/`：                                       │
│    ├── PlayerExtensions.cs   (包含 HasItem, CountItem, GetModPlayer<T> 等)   │
│    ├── ItemExtensions.cs     (包含 CountsAsClass, Prefix, IsAir 等)          │
│    ├── NPCExtensions.cs      (包含 HasBuff, GetGlobalNPC<T> 等)              │
│    ├── TileObjectExt.cs      (包含 CanPlace 9参数 checkStay 判定)            │
│    └── SetsExtensions.cs     (补齐 tML 专属 ID.Sets 字典与动态扩容)          │
└─────────────────────────────────────────────────────────────────────────────┘
```

---

**生成结果的性质（务必明确）**：

- 管线输出 = **签名对齐的声明骨架** + 待实现标记（`// TODO: 语义对齐 tML`），**不是成品代码**；
- 每个新增方法的方法体必须人工按 tML 语义实现，且可能依赖 TPML 框架类（`ModItem`/`GlobalItem`/`PlayerLoader`）**先存在**；
- 属性/索引器类新增成员不进扩展类，单独抽出走 Prepatcher 注入或门面承载；
- 修改既有方法体的 hunk **不进入本管线**，汇入 §5 的"方法体修改清单"由人工审计。

---

## 4. 典型代表场景实现对照

### 4.1 场景 A：实例扩展方法 (`PlayerExtensions.cs` / `ItemExtensions.cs`)

```csharp
namespace TPML.Content
{
    public static class PlayerExtensions
    {
        /// <summary>
        /// 检查玩家当前是否拥有指定 buff（对齐 tML Player.HasBuff）
        /// 注意：Player.HasItem / CountItem / GetModPlayer 已由原版或 TPML 既有层提供，勿再重复封装。
        /// </summary>
        public static bool HasBuff(this Player player, int type)
        {
            if (player == null) return false;
            return player.FindBuffIndex(type) != -1;
        }
    }
}
```

### 4.2 场景 B：静态增强门面 (`TileObjectExt.cs`)

```csharp
namespace TPML.Content
{
    public static class TileObjectExt
    {
        /// <summary>
        /// 100% 对齐 tModLoader TileObject.CanPlace(..., checkStay)
        /// 具备 checkStay 旁路自身占位阻挡，同时完整校验 AnchorBottom/Top/Left/Right/Wall 支撑
        /// </summary>
        public static bool CanPlace(int x, int y, int type, int style, int dir, out TileObject objectData, bool onlyCheck = false, int? forcedRandom = null, bool checkStay = false)
        {
            // 完整包含 tML 算法：当 checkStay = true 时跳过 tileSafely.active 占位阻挡检测
            // 严格执行底层地面与挂载锚点判定
        }
    }
}
```

---

## 5. 修改原版方法体类补丁的处理策略

> 大量 tML patch 不是新增成员，而是**直接改写原版方法体**（在 `WorldGen.KillTile`、`NPC.NPCLoot`、`Player.QuickSpawnItem` 等内部插入 Loader 调用、改变行为分支）。这类补丁无法用扩展方法表达，需按"修改位置 × 运行频率 × 模组依赖"选择手段。

### 5.1 手段对照表

| 补丁形态 | 处理手段 | 承载工具 | 开销 / 韧性 |
| :--- | :--- | :--- | :--- |
| 方法**入口/出口**插入逻辑（先钩子后 vanilla，或反之） | `On_` 运行时包装 | TerrariaHooks `On_` | 逐调用 detour 开销；对 vanilla 版本变更较稳 |
| 方法体**中间**插入逻辑 / 跳过某分支 | `IL_` 运行时插桩 或 Cecil 加载期在指定 IL 位置插入 | TerrariaHooks `IL_` / Prepatcher `IPrepatcher` | `IL_` 零源码侵入但按 IL 模式锚定、跨版本脆；Cecil 零运行时开销 |
| **整体替换**方法行为（tML 改得面目全非） | Cecil 加载期将方法体整体重写为 TPML 实现（Publicizer 强类型直连原版成员） | 启动引导器 Cecil 预修补 | 零运行时开销、可单测；需忠实复刻语义，差异会成为模组可见 Bug |
| 修改已有方法**签名**（加参数） | 运行时钩子无法解决；只能 Cecil 改写签名并重定向调用点 | Cecil 预处理 | 成本高、脆弱，非高频 API 尽量避免 |

### 5.2 决策顺序（三问）

1. **模组真的依赖这个行为吗？** 许多"改体"只为支撑 tML 独有特性（ModItem/Sets/Loader）。TPML 不需要该行为时，**"不处理"就是最省的处理**——先做依赖 triage，勿照单全收。
2. **在入口/出口还是方法体中间？** 入口/出口用 `On_` 包装即可；**`On_` 表达不了"方法体中间改逻辑"**，只有中间插入/跳过才需要 `IL_` 或 Cecil。
3. **是否在热路径上（Update/Draw/KillTile）？** 热路径优先 Cecil 预修补（零运行时开销）；冷路径可用 `On_` 图省事。

### 5.3 配套工程手段

- **方法体修改清单（Manifest）**：写脚本对"原版源码 vs tML Patch 后源码"做 diff，产出"哪些 vanilla 方法被改、改在哪、tML 新增了哪些内部调用"，作为人工审计队列。**自动化只负责"自动发现"，决策与实现仍是人工**。
- **复刻兜底原则**：决定复刻某个 tML 方法体时，优先用 **Publicizer 强类型直连**在 TPML 中整体重写（静态门面 + 可选 IL 重定向），避免用多个零散 `On_`/`IL_` 拼凑（语义难保证、难调试）。
- **版本锁定与增量比对**：tML Patch 随版本持续变动，锁定一个基准 tML 版本作为"契约快照"，新版发布时用 Manifest 脚本做增量比对、只审计变化的方法。
- **行为回归**：方法体重写属高风险改动，按需用 GABS 实机回归（Test 角色/世界），验证与原版 + tML 语义一致。

---

## 6. 实施路线与演进规划

1. **第一阶段（核心刚需手写沉淀 - 已完成）**：
   - 实现 `TileObjectExt.CanPlace(..., checkStay)`，彻底解决多方块机器/家具的放置与破坏自毁问题；
   - 在 `ItemLoader` / `TileLoader` 中实现 `ResizeSetsClass` 递归动态扩容，彻底解决 Tooltip 与绘制越界；
2. **第二阶段（高频 API 扩展包 - 进行中）**：
   - 在 `TPML.Content/Extensions/` 下建立常用玩家、物品、NPC、Utils 扩展集合；
   - **按真实缺口排序**（而非按 patch 数量）：`HasItem`/`GetModPlayer` 已存在，勿重复；本批已落地 `HasBuff`/`CanAfford`/`CloneDefaults`/`GetModItem()`/`NextBool` 等（见 `TPML.Content/IMPLEMENTATION_PLAN.md`）；
   - `CountsAsClass` / `DamageClass` 为独立子系统，不塞进扩展层；属性类成员（`Item.ModItem`）走 Prepatcher 注入访问器；
   - 建立"方法体修改清单"（§5.3 Manifest），对新版 tML 的方法体改动做依赖 triage；
3. **第三阶段（半自动脚手架生成器）**：
   - **已落地差异发现**：`uv run python Scripts/inventory_tml_patches.py` → `docs/TML_API_MANIFEST.md`（只发现、不实现）；
   - 后续如需 `Scripts/generate_tml_extensions.py`：只对 Manifest 中 `suggested=extension` 的条目生成声明骨架；方法体实现仍为人工语义对齐。

---

## 7. 结语

本方案将 tModLoader 庞大的侵入式 Patch 遗产转化为现代 C# **高内聚、低耦合的 Extension 体系 + 运行行为兼容层**，既保证了原版轻量运行环境的纯净与稳定，又显著降低 tML 模组的移植成本。**需明确边界**："免修改移植"仅对纯便捷方法调用类 API 成立；属性/签名变更类成员需 Prepatcher 注入或门面承载；方法体改动类依赖需按 §5 策略逐项审计复刻。本方案的价值在于**提高移植成功率、压缩移植工作量**，而非对任意 tML 模组的一键零改动移植。
