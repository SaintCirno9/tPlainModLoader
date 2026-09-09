# OptimizeAndTool (QoL) 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）
- 日期：2026-08-29
- 审查方式：只读审查（未修改任何源码/配置）；关键原版 API 签名与语义均对照 `GameSource/Terraria` 反编译源逐一查证

## 审查范围与规模

- 目录：`tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool/Content/QoL/`（含 Fishing、GuaranteedDrop、InfiniteBuff、Pipette、Reforge、VeinMining 全部子目录）
- 规模：**46 个 .cs 文件，共 8857 行**
- 严重度定义：P0=崩溃/存档损坏/数据丢失；P1=功能错误、逻辑 bug、确定线程安全问题、内存泄漏；P2=边界条件、性能、罕见路径、兼容隐患、规范违例；P3=轻微质量问题

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|------|--------|------|------|------|
| P1-1 | P1 | TownNPCOptimization.cs:185-197 | GetRanges Patch 全局篡改图格交互范围，全屏挖矿+制作站扫描热路径 13 倍 | 已落地 |
| P1-2 | P1 | KeepBuffsOnDeath.cs:41-65 | 死亡保 Buff 静态快照在联机多玩家间交叉污染（Buff 串号） | 已落地 |
| P1-3 | P1 | PipetteEngine.cs:263-297 | 吸管归还大背包路径无越界守卫且吞异常，异常时静默丢失物品 | 已落地 |
| P2-1 | P2 | SlimeAndLava.cs:102-109 | 用 Postfix 而非 Finalizer 恢复 Main.remixWorld/getGoodWorld，异常时全局永久污染 | 已落地 |
| P2-2 | P2 | DiscoveredItemTracker.cs:58-66 | 已发现物品单集合忽略 player 参数：联机多玩家共享保底状态、服务器不持久化 | 未复核 |
| P2-3 | P2 | UncapMaxLifePatch.cs:116-131 | Transpiler 只解除 statLifeMax 截断，读档 statLife 仍被钳回 400 | 未复核 |
| P2-4 | P2 | ExpertDebuffTime.cs:42-47 | 短路 AddBuff_DetermineBuffTimeToAdd 连带破坏 resistCold 的 Chill/Frozen 时长缩短 | 已落地 |
| P2-5 | P2 | Economy.cs:43-51 | 低倍率下 NPC 身价 (int) 截断为 0，依赖 value>0 的掉落链路失效 | 已落地 |
| P2-7 | P2 | FishingCatchProcessor.cs:229-235 | 垃圾变现大额铜币产生 stack>maxStack 非法堆叠 | 已落地 |
| P2-8 | P2 | NoConsumeItems.cs:171-197 | 无限弹药 snapshot 残留 + 每发弹药 new int[58] 热路径分配 | 未复核 |
| P2-9 | P2 | BedRules.cs:113-132 | 睡觉倍率 Finalizer 破坏 FreezeTime 与快进（dayRate=60）状态 | 未复核 |
| P2-10 | P2 | TownNPCOptimization.cs:269-273 | TeleportNPCToChairOrHome 调 StartRoomCheck 污染全局 canSpawn/roomX1 入住判定 | 未复核 |
| P2-11 | P2 | TownNPCOptimization.cs:607-629 | 旅商手动刷新商品联机客户端本地重 roll 不同步 | 未复核 |
| P2-13 | P2 | AnglerQuestOptimization.cs:111-117 | 渔夫任务无冷却联机客户端本地 AnglerQuestSwap 造成任务漂移 | 未复核 |
| P2-14 | P2 | DiscoveredItemTracker.cs:46-50,227-229 | 规范违例：绕过 Sidecar 引擎生成独立 Player_*_discovered.json | 未复核 |
| P3-1 | P3 | FishingInfoHUD.cs:120-158 | HUD 每帧字符串插值与 List 分配 | 未复核 |
| P3-2 | P3 | AutoFishingSupplies.cs:27,366-404 | chumCooldowns 静态字典只增不减、浮标槽位复用残留冷却 | 未复核 |
| P3-3 | P3 | NoConsumeItems.cs:118-146 | 无限电线单格路径未覆盖作动器 849，与 UI 文案不符 | 未复核 |
| P3-4 | P3 | VeinMiningLogic.cs:93-94 | KillTile 失败时 minedCount 虚增，提前耗尽连锁上限 | 未复核 |
| P3-5 | P3 | ReforgeOptimization.cs:308-313 | lastItemType 仅按 type 判重，同类型换实例不重置选中前缀 | 未复核 |
| P3-6 | P3 | Patch_Reforge.cs:107-126 | Transpiler 依赖常量 70/40 匹配，版本更新静默失效 | 未复核 |
| P3-7 | P3 | AutoFishingSystem.cs:102 | 硬编码浮标 ProjectileID 范围 986-993 | 未复核 |
| P3-8 | P3 | AutoFishingSupplies.cs:290-318 | 渔夫套装加成无 whoAmI 限制，联机对远端玩家每帧扫描背包 | 未复核 |
| P3-9 | P3 | KeepBuffsOnDeath.cs:48-49 | 死亡期间每帧 Clone 两个 int[]（小分配） | 未复核 |
| P3-10 | P3 | DiscoveredItemTracker.cs:161,197,232 | 多处空 catch 吞 IO/JSON 异常 | 未复核 |
| P3-11 | P3 | ReflectionInspector.cs:1-2 | 空壳文件（仅注释） | 未复核 |

> 复核剔除：P2-6——原版客户端每 tick 执行 Main.TrySyncingMyPlayer()，对全部 4 个 bank（bank/bank2/bank3/bank4）差量比对并发 SendData(5)，本地重排一帧内即推送服务器，不存在漂移（2026-08-30 复核判为误报）。证据：Main.cs:17410-17413 每帧调用、Main.cs:17786-17794 四 bank 差量比对发送、Main.cs:17927 发送后 clientClone 刷新快照。
> 复核剔除：P2-12——TPML.Content 的 ItemLoader.EnsureArraySizes 每次 Register 都把 ItemID.Sets 全部数组扩容到 type+64，运行期越界不可达（2026-08-30 复核判为误报）。mod 物品 ID 自 6200 起确实超过 ItemID.Count=6196，扩容后索引始终合法。

统计：**P0=0，P1=3，P2=12，P3=11**（含 2026-08-30 复核调整）。

## 问题详情

### P1-1 GetRanges Patch 全局篡改图格交互范围
- 严重度：P1（默认开启，功能性副作用 + 确定性能退化）
- 位置：`TownNPCOptimization.cs:185-197`
```csharp
[HarmonyPatch(typeof(TileReachCheckSettings), nameof(TileReachCheckSettings.GetRanges))]
public static class Patch_TileReachGetRanges
{
    [HarmonyPostfix]
    public static void Postfix(ref int x, ref int y)
    {
        if (EnableInfiniteNPCReach.val)
        {
            if (x < 150) x = 150;
            if (y < 150) y = 150;
        }
    }
}
```
- 问题分析：`TileReachCheckSettings.GetRanges`（GameSource `TileReachCheckSettings.cs:30`）是**所有**图格交互判定的共享底层，`TileReachCheckSettings.Simple` 在原版有 30+ 处消费点，包括：挖矿/锤/斧/刮刀判定（Player.cs:17749-17774）、放墙/放块（Player.cs:39911/40030）、提炼机与大炮（17749/17754）、**AdjTiles 制作站扫描**（Player.cs:35950 `Simple.GetTileRegion`）、宝箱交互（31271 等）。把 x/y 强制抬到 150 后：1) 玩家获得 ±150 格（全屏）挖掘/砍树/放置能力，远超"NPC 全屏对话"的设计意图；2) `AdjTiles` 每 tick 扫描面积从约 84² 提升到 300²（约 13 倍，9 万图格/帧热路径）；3) 联机下客户端超范围操作会被服务器校验拒绝，产生"能挖但无效"的体验。
- 影响：默认开关 `EnableInfiniteNPCReach = true`，即装即生效；性能与玩法双重副作用。
- 修复建议：不要 Patch 共享的 `GetRanges`，改为在 NPC 对话交互专用判定点（如 NPC 点击命中检测处）用自定义距离做前缀放行，或仅对 `Main.SmartInteract` 相关路径生效。

### P1-2 死亡保 Buff 静态快照跨玩家污染
- 严重度：P1（联机确定性 bug）
- 位置：`KeepBuffsOnDeath.cs:41-65`
```csharp
private static int[] savedBuffType = null;
private static int[] savedBuffTime = null;

[HarmonyPrefix]
internal static void Prefix(Player __instance)
{
    if (!KeepBuffsOnDeath.Enable.val) return;
    savedBuffType = (int[])__instance.buffType.Clone();
    ...
}
[HarmonyFinalizer]
internal static void Finalizer(Player __instance) { ...写回... }
```
- 问题分析：`Player.UpdateDead` 对**所有 active 玩家**每帧调用（客户端也会更新远端玩家的死亡状态）。快照存放在静态字段而非 `__state`：本地玩家 A 与远端玩家 B 同帧死亡时，A 的 Prefix 保存 A 的 buff，B 的 Prefix 覆盖为 B 的 buff，A 的 Finalizer 把 B 的 buff 写回 A → 联机下死亡玩家之间 Buff 串号（可能把敌对 debuff 写给本地玩家）。
- 影响：单机单人正常；联机确定性串号。
- 修复建议：改用 Harmony `__state` 机制（Prefix `out int[] __state`、Finalizer 接收 `__state`），快照随方法调用隔离。

### P1-3 吸管归还大背包路径静默丢物
- 严重度：P1（物品丢失，触发窗口窄）
- 位置：`PipetteEngine.cs:263-297`
```csharp
Item heldItem = player.inventory[currentPipetteSlot] ?? new Item();
Item originalItem = (bigBagSourceSlot < BigBag.BigBag.Slots.Length) ? BigBag.BigBag.Slots[bigBagSourceSlot] : new Item();
player.inventory[currentPipetteSlot] = originalItem;   // 手持物块先被顶掉
if (heldItem != null && !heldItem.IsAir && heldItem.stack > 0)
{
    BigBag.BigBag.Slots[bigBagSourceSlot] = new Item(); // 此行无越界守卫
    BigBag.BigBag.DepositItem(heldItem, bigBagSourceSlot); // 返回值未检查
}
...
catch (System.Exception ex) { LogManager...Error(...); }
finally { isFromBigBag = false; bigBagSourceSlot = -1; }
```
- 问题分析：读取 `originalItem` 做了 `bigBagSourceSlot < Slots.Length` 守卫，但紧接着 `Slots[bigBagSourceSlot] = new Item()` 没有同样守卫；且 `DepositItem` 的返回值被忽略。若 `bigBagSourceSlot` 因任何原因失效（大背包重置/缩容），`heldItem` 已先被 `originalItem` 覆盖出背包，随后异常被 `catch` 吞掉、`finally` 重置状态——物品**静默丢失**。
- 影响：玩家物品丢失（手持物块消失且不进大背包）。
- 修复建议：对两处 `Slots[bigBagSourceSlot]` 访问统一加边界守卫；检查 `DepositItem` 返回值，失败时把 `heldItem` 塞回背包空格或 `QuickSpawnItem` 落地。

### P2-1 熔岩史莱姆 Patch 用 Postfix 而非 Finalizer 恢复全局世界标志
- 严重度：P2（罕见路径，后果全局）
- 位置：`SlimeAndLava.cs:102-109`
```csharp
[HarmonyPostfix]
internal static void Postfix()
{
    if (!modified) return;
    if (savedRemixWorld) Main.remixWorld = false;
    if (savedGetGoodWorld) Main.getGoodWorld = true;
    modified = false;
}
```
- 问题分析：Prefix 临时改写 `Main.remixWorld` / `Main.getGoodWorld`（影响全局面貌/生成/掉落的全局标志），恢复写在 `[HarmonyPostfix]`。若 `NPC.HitEffect` 抛异常，Postfix 不执行，标志永久污染。同仓库 `Patch_BannerRequirement`（BannerAndBestiary.cs:69-74）已用 `[HarmonyFinalizer]` 正确处理同类场景，此处未对齐。
- 影响：异常路径下世界行为整体错乱且不可逆（直至重启）。
- 修复建议：改为 `[HarmonyFinalizer]`。

### P2-2 已发现物品追踪器联机串号与不持久化
- 严重度：P2（联机；单机正常）
- 位置：`DiscoveredItemTracker.cs:58-66`
```csharp
public static bool HasDiscovered(Player player, int itemId)
{
    if (itemId <= 0) return true;
    lock (_lock)
    {
        return _discoveredItems.Contains(itemId);
    }
}
```
- 问题分析：签名带 `player` 但实现完全忽略，进程级单集合。注释宣称"严格按角色隔离"，但：1) 专用服务器上 `LoadForPlayer` 不会被调用（`ActivePlayerName` 为 null），`RecordDiscovered`（由 Patch_GuaranteedDrop 的 ResolveRule/GetItem 钩子驱动）只写内存且退出即失——服务器上保底记忆永不持久化；2) 服务器上所有玩家共享同一集合，玩家 A 首杀触发保底并收录后，玩家 B 的同物品保底不再触发，与"按角色首见保底"语义冲突。
- 影响：联机保底逻辑退化；单机无影响。
- 修复建议：服务器端按 `info.player.name` 维护 `Dictionary<string, HashSet<int>>`；或明确文档限定单机功能。

### P2-3 解除血量上限未处理读档 statLife 钳回
- 严重度：P2（功能缺陷）
- 位置：`UncapMaxLifePatch.cs:116-131`；对照 `GameSource/Terraria/Player.cs:55877-55893`
```csharp
// Transpiler 仅替换 500：
if (instr.opcode == OpCodes.Ldc_I4 && (instr.operand is int val && val == 500))
    yield return new CodeInstruction(OpCodes.Call, limitGetter);
```
```csharp
// 原版 Deserialize 中紧随其后：
newPlayer.statLife = fileIO.ReadInt32();
newPlayer.statLifeMax = fileIO.ReadInt32();
if (newPlayer.statLifeMax > 500) { newPlayer.statLifeMax = 500; }   // 已被 Transpiler 覆盖
...
if (newPlayer.statLife > 400) { newPlayer.statLife = 400; }          // 未覆盖
```
- 问题分析：已确认 `Deserialize` 方法体内 `500` 仅出现一次（替换安全），但 `statLife > 400 → 400`（以及 `statManaMax > 200`）的钳制仍在——超上限角色读档后**当前血量被钳回 400**（上限保留 32767），需要重新回血。另外 statLifeMax > 500 写入 .plr 后，无本模组的原版客户端读取会截断为 500（数据不损坏但可移植性受损）。
- 修复建议：对 400/200 的钳制一并替换为与 Enable 联动的动态上限，或在读档后补 `statLife = Math.Min(statLife, statLifeMax2)` 的同步逻辑。

### P2-4 专家 Debuff 时长还原连带破坏抗寒缩短
- 严重度：P2（罕见路径功能倒退）
- 位置：`ExpertDebuffTime.cs:42-47`
```csharp
internal static bool Prefix(int type, int time, ref int __result)
{
    if (!ExpertDebuffTime.Enable.val) return true;
    __result = time;
    return false;
}
```
- 问题分析：原版 `AddBuff_DetermineBuffTimeToAdd`（Player.cs:5420-5445）除专家/大师 ×2/×2.5 外，还包含：`resistCold`（抗寒）时 Chill(46) `time/4`、Frozen(47) `time/2` 的**缩短**修正，以及 deadCellsPotionStation 的 ×1.2 延长。Prefix 无差别短路后，开启"经典 Debuff 时长"的玩家若持有抗寒（冰霜抗性装备/药水），受 Chill/Frozen 的时间反而变成原版 4 倍/2 倍。
- 修复建议：仅当 `BuffID.Sets.BuffTimeIsExtendedWithGameDifficulty[type]` 为 true 时短路（已查证该集合 BuffID.cs:28 不含食物，不影响本模组无尽续杯）。

### P2-5 低倍率下 NPC 身价截断为 0
- 严重度：P2（边界条件）
- 位置：`Economy.cs:43-51`
```csharp
public override void SetDefaultsPostfix(NPC This, int Type, NPCSpawnParams spawnparams)
{
    if (!Economy.EnableCoinDropRate.val) return;
    if (This.value > 0f)
    {
        This.value = (int)(This.value * Economy.CoinDropRate.val);
    }
}
```
- 问题分析：`CoinDropRate` 允许 0.01~100。`NPC.value` 为 float，`(int)` 截断：value<100 且 rate=0.01 时身价直接归 0。`value <= 0` 在原版/本模组多处有语义（如 `SlimeAndLava.cs:57` 的 `__instance.value <= 0f` 跳过史莱姆体内物品、原版掉钱分支），归 0 后这些 NPC 完全不掉钱、史莱姆不再含物。
- 修复建议：`This.value = Math.Max(1f, This.value * rate)`，或在乘算后保留下限。

### P2-6 【已复核剔除·误报】钱币自动入存钱罐联机同步（待确认）
- 严重度：P2（联机兼容隐患）
- 位置：`PortableContainer.cs:136-290`
- 问题分析：`TransferInventoryCoinsToPiggyBank` 在客户端本地清空/重排 `player.bank.item`。1.4.4 联机下 bank 内容存于服务器（制作扣料 `CraftingRequests.ConsumeItemsFrom` 对 bank 有服务器断言与 chestIndex 机制），客户端本地重排不发包，可能与服务器状态漂移（回档或复制）。单机正常。
- 待确认点：TPML 环境下 bank 的联机同步消息流（80/81 等）是否会在本地修改后被服务器覆盖。
- 修复建议：联机（netMode==1）时禁用该功能或补同步；UI 文案标注仅限单机。

> **【2026-08-30 复核】结论：误报。** 原版客户端每游戏帧执行 `Main.TrySyncingMyPlayer()`（GameSource `Main.cs:17410-17413`，`netMode == 1` 分支）。该函数对全部 4 个随身银行（bank/bank2/bank3/bank4）做差量比对并自动发包：`Main.cs:17786-17794` 对四个 bank 逐数组调用 `TrySyncingItemArray`，其内部（`Main.cs:17930-17940`）逐槽 `IsNetStateDifferent` 比对，不同则 `SendData(5, ...)`（SyncEquipment，槽号 `PlayerItemSlotID.Bank1_0 + i`）。发送后 `Main.cs:17927` 立即 `clientClone(clientPlayer)` 刷新快照（`Player.clientClone` 明确覆盖四个 bank 的 item，`Player.cs:55145-55151`），服务器侧消息 5 接收处理（`MessageBuffer.cs:400-455`）经 `PlayerItemSlotID.SlotReference` 写入对应玩家的 bank 槽位。因此 `TransferInventoryCoinsToPiggyBank` 本地清空/重排 bank 后最迟下一 tick 即被推送服务器并写入服务器权威状态，不存在"本地修改后被服务器覆盖/漂移"的前提，无需 netMode 门禁。

### P2-7 垃圾变现产生超 maxStack 非法堆叠
- 严重度：P2（非法数据，多数系统可容忍）
- 位置：`FishingCatchProcessor.cs:229-235`
```csharp
for (int i = 0; i < 4; i++)
{
    if (coins[i] > 0)
    {
        player.QuickSpawnItem(source, ItemID.CopperCoin + i, (int)coins[i]);
    }
}
```
- 问题分析：原版 `QuickSpawnItem`（Player.cs:7174-7181）直接 `item2.stack = stack`，**不做 maxStack 钳制**。钱币 maxStack=100（本模组 `ItemMaxStackPatch` 亦明确排除钱币），挂机变现累积大额铜币（如 1000+）时会生成单个 stack>100 的非法铜币（`GetOrDropItem` 保证不会丢失，但物品本身非法，存档/网络同步路径行为未定义）。
- 修复建议：按 100 一组循环 `QuickSpawnItem`，或改用 `Utils.CoinsSplit` 后逐组发放（钓鱼 HUD 的 FormatCoins 已正确分级）。

### P2-8 无限弹药快照残留与热路径分配
- 严重度：P2
- 位置：`NoConsumeItems.cs:171-197`
```csharp
[HarmonyPrefix]
internal static void Prefix(Player __instance)
{
    if (!NoConsumeItems.NoConsumeAmmo.val) return;  // snapshot 不重置
    snapshot = new int[58];                          // 每发弹药分配一次
    ...
}
```
- 问题分析：1) 开关在 Prefix 后、Finalizer 前切换（同帧窗口）时会用上一帧旧快照恢复错误堆叠；2) 高射速武器每发子弹 `new int[58]`（232B）分配，纯热路径 GC 压力。Finalizer 恢复逻辑本身（含 maxStack 语义的恢复略有出入：直接 `item.stack = snapshot[i]` 会跳过 3996 上限校验，但快照即真实值，可接受）。
- 修复建议：snapshot 复用单数组 + `Array.Clear`/版本号；开关关闭时置 `snapshot = null`。

### P2-9 睡觉倍率 Finalizer 破坏冻结时间/快进
- 严重度：P2（边界条件）
- 位置：`BedRules.cs:113-132`
```csharp
Main.dayRate = (int)(Main.dayRate / 5f * BedRules.BedTimeRate.val);
if (Main.dayRate < 1) Main.dayRate = 1;
```
- 问题分析：原版 `UpdateTimeRate`（Main.cs:6377-6404）在 FreezeTime 创意力量下 `dayRate=0`、`IsFastForwardingTime` 下 `dayRate=60` 并提前 return（Finalizer 仍执行）。全睡判定成立时：0/5×rate=0 → 被 clamp 成 1，**时间冻结被打破**；60/5×10=120，**快进速率被误改**。
- 修复建议：Finalizer 中先检查 `dayRate` 是否属于"全睡加速"的语义值（如 `dayRate % 5 == 0` 且非 60）或直接缓存 Prefix 读到的原值按比例替换。

### P2-10 StartRoomCheck 全局状态污染入住判定
- 严重度：P2
- 位置：`TownNPCOptimization.cs:269-273`；对照 `GameSource/Terraria/WorldGen.cs:5980-6011, 5332-5336`
- 问题分析：`WorldGen.StartRoomCheck` 重置静态 `roomX1/roomX2/roomY1/roomY2、houseTile[]、canSpawn、roomTiles`。`TeleportNPCToChairOrHome`（夜间自动回房每秒×每 NPC、一键召回、换房瞬移）在 Player.Update 阶段调用它，随后 `WorldGen.SpawnTownNPC`（WorldGen.cs:5332-5336）会消费残留的 `canSpawn` 决定本 tick 是否放行入住。mod 房间检查失败留下的 `canSpawn=false` 会拒绝一次本应独立的入住判定（下 tick 重试）；成功残留可能放行坏房。
- 修复建议：调用后保存并恢复 `canSpawn`（其余 room 字段原版每次使用前都会自建，风险低），或改用不落全局状态的房间边界自算。

### P2-11 旅商手动刷新商品联机不同步
- 严重度：P2
- 位置：`TownNPCOptimization.cs:607-629`
- 问题分析：`Chest.SetupTravelShop()` 以 `Main.rand` 本地重 roll 商店；联机下 `Chest.travelShop` 权威数据在服务器，本地刷新后下次同步即被覆盖（或与服务器界面不一致）。中键触发（`GUIChatDrawInnerPostfix`）与指令均无 `netMode` 检查。
- 修复建议：`Main.netMode != 0` 时提示不可用或仅客户端本地预览。

### P2-12 【已复核剔除·误报】ExtractinatorMode 对 mod 物品可能越界（待确认）
- 严重度：P2
- 位置：`FasterExtractinator.cs:56`
```csharp
if (ItemID.Sets.ExtractinatorMode[item.type] < 0) return;
```
- 问题分析：若 TPML 的 mod 物品 type 分配空间超出 `ItemID.Count`，携带 mod 泥沙类物品（createTile/可提炼）调用提炼机时 `ExtractinatorMode[item.type]` 越界抛异常。
- 待确认点：TPML.Content 的 mod 物品 ID 分配区间与该数组实际长度（原版为 `new int[ItemID.Count]`）。
- 修复建议：加 `item.type < ItemID.Count` 守卫（同文件 `VeinMiningSets`、`Patch_GuaranteedDrop` 均已有此类习惯）。

> **【2026-08-30 复核】结论：误报。** mod 物品 ID 自 6200 起分配，确实超过 `ItemID.Count = 6196`，"越界"担忧的前提属实。但 TPML.Content 的 `ItemLoader.EnsureArraySizes` 在每次 `Register` 物品时都会把 `ItemID.Sets` 全部数组（含本条涉及的 `ExtractinatorMode`）扩容到 `type + 64`，因此 mod 物品 type 分配空间内的索引访问始终合法，运行期越界不可达。原报告建议的 `item.type < ItemID.Count` 守卫无必要，本条整条剔除。

### P2-13 渔夫任务无冷却联机任务漂移
- 严重度：P2（默认关闭）
- 位置：`AnglerQuestOptimization.cs:111-117`
```csharp
if (EnableNoAnglerCooldown.val)
{
    Main.anglerQuestFinished = false;
    Main.anglerWhoFinishedToday?.Clear();
    Main.AnglerQuestSwap();
    ...
}
```
- 问题分析：联机（netMode==1）下 `AnglerQuestSwap` 以客户端 `Main.rand` 本地换任务，权威任务索引在服务器（消息 75 只同步完成标志），本地任务与服务器漂移 → 之后钓上的"任务鱼"与服务器不符，交付判定失败。默认关闭，属作弊开关的联机已知限制。
- 修复建议：netMode==1 时跳过本地 Swap 并提示，或发送任务交换请求给服务器。

### P2-14 规范违例：独立 json 持久化文件
- 严重度：P2（项目规范违例）
- 位置：`DiscoveredItemTracker.cs:46-50, 227-229`
```csharp
return Path.Combine(SidecarSaveManager.SaveDirectory, $"Player_{cleanName}_discovered.json");
...
File.WriteAllText(path, json);
```
- 问题分析：按仓库规范，角色级自定义数据必须走 TPML Sidecar 伴随存档（`ModItemSidecarEngine`/`SidecarSaveManager` 的 `Player_<name>.tpml_data`），"严禁随意生成零散外置持久化文件"。该文件虽放在 Sidecar 目录内，但以独立 json 文件存在，绕过了统一伴随存档引擎（同模组 `PipetteEngine` 正确订阅了 `ModItemSidecarEngine.OnResetContainers`）。
- 修复建议：将 discovered 集合并入该角色的 `.tpml_data` Sidecar 容器，或经 `SidecarSaveManager` 提供的扩展槽持久化。

### P3 汇总（简述）

1. **P3-1** `FishingInfoHUD.cs:120-158`：每帧字符串插值 + `new List<KeyValuePair<...>>`，HUD 热路径分配，建议缓存到扫描节流。
2. **P3-2** `AutoFishingSupplies.cs:27,366-404`：`chumCooldowns` 以浮标 whoAmI 为 key 只增不减（上限 maxProjectiles 项，非无限泄漏）；浮标销毁后槽位被新浮标复用时残留旧冷却。
3. **P3-3** `NoConsumeItems.cs:118-146`：无限电线单格路径只恢复 Wire(530)，作动器(849) 单格放置不恢复，与 UI 文案"电线/作动器"不符（批量路径已覆盖 849）。
4. **P3-4** `VeinMiningLogic.cs:93-94`：`WorldGen.KillTile` 可能不实际破坏（支撑判定），`minedCount++` 无条件执行，会虚耗单次连锁上限。
5. **P3-5** `ReforgeOptimization.cs:308-313`：`item.type != lastItemType` 才重置 `SelectedPrefixId`，同类型换一件武器仍保留上一件的锁定前缀（前缀可 roll 集合按 type 缓存本身已对照原版 `BestPrefixValue`/`GetRollablePrefixes` 确认只依赖 type，缓存正确）。
6. **P3-6** `Patch_Reforge.cs:107-126`：Transpiler 依赖 `Ldc 70/40 + Add` 常量模式定位重铸锤坐标，原版 IL 变化即静默失效（仅 UI 位置回退，无崩溃）。
7. **P3-7** `AutoFishingSystem.cs:102`：`(__instance.type >= 986 && __instance.type <= 993)` 硬编码浮标 ID 区间，1.4.5 新钓竿需人工维护。
8. **P3-8** `AutoFishingSupplies.cs:290-318`：`UpdateEquipsPostfix` 无 `whoAmI != Main.myPlayer` 过滤，联机对每个远端玩家每帧做背包全扫描找渔夫套装。
9. **P3-9** `KeepBuffsOnDeath.cs:48-49`：死亡期间每帧 Clone 两个 `int[22]`，小对象分配（修复 P1-2 时可一并解决）。
10. **P3-10** `DiscoveredItemTracker.cs:161,197,232`：存档读写的三处空 `catch { }`，存档损坏/磁盘错误静默吞掉，用户无感知。
11. **P3-11** `ReflectionInspector.cs`：仅 2 行注释的空壳文件，建议删除或注明用途。

## 已查证无问题的重点项（误报控制记录）

以下高风险点已逐一对照 `GameSource/Terraria` 源码验证，**确认无问题**，避免后续复查误报：

1. **Harmony 签名/重载**：`Player.GetItem` 在当前 GameSource 中只有单一声明（`GetItem(Item, GetItemSettings)`，Player.cs:39638），`Patch_GuaranteedDrop`/`AnglerQuestOptimization` 的未消歧 Patch 不会触发 AmbiguousMatchException；`Player.ItemSpace` 有 `Item/WorldItem` 双重载但已显式 `typeof(Item)` 消歧；`FocusHelper.UpdateFocus(out bool)` 的 postfix 以 `ref` 注入并写回有效；`TileReachCheckSettings.GetRanges(out)`、`Fishing_GetBait(out,out)`、`FishingCheck_RollDropLevels(out×6)`、`GetFishingPondState(out×4)` 等 out 参数以 ref 注入均合法且参数名全部匹配；`ShopHelper.GetTravelingMerchantPrices(NPC)`、`NPCKillsTracker.RegisterKill(NPC)`、`Main.NPCChatText_DoNurseHeal(int)`、`Main.GetNurseHealCost()`、`Player.GetAnglerReward(NPC,int)`、`Item.Prefix(int,out bool)`、`PlaceJunglePlant(int,int,ushort,int,int,bool)`、`WorldGen.TrySpawningTownNPC(int,int)`、`AI_001_Slimes_GenerateItemInsideBody(bool)`、`PickTile_DetermineDamage` 签名全部吻合。
2. **`Player.Deserialize` Transpiler 安全**：方法体内 `Ldc_I4 500` 仅出现一次（Player.cs:55879），无误伤。
3. **`CompactDrawBuffBar`** 与原版 `Main.DrawInterface_Resources_Buffs`（Main.cs:43980-44040）布局/悬停/横幅处理逐行对齐，`__result = drawBuffText` 保住了"最后悬停槽位"契约。
4. **重铸扣费**：原版点击重铸锤先 `BuyItem` 再调 `ReforgeItemInReforgeSlot()`（Main.cs:42419-42421），`Patch_Reforge` prefix 拦截后者，`PerformAutoReforge` 从第 2 次起自行扣费的假设成立。
5. **随身容器制作注入**：原版 `CollectItemsFromChests` 每次开头 `_recipeChests.Clear()`（Recipe.cs:377），`AddBankToRecipe` 的 Contains 防重 + 扣料链路（`CraftingRequests.ConsumeItemsFrom` 遍历 `_recipeChests`）自洽，无材料双计数。
6. **无尽药水续杯**：`Player.AddBuff(int,int,bool fromNetPvP)` 第三参语义正确；食物 `IsFedState` 先清后加的行为已用 `HasNaturalFoodBuff`（>2 帧阈值）防护；专家模式时长乘数集合 `BuffTimeIsExtendedWithGameDifficulty`（BuffID.cs:28）不含食物/常规药水 buff，续杯 2 帧机制不受专家模式影响。
7. **自动钓鱼挂机连钓**：`SetFishingCheckResults` postfix 清 `ai[1]/localAI[1]` 与原版 AI_061 的计时/咬钩分支（Projectile.cs:54758-54801）吻合，浮标正常重置计时，无同帧重复交付。
8. **`selectedItemState`**：`Player.selectedItem => selectedItemState.Selected`（Player.cs:3835），吸管/切物保护直接改结构体字段有效。
9. **满血复活**：`Player.Spawn` 的 `if (spawnMax)` 满血分支确实存在且仅在 `statLife<=0` 复活路径消费（Player.cs:37889-37892）。
10. **反射规范**：未发现运行时反射访问原版成员；`AccessTools`/`GetMethod` 仅用于 Harmony patch 目标解析（合法用途），`Recipe._recipeChests`、`Player.HandleBeingInChestRange` 等经 Publicizer 强类型直连；未发现旧日志（`tContentPatch.Utils.Log`/`DualWriter` 等）使用，`PipetteEngine` 正确使用 `TPML.Core.Logging.LogManager`。

## 总体评价

**代码质量印象**：整体水准较高。模块划分清晰（Patch 类 + System/Engine 类分离）、注释详尽且大量标注了原版源码行号与对齐目标（ImproveGame/AutoFisher），热路径有节流（15 tick 扫描）、静态集合复用与性能探针意识；Harmony 用法整体规范，prefix/postfix/finalizer/transpiler 选择有明确理由（`Patch_BannerRequirement` 的 Finalizer 防异常恢复、`DrawBuffIconPrefix` 对原版返回值契约的守护都是亮点）。签名层面经逐一核对未发现任何会导致 Patch 抛错的错误——这在 8000+ 行的 Harmony 补丁集中并不多见。

**共性风险**：
1. **"改共享状态 + Prefix/Postfix 成对恢复"模式缺乏 Finalizer 兜底**（P2-1）以及**静态快照字段在多实例方法间共享**（P1-2、P2-8），是本次最集中的两类缺陷，建议建立"凡临时改写全局/静态状态一律 Finalizer 恢复、凡 per-call 状态一律 `__state`"的硬性约定。
2. **联机语义普遍缺位**：约 1/3 的功能（保底掉落、钱币入罐、旅商刷新、任务无冷却、死亡保 Buff）在 netMode==1 下无防护或行为漂移，多数默认关闭或单机可用，但建议统一引入 netMode 门禁并在 UI 标注"仅限单机"。
3. **对原版私有判定点的 Patch 选择偶有"过宽"**：P1-1 的 `GetRanges` 与 P2-4 的 `AddBuff_DetermineBuffTimeToAdd` 都是共享底层入口，一处 patch 波及远超设计目标的调用面，后续新增补丁应优先选择语义单一的消费点。
