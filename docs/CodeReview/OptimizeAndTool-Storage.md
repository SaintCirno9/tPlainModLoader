# OptimizeAndTool (Storage/BigBag) 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）；日期：2026-08-29
- 审查范围与规模：
  - `tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/Storage/`（AccessoryBox、ItemContainer、Core 全部子目录）
  - `tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/BigBag/`
  - 合计 31 个 .cs 文件，5889 行（排除 bin/obj）。审查方式：只读人工审查 + 对照 `GameSource/Terraria` 原版源码与 `TPML.Content`/`tContentPatch` 框架源码查证 API 语义。
- 严重度统计：P0 = 0，P1 = 4，P2 = 11，P3 = 8。

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|------|--------|------|------|------|
| P1-1 | P1 | Patch_ItemContainerInteractions.cs:161-215；Patch_BigBagPickup.cs:12-58 | GetItem 全局拦截过宽，从原版箱子/虚空袋取物被自动吸回容器 | 已落地 |
| P1-2 | P1 | Patch_ItemContainerInteractions.cs:161；Patch_BigBagPickup.cs:15 | 两个无优先级 Prefix patch 同一 Player.GetItem，执行顺序不确定且互相吞没 | 已作废 |
| P1-3 | P1 | AccessoryBagItem.cs:579,631,660 | LoadData 忽略存档 totalSlots，缩减容量配置后读档物品静默丢失 | 已落地 |
| P1-4 | P1 | AccessoryBagDuplicateCleaner.cs:39-47 | 重复 BagID 袋子被 TurnToAir 直接删除，内容无补偿掉落 | 已落地 |
| P2-1 | P2 | UniversalBagSlot.cs:70-123；Patch_AccessoryBagInteractions.cs:158-178 | 收藏（favorited）保护不一致，收藏物品可被拿走/Shift 转移 | 未复核 |
| P2-2 | P2 | Patch_BigBagShiftTransfer.cs:49-58 | cursorOverride==9 无来源校验，Journey 研究菜单 Shift 献祭被劫持存入大背包 | 未复核 |
| P2-3 | P2 | BigBag.cs:814-819；tContentPatch/ModPatch/Patch_Player.cs:88-98 | 角色列表预览即触发 LoadForPlayer，内存数据与 ActivePlayerName 被预览角色覆盖 | 未复核 |
| P2-4 | P2 | AccessoryBagItem.cs:52；AccessoryBagPlayer.cs:66-68 | IsValidBagItem 以 prefix>0 放行任意带修饰物品入袋并参与属性挂载 | 未复核 |
| P2-5 | P2 | ModItemSidecarEngine.cs:259-296；BigBag.cs:809 | Sidecar 容器保存为非原子读改写，且每次存档双写同一文件放大损坏窗口 | 已落地 |
| P2-6 | P2 | BigBag.cs:764,807 | 同名角色共享 Sidecar 文件且 ActivePlayerName 仅按名字判定 | 已落地 |
| P2-7 | P2 | BigBagInventoryAdapter.cs:33-36；AccessoryBagDuplicateCleaner.cs:21-25 | 容器可嵌套存入大背包，嵌套容器语义未定义且不在防重复扫描范围 | 未复核 |
| P2-8 | P2 | UniversalBagWindow.cs:534-551；BigBag.cs:165 | 筛选态 RebuildSlots 中扩容触发 OnCapacityChanged 重入，UI 槽位元素重复 | 未复核 |
| P2-9 | P2 | UniversalBagWindow.cs:445-455,685-703,759 | UI 全量重建 + 双次 Recalculate + 每帧 Asset.Request 的性能热点 | 未复核 |
| P2-10 | P2 | AccessoryBagPlayer.cs:18-185 | 每 tick 重扫全部袋子并触发全部套装 Effect，性能与平衡隐患 | 未复核 |
| P2-11 | P2 | AccessoryBagPlayer.cs:192-202 | 垃圾桶"保护"立即清空袋子并重置 BagID，不可撤销 | 未复核 |
| P3-1 | P3 | AccessoryBagFusionSource.cs:32-45；InventoryFusionManager.cs:355-357 | Fusion 源返回临时数组，消耗到 0 时袋内残留 stack<=0 死对象 | 未复核 |
| P3-2 | P3 | BigBag.cs:761-766 | BigBagStorage.SaveNow 无任何调用点（死代码） | 未复核 |
| P3-3 | P3 | BigBag.cs:28,54 | HotKey 配置项已迁移 ModKeybind 仍暴露，修改无效 | 未复核 |
| P3-4 | P3 | Patch_ItemContainerInteractions.cs:188-198 | 自动吸入后不刷新配方列表，与饰品袋行为不一致 | 未复核 |
| P3-5 | P3 | Patch_ItemContainerInteractions.cs:150；Patch_AccessoryBagInteractions.cs:197 | 中键检测篡改 PlayerInput.MouseInfoOld 有全局副作用 | 未复核 |
| P3-6 | P3 | BigBag.cs:85-106 | EnsureCapacitySafety 用空 catch 吞掉全部异常 | 未复核 |
| P3-7 | P3 | Patch_ItemContainerInteractions.cs:116-133 | 药水袋 Shift 转移缺少 OverrideLeftClick 拦截层（与 BigBag 不对称） | 未复核 |
| P3-8 | P3 | UniversalBagWindow.cs:474,593 | RebuildSlots 中 contentArea.Height 被连续设置两次，前者无效 | 未复核 |

## 问题详情

### P1-1 GetItem 全局拦截过宽，从原版箱子/虚空袋取物被自动吸回容器

- **严重度**：P1（功能错误，取物流程被劫持）
- **位置**：`Content/Storage/ItemContainer/Patch_ItemContainerInteractions.cs:161-215`；`Content/BigBag/Patch_BigBagPickup.cs:15-58`；`Content/Storage/AccessoryBox/Patch_AccessoryBagInteractions.cs:73`
- **代码摘录**：
  ```csharp
  [HarmonyPatch(typeof(Player), nameof(Player.GetItem), typeof(Item), typeof(GetItemSettings))]
  [HarmonyPrefix]
  public static bool GetItemPrefix(Player __instance, Item newItem, GetItemSettings settings, ref Item __result)
  {
      ...
      if (ItemContainerItem.IsTransferringOut) return true;   // 仅防护自身取出路径
      ...
      if (TryAutoStoreInArray(__instance.inventory) || ... )  // 扫描背包/银行中的容器实体
      {
          __result = new Item();
          return false;                                       // 吸入药水袋/旗帜盒，跳过原版入包
      }
  ```
- **问题分析**：`Player.GetItem` 是原版所有"物品进入背包"的统一入口，覆盖：掉落物拾取、从箱子 Shift 取出（`cursorOverride == 8` 分支调用 `GetItem`）、箱子界面 Loot All（`GetItemSettings.LootAll`）、虚空袋流程等。该 Prefix 只用 `ItemContainerItem.IsTransferringOut` 防护了自家窗口的取出路径，对**从原版箱子取物到背包**的场景没有任何 settings/来源过滤：
  1. 玩家打开原版箱子（`chest >= 0`）取出药水 → `GetItem` → 背包中若有 `AutoStorage` 开启的药水袋 → 物品被直接吸入袋子（`__result = new Item()`），永远无法进入背包，除非手动关闭所有袋子/容器的自动收纳；
  2. 大背包侧（`Patch_BigBagPickup.GetItemPrefix`）同理：`AutoStackOnPickup` 开启时，从箱子取出的物品若大背包已有同类会被直接堆进大背包；
  3. `Patch_AccessoryBagInteractions.HandleQuickHoverTransfer`（73 行）按 `]` 从饰品袋提取物品时调用 `player.GetItem` 且**未设置** `IsTransferringOut`：提取药水时若背包内有 AutoStorage 药水袋，物品会被立即吸回药水袋，提取动作失效。
- **影响**：用户无法按原版习惯把物品从箱子/虚空袋取出到背包；`]` 快捷提取被自动收纳吞掉。不丢数据，但核心取物流程被破坏。
- **修复建议**：将拦截条件收紧到"真实世界拾取"场景（如 `settings == GetItemSettings.RegularItemPickup` 或来源为掉落物），或为"从容器取出"统一使用 `IsTransferringOut` 风格的令牌；`HandleQuickHoverTransfer` 补 `IsTransferringOut` 包裹。

### P1-2 两个无优先级 Prefix patch 同一 Player.GetItem，执行顺序不确定且互相吞没

- **严重度**：P1（确定的 Harmony 语义问题，行为不可控）
- **位置**：`Patch_ItemContainerInteractions.cs:161`（`GetItemPrefix`）；`Patch_BigBagPickup.cs:15`（`GetItemPrefix`）
- **代码摘录**：两个类均声明
  ```csharp
  [HarmonyPatch(typeof(Player), nameof(Player.GetItem), typeof(Item), typeof(GetItemSettings))]
  [HarmonyPrefix]
  public static bool GetItemPrefix(...)   // 都可能 return false
  ```
- **问题分析**：Harmony 多个 Prefix 在未指定 `[HarmonyPriority]` 时同优先级按应用顺序执行，且任一 Prefix `return false` 会跳过**后续所有 Prefix 与原方法**。因此"药水袋/旗帜盒自动吸入"与"大背包自动堆叠"哪个先生效完全取决于 patch 应用顺序（类加载/静态构造顺序），不可控；先执行者完全吸收时另一个功能对同一物品永远不生效（例如大背包已有同类药水时，药水袋的 AutoStorage 对拾取药水形同虚设，或反之）。
- **影响**：自动收纳优先级不确定，跨次启动/加载顺序变化时行为漂移；后执行的 Prefix 的功能被静默吞没。
- **修复建议**：合并两个 Prefix 为一个统一调度入口（按各自 Priority 显式排序处理），或为两 patch 显式设置 `[HarmonyPriority]` 并在逻辑上保证级联（前一级只部分吸收时继续交给下一级）。

### P1-3 AccessoryBagItem.LoadData 忽略存档 totalSlots，缩减容量配置后读档物品静默丢失

- **严重度**：P1（数据丢失路径）
- **位置**：`Content/Storage/AccessoryBox/AccessoryBagItem.cs:579,631,660`（SaveData 侧 530 行）
- **代码摘录**：
  ```csharp
  // SaveData: 明确写了 totalSlots
  tag["totalSlots"] = personalInventory != null ? personalInventory.Length : 40;
  // LoadData: 只用当前配置重建容量，从不读取 totalSlots
  int cap = Math.Max(10, Math.Min(150, AccessoryBagConfig.TotalSlots.val));
  personalInventory = new Item[cap];
  ...
  if (id > 0 && slot >= 0 && slot < cap)   // 超界物品直接跳过，无掉落补偿
  ```
- **问题分析**：`SaveData` 保存了 `totalSlots`（还兼容保存了每个物品的 `slot` 索引），但 `LoadData` 用**当前配置值** `AccessoryBagConfig.TotalSlots.val` 重建数组。当玩家把容量配置从大改小（如 100 → 20）后读档，槽位 20~99 中的物品在反序列化循环中被 `slot < cap` 条件直接丢弃，且不像 `ResizeToConfig`（512-522 行）那样对溢出物品调用 `GetOrDropItem` 补偿——物品静默蒸发。对照：`ItemContainerItem`（药水袋/旗帜盒）容量是编译期常量（200/500）无此问题；BigBag 走 `LoadPlayerContainer` 的 `maxSlot + 1` 自适应扩容也无此问题。
- **影响**：改配置后读档，饰品袋内超出新容量的所有物品永久丢失且无任何提示。
- **修复建议**：`LoadData` 优先读取存档 `totalSlots`（取 `Math.Max(存档值, 当前配置)`），超界物品复用 `ResizeToConfig` 的掉落补偿逻辑。

### P1-4 重复 BagID 袋子被 TurnToAir 直接删除，内容无补偿掉落

- **严重度**：P1（物品+内容物丢失路径）
- **位置**：`Content/Storage/AccessoryBox/AccessoryBagDuplicateCleaner.cs:39-47`
- **代码摘录**：
  ```csharp
  if (seen.Contains(bag.BagID))
  {
      it.TurnToAir();
      Main.NewText($"[AccessoryBag] 检测到重复饰品袋 {bag.ShortID}，已自动安全清理。", Color.OrangeRed);
  }
  ```
- **问题分析**：`AccessoryBagItem.Clone`（679 行）中 `clone.BagID = BagID` 使克隆袋与原袋共享 GUID（`ItemLoader.OnItemCloned` 会在 TPML 复制物品时调用）。一旦两个同 BagID 的袋子同时出现在背包/银行（任何产生物品副本的场景），30 tick 后后者被 `TurnToAir` 整体删除。删除的是**袋子实物本身**，其 `personalInventory` 中的全部饰品既不掉落也不返还，仅弹一条提示。作为防复制手段可以理解，但至少应把袋内物品 `DropAllItems` 落地再删除袋子。另注意 `BigBag.Slots` 不在扫描数组内（仅 inventory + 4 个 bank），大背包里的同 ID 袋子不会被清理，防护并不完整（见 P2-7）。
- **影响**：一旦触发防重复逻辑，玩家损失一整个袋子及其全部内容且不可恢复。
- **修复建议**：检测到重复 BagID 时，不删除任何袋子，而是合并两个袋子的内容到**容量/物品数量较多的那个袋子**，删除另一个空袋或余出的袋子。这样既防止了物品丢失，也自然解决了重复 ID 问题。

### P2-1 收藏（favorited）保护不一致，收藏物品可被拿走/Shift 转移

- **严重度**：P2（边界条件/交互不一致）
- **位置**：`Content/Core/UniversalBagSlot.cs:70-88,91-98,115-122`；`Patch_AccessoryBagInteractions.cs:158-178`
- **代码摘录**：
  ```csharp
  // UniversalBagSlot.LeftClick 拿取：无 favorited 检查
  Main.mouseItem = item.Clone();
  bag.Slots[slotIndex] = new Item();
  // Patch_AccessoryBagInteractions.LeftClickPrefix Shift 存入：无 item.favorited 检查
  currentBag.personalInventory[i] = item.Clone();
  inv[slot] = new Item();
  ```
- **问题分析**：原版中收藏物品在物品栏不可被鼠标拿取、不可被 Shift 转移（`PickItemMovementAction` 对 favorited 返回不可移动）。本实现中：容器内收藏物品可被左键直接拿走、可被交换换出、可被 Shift 提取（而 DrawSelf 303 行却用 `!item.favorited` 才显示快速转移光标，UI 暗示与实际行为矛盾）；饰品袋 Patch 的"窗口打开时 Shift+左键存入"分支也绕过了 `TryDepositFromSlot` 的 favorited 检查（对照 `Patch_BigBagShiftTransfer.cs:29` 与 `ItemContainerItem.TryDepositFromSlot:164` 都有检查）。
- **影响**：收藏锁定语义在容器内失效/不一致，玩家收藏保护的物品可能被意外转移。
- **修复建议**：`UniversalBagSlot.LeftClick/RightClick` 与 `Patch_AccessoryBagInteractions.LeftClickPrefix` 分支 2 统一补 `favorited` 检查，与 `TryDepositFromSlot` 对齐。

### P2-2 cursorOverride==9 无来源校验，Journey 研究菜单 Shift 献祭被劫持

- **严重度**：P2（罕见路径功能劫持）
- **位置**：`Content/BigBag/Patch_BigBagShiftTransfer.cs:49-58`
- **代码摘录**：
  ```csharp
  if (Main.cursorOverride == 9)
  {
      if (BigBag.TryPlacingInBigBag(inv, slot, justCheck: false))
      { ... __result = true; return false; }
  }
  ```
- **问题分析**：原版 `ItemSlot.OverrideLeftClick` 的 `cursorOverride == 9` 分支除箱子转移外还处理创意模式研究菜单（`Main.CreativeMenu.IsShowingResearchMenu()` → `SwapItem + SacrificeItemInSacrificeSlot`）。原版 `GetAlternateClickAction` 在研究菜单 Shift 点击时同样返回 `TransferToChest`（cursor 9）。该 Prefix 只要 `ModifyInterfaceLayers.BigBagIsOpen` 就按 9 拦截，无 `IsShowingResearchMenu()` 排除：大背包窗口开着时，在研究菜单 Shift 点击物品会被直接塞进大背包而不是献祭研究。
- **影响**：Journey 模式研究流程被劫持（物品进了大背包，研究进度不变）。
- **修复建议**：Prefix 开头增加 `if (Main.CreativeMenu.IsShowingResearchMenu() || Main.InReforgeMenu || Main.InGuideCraftMenu) return true;` 排除原版特殊菜单。

### P2-3 角色列表预览即触发 LoadForPlayer，内存数据与 ActivePlayerName 被预览角色覆盖

- **严重度**：P2（状态漂移，依赖后续钩子纠正）
- **位置**：`Content/BigBag/BigBag.cs:814-819`；`tPlainModLoader/tContentPatch/ModPatch/Patch_Player.cs:88-98`
- **代码摘录**：
  ```csharp
  [HarmonyPatch("LoadPlayer")]   // Player.LoadPlayer（静态）
  [HarmonyPostfix]
  public static void LoadPlayerPostfix(PlayerFileData __result)
  { ... mod.ForTry(item => item.LoadPlayerPostfix(res)); }   // → BigBagStorage.LoadForPlayer
  ```
- **问题分析**：原版主菜单加载角色列表时会对**每个**角色调用 `Player.LoadPlayer` 用于预览，因此 `BigBagStorage.LoadForPlayer` 会被列表中每个角色依次触发：`BigBag.Slots` 被最后一个预览角色的数据覆盖、`ActivePlayerName` 漂移为该预览角色名。当前防护链（`Patch_PlayerFileData.SetAsActivePostfix` 先 `ResetContainers` 再重载、`BigBagWindow.OnOpen` 校验名字兜底、`SavePlayerPrefix` 名字不匹配拒写）能纠正最终状态，但正确性依赖"SetAsActive 必然在其后执行"的时序假设，任何跳过 `SetAsActive` 的新增入口（如"快速继续"类功能）都会导致读错数据/拒写丢档。同构问题也存在于 Sidecar 引擎的 `OnPlayerLoaded` 广播。
- **影响**：正常流程无损坏；脆弱的时序耦合，扩展入口时容易踩坑。
- **修复建议**：`LoadForPlayer` 内区分"预览加载"与"激活加载"（如校验 `player == Main.LocalPlayer` 或 `playerFile.IsPlayerRunning`），仅在激活态加载。

### P2-4 IsValidBagItem 以 prefix>0 放行任意带修饰物品入袋并参与属性挂载

- **严重度**：P2（准入逻辑过宽）
- **位置**：`Content/Storage/AccessoryBox/AccessoryBagItem.cs:52`；`AccessoryBagPlayer.cs:66-68`
- **代码摘录**：
  ```csharp
  return item.accessory || item.headSlot >= 0 || item.bodySlot >= 0 || item.legSlot >= 0 || item.defense > 0 || item.prefix > 0;
  ...
  if (AccessoryBagConfig.AllowPrefixRoll.val && (it.accessory || it.prefix > 0))
      This.GrantPrefixBenefits(it);
  ```
- **问题分析**：`prefix > 0` 意味着几乎所有带修饰语的物品（Legendary 剑、Godly 镐、带前缀的武器/工具等）都满足饰品袋准入；并且 `UpdateEquipsPostfix` 中对袋内这类物品调用 `GrantPrefixBenefits`（原版私有成员，Publicizer 直连，符合规范），即**袋内任意带前缀武器的前缀属性都会常驻生效**。若为有意设计应显式说明；若非有意，则是准入判定被"防御 > 0 || prefix > 0"两个尾条件放大。
- **影响**：饰品袋变成"前缀属性挂载器"，平衡性与命名（"饰品袋"）不符。
- **修复建议**：若非有意，将准入收紧为 `accessory || headSlot/bodySlot/legSlot >= 0`；`AllowPrefixRoll` 也应限定 `it.accessory`。

### P2-5 Sidecar 容器保存为非原子读改写，且每次存档双写同一文件放大损坏窗口

- **严重度**：P2（存档安全隐患，放大引擎已知问题；引擎侧已知问题另册收录，此处聚焦存储模组调用方式）
- **位置**：`TPML.Content/IO/ModItemSidecarEngine.cs:259-296`（`SavePlayerContainer`）；`Content/BigBag/BigBag.cs:809`（`BigBagPlayer.SavePlayerPrefix`）
- **代码摘录**：
  ```csharp
  // SavePlayerContainer: 读整个 JSON → 替换一个 key → 全量覆盖写回（非原子）
  string json = File.ReadAllText(path);
  data = JsonConvert.DeserializeObject<PlayerSidecarData>(json);
  ...
  data.Containers[containerKey] = SerializeSlots(items);
  File.WriteAllText(path, output);            // 对比 SavePlayerCustomProperty 有 .tmp+File.Move 原子写
  ```
- **问题分析**：同一 Sidecar 文件（`Player_<name>.tpml_data`）在保存玩家时被写两次：先 `Patch_Player.SavePlayerPrefix` → `ModItemSidecarEngine.OnPlayerSavePrefix` 全量写一次（599 行，同样非原子），随后 `mod.ForTry` → `BigBagPlayer.SavePlayerPrefix` → `SavePlayerContainer` 再"读改写"一次。读改写窗口期崩溃/掉电会导致文件损坏，而下一次读取失败时 `data == null` 会新建空数据覆盖写回，**饰品袋/药水袋/旗帜盒的物品级 CustomData 与大背包容器数据全部丢失**。存储模组无法修复引擎，但"双写"把风险窗口扩大了一倍，且 `SaveNow`（若被启用为周期保存）会在任意时刻引入额外读改写。
- **影响**：崩溃时可能损坏伴随存档并连带丢失所有容器与 ModItem 自定义数据。
- **修复建议**：模组侧至少合并为单次写入（BigBag 数据并入 `OnPlayerSavePrefix` 的容器收集，或在 `SavePlayerPostfix` 写）；推动引擎侧 `SavePlayerContainer` 采用与 `SavePlayerCustomProperty` 一致的 `.tmp + File.Move` 原子写。

### P2-6 同名角色共享 Sidecar 文件且 ActivePlayerName 仅按名字判定

- **严重度**：P2（兼容隐患/跨角色污染）
- **位置**：`Content/BigBag/BigBag.cs:764,807`
- **代码摘录**：
  ```csharp
  if (player == null || string.IsNullOrEmpty(ActivePlayerName) || player.name != ActivePlayerName) return;
  ...
  if (!string.IsNullOrEmpty(BigBagStorage.ActivePlayerName) && playerFile.Player.name == BigBagStorage.ActivePlayerName)
  ```
- **问题分析**：Sidecar 路径按 `Player_<name>.tpml_data` 生成（引擎按名字寻址），两个同名角色必然共享同一文件；模组侧 `ActivePlayerName` 与写入校验也只比较名字。玩家 A（"Test"）的大背包数据会被同名的玩家 B（"Test"）读出并覆盖写回。这是引擎层设计（已知），模组侧完全依赖名字使风险固化。
- **影响**：同名角色间大背包数据互相覆盖（后保存者胜），属于静默数据污染。
- **修复建议**：短期内至少在文档/UI 标注同名风险；长期推动 Sidecar 路径混入角色文件唯一标识（如 PlayerFileData 的 UUID/路径哈希）。

### P2-7 容器可嵌套存入大背包，嵌套容器语义未定义且不在防重复扫描范围

- **严重度**：P2（边界条件/语义未定义）
- **位置**：`Content/BigBag/BigBagInventoryAdapter.cs:33-36`；`AccessoryBagDuplicateCleaner.cs:21-25`
- **代码摘录**：
  ```csharp
  public bool MeetEntryCriteria(Item item, int targetSlot = -1)
      => item != null && !item.IsAir;      // 大背包接受一切物品，包括其他容器实体
  ```
- **问题分析**：大背包准入无任何过滤，可把饰品袋/药水袋/旗帜盒实体（含其全部内容）存入。序列化层面引擎支持嵌套（`SerializeSlots` 会递归保存袋子的 `CustomData`），但：嵌套在大背包中的袋子不参与 `AccessoryBagCacheManager` 扫描（被动属性失效，合理），也**不在** `AccessoryBagDuplicateCleaner` 的扫描范围（仅 inventory + bank1-4），防重复防护对嵌套容器是盲区；且嵌套袋子中的药水对 `InfinitePotionAndBuff` 判定是否可见无任何处理。整体上"容器套容器"的行为链路从未被定义。
- **影响**：行为不可预期；同 BagID 袋子可在大背包与背包中长期共存（防重复失效）。
- **修复建议**：大背包准入排除 Mod 容器实体（`ItemLoader.GetModItem(item) is ItemContainerItem or AccessoryBagItem` 拒绝），或完整定义嵌套语义并纳入扫描。

### P2-8 筛选态 RebuildSlots 中扩容触发 OnCapacityChanged 重入，UI 槽位元素重复

- **严重度**：P2（低概率 UI 重复元素，无数据损坏）
- **位置**：`Content/Core/UniversalBagWindow.cs:534-551`；`Content/BigBag/BigBag.cs:165`；`BigBagInventoryAdapter.cs:30`
- **代码摘录**：
  ```csharp
  // RebuildSlots（筛选态）：
  if (CurrentBag.IsDynamicCapacity) { CurrentBag.EnsureTrailingEmptySlots(10); ... }
  // BigBag.ExpandCapacityInternal:
  Slots = newSlots; ... OnCapacityChanged?.Invoke();     // → adapter.TriggerSlotsChanged → 窗口 Rebuild
  ```
- **问题分析**：调用链 `RebuildSlots → BigBag.EnsureTrailingEmptySlots → ExpandCapacityInternal → OnCapacityChanged → adapter.TriggerSlotsChanged → window.Rebuild → RebuildSlots`（重入）。重入的 `RebuildSlots` 会 `wp.Elements.Clear()` 后重新 Append 全部槽位；外层 `foreach (int slotIdx in displaySlotIndices)` 从断点继续 Append，导致**重入点之前已 Append 的槽位被添加两次**（重复绘制与重复命中区域）。触发条件：筛选/分类状态打开大背包窗口时尾部空位恰好不足 10（如 Fusion 消耗掉了最后一个槽位的物品触发 `OnModified`）。重入后二次 `EnsureTrailingEmptySlots` 不再扩容，递归终止，故无死循环。
- **影响**：特定时序下 UI 槽位重复渲染/点击区域重叠。
- **修复建议**：`RebuildSlots` 入口加重入保护（`bool _rebuilding`），或 `ExpandCapacityInternal` 不直接 `Invoke` 而由外层在安全点统一通知。

### P2-9 UI 性能：全量重建 + 双次 Recalculate + 每帧 Asset.Request

- **严重度**：P2（性能）
- **位置**：`Content/Core/UniversalBagWindow.cs:445-455`（每次变动全量重建全部 `UniversalBagSlot`）、`685-703`（`UIBoxWrapPanel.RecalculateChildren` 对每个子元素调用两次 `item.Recalculate()`）、`759`（`UIBoxButton.DrawSelf` 每帧 `Main.Assets.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad)`）
- **代码摘录**：
  ```csharp
  foreach (UIElement item in Elements)
  {
      item.Recalculate();        // 第一次
      ...
      item.Recalculate();        // 第二次
  }
  ...
  Asset<Texture2D> asset = Main.Assets.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad);  // 每帧每按钮
  ```
- **问题分析**：大背包几百格时，任何一次堆叠/转移都会销毁并重建数百个 slot 元素；换行面板每帧对每个元素 Recalculate 两次；工具栏每个按钮每帧同步请求贴图（虽有内部缓存仍走请求路径）。
- **影响**：大容量 + 频繁操作时 UI 帧耗时上升（GC 压力 + 布局计算）。
- **修复建议**：Recalculate 只保留布局前一次；槽位元素池化或 diff 更新；`Asset` 结果按 path 缓存到字段。

### P2-10 每 tick 重扫全部袋子并触发全部套装 Effect

- **严重度**：P2（性能/平衡）
- **位置**：`Content/Storage/AccessoryBox/AccessoryBagPlayer.cs:18-185`
- **代码摘录**：
  ```csharp
  var bags = AccessoryBagCacheManager.GetAllBags();      // 每 tick（10 tick 刷一次缓存）
  ... // 双重循环：袋数 × 槽数（≤150）× GrantPrefixBenefits/GrantArmorBenefits/ApplyEquipFunctional
  // UpdateArmorSetsPostfix:
  for (int s = 0; s < allSets.Count; s++) { ... if (!wornOnBody) set.Effect(This); }  // 全部命中套装每帧触发
  ```
- **问题分析**：`UpdateEquipsPostfix` 与 `UpdateArmorSetsPostfix` 每 tick 全量扫描所有袋子的所有槽位并逐物品调用原版装备效果函数；套装加成开启时**每个满足条件的套装**每帧都触发 `Effect`（原版一次最多一套）。配合 `EnableEffectiveSlotsLimit` 关闭时上限 150 格，多个袋子叠加时是稳定的每 tick 热路径。`UpdateArmorSets_Always_*` 系列的重复调用与原版 `UpdateArmorSets` 的时序叠加也未做幂等验证。
- **影响**：极端配置（多袋满载）下帧耗时上升；多套装同时生效本身是明示的作弊功能，但"每帧重复触发 Effect"对带计时器的套装（如甲虫/星辰之魂）可能有累积副作用（未验证，待确认）。
- **修复建议**：袋内物品变化时缓存"生效物品快照"，每 tick 只遍历快照；套装 Effect 触发加去重。

> **【2026-08-30 复核】结论：维持 P2（主体）；原待确认子点（Effect 累积副作用）复核为误报，解除。** 原版调用时机即每帧一次：`Player.UpdateArmorSets`（GameSource `Player.cs:16416-16426`）经 `ArmorSetBonuses.GetCompleteSet(...)?.Effect(this)` 触发，每帧至多一套（`ArmorSetBonuses.cs:512-531`）。Effect 的原版契约就是"每帧调用一次"，其实现均按此设计（`ArmorSetBonuses.cs:388-484`）：计时器类如 `ApplySetBonus_Solar`/`ApplySetBonus_BeetleDefense` 为 `solarCounter++`/`beetleCounter++`（每帧 +1、180 帧得盾，每帧一次调用正是原版速率），其余为帧内幂等置位/条件创建。模组侧每个套装每帧至多触发 1 次（`allSets` 遍历无重复条目），`!wornOnBody` 与原版三件套匹配逻辑等价——已穿戴套装由原版触发、模组跳过，不构成同帧双触发；额外补调的 `UpdateArmorSets_Always_*` 第二遍均为幂等卫语句（唯一非幂等的是甲虫光球视觉物理，属纯外观、无玩法计时器）。原报告相关的"1.4.4/1.4.5 行为差异待确认"一并解除：以上契约与幂等性均对照 1.4.5 反编译源逐行核实。P2 主体主张（每 tick 全量重扫全部袋子的性能热路径）独立成立，性能建议（快照缓存）按原报告执行。

### P2-11 垃圾桶"保护"立即清空袋子并重置 BagID，不可撤销

- **严重度**：P2（设计取舍副作用）
- **位置**：`Content/Storage/AccessoryBox/AccessoryBagPlayer.cs:192-202`
- **代码摘录**：
  ```csharp
  Item trash = This.trashItem;
  if (trash != null && !trash.IsAir)
  {
      AccessoryBagItem bag = ItemLoader.GetModItem(trash) as AccessoryBagItem;
      if (bag != null && !bag.IsEmpty())
      {
          bag.DropAllItems(This);
          bag.ResetBagData();    // BagID 换新，旧 Sidecar 数据成孤儿
      }
  }
  ```
- **问题分析**：原版垃圾桶内容在死亡/覆盖前**可以取回**。该逻辑在袋子进入垃圾桶的当帧立即清空内容（掉落）并更换 BagID：玩家只是临时把袋子放进垃圾桶（例如想腾双手）后取回，会发现内容已掉在脚下、袋子变成新编号空袋（旧编号数据永久孤儿）。防护本意（防止袋子被垃圾桶机制连内容删除）成立，但时机过于激进。
- **影响**：可取回场景被永久化，内容散落 + 数据孤儿。
- **修复建议**：把清理时机移到袋子真正被删除的时刻（如 `Player.Update` 的 trash 清空点 / 死亡掉落），而非"进入垃圾桶即清理"。

### P3-1 Fusion 源返回临时数组，消耗到 0 时袋内残留 stack<=0 死对象

- **严重度**：P3（轻微不一致）
- **位置**：`Content/Storage/AccessoryBox/AccessoryBagFusionSource.cs:32-45`；`TPML.Content/Fusion/InventoryFusionManager.cs:355-357`
- **代码摘录**：
  ```csharp
  // AccessoryBagFusionSource.GetSlots: 返回新建的 list.ToArray()
  return list.ToArray();
  // InventoryFusionManager.ConsumeItem:
  it.stack--;
  if (it.stack <= 0) slots[i] = new Item();   // 只替换临时数组的槽位，袋子内 personalInventory[i] 不变
  ```
- **问题分析**：Fusion 扣料契约用"槽位替换 + 引用改 stack"实现。BigBag 直接返回 `BigBag.Slots` 引用所以完全生效；饰品袋返回临时数组，堆叠扣减通过引用生效，但扣到 0 时的槽位替换作用在临时数组上，袋子内残留 `stack == 0` 的 Item 对象。因其 `IsAir == true`，UI/统计/保存均视作空格，无功能损害，仅造成数组内容与逻辑状态不一致。
- **修复建议**：`OnModified` 时顺带把 `stack <= 0` 的槽位替换为 `new Item()`，或让 `GetSlots` 返回袋子原数组（多袋需扁平化时可改为返回"每袋一段"的机制，属框架改造）。

### P3-2 BigBagStorage.SaveNow 无任何调用点（死代码）

- **严重度**：P3
- **位置**：`Content/BigBag/BigBag.cs:761-766`
- **代码摘录**：`public static void SaveNow() { ... ModItemSidecarEngine.SavePlayerContainer(player, ContainerKey, BigBag.Slots); }`
- **问题分析**：全仓检索无调用点。大背包数据实际仅随 `Player.SavePlayer` 落盘。若原意是周期性保存则未接线，游戏强退时本次会话容器改动全部丢失（与原版存档行为一致，可接受）。
- **修复建议**：删除或接线（例如保存世界/定时器调用），并注意 P2-5 的读改写竞态。

### P3-3 HotKey 配置项已迁移 ModKeybind 仍暴露，修改无效

- **严重度**：P3
- **位置**：`Content/BigBag/BigBag.cs:28,54`
- **代码摘录**：`CommandBuild.get1("bigBagHotKey", EnableBigBag, HotKey, new CommandString())`
- **问题分析**：快捷键实际由 `BigBagKeybind`（tContentPatch ModKeybind，默认 X）驱动，`HotKey` 字段已无消费者，但配置面板/命令仍可修改，造成"改了没效果"的困惑。
- **修复建议**：移除该配置项，或在 setter 中同步写回 ModKeybind 绑定。

### P3-4 自动吸入后不刷新配方列表

- **严重度**：P3
- **位置**：`Patch_ItemContainerInteractions.cs:188-198`
- **代码摘录**：`container.TryDeposit(newItem, sort: true);`（无 `Recipe.UpdateRecipeList()`，对照 `LeftClickPrefix:91` 有调用；`ItemContainerItem.TriggerSlotsChanged` 也不含配方刷新，而 `AccessoryBagItem.TriggerSlotsChanged:32-39` 有）
- **问题分析**：拾取自动吸入袋中材料后，打开的合成界面材料计数不刷新，行为与饰品袋不一致。
- **修复建议**：在 `GetItemPrefix` 吸收成功分支补 `Recipe.UpdateRecipeList()`，或把刷新统一收敛进 `ItemContainerItem.TriggerSlotsChanged`。

### P3-5 中键检测篡改 PlayerInput.MouseInfoOld

- **严重度**：P3
- **位置**：`Patch_ItemContainerInteractions.cs:150`；`Patch_AccessoryBagInteractions.cs:197`
- **代码摘录**：`Terraria.GameInput.PlayerInput.MouseInfoOld = Terraria.GameInput.PlayerInput.MouseInfo;`
- **问题分析**：为防中键连触发直接把 Old 状态覆写为当前状态，会吞掉同帧其他依赖"按下沿"检测的原版/模组中键功能一帧。窗口打开功能本身工作正常。
- **修复建议**：改为记录本地 `lastMiddleDown` 时间戳做去抖，不动全局输入状态。

### P3-6 EnsureCapacitySafety 用空 catch 吞掉全部异常

- **严重度**：P3
- **位置**：`Content/BigBag/BigBag.cs:85-106`
- **代码摘录**：`try { ... Array.Resize(...); } catch { }`
- **问题分析**：扩容原版静态 glow/钱币槽数组失败时静默吞掉，后续大背包扩容到超界时才会以更难排查的 `IndexOutOfRangeException` 显形。
- **修复建议**：catch 中至少 `Logger.Warn` 记录（TPML 统一日志），或去掉 try 直接失败可见。

### P3-7 药水袋 Shift 转移缺少 OverrideLeftClick 拦截层（与 BigBag 不对称）

- **严重度**：P3（防御缺失；常规时序被 LeftClickPrefix 分支 2 遮蔽）
- **位置**：`Patch_ItemContainerInteractions.cs:116-133`
- **代码摘录**：只有 `GetAlternateClickActionPostfix` 注入 `TransferToChest`，无对应 `OverrideLeftClick` Prefix。
- **问题分析**：注入 `TransferToChest` 后，若 `LeftClickPrefix` 分支 2 的 `TryDepositFromSlot(实际执行)` 因任何原因返回 false，会 fall-through 到原版 `OverrideLeftClick` 的 `cursorOverride == 9` 分支 → `ChestUI.TryPlacingInChest` → `Player.GetCurrentContainer()` 在 `chest == -1` 时返回 **null** → `currentContainer.item` 将 NRE（已对照原版源码确认无 null 防护）。经核验 justCheck 与实际执行为同帧同状态，当前实际不可达，但 BigBag 侧有完整双层拦截而药水袋只有单层，防御不对称。
- **修复建议**：补一个与 `Patch_BigBagShiftTransfer.OverrideLeftClickPrefix` 对称的拦截（条件 `ItemContainerWindow.IsOpen && cursorOverride == 9`），或注入前校验 `GetCurrentContainer() != null`。

### P3-8 RebuildSlots 中 contentArea.Height 被连续设置两次

- **严重度**：P3
- **位置**：`Content/Core/UniversalBagWindow.cs:474,593`
- **代码摘录**：
  ```csharp
  contentArea.Height.Set(-topOffset, 1);   // 474 行
  ...
  contentArea.Height.Set(gridH, 0);        // 593 行，直接覆盖前者
  ```
- **问题分析**：474 行的相对高度设置在同一方法内被 593 行绝对值覆盖，前一步无效（无害冗余），徒增阅读困惑。
- **修复建议**：删除 474 行的高度设置（保留 Top）。

## 规范符合性核查（P2 类规范违例专项）

- **反射访问原版成员**：未发现。`GrantPrefixBenefits`、`GrantArmorBenefits`、`ApplyEquipFunctional(int, Item)`、`ItemSlot.inventoryGlowTimeChest` 等均为 Publicizer 强类型直连，符合项目"零反射"规范。`HarmonyPatch` 目标方法均使用 `nameof`。
- **零散外置持久化文件**：未发现。容器数据均走 `ModItemSidecarEngine`（`Player_<name>.tpml_data`），未见独立写盘文件。
- **废弃旧日志**（`tContentPatch.Utils.Log`/`DualWriter` 等）：审查范围内未发现；Sidecar 引擎内部使用 `ModLoader.Log`（框架层，范围外）。
- **主线程安全**：全部容器操作、UI 交互、Sidecar IO 均在主线程（UI 事件/Player.Update 链）执行，未发现后台线程访问游戏状态。

## 总体评价

- **代码质量印象**：整体架构清晰，`IBagInventory` 契约 + `UniversalBagWindow/UniversalBagSlot` 通用 UI 的抽象复用度高，四个容器（饰品袋/药水袋/旗帜盒/大背包）共享一套窗口与槽位实现；容器交互对部分堆叠转移、动态扩容尾部保底空位、`IsTransferringOut` 防重入等细节有明显的设计意识；Sidecar 绑定与 `maxSlot + 1` 自适应扩容的持久化思路是正确的。注释规范、作者标注统一。
- **共性风险 1——Patch 点过宽**：多个功能（自动吸入、Shift 转移）选择在原版宽入口（`Player.GetItem`、`GetAlternateClickAction`、`cursorOverride` 数值）上拦截，缺少来源/场景过滤，导致取物劫持、研究菜单劫持、双 patch 顺序不确定等一整类问题（P1-1、P1-2、P2-2）。建议统一收敛到更精确的 patch 点或显式的调度层。
- **共性风险 2——一致性地带**：收藏保护、配方刷新、favorited/容量校验在各容器实现中"有的有、有的没有"（P2-1、P3-4），建议以基类/契约为唯一实现点，减少子类旁路。
- **共性风险 3——持久化依赖名字与多层读写**：Sidecar 按角色名寻址 + 非原子读改写 + 每次存档双写，是当前存档安全的最大隐患组合（P2-5、P2-6），建议优先推动引擎侧原子写并精简模组侧写盘次数。
- **审查局限性**：`InfinitePotionAndBuff`、`PortableContainer`、`ModifyInterfaceLayers` 等相邻模块仅按需查证接口；`ArmorSetBonuses` 每帧重复触发 `Effect` 的累积副作用（P2-10）已于 2026-08-30 复核解除（原版 Effect 契约即每帧调用且实现帧内幂等：`Player.UpdateArmorSets` 每帧至多一套，`Player.cs:16416-16426`、`ArmorSetBonuses.cs:512-531,388-484`；模组每套每帧至多 1 次且跳过已穿戴套装，无累积副作用；本条"1.4.4/1.4.5 行为差异待确认"一并解除）；原版 1.4.5 在 1.4.4 反编译源之上的行为差异未实机验证。
