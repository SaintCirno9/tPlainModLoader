# TPML.Content 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）
- 日期：2026-08-29
- 审查范围：`tPlainModLoader/tPlainModLoader/TPML.Content/`（排除 bin/、obj/）
- 规模：24 个 .cs 文件，5436 行
- 审查方式：只读审查。所有 Harmony Patch 目标与原版语义均已对照 `GameSource/Terraria`（1.4.4 反编译源码）逐条验证（包括 `Player.ItemCheck` 内部 tick 时序、`CraftingRequests`、`FlexibleTileWand`、`Recipe`、`ContentSamples` 等），标注"待确认"处为无法完全闭环确认的点。

---

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
| --- | --- | --- | --- | --- |
| P0-1 | P0 | IO/ModItemSidecarEngine.cs:267-290, 447-459, 596-604, 921-930 | Sidecar 写盘非原子 + 损坏文件被空数据覆盖重建，可致数据永久丢失 | 已落地 |
| P1-1 | P1 | Fusion/Patch_UnifiedInventoryFusion.cs:149-188 | 经典魔杖外部源扣料状态捕获时序错位，背包最后一个材料被原版消耗后外部源被多扣 1 个 | 已落地 |
| P1-2 | P1 | Engine/ContentHookDispatcher.cs:298-315 | `CanUseItem` 触发条件在常规使用路径恒不成立，ModItem.CanUseItem 基本失效 | 已落地 |
| P1-3 | P1 | IO/SidecarSaveManager.cs:45-78 | 以玩家名/世界名作存档键：同名角色（含大小写变体）数据交叉污染，重命名后数据孤儿化 | 已落地 |
| P2-1 | P2 | Core/ItemLoader.cs:31-33, 80-84, 280-283 | 反射访问 ReLogic Asset\<T\> 私有后备字段并以 GetUninitializedObject 构造（规范违例） | 未复核 |
| P2-2 | P2 | Core/ItemLoader.cs:90-133 | 反射枚举并写入 ItemID.Sets / PrefixLegacy.ItemSets 静态数组（规范违例边缘） | 未复核 |
| P2-3 | P2 | Engine/ContentHookDispatcher.cs:740-757 | SafeGameInterfaceLayer 每帧反射 Invoke 调用 DrawSelf（性能 + 规范违例） | 未复核 |
| P2-4 | P2 | Core/RecipeLoader.cs:124-135 | ModRecipe 超过 15 种材料静默截断、多个 AddTile 仅取第一个、不支持配方组 | 未复核 |
| P2-5 | P2 | Core/TileItemResolver.cs:161-199 | 缓存未命中时对全量物品做 `new Item()+SetDefaults` 双重扫描（性能） | 未复核 |
| P2-6 | P2 | Core/ItemLoader.cs:170-176, 230-284 | ReloadTextures / 重复加载纹理时旧 Texture2D 不 Dispose（显存泄漏） | 未复核 |
| P2-7 | P2 | Fusion/InventoryFusionManager.cs:61-78 | GetActiveSources 在锁内执行外部回调且每次分配快照 List（热路径 GC 压力 / 重入风险） | 未复核 |
| P2-8 | P2 | Core/ModKeybind.cs:39-42 | KeybindLoader 为空壳实现，GetState/JustPressed/JustReleased 恒 false 静默失效 | 未复核 |
| P2-9 | P2 | IO/ModItemSidecarEngine.cs:44-70 | Sidecar 数据结构无 Schema 版本号，未来格式演进无兼容锚点 | 未复核 |
| P2-10 | P2 | IO/ModItemSidecarEngine.cs:259-296 | SavePlayerContainer 读-改-写无锁且非原子，与其它写者交错可丢失更新 | 已落地 |
| P2-11 | P2 | IO/ModItemSidecarEngine.cs:81-82, 443, 655 | _playerTempSwap 依赖调用方严格成对调用，不成对时模组物品在内存中永久置空 | 未复核 |
| P2-13 | P2 | Fusion/Patch_UnifiedInventoryFusion.cs:175-188 | 使用中切换手持物品时外部源扣料被跳过（漏扣，玩家得利方向） | 未复核 |
| P2-14 | P2 | Engine/ContentHookDispatcher.cs:171-182 | Mod 物品完全旁路原版 Item.SetDefaults（不设 active/width/height 等，全依赖 ModItem.SetDefaults） | 未复核 |
| P3-1 | P3 | Fusion/InventoryFusionManager.cs:28 | RegisterSource 中已注册源 Id 为 null 时抛 NRE | 未复核 |
| P3-2 | P3 | Core/Mod.cs:87-99; Core/ModContent.cs:28-47 | 重名模组被静默忽略；同类型第二实例"已 Load 但未注册"状态不一致 | 未复核 |
| P3-3 | P3 | Core/ModPlayer.cs:116-127 | GetModPlayer 兜底实例化不设置 `Mod`，模组代码访问 `instance.Mod.*` 会 NRE | 未复核 |
| P3-4 | P3 | Core/ItemLoader.cs:46-47 | `_itemsByName` 短名键被后注册同名物品覆盖，短名查找有歧义 | 未复核 |
| P3-5 | P3 | Fusion/Patch_UnifiedInventoryFusion.cs:281-302 | 制作统计在 `SubtractPendingRequests` 之后追加外部物品；外部源"未收藏"过滤与原版口径不一致 | 未复核 |
| P3-6 | P3 | Engine/ContentHookDispatcher.cs:78-82; Assets/ModAssetRepository.cs:18-26 | HasOverride 死代码；ModAssetRepository.Request 恒返回 Empty 且缓存空资产 | 未复核 |

> 复核剔除：P2-12——服务器（netMode=2）从不调用 Player.SavePlayer（原版全部 3 个调用点均在非服务器路径：Netplay.cs:559 断线时已先 `Main.SwitchNetMode(0)`、WorldGen.cs:6618 单人退出、WorldGen.cs:6813 自动保存且 Main.cs:19987 明确排除 netMode==2），模组物品写入 .plr 的场景不存在，guard 差异是死代码差异。

问题计数：**P0 = 1，P1 = 3，P2 = 13，P3 = 6，共 23 条**（含 2026-08-30 复核调整）。

---

## 问题详情

### P0-1 Sidecar 写盘非原子 + 损坏文件被空数据覆盖重建，可致数据永久丢失

- 严重度：P0（存档损坏 → 数据丢失）
- 位置：
  - `IO/ModItemSidecarEngine.cs:289-290`（SavePlayerContainer 直接覆盖写）
  - `IO/ModItemSidecarEngine.cs:267-275, 447-459`（读取失败被吞、data 置 null 后重建）
  - `IO/ModItemSidecarEngine.cs:596-604`（OnPlayerSavePrefix 直接覆盖写）
  - `IO/ModItemSidecarEngine.cs:921-930`（OnWorldSavePrefix 直接覆盖写）
- 代码摘录：

```csharp
// SavePlayerContainer / OnPlayerSavePrefix / OnWorldSavePrefix 均为：
if (File.Exists(path))
{
    try { string json = File.ReadAllText(path); data = JsonConvert.DeserializeObject<PlayerSidecarData>(json); }
    catch { }                       // 读取失败：旧数据被静默丢弃
}
if (data == null)
{
    data = new PlayerSidecarData { PlayerName = player.name };   // 以空数据重建
}
...
File.WriteAllText(path, output);    // 直接覆盖，无临时文件
```

对比同文件 `SavePlayerCustomProperty`（ModItemSidecarEngine.cs:393-397）已经采用了 `path + ".tmp"` → `File.Delete` → `File.Move` 的原子写模式，说明原子写在本项目内是明确意图，但三条主保存路径没有采用。

- 问题分析：
  1. `File.WriteAllText` 先截断/重建文件再写入，写一半时崩溃/断电/杀进程会留下截断的 JSON。
  2. 下一次保存时，损坏文件反序列化失败被 `catch { }` 吞掉，`data == null` 后以**空数据**重建并**覆盖写回**——旧文件中所有 Containers / CustomProperties / ModPlayer 数据（含已从原版槽位置空的模组物品唯一副本）被彻底清除。
  3. 世界侧同理：`World_<name>_<id>.tpml_data` 损坏后 `OnWorldLoaded` 抛异常被吞，箱子/展示架中的模组物品无法回填，且下次保存直接写空快照。
- 影响：低概率事件（写盘瞬间崩溃）但后果是**永久性数据丢失**，且用户无任何提示。模组物品在原版 .plr/.wld 中已被置空，Sidecar 是唯一副本。
- 修复建议：三条主保存路径统一改为 tmp 文件 + `File.Move(tmp, path, overwrite: true)` 原子替换；读取失败时保留损坏文件副本（如改名 `.bak`）并告警，而不是以空数据覆盖。

### P1-1 经典魔杖外部源扣料时序错位，外部源被多扣 1 个（重复扣料）

- 严重度：P1（功能错误 / 重复扣料）
- 位置：`Fusion/Patch_UnifiedInventoryFusion.cs:149-188`
- 代码摘录：

```csharp
[HarmonyPatch(typeof(Player), nameof(Player.ItemCheck))]
[HarmonyPrefix]
private static void ItemCheckPrefix(Player __instance, out (...) __state)
{
    ...
    if (!__instance.dontConsumeWand && __instance.itemTimeMax != 0 && __instance.itemTime == __instance.itemTimeMax)
    {
        ... // 记录 (true, tileWand, hasInInv)，hasInInv = 当前背包是否有材料
    }
}
[HarmonyPatch(typeof(Player), nameof(Player.ItemCheck))]
[HarmonyPostfix]
private static void ItemCheckPostfix(Player __instance, (...) __state)
{
    ...
    if (!__state.hadInInventory)
        InventoryFusionManager.ConsumeItem(__instance, __state.wandType);  // 背包无材料 → 扣外部源
}
```

- 原版语义（GameSource/Terraria/Player.cs，已逐行核对）：
  1. `Player.ItemCheck()`（42919 行起）中，`itemTime--` 位于 43165 行；
  2. 放置与 `ApplyItemTime`（`itemTime = itemTimeMax = val`）发生在 `ItemCheck_OwnerOnlyCode`（43183 行调用）→ `PlaceThing`（43946）→ `PlaceThing_Tiles_PlaceIt`（40457 行 ApplyItemTime），即在递减**之后**；
  3. 原版经典魔杖消耗在 43594 行：`!dontConsumeWand && itemTimeMax != 0 && itemTime == itemTimeMax && item.tileWand > 0` 时扫描 `inventory[0..58)` 并 `stack--`。
  - 因此**发起 tick（tick N）内**：进入 ItemCheck 时 `itemTime == 0`，TPML Prefix 条件不成立；中段原版完成放置并消耗背包材料，`itemTime == itemTimeMax == val`；**下一 tick（tick N+1）进入 ItemCheck 时** `itemTime == itemTimeMax == val`（尚未递减），TPML Prefix 条件**此时才成立**，其 `hasInInventory` 读到的是原版已消耗后的背包状态。
- 问题分析：
  - 材料仅在外部源：tick N 原版扣不到，tick N+1 TPML 扣外部 1 个 → 正确（滞后一 tick）。
  - 背包材料 ≥ 2：tick N 原版扣 1，tick N+1 `hasInInventory == true` → 不扣外部 → 正确。
  - **背包材料恰好 1 个且外部源也有**：tick N 原版扣掉最后一个，tick N+1 `hasInInventory == false` → TPML 误判"背包本来就没有"再扣外部 1 个 → **每次放置共消耗 2 个**。
- 影响：同时持有背包材料与外部容器（大背包/药水袋等）材料时，背包最后一个材料被用掉的每一次放置都会多吞 1 个外部材料；静默复现，玩家难以察觉。
- 修复建议：改为 Postfix 捕获"本 tick 原版是否已消耗"（例如对 `PlaceThing_Tiles_PlaceIt` 后的 `itemTime == itemTimeMax` 状态或直接 Postfix `PlaceThing`）判定扣外部；或在 Prefix 阶段以 `itemTime == 0 && 将要发起放置` 作为状态捕获点，保证与原版消耗发生在同一 tick。

### P1-2 CanUseItem 触发条件在常规使用路径恒不成立，ModItem.CanUseItem 基本失效

- 严重度：P1（功能未生效）
- 位置：`Engine/ContentHookDispatcher.cs:298-315`
- 代码摘录：

```csharp
private static bool Player_ItemCheck_Prefix(Player __instance)
{
    if (__instance.CCed) return true;
    Item item = __instance.inventory[__instance.selectedItem];
    if (item != null && !item.IsAir && __instance.itemAnimation > 0
        && __instance.itemAnimation == __instance.itemAnimationMax)   // 关键条件
    {
        bool? canUse = ItemLoader.CanUseItem(item, __instance);
        if (canUse == false) { __instance.itemAnimation = 0; __instance.itemTime = 0; return false; }
        ItemLoader.UseItem(item, __instance);
    }
    return true;
}
```

- 原版时序（GameSource/Terraria/Player.cs）：使用发起在 `ItemCheck` 内 43063-43116 行（`ItemCheck_TryStartUse` → `ItemCheck_StartActualUse` → `ApplyItemAnimation` 置 `itemAnimation = useAnimation`），随后 43143 行 `itemAnimation--`。即发起 tick 结束时 `itemAnimation == useAnimation - 1 < itemAnimationMax`；后续 tick 只会更小；发起 tick **入口处** `itemAnimation == 0`。
- 问题分析：`itemAnimation > 0 && itemAnimation == itemAnimationMax` 在 `ItemCheck` 入口处任何正常使用流程下都无法成立（入口要么为 0，要么已递减过），因此 `ModItem.CanUseItem` 拦截与该处的 `UseItem` 分发在主流程中是死代码。`CanUseItem == false` 无法阻止使用（UseItem 已经由 `ItemCheck_StartActualUse` Postfix 正常触发）。
- 影响：模组作者以为 `CanUseItem` 返回 false 可禁用物品，实际不生效（含 UseItem 分支的重复保险逻辑）；同时若某些非常规路径（如 `SetDummyItemTime`、快速使用）恰好命中条件，会在使用中途把 `itemAnimation/itemTime` 清零并跳过整个 `ItemCheck`，行为不可预期。
- 修复建议：将 `CanUseItem` 检查挂到 `ItemCheck_TryStartUse` / `ItemCheck_CheckCanUse_Inner` 的 Prefix（返回 false 即可干净地否决使用），删除 `Player_ItemCheck_Prefix` 中的死条件分支。

### P1-3 以玩家名/世界名作存档键：同名数据交叉污染、重命名孤儿化

- 严重度：P1（跨角色/跨世界数据污染，审查重点维度）
- 位置：`IO/SidecarSaveManager.cs:45-78`
- 代码摘录：

```csharp
public static string GetPlayerSavePath(Player player)
{
    string name = CleanFileName(player?.name ?? "unknown");
    return Path.Combine(SaveDirectory, $"Player_{name}.tpml_data");
}
public static string GetWorldSavePath()
{
    string name = CleanFileName(Main.worldName ?? "unknown");
    int id = Main.worldID;
    return Path.Combine(SaveDirectory, $"World_{name}_{id}.tpml_data");
}
```

- 问题分析：
  1. 原版以玩家文件路径（`Local Player_<name>.plr`）区分角色，而 Sidecar 仅以 `player.name` 为键。新建同名角色会**直接继承/覆盖**前一个同名角色的模组物品、扩展容器与 CustomProperties——这是跨角色数据污染，且 `SavePlayerContainer`/`SavePlayerCustomProperty` 的读-改-写会把 A 角色的容器数据写进 B 角色文件。
  2. Windows 文件系统大小写不敏感：`CleanFileName`（45-53 行）只替换非法字符、不改大小写，玩家 "test" 与 "TEST" 映射到同一文件。
  3. 玩家/世界重命名后旧文件成为孤儿（新文件从空开始），用户视角即"存档数据全丢"；世界至少还有 `worldID` 参与命名，玩家则完全无稳定标识。
- 影响：多角色/改名场景下的数据污染与"丢失"；与 AGENTS.md 中 Sidecar 设计目标（角色级隔离）不符。
- 修复建议：键改为原版玩家文件标识（`PlayerFileData` 的文件路径/唯一 ID）；兼容旧文件可在首次加载时按名字迁移。`CleanFileName` 建议同时 `ToLowerInvariant()` 归一或追加稳定 ID。

### P2-1 反射访问 ReLogic Asset\<T\> 私有后备字段并以 GetUninitializedObject 构造（规范违例）

- 严重度：P2（项目规范违例 + 兼容隐患）
- 位置：`Core/ItemLoader.cs:31-33, 80-84, 280-284`
- 代码摘录：

```csharp
private static readonly FieldInfo _assetValueField = typeof(Asset<Texture2D>).GetField("<Value>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
private static readonly FieldInfo _assetStateField = typeof(Asset<Texture2D>).GetField("<State>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
private static readonly FieldInfo _assetNameField = typeof(Asset<Texture2D>).GetField("<Name>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
...
var emptyAsset = (Asset<Texture2D>)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Asset<Texture2D>));
_assetNameField?.SetValue(emptyAsset, string.Empty);
_assetStateField?.SetValue(emptyAsset, AssetState.Loaded);
```

- 问题分析：AGENTS.md 第 4.1 条明确"严禁使用反射（FieldInfo/GetValue/Invoke 等）访问原版成员"，且 Krafs.Publicizer 已公开原版与 ReLogic 成员。此处依赖编译期字符串 `"<Value>k__BackingField"` 与 ReLogic 内部布局，ReLogic/游戏更新即静默失效（`?.SetValue` 失败不报错，资产状态错误）。`GetUninitializedObject` 跳过构造函数，Asset 其余实例字段（依赖列表等）保持 null，后续任何触碰这些成员的原版代码存在 NRE 风险（待确认：当前 `Value`/`IsLoaded` 路径可用）。
- 修复建议：改用 Publicizer 强类型直连（`asset.Value = ...; asset.State = ...`）或走 `Asset<T>` 正常构造/`Main.Assets` 注册。

> **【2026-08-30 复核】结论：维持 P2（"待确认"解除）。** 反射违例本身维持；经全文核对 GameSource/ReLogic/ReLogic.Content/Asset.cs，`Asset<T>` 为纯自动属性 POCO——实例成员仅 Name/State/IsDisposed/Source/Value 后备字段，无任何需构造函数初始化的集合/依赖字段；`IsLoaded => State == AssetState.Loaded`（Asset.cs:12）与 `Value`（Asset.cs:20）均只读后备字段，ItemLoader 设置 `<Name>`/`<State>` 后（ItemLoader.cs:81-83）即 IsLoaded == true、Value == null。Value==null 的消费安全性：Asset 内部全部路径有 null guard——`Unload()` 的 `if (Value is IDisposable)`、`Dispose(bool)` 的 `if (disposing && Value != null)`、`SubmitLoadedContent` 覆盖前 `if (Value is IDisposable)`（Asset.cs:33-61,68-84）；空资产仅填充 `TextureAssets.Item` 中原为 null 的未使用槽位（ItemLoader.cs:77-86），无物品 type 指向它们，访问行为与 null 槽位等价或更安全。即 GetUninitializedObject 构造的空资产在 Value/IsLoaded 路径确认可用、无 NRE 风险，但依赖编译期字符串名访问 ReLogic 后备字段仍违反 AGENTS.md 4.1 零反射铁律，Publicizer 直连（`asset.Name = ""; asset.State = AssetState.Loaded;`）即可替代。

### P2-2 反射枚举并写入 ItemID.Sets / PrefixLegacy.ItemSets 静态数组（规范违例边缘）

- 严重度：P2（规范违例边缘；逻辑上正确）
- 位置：`Core/ItemLoader.cs:90-103, 120-133`
- 代码摘录：

```csharp
foreach (FieldInfo field in typeof(ItemID.Sets).GetFields(BindingFlags.Public | BindingFlags.Static))
{
    if (field.FieldType.IsArray)
    {
        Array arr = field.GetValue(null) as Array;
        ...
        field.SetValue(null, newArr);
    }
}
```

- 问题分析：以反射遍历并替换静态数组属于"以反射访问原版成员"。作为批量扩容的通用手段有一定合理性（逐个强类型列出数百个字段不现实），且扩容语义与原版数组兼容；但它在每次 `EnsureArraySizes` 时全量反射扫描（注册期调用，非热路径，性能可接受）。次要问题：对非按物品 ID 索引的数组也会扩容（无害），且新数组元素未按各 Set 的约定初始化（`bool` 默认 false、引用默认 null，与原版尾部默认一致）。
- 修复建议：至少为该处加注释说明豁免理由；或改为启动期一次性扩容（当前每注册一个物品都会全量扫描一遍）。

### P2-3 SafeGameInterfaceLayer 每帧反射 Invoke 调用 DrawSelf

- 严重度：P2（性能 + 规范违例）
- 位置：`Engine/ContentHookDispatcher.cs:740-757`
- 代码摘录：

```csharp
private static readonly MethodInfo _drawSelfMethod = typeof(GameInterfaceLayer).GetMethod("DrawSelf", ...);
protected override bool DrawSelf()
{
    ...
    return (bool)_drawSelfMethod.Invoke(_inner, null);   // 每帧、每个图层
}
```

- 问题分析：`DrawSelf` 为 protected，Publicizer 后可直接 `_inner.DrawSelf()` 强类型调用；当前每帧对约 20 个图层各做一次反射 Invoke（装箱、安全检查），属无谓开销，且违反零反射规范。异常节流（`_errorThrottle++ % 60`）逻辑本身合理。
- 修复建议：改为 Publicizer 直连调用。

### P2-4 ModRecipe 超过 15 种材料静默截断、多个 AddTile 仅取第一个、不支持配方组

- 严重度：P2（边界条件 / 静默错误）
- 位置：`Core/RecipeLoader.cs:124-135`
- 代码摘录：

```csharp
for (int i = 0; i < RequiredItems.Count && i < recipe.requiredItem.Length; i++)   // 超出 maxRequirements(15) 静默丢弃
...
if (RequiredTiles.Count > 0)
{
    recipe.requiredTile = RequiredTiles[0];     // 其余 AddTile 静默忽略
```

- 问题分析：原版 `Recipe.maxRequirements = 15`、`requiredTile` 单值是原版限制，截断不可避免，但**无任何日志/异常**，模组作者配方多了材料会"看起来注册成功却缺材料"。`RequiredItemEntry` 仅以 `itemIdOrRecipeGroup` 原始 ID 注册，未提供 `RecipeGroup` API，含配方组的配方无法正确表达（`CountUnfavoritedMatching` 的 group 消耗链路对 ModRecipe 自身不可达）。
- 修复建议：超出 15 或多个 AddTile 时至少 `ModLoader.Log` 告警；按需补 `AddRecipeGroup` API。

### P2-5 TileItemResolver 缓存未命中时对全量物品做 new Item()+SetDefaults 双重扫描

- 严重度：P2（性能）
- 位置：`Core/TileItemResolver.cs:161-174, 190-199`
- 代码摘录：

```csharp
for (int i = 1; i < ItemID.Count; i++)
{
    Item item = ContentSamples.ItemsByType != null && ContentSamples.ItemsByType.TryGetValue(i, out var it) ? it : null;
    if (item == null) { item = new Item(); item.SetDefaults(i); }
    if (item.createTile == lookupTile && item.placeStyle == style) { ... }
}
...
for (int i = 1; i < ItemID.Count; i++)
{
    Item item = new Item();
    item.SetDefaults(i);              // 全量重设默认值
    if (item.createTile == lookupTile) { ... }
}
```

- 问题分析：`GetTileItemId` 未命中缓存时先遍历 ContentSamples 字典（约 5456+ 项），再退化为对 1..ItemID.Count 逐个 `new Item(); SetDefaults(i)`（SetDefaults 开销大，还会触发 43594 行之后的复杂逻辑链），且"精确匹配"与"宽容匹配"两轮都是全量。该解析器服务于吸管/拾取热路径（ModItemSidecar 生态的放置反查），一次未命中即数千次 Item 构造；结果虽会写缓存，但首个未命中样式会卡顿。
- 修复建议：启动时按 `createTile/placeStyle` 建立反向索引（一次遍历），未命中仅查索引；`SetDefaults` 兜底循环删除或限定范围。

### P2-6 ReloadTextures / 重复加载纹理不 Dispose 旧 Texture2D

- 严重度：P2（资源泄漏，重载路径）
- 位置：`Core/ItemLoader.cs:170-176, 230-233, 240, 266-269, 284`
- 代码摘录：

```csharp
public static void ReloadTextures()
{
    foreach (var kvp in _itemsByType)
    {
        LoadItemTexture(kvp.Value);     // 每次内部 new Texture2D(...) 并直接覆盖 TextureAssets.Item[type]
    }
}
```

- 问题分析：`LoadItemTexture` 每次都创建新 `Texture2D`（rawimg 解码、FromStream、错误兜底三处）后直接写入 `TextureAssets.Item[item.Type]`，旧纹理未被 `Dispose()`，GPU 资源泄漏。触发路径：`ReloadTextures()`（重载/重入世界调用）与 `EnsureTextureLoaded` 反复命中"未加载"判断的场景（如宽高 ≤1 的占位纹理会被反复重建，ItemLoader.cs:304-317）。
- 修复建议：覆盖前 `TextureAssets.Item[item.Type]?.Value?.Dispose()`（确认无共享后）；`EnsureTextureLoaded` 对失败纹理加失败计数防止每帧重建。

### P2-7 GetActiveSources 在锁内执行外部回调且每次分配快照 List

- 严重度：P2（线程安全边界 + 热路径 GC 压力）
- 位置：`Fusion/InventoryFusionManager.cs:61-78`
- 代码摘录：

```csharp
lock (_lock)
{
    var list = new List<IFusionItemSource>(_sources.Count);
    for (...)
    {
        var src = _sources[i];
        if (src != null && src.IsActive(player))   // 外部模组代码在管理器私有锁内执行
            list.Add(src);
    }
    return list;
}
```

- 问题分析：
  1. `src.IsActive(player)` 是外部模组回调，若其中再调用 `RegisterSource/UnregisterSource`（同线程 Monitor 可重入不会死锁，但跨线程注册时回调期间会阻塞；若回调内部等待另一把被注册线程持有的锁则可死锁）。
  2. `HasItem/CountItem/ConsumeItem` 经由 Harmony Postfix 在每帧多次触发，每次 `GetActiveSources` 都分配一个新 List，热路径 GC 压力可观。
- 修复建议：锁内只做 `_sources` 快照拷贝（或使用不可变数组 + `Interlocked.Exchange` 发布），`IsActive` 过滤移出锁外；热路径可复用缓存 List/按 player 维度缓存一帧内的快照。

### P2-8 KeybindLoader 为空壳实现，按键 API 静默失效

- 严重度：P2（公开 API 语义失效）
- 位置：`Core/ModKeybind.cs:39-42`
- 代码摘录：

```csharp
public static bool GetState(string name) => false;
public static bool JustPressed(string name) => false;
public static bool JustReleased(string name) => false;
public static void Update() { }
```

- 问题分析：`RegisterKeybind` 只构造对象不注册任何存储，运行时查询恒 false。公开 API 未实现且无 `NotSupportedException`/日志提示，模组作者绑定的功能会**静默永远不触发**，排查成本高。另外 `ModKeybind.Current` 等实例属性也全部转发到该空壳。相比之下 `ModAssetRepository.Request` 恒返回 Empty（P3-6 一并提及）属于同类占位实现，但资产路径有 `HasAsset/GetFileBytes` 真实数据兜底。
- 修复建议：至少在 `RegisterKeybind` 内记录已注册键名并在 `GetState` 等入口输出一次性告警；或对接 `tContentPatch` 的 KeybindLoader 按键总线。

### P2-9 Sidecar 数据结构无 Schema 版本号

- 严重度：P2（兼容隐患）
- 位置：`IO/ModItemSidecarEngine.cs:44-70`（PlayerSidecarData / WorldSidecarData 定义）
- 代码摘录：`PlayerSidecarData` / `WorldSidecarData` 均无 `Version`/`SchemaVersion` 字段。
- 问题分析：存档格式（Location 命名、Container 结构、CustomData 编码）未来任何演进都无法在读取端区分旧格式；当前 `OnPlayerLoaded` 对字段缺失靠 JSON 默认值兜底，一旦键名/语义调整将出现静默错位。
- 修复建议：为两个数据类增加 `int Version = 1` 并在读取端按版本分支。

### P2-10 SavePlayerContainer 读-改-写无锁且非原子

- 严重度：P2（并发 / 数据一致性）
- 位置：`IO/ModItemSidecarEngine.cs:259-296`
- 代码摘录：见 P0-1 引用的读取段与 `File.WriteAllText(path, output)`。
- 问题分析：与 `SavePlayerCustomProperty`（tmp+move 原子）和 `OnPlayerSavePrefix`（直接覆盖）三方对同一文件做读-改-写，无任何锁。主线程串行调用时安全；一旦任何模组在工作线程调用保存 API（接口未约束），即出现 lost update（例如 CustomProperty 的原子替换被随后以旧快照为基础的容器写覆盖）。
- 修复建议：引入统一的 `SidecarSaveManager` 文件级互斥（`private static readonly object _fileLock`）+ 全部写路径统一走原子替换。

### P2-11 _playerTempSwap 依赖调用方严格成对调用

- 严重度：P2（异常路径数据丢失；触发点部分在范围外）
- 位置：`IO/ModItemSidecarEngine.cs:81-82, 443, 507-508, 655`
- 代码摘录：

```csharp
public static void OnPlayerSavePrefix(Player player)
{
    ...
    _playerTempSwap.Clear();          // 若上一次 Postfix 未执行，此处直接丢弃暂存 → 物品在内存中永久消失
    ...
    array[i] = new Item();            // 槽位被置空
```

- 问题分析：swap 机制要求 Prefix/Postfix 严格成对。调用方 `tContentPatch/ModPatch/Patch_Player.cs:61-89` 中 `OnPlayerSavePrefix` 先执行、随后 `mod.ForTry(...)` 才执行——若 ForTry 抛出异常且 Prefix 未捕获，原版 `SavePlayer` 与 `OnPlayerSavePostfix` 均不执行，玩家背包中的模组物品在本会话内永久变为空气（存档层面 .plr 无模组物品、伴随文件已写、下次读档可恢复部分数据，但当前内存态丢失）。范围外因素，故标"待确认"：`mod.ForTry` 是否保证吞异常需查 tContentPatch 实现。
- 修复建议：引擎侧提供 `TryRollback`/超时兜底；调用方保证 Prefix 全程 try/catch。

> **【2026-08-30 复核】结论：维持 P2（触发链修正、后果加重）。** 成对性风险真实，但原"ForTry 抛异常"路径不成立：`ListHelp.ForTry`（tContentPatch/ModPatch/Utils.cs:34-55）双层 try 全部吞异常（仅 OutputDebug 记录），Patch_Player.cs:71 的 `mod.ForTry(...)` 不会抛出（另 OnPlayerSavePrefix 在第 68 行、先于 ForTry 第 71 行执行，原报告行序描述亦需修正）。真实的不成对路径有两条：a) `OnPlayerSavePrefix` 自身存在裸露异常点——`ItemLoader.GetModItem(it)`（ModItemSidecarEngine.cs:476、541，无 try 包裹）抛出时 Harmony prefix 异常向上传播，原版 SavePlayer 与 Postfix 均不执行；b) 原版 SavePlayer 自身异常——`InternalSavePlayer` 捕获后经 `FancyErrorPrinter.ShowFileSavingFailError` 提示并 `throw;`（GameSource Player.cs:55353-55367），Patch_Player 未定义 Finalizer，Postfix 同样不执行——写盘失败是比 a) 更现实的触发面。后果比原报告更重：不成对后 `_playerTempSwap` 滞留，下一次 SavePlayerPrefix 第 443 行 Clear 丢弃暂存，data.Items 重建后从已空背包重新提取，Sidecar 被空条目覆盖写回（ModItemSidecarEngine.cs:596-604 直接覆盖）——持久层唯一副本也丢失，与 P0-1 的"非原子写 + 损坏重建"链路叠加。

### P2-12【已复核剔除·误报】服务器端跳过玩家 Sidecar，模组物品按原样写入 .plr（待确认）

- 严重度：P2（多端一致性；触发点在范围外）
- 位置：调用方 `tContentPatch/ModPatch/Patch_Player.cs:63-64`：`if (Main.netMode != 0 && Main.netMode != 1) return;`（netMode==2 即服务器直接跳过 Sidecar 前后置）；对比 `Patch_WorldFile.cs:17-18` 的世界保存 guard `Main.netMode != 0 && Main.dedServ == false` 允许服务器执行。
- 问题分析：服务器上玩家模组物品不会被移出槽位，`Player.SavePlayer` 会把 `type >= 6200` 的非法 ID 写入 .plr（原版读取端无 TPML 前缀拦截时 `Item.SetDefaults` 走未知类型分支）。玩家/世界两侧 guard 口径不一致，疑似疏漏而非设计。
- 修复建议：统一口径；若不支持服务器生态，至少在检测到 netMode==2 时告警。

> **【2026-08-30 复核】结论：误报（整条剔除）。** guard 口径差异本身属实：Patch_Player.cs:64/78 `if (Main.netMode != 0 && Main.netMode != 1) return;`（netMode==2 跳过 Sidecar）对比 Patch_WorldFile.cs:19/29 的世界侧 guard 允许服务器执行。但后果链不存在：原版 `Player.SavePlayer` 全部 3 个调用点均在非服务器路径——Netplay.cs:559（客户端断线，第 556 行 `Main.SwitchNetMode(0)` 先于 SavePlayer 执行，调用时 netMode 已是 0）、WorldGen.cs:6618（单人保存退出）、WorldGen.cs:6813（自动保存，Main.cs:19987 明确 `if (netMode != 2)` 才调用）——即服务器从不写 .plr。SSC（服务器侧角色）另有双保险：`if (!Main.ServerSideCharacter)` 才写文件（Player.cs:55373），且 `InternalSavePlayerFile` 开头 `if (playerFile.ServerSideCharacter) return;`（Player.cs:55360-55362）。因此 guard 差异是死代码差异，无任何运行时后果。

### P2-13 使用中切换手持物品时外部源扣料被跳过

- 严重度：P2（罕见路径）
- 位置：`Fusion/Patch_UnifiedInventoryFusion.cs:175-188`（Postfix 再次校验 `inventory[selectedItem].tileWand`；见 P1-1 时序分析）
- 问题分析：外部材料放置发生在 tick N，而 TPML 扣料延迟到 tick N+1 才以"当前手持物品"为条件；若玩家在两 tick 之间切换了手持物品，Postfix 直接不扣料 → 免费放置一次。方向上玩家得利，频率低。
- 修复建议：与 P1-1 一并重构扣料时机后自然消除。

### P2-14 Mod 物品完全旁路原版 Item.SetDefaults

- 严重度：P2（兼容隐患 / 设计权衡）
- 位置：`Engine/ContentHookDispatcher.cs:171-182`
- 代码摘录：

```csharp
private static bool Item_SetDefaults_Prefix(Item __instance, int Type)
{
    var modItem = ItemLoader.GetItem(Type);
    if (modItem == null) return true;
    __instance.type = Type;
    __instance.stack = 1;
    __instance.prefix = 0;
    ItemLoader.SetDefaults(__instance);
    return false;      // 跳过原版 SetDefaults 全部逻辑
}
```

- 问题分析：原版 `SetDefaults` 还负责 `active`、`width/height`、`ResetStats`、稀有度/价值等基础字段；Prefix 直接短路意味着 ModItem.SetDefaults 必须手工补齐全部字段，漏一个就是隐形成/不可拾取等隐性 bug。另注：`ItemLoader.Register` 中 `sample.netDefaults(type)`（ItemLoader.cs:57-63）被该 Prefix 接住后可正常工作，`ContentSamples.ItemsByType` 为字典可容纳 6200+（已核实 Terraria/ID/ContentSamples.cs:817），此处无越界问题。
- 修复建议：Prefix 中先复制一次原版对"未知类型"的兜底路径（active/width/height 默认值）再交给 ModItem.SetDefaults，降低模组作者负担。

### P3-1 RegisterSource 中已注册源 Id 为 null 时抛 NRE

- 严重度：P3
- 位置：`Fusion/InventoryFusionManager.cs:28`
- 代码摘录：`_sources.RemoveAll(s => s.Id.Equals(source.Id, StringComparison.OrdinalIgnoreCase));`
- 问题分析：已注册源若实现 `Id => null`，注册第二个源时 `NullReferenceException`（且发生在 lock 内）。`UnregisterSource` 对参数判空但对存量源未判空。
- 修复建议：`string.Equals(s.Id, source.Id, OrdinalIgnoreCase)`。

### P3-2 重名模组静默忽略；同类型第二实例"已 Load 未注册"

- 严重度：P3
- 位置：`Core/ModContent.cs:28-47`；`Core/Mod.cs:87-99`
- 代码摘录：

```csharp
// ModContent.RegisterMod
if (_mods.TryGetValue(mod.Name, out Mod existing) && !ReferenceEquals(existing, mod))
    return;                                    // 静默丢弃，无日志

// Mod.AddContent
_content.Add(content);
content.Load(this);
ModContent.RegisterContent(content);           // 同类型已存在时此处被拒，但 hook 已注册
ContentHookDispatcher.RegisterHookInstances(new[] { content });
```

- 问题分析：同名模组冲突不告警；`AddContent` 对同类型重复实例先加载、先挂 hook，再被 `RegisterContent` 按 Type 去重拒绝，导致该实例处于"活跃但 `ModContent.GetContent` 不可见"的不一致状态（受影响面小：`RegisterHookInstances` 有 `Contains` 去重，但 `_allContent`/`_instances` 缺失）。
- 修复建议：两处拒绝路径补充告警日志；`AddContent` 把去重判断前置到 `Load` 之前。

### P3-3 GetModPlayer 兜底实例化不设置 Mod

- 严重度：P3
- 位置：`Core/ModPlayer.cs:116-127`
- 代码摘录：

```csharp
// 兜底直接实例化
var instance = (T)Activator.CreateInstance(typeof(T), true);
instance.Player = player;
instance.Initialize();      // 未设置 instance.Mod
```

- 问题分析：当 `T` 未被任何模组注册（或 IsLoadingEnabled 过滤后）时兜底实例化，`Mod == null`；模组代码在 Initialize/SaveData 中访问 `Mod.Logger`/`Mod.Name` 即 NRE。且"未注册也实例化"本身让失效内容仍然参与运行。
- 修复建议：兜底路径删除或返回 null 并告警；至少补 `instance.Mod = ...`。

### P3-4 _itemsByName 短名键被后注册同名物品覆盖

- 严重度：P3
- 位置：`Core/ItemLoader.cs:46-47`
- 代码摘录：

```csharp
_itemsByName[item.FullName] = type;
_itemsByName[item.Name] = type;     // 两个模组各有 "IronIngot" 时后者覆盖前者
```

- 问题分析：`ItemType(modName, itemName)` 优先全名匹配不受影响，但短名回退（506-509、516-522 行）与 `ModContent.ItemType(fullName)` 的短名回退会静默解析到后注册者。同名跨模组物品的引用歧义。
- 修复建议：短名冲突时保留首注册并在日志提示歧义。

### P3-5 制作统计口径差异（SubtractPendingRequests 顺序、未收藏过滤）

- 严重度：P3
- 位置：`Fusion/Patch_UnifiedInventoryFusion.cs:281-302`
- 代码摘录：Postfix 中 `CollectUnfavoritedItems` 后调用 `Recipe.AddFakeCountsForItemGroups()`（已核实原版 `AddFakeCountsForItemGroups` 为赋值语义，Recipe.cs:409-417，重复调用无叠加问题；但原版 `CollectItemsToCraftWithFrom` 末尾的 `CraftingRequests.SubtractPendingRequests()`（Recipe.cs:372）发生在 Postfix 追加**之前**）。
- 问题分析：待处理合成请求（多人）未从外部源计数中扣除，制作 UI 可用数量轻微虚高；外部源按 `!favorited` 过滤而原版背包统计含收藏物品，是有意的"保护收藏"策略但与原版口径不一致（UI 显示数量与可合成数量在边缘情况下不一致）。均无物品损失。
- 修复建议：Postfix 中追加外部物品后自行调用 `CraftingRequests.SubtractPendingRequests()` 等价扣除。

### P3-6 死代码与恒空实现

- 严重度：P3
- 位置：`Engine/ContentHookDispatcher.cs:78-82`（`HasOverride` 无调用方）；`Assets/ModAssetRepository.cs:18-26`（`Request<T>` 恒返回 `Asset<T>.Empty` 并把空资产写入缓存，与 `Mod.GetFileBytes` 真实文件能力并存，语义易混淆）；`Core/ModContent.cs:143-146`（`Request<T>` 忽略泛型参数恒返回 `Asset<Texture2D>.Empty`）。
- 问题分析：均为占位/遗留代码，无运行时危害，但会误导调用方以为资产已加载。
- 修复建议：删除 `HasOverride`；占位 Request 至少注释标明"未实现"。

---

## 总体评价

**代码质量印象**：TPML.Content 的整体骨架清晰（Content 注册 / Hook 分发 / Fusion 调度 / Sidecar 持久化分层明确），Harmony Patch 的方法签名绑定经逐条核对与原版 1.4.4 完全吻合（含可选参数、重载消歧、私有方法名），说明对原版 API 做过认真对表；`CraftingRequests`/`FlexibleTileWand`/`FindPaintOrCoating` 的扣料协同（引用共享 + Postfix 兜底 + 通知持久化）设计思路正确。`cachedItemSpawnsByType` 扩容补 -1、TagCompound 的 JToken 兼容分支等细节也体现了对原版语义的核对。

**共性风险**：
1. **Sidecar 的可靠性强依赖"单线程串行 + 文件不损坏"两个理想假设**——非原子写、损坏即重建、玩家名作键，三者叠加构成唯一的 P0 级数据丢失链，建议优先统一为"原子替换 + 锁 + 坏文件隔离"。
2. **状态机对原版 tick 时序的假设未经源码级验证**——P1-1/P1-2 两个问题都源于"以 ItemCheck 入口状态近似原版中段状态"，这类 Patch 建议一律改为在原版动作发生点（PlaceThing/CheckCanUse）就近拦截。
3. **反射残留**——Asset\<T\> 后备字段、每帧 DrawSelf Invoke 等均可用 Publicizer 直连替换，符合项目零反射铁律。
4. **占位实现无告警**——KeybindLoader、ModAssetRepository 等空壳 API 会把"功能不存在"伪装成"功能正常"，建议至少加一次性告警。

以上问题均有明确代码依据；P2-11/P2-12 的触发链部分位于 tContentPatch（审查范围外），已在条目中标注关联位置，建议后续对该目录做一轮配套复审。
