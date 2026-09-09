# OptimizeAndTool (Cheat) 代码审查报告

- **审查人**：SaintCirno9（AI 辅助审查）
- **日期**：2026-08-29
- **审查范围**：`C:\Users\loris\Documents\Cirno9TerrariaMods\tPlainModLoader\Mods\OptimizeAndTool\OptimizeAndTool\OptimizeAndTool\Content\Cheat\`（含 Function1、Function2、HeldItemModify、PlayerModify、QoL 全部子目录，排除 bin/obj）
- **规模**：41 个 .cs 文件，约 4392 行（最大单文件 MinionMemoryTracker.cs 628 行）
- **查证方式**：只读审查；Hook 挂载点查证自 `tPlainModLoader\tPlainModLoader\tContentPatch\ModPatch\`（Patch_Player.cs / Patch_Main.cs / Patch_WorldGen.cs / Patch_TileLightScanner.cs / Utils.cs ForTry）；原版 API 语义查证自 `GameSource\Terraria\`（1.4.5 反编译子集，个别类型未收录已标注）。未修改任何源码。

---

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| P1-01 | P1 | QoL/MinionMemoryTracker.cs:89-108 | IsMinionSummonItem 把所有带 buff 的物品（药水/食物等）误判为召唤物品，污染反查映射并使"主动驱散清空记忆"失效 | 已落地 |
| P1-02 | P1 | Function2/Function_displayInfected.cs:60-118 | 后台线程操作游戏状态（Main.NewText / Main.Pings），且 GameUpdateCount 窗口期 ping 洪泛 | 已落地 |
| P1-03 | P1 | Function2/Function_mapRevealer.cs:82-114,116-170 | 多人路径后台线程改玩家坐标/发网络包/解锁地图；单人路径单帧全图 UnlockMapSection 卡死 | 已落地 |
| P2-01 | P2 | PlayerModify/ValSet.cs:38 | armorPenetration 用赋值覆盖原版（UpdateEquips 中 +=）的饰品穿甲加成 | 已落地 |
| P2-02 | P2 | Function1/Function_buff.cs:24 | clearBuff 循环 `i < maxBuffs - 1` 漏清最后一个 buff 槽 | 已落地 |
| P2-03 | P2 | Function2/Function_chestAddAll.cs:56 | Deprecated 判定误用槽位下标 i 当物品 id | 已落地 |
| P2-04 | P3 | HeldItemModify/ValSet.cs:13-16,109-116 | useTime/useAnimation 无下限钳制，可设 0/负值 | 已落地 |
| P2-05 | P2 | CheatUtils.cs:76,96-99 | OutputNPCName 用 Main.player 做边界检查却索引 Main.npc，i≥200 越界 | 已落地 |
| P2-06 | P2 | Function2/Function_damagePlay2.cs:58-70 | 单人模式下 SendPlayerHurt→SendData 直接 return，功能静默无效 | 已落地 |
| P2-07 | P2 | Function1/Function_skin.cs:21-23,40-42,62-63 | 皮肤套装直接 SetDefaults 覆盖实用饰品槽，原饰品静默丢失无确认 | 未复核 |
| P2-08 | P2 | CheatUtils.cs:9-44 | aimAdvance 预瞄用"到世界原点距离之差"代替两点距离，结果系统性偏差 | 已落地 |
| P2-09 | P3 | Function2/Function_particleSpawn.cs:54,63 | 枚举钳制 off-by-one（允许 ==Count 越界值）；Normalize(0) 产生 NaN 运动向量 | 已落地 |
| P2-10 | P2 | Function1/Function_noDead2.cs:18、Function_noTeleport.cs:22 | 规范违例：用字符串 GetMethod("...") 获取 Harmony 目标，应使用 nameof(...) | 已作废 |
| P3-01 | P3 | Function1/Function_mapTeleport.cs:45、QoL/Patch_AltRightClickTeleport.cs:141 | 传送无碰撞检查/保底路径可把玩家嵌入实心方块 | 未复核 |
| P3-02 | P3 | QoL/Patch_Ecology.cs:167-183 | ShakeTree Postfix 以 numTreeShakes 判定"成功摇树"，树冠被围死提前 return 的树也会额外掉果 | 未复核 |
| P3-03 | P3 | QoL/Patch_Ecology.cs:42-48 | GrowAlch 前缀改 type 后缺 SquareTileFrame（原版有），单人下无刷新联动 | 未复核 |
| P3-04 | P3 | Function1/Function_lifeRecoverProj.cs:34,41 | `distance != float.NaN` 恒真（NaN 比较错误，靠 `d > NaN == false` 碰巧工作）；41 行为死代码 | 未复核 |
| P3-05 | P3 | Function1/Function_fly.cs:24-27（同 fly2/playToPlay/screenOff） | `new TriggersSet(); control.CopyInto(This)` 兜底分支为无意义死代码 | 未复核 |
| P3-06 | P3 | QoL/MinionMemoryTracker.cs:45,52-56,297,452 | 锁不一致：_activeMemory/_projToItem 部分路径无锁读写；_itemIsSentry 只写不读；_isDirty 实际无效 | 未复核 |
| P3-07 | P3 | QoL/MinionMemoryTracker.cs:373 | SyncActiveMinions 对玩家所有弹幕调用 FindItemIdForProjectile，未命中时全量遍历 ContentSamples（有缓存，首次帧开销大） | 未复核 |
| P3-08 | P3 | 多处（Function_fly2.cs:85 等） | SendData(13/21/31/32/65) 魔法数字消息号；单人下全部为 no-op（已验证），仅维护性问题 | 未复核 |

---

## 问题详情

> 以下文件路径均相对 `C:\Users\loris\Documents\Cirno9TerrariaMods\tPlainModLoader\Mods\OptimizeAndTool\OptimizeAndTool\OptimizeAndTool\Content\Cheat\`。

### P1-01 IsMinionSummonItem 把所有 buff 类物品误判为召唤物品

- **严重度**：P1（功能逻辑错误，普遍触发）
- **位置**：QoL/MinionMemoryTracker.cs:89-108（关键 95-107）；波及 :352-361、:64-78
- **代码摘录**：
  ```csharp
  public static bool IsMinionSummonItem(Item item)
  {
      if (item == null || item.type <= ItemID.None) return false;
      if (item.sentry) return true;
      if (item.summon) { ... }
      else if (item.buffType > 0 && !Main.vanityPet[item.buffType] && !Main.lightPet[item.buffType])
      {
          return true;   // ← 任何带非宠物 buff 的物品（药水/食物/药水类 buff 物品）都返回 true
      }
      return false;
  }
  ```
- **问题分析**：`EnsureLookup()`（:59-79）对 `ContentSamples.ItemsByType` 全量物品调用该判定。原版药水（如铁皮药水 `buffType=Ironskin`）、食物等 `summon=false` 但 `buffType>0`，全部落入 `else if` 分支，被注册进 `_buffToItem`、`_itemToBuff` 等反查映射（:66-77）。其直接后果在 `SyncActiveMinions`（:352-361）：
  ```csharp
  if (FindItemIdForBuff(buff) > 0) { summonBuffCount++; }
  ```
  玩家身上**任意**药水/食物 buff 都会被 `FindItemIdForBuff` 命中（药水已注册进 `_buffToItem`），使 `summonBuffCount` 恒 ≥ 1，导致"场上无仆从且无召唤 buff → 判定主动驱散 → 清空记忆"的分支（:401-412）几乎永远无法进入。
- **影响**：仆从自动重召功能的"主动驱散即遗忘"语义失效——玩家驱散仆从后（哪怕只喝了一瓶药水），死亡/重生/进世界仍会按旧记忆重新召唤。同时映射表被数十个药水条目污染，属长期脏数据。
- **修复建议**：删除 `else if` 分支或收紧条件（例如要求 `item.summon || item.sentry`，或额外校验 `it.shoot > 0 && ProjectileID.Sets` 召唤语义）；`EnsureLookup` 注册后可对 `_buffToItem` 做白名单校验。

### P1-02 displayInfected 后台线程操作游戏状态 + Pings 洪泛

- **严重度**：P1（确定的线程安全问题；附带内存/性能风险）
- **位置**：Function2/Function_displayInfected.cs:60-118（关键 :65、:78、:110-117）
- **代码摘录**：
  ```csharp
  _ = Task.Run(async () =>
  {
      ...
      Main.NewText("开始查找");                       // ← 后台线程
      ...
      Main.NewText("发现感染, 在地图上标记");
      Main.Pings.Add(new Vector2(showInfected_x, showInfected_y)); // ← 后台线程
      await Task.Delay(1000);
      continue;
      ...
      if (Main.GameUpdateCount % 120 == 0)
          Main.Pings.Add(new Vector2(showInfected_x, showInfected_y)); // ← 无延时分支
      ...
  });
  ```
- **问题分析**：
  1. `Main.NewText` 与 `Main.Pings.Add`（`Main.Pings` 为 `PingMapLayer`，内部普通 List）均在 `Task.Run` 后台线程调用，与主线程的聊天渲染、地图 ping 渲染/网络写入并发访问同一集合，非线程安全，可触发 `InvalidOperationException` 或集合内部状态损坏。
  2. else 分支（未发现感染的扫描路径）**没有任何延时**，是纯忙等全图扫描（约 8400×2400 ≈ 2000 万格）。其中 `Main.GameUpdateCount % 120 == 0` 在同一个游戏帧内对后台循环的所有迭代都成立——即每约 2 秒的一个 16ms 窗口内，后台循环会向 `Main.Pings` 连续塞入数万至数十万个相同 ping，导致列表暴涨（内存 + 每帧渲染遍历全部 ping 的主线程负载），近似自旋 DoS。
  3. `Main.IsTileBiomeSightable(tile.type, (short)x, (short)y, ref _c)`（:108）将图格坐标当作 frameX/frameY 传入——已查证 1.4.5 该方法体未使用这两个参数（Main.cs:22048-22066），当前无实际影响，但属参数语义误用（并入本条备注）。
- **影响**：多人/单人开启"显示感染方块"后，轻则后台线程异常（被 `catch` 吞掉误报"查找失败"），重则集合竞争崩溃；全图扫描期间持续 CPU 单核打满 + ping 列表内存暴涨。
- **修复建议**：扫描循环每格或每行 `await Task.Delay(...)` 让出；扫描结果（命中坐标）先入并发队列，由主线程（`Main.QueueMainThreadAction`）统一 `NewText`/`Pings.Add`；进度型 ping 加节流（每 N 毫秒最多一个）。

### P1-03 mapRevealer 后台线程改玩家位置/发包/解锁地图；单人全图解锁卡死主线程

- **严重度**：P1（确定的线程安全问题 + 显著卡顿）
- **位置**：Function2/Function_mapRevealer.cs:82-114（Task.Run 调度）、:116-145（后台任务体）、:146-170（lightMap）
- **代码摘录**：
  ```csharp
  _ = Task.Run(async () =>
  {
      ...
      await a1_MapRevealer_Task(player);   // :135  player.position = v;（后台线程写坐标）
      ...                                   // :137  NetMessage.SendData(13, ...);（后台线程发包）
  });
  ...
  private static void lightMap()
  {
      for (int x = 0; x < Main.Map.MaxWidth; x++)
          for (int y = 0; y < Main.Map.MaxHeight; y++)
              Main.Map.UnlockMapSection(x, y);   // 多人：后台线程调用；单人：主线程一次执行约 2000 万次
  }
  ```
- **问题分析**：
  1. 多人路径在 `Task.Run` 内反复 `player.position = v`（与主线程 `Player.Update` 的碰撞/移动运算竞争）、`NetMessage.SendData(13, ...)`（网络缓冲与套接字写入非线程安全）、`lightMap()` 内 `Main.Map.UnlockMapSection`（地图数据结构非并发安全）。
  2. 单人路径在 `UpdatePrefix`（主线程）内一次性同步执行 `lightMap()`：`MaxWidth × MaxHeight` 即全图尺寸（中世界 8400×2400 ≈ 2000 万次 `UnlockMapSection`），单帧耗时可达秒级，表现为点下"点亮全图"后游戏长时间假死。
  3. `catch` 吞掉全部异常仅提示"点亮失败"（:92-95、:166-169），失败后状态不可观测。
- **影响**：多人下随机崩溃/位置跳变风险；单人下全图点亮时游戏冻结数十秒（无进度反馈）。
- **修复建议**：`UnlockMapSection` 分片执行（每帧处理 N 行，主线程协程式推进）；多人路径的位置改写与 SendData 全部经 `Main.QueueMainThreadAction` 回主线程；移除空 catch 或至少记录日志（`LogManager`）。

### P2-01 armorPenetration 赋值覆盖原版饰品穿甲加成

- **严重度**：P2
- **位置**：PlayerModify/ValSet.cs:36-39
- **代码摘录**：
  ```csharp
  if (armorPenetration.val)
  {
      This.armorPenetration = armorPenetration_val.val;
  }
  ```
- **问题分析**：该代码在 `UpdateArmorSetsPostfix`（tContentPatch 挂接 `Player.UpdateArmorSets` 的 Postfix）中执行。已查证原版：`Player.ResetEffects()` 中 `armorPenetration = 0`（Player.cs:18437），随后 `UpdateEquips` 中饰品效果 `armorPenetration += num`（:13387）、`:14593`（`case 4007: armorPenetration += 5`）累加。`UpdateArmorSets` 晚于 `UpdateEquips` 执行，此处直接**赋值**会把鲨牙项链等饰品已加的穿甲清零。
- **影响**：开启"穿甲"作弊后，其他来源（饰品）的穿甲加成被静默吞掉。
- **修复建议**：改为 `This.armorPenetration += armorPenetration_val.val;`（与同文件 damage 的 `+=` 模式保持一致）。

### P2-02 clearBuff 漏清最后一个 buff 槽

- **严重度**：P2
- **位置**：Function1/Function_buff.cs:24-28
- **代码摘录**：
  ```csharp
  for (int i = 0; i < Player.maxBuffs - 1; ++i)
  {
      player.buffType[i] = 0;
      player.buffTime[i] = 0;
  }
  ```
- **问题分析**：`Player.maxBuffs` 是 buff 总数（本 GameSource 为 44，1.4.4 为 22），`buffType.Length == maxBuffs`。循环上界 `maxBuffs - 1` 使最后一个槽（`maxBuffs-1`）永不清空。原版自身遍历均用 `i < maxBuffs`（Player.cs:5245）。
- **影响**："清空 buff"总残留最后一个槽位的 buff（若残留的是增益则功能偏差；若敌对 debuff 则清不干净）。
- **修复建议**：改为 `i < Player.maxBuffs`，或直接调用原版 `DelBuff` 相关接口。

### P2-03 chestAddAll 的 Deprecated 判定索引错误

- **严重度**：P2
- **位置**：Function2/Function_chestAddAll.cs:55-56
- **代码摘录**：
  ```csharp
  int id = Utils.getRand(1, ids + 1);
  if (ItemID.Sets.Deprecated[i]) id = 1;//已弃用
  ```
- **问题分析**：`i` 是**箱子槽位下标**（0..39），`ItemID.Sets.Deprecated[]` 按**物品 type** 索引。本意显然是判断随机抽到的 `id` 是否为弃用物品（`Deprecated[id]`），却写成了 `Deprecated[i]`——槽位 0..39 对应小 id 物品大多非弃用，判定基本恒假；同时真正的弃用 `id` 未被过滤，仍会被 `SetDefaults(id)` 放入箱子。
- **影响**：抽中弃用物品 id 时行为不可预期（空贴图/异常属性物品进箱子），过滤逻辑完全失效。
- **修复建议**：改为 `if (ItemID.Sets.Deprecated[id]) id = 1;`。

### P2-04 useTime/useAnimation 无下限钳制

- **严重度**：P3（边界条件）
- **位置**：HeldItemModify/ValSet.cs:13-16（`GetSetReset<int>()` 无钳制 func）、:109-116
- **代码摘录**：
  ```csharp
  public static GetSetReset<int> useTime = new GetSetReset<int>();
  public static GetSetReset<int> useTime_val = new GetSetReset<int>();
  ...
  if (useTime.val) { item.useTime = useTime_val.val; }
  if (useAnimation.val) { item.useAnimation = useAnimation_val.val; }
  ```
- **问题分析**：UI/命令可把 `useTime_val`、`useAnimation_val` 设为 0 或负值（对比同文件 `PlayerModify` 的 `grabRange_val` 有 `GetIntFunc(0)` 下限，此处缺失）。原版存在以 useAnimation/useTime 为基准的比例与除法运算（如 `SetItemAnimation(useAnimation, meleeSpeed)`、动画进度比例等），0/负值可能导致除零得 NaN/Infinity 或物品永不可用/永续动画。**待确认点**：具体哪些原版路径会在这些值下产生可见异常（NaN 传播范围未逐一验证），不排除仅为"物品行为怪异"。
- **影响**：极端输入下 UI/动画数值异常；负 useTime 使部分物品永远无法再使用。
- **修复建议**：为 `useTime_val`/`useAnimation_val` 增加 `GetIntFunc(1)` 下限（与 `Function_newItemToPlay.nitp_cd` 同模式）。

> **【2026-08-30 复核】结论：调整，P2 → P3。** 负值确实使物品永久不可用：`itemTime` 为负时 `ItemTimeIsZero`（`itemTime == 0`）恒假且 `if (itemTime > 0) itemTime--` 永不执行（GameSource `Player.cs:43163-43165`），所有使用入口均要求 `ItemTimeIsZero`/`itemAnimation == 0`（`Player.cs:25407,40056,42197` 等），该物品永久无法再次进入使用状态；但可切换手持物品触发模组 `ResetItemProperties`（`ValSet.cs:74-78`）自恢复，存档前另有 `SavePlayerPrefix` 还原（`ValSet.cs:41-48`）。"除零 NaN"不成立：全 `Player.cs` 唯一的整除/取模点 `itemAnimation % useAnimation`（`Player.cs:51808`，useStyle==13 分支）位于 `ItemCheck_ApplyUseStyle`，入口被 `AnimatePlayerAndGetItemFrame` 的 `if (itemAnimation > 0)` 守卫（`Player.cs:43708-43712`）拦截，原版另一处 `60f / useAnimation`（`Player.cs:19611`）自带 `useAnimation > 0` 守卫，不存在可达的除零路径。0 值后果仅为行为怪异（射击类每帧连发、近战挥砍失效），无 NaN、无异常、无崩溃。属自伤性作弊输入的边界缺陷，维持原修复建议（`useTime_val`/`useAnimation_val` 补 `GetIntFunc(1)` 下限）。

### P2-05 OutputNPCName 数组越界

- **严重度**：P2
- **位置**：CheatUtils.cs:72-99（关键 :76、:98）
- **代码摘录**：
  ```csharp
  public static void OutputEntityListName<T>(T[] list, int i, ...)
  {
      if (Main.player.IndexInRange(i) == false) { ... return; }   // ← 永远用 Main.player 检查
      T o = list[i];                                              // ← 实际索引传入的 list
      ...
  }
  public static void OutputNPCName(int i)
  {
      OutputEntityListName(Main.npc, i, ...);   // Main.npc.Length = 200，Main.player.Length = 255
  }
  ```
- **问题分析**：边界检查写死为 `Main.player`，对 NPC 列表而言 i∈[200,255) 时通过检查但 `Main.npc[i]` 越界，抛 `IndexOutOfRangeException`。该回调挂接在 `GetSetReset.OnValUpdate`（Function_damagePlay2.cs:40、Function_mouseToPlayAngle.cs:21 等）与 UI 文本框解析路径上，是否被外层捕获取决于命令框架。
- **影响**：在 UI/命令中输入 200~254 的"npc id"时可能异常中断输入处理。
- **修复建议**：改为 `if (list == null || i < 0 || i >= list.Length)`。

### P2-06 damagePlay2 单人模式静默无效

- **严重度**：P2（功能错误）
- **位置**：Function2/Function_damagePlay2.cs:58-70
- **代码摘录**：
  ```csharp
  NetMessage.SendPlayerHurt(i, reason, damagePlay_damage.val, -1, true, true, -1, -1, -1);
  ```
- **问题分析**：已查证原版 `SendPlayerHurt` 仅封包 `SendData(117, ...)`，而 `NetMessage.SendData` 首行即 `if (Main.netMode == 0) return;`。因此单人模式下五个"造成 xx 伤害"按钮全部**静默无效**（数据包无人接收，本地不做任何伤害结算），UI 也没有任何提示。对比同目录 `Function_damagePlay`（弹幕 + `Damage()`）在单人可用。附带说明：`hitContext = -1` 即 `ImmunityCooldownID.General`（= -1），该参数本身合法。
- **影响**：单人点击按钮无任何效果，易被误判为 bug；若本就定位为"服务端注入使用"（类似 stopTileConvert 的说明），应在 UI 注明。
- **修复建议**：单人模式下回退为本地 `Main.player[id].Hurt(...)`，或在 UI 提示仅多人可用。

> **【2026-08-30 复核】结论：维持 P2。** `NetMessage.SendPlayerHurt` 仅封包 `SendData(117, ...)`（GameSource `NetMessage.cs:2633-2640`），而 `NetMessage.SendData` 首行即 `if (Main.netMode == 0) { return; }`（`NetMessage.cs:81-86`）——单人 no-op 实锤，五个"造成 xx 伤害"按钮全部静默无效。联机下服务器侧消息 117 处理还有 PvP 门控（`MessageBuffer.cs:3890-3907`）：仅"打自己"或"双方均开启 PvP（hostile）"才执行 `Hurt`，实际覆盖面进一步收窄。代码无任何 netMode 门禁/注释/UI 提示，且同目录 `Function_damagePlay`（弹幕 + 本地 `Damage()`）单人可用，无法确认"有意设计"。维持 P2，按原建议补单人本地 `Hurt` 回退或 UI 标注"仅多人（且需 PvP）可用"。

### P2-07 皮肤套装直接覆盖实用饰品槽且无确认

- **严重度**：P2（数据丢失风险，作弊场景下风险可控）
- **位置**：Function1/Function_skin.cs:16-25,36-43,55-65
- **代码摘录**：
  ```csharp
  accessories[2].SetDefaults(4989);//翱翔徽章    ← accessories = armor[3..9]，实用饰品槽
  accessories[3].SetDefaults(3883);//双足翼龙之翼
  ```
- **问题分析**：`Utils.getAccessories` 返回 `player.armor[3..10]` 即**功能饰品槽**（非幻装）。skin1/skin2 直接对这些槽 `SetDefaults` 覆盖：若槽内原有饰品，将被静默替换；随后保存角色即永久丢失原饰品。`skinClear` 同理会清空实用饰品、幻装与染料。
- **影响**：一次误点"皮肤1/皮肤2"即可能丢失玩家重要饰品（如天界星盘，skin2 反而会写入 `accessories[4]`）。
- **修复建议**：仅写幻装槽（armor[10..19]）；或覆盖前检查 `type > 0` 给出确认/先存背包。

### P2-08 aimAdvance 预瞄数学错误

- **严重度**：P2（功能不准，不影响稳定性）
- **位置**：CheatUtils.cs:9-44（关键 :13、:23、:29-35）
- **代码摘录**：
  ```csharp
  float lenT = Math.Abs(position.Length() - targetP2.Length());
  // 循环内：
  lenT = Math.Abs(position.Length() - targetP2.Length());
  ...
  Vector2 targetP2_old = targetP2 -= targetV;   // targetP2_old 与 targetP2 恒为同一值
  ...
  return gap < gap_old ? targetP2 : targetP2_old;   // 两分支返回值相同
  ```
- **问题分析**：收敛判据用的是 `‖position‖ − ‖target‖`（各自**到世界原点**的距离之差），而非 `‖target − position‖`（两点间距）；除非两者与原点近似共线，该判据与实际飞行距离无关，预测步数系统性偏差。另外 `targetP2_old` 在减一步**之后**才赋值，与 `targetP2` 恒等，末段"二选一"比较永远返回同一值（实际返回的是收敛前一步的位置）。该函数当前唯一调用方为 `Function_mouseToPlayAngle`（自动瞄准的"预瞄"增强）。
- **影响**：开启"预瞄"后瞄准点偏移不稳定；末段精修逻辑为死代码。
- **修复建议**：`lenT` 用 `(targetP2 - position).Length()`；`targetP2_old` 应在减步**之前**拷贝。

### P2-09 particleSpawn 枚举钳制 off-by-one 与 NaN 运动向量

- **严重度**：P3（边界条件）
- **位置**：Function2/Function_particleSpawn.cs:53-54,63
- **代码摘录**：
  ```csharp
  if (particleSpawn_set.val < 0) particleSpawn_set.val = 0;
  else if (particleSpawn_set.val > (int)ParticleOrchestraType.Count)
      particleSpawn_set.val = (int)ParticleOrchestraType.Count;   // ← 应为 Count - 1
  ...
  Vector2 vector = Vector2.Normalize(Main.MouseWorld - This.Center) * particleSpawn_speed.val;
  ```
- **问题分析**：合法枚举值为 `[0, Count-1]`，钳到 `Count` 本身仍是越界枚举值，将传入 `ParticleOrchestration`（该类型未收录于本地反编译子集，无法确认越界值在原版内的具体行为——**待确认**，最坏情况是查表越界异常，被 ForTry 吞掉）。另外当鼠标位置与玩家中心重合时 `Vector2.Normalize(0)` 返回 NaN 向量，作为 `MovementVector` 注入粒子系统。
- **影响**：特定输入下粒子异常/可能异常日志刷屏；NaN 粒子轨迹不可控。
- **修复建议**：上界改 `Count - 1`；对零向量直接 `vector = Vector2.Zero`。

> **【2026-08-30 复核】结论：调整，P2 → P3。** `ParticleOrchestraType` 共 82 个具名值（`Count = 82`，合法范围 0..81），钳到 `Count` 确为越界，off-by-one 本身属实。但越界值的最坏行为是静默无效果：`ParticleOrchestrator.SpawnParticlesDirect`（GameSource `ParticleOrchestrator.cs:162-415`）主体为 `if (Main.netMode != 2) { switch (type) { ... } }`，无 default 分支，未匹配的枚举值什么都不做，无查表、无异常、无崩溃；联网路径 `NetParticlesModule.Serialize` 仅写 `(byte)type`，接收端走同一 switch，同样无效果。NaN 路径确认但后果轻微：XNA/MonoGame 的 `Vector2.Normalize()` 对零向量产生 (NaN, NaN)，仅对有 case 的类型作为粒子 `Velocity` 生效，粒子位置随即变 NaN → 不可见/被剔除，无崩溃。两点均真实存在，但最坏后果为"选到无效类型无粒子 / NaN 粒子不可见"，与原 P2 设想的"查表越界异常"不符，降为 P3；修复建议不变（上界改 `Count - 1`，零向量直接置 `Vector2.Zero`）。

### P2-10 规范违例：字符串 GetMethod 获取 Harmony 补丁目标

- **严重度**：P2（规范违例；当前无功能性风险）
- **位置**：Function1/Function_noDead2.cs:18、Function1/Function_noTeleport.cs:22
- **代码摘录**：
  ```csharp
  addPatch.AddPrefix(typeof(Player).GetMethod("KillMe"), typeof(Function_noDead2).GetMethod("KillMe"));
  addPatch.AddPrefix(typeof(Player).GetMethod("Teleport"), typeof(Function_noTeleport).GetMethod("Teleport"));
  ```
- **问题分析**：项目规范要求"Harmony 方法名优先使用 `nameof(...)`"，且本目录其余补丁（Patch_Ecology/Patch_Pylon/Patch_AntiGrief/Patch_SmartSelectRange）均已用 `[HarmonyPatch(typeof(X), nameof(X.Y))]`。此处用运行时字符串反射查找目标，若未来原版出现同名重载会抛 `AmbiguousMatchException` 且编译期不可见。已查证当前 1.4.5 源码中 `Player.KillMe`（Player.cs:39105）与 `Player.Teleport`（:37696）公开重载唯一，暂无歧义；前缀签名与原版参数子集匹配、返回 bool 语义正确。
- **影响**：维护性/升级兼容风险。
- **修复建议**：改用 `nameof(Player.KillMe)` / `nameof(Player.Teleport)` 传入（IAddPatch 若只收 MethodInfo，可在此处改由字符串绑定框架或自行 `AccessTools.Method` + 断言非空）。

### P3-01 传送类功能可把玩家嵌入实心方块

- **严重度**：P3（设计取舍）
- **位置**：Function1/Function_mapTeleport.cs:45（直接 `This.Center = mouseWordPos`，无任何碰撞检查）；QoL/Patch_AltRightClickTeleport.cs:140-141（"周围全为实心墙时保底传送到鼠标点"）
- **问题分析/影响**：地图传送与 Alt+右键传送在目标无空位时仍会强制落点，玩家可被卡进实心地形持续掉血（窒息）。作为作弊功能可接受，建议至少在保底路径提示或记录。
- **修复建议**：可选——保底路径改为最近已探索空位；或保留现状并在说明中注明。

### P3-02 ShakeTree"必掉水果"判定依赖的计数在无效摇树上也会自增

- **严重度**：P3
- **位置**：QoL/Patch_Ecology.cs:167-183（Postfix 判定 :175）
- **问题分析**：已查证原版 `WorldGen.ShakeTree`（WorldGen.cs:63648 起）：`numTreeShakes++`（:63666）发生在 `IsTileALeafyTreeTop/SolidTiles` 校验**之前**；树冠被实心方块包围时原版在自增后才 return（不产生任何掉落）。Postfix 以 `WorldGen.numTreeShakes <= __state` 判定"成功摇树"，会把这类无效摇树也当作成功而额外掉果（即摇一棵原版摇不了的树也必掉水果）。
- **影响**：轻微行为偏差，无稳定性风险。
- **修复建议**：改用后缀对比 `Main.rand` 状态或 `[HarmonyPatch]` 前缀记录"已通过全部校验"的标记（如前缀记录 `treeShakeX[numTreeShakes]` 后 Postfix 比对该树是否仍在列表且原版确实发放了掉落）。

### P3-03 GrowAlch 前缀缺 SquareTileFrame

- **严重度**：P3
- **位置**：QoL/Patch_Ecology.cs:42-48
- **问题分析**：已查证原版 `GrowAlch`（WorldGen.cs:46184 起）改 `tile.type` 后统一调用 `SquareTileFrame(x, y)`（单人也会执行，用于邻接/光照/地图联动），而本前缀只发 `SendTileSquare`（单人下 no-op）。草药图格 frame 无需重排，故大概率无可见问题，但联动刷新缺失与原版路径不一致。
- **修复建议**：补一行 `WorldGen.SquareTileFrame(x, y);`。

### P3-04 lifeRecoverProj 的 NaN 比较

- **严重度**：P3
- **位置**：Function1/Function_lifeRecoverProj.cs:34（:41 为死代码）
- **代码摘录**：
  ```csharp
  if (distance != float.NaN && d > distance) continue;
  ...
  if (0 > id || id > Main.player?.Length - 1) return;   // id 恒为合法 whoAmI，永假死代码
  ```
- **问题分析**：`x != float.NaN` 在 IEEE754 下恒为 true，本意应为 `!float.IsNaN(distance)`。当前恰因 `d > NaN` 恒 false 而在首轮正确赋值，功能碰巧成立，但语义错误、易在后续修改中踩坑。
- **修复建议**：`if (!float.IsNaN(distance) && d > distance) continue;`，并删除 :41。

### P3-05 空 TriggersSet 兜底为无意义死代码

- **严重度**：P3
- **位置**：Function1/Function_fly.cs:24-27；同模式 Function_fly2.cs:39-44、Function2/Function_playToPlay.cs:57-62、Function2/Function_screenOff.cs:50-55
- **代码摘录**：
  ```csharp
  TriggersSet control = PlayerInput.Triggers?.Current;
  if (control == null)
  {
      control = new TriggersSet();
      control.CopyInto(This);   // 新建空触发集再 CopyInto，所有按键恒为 false
  }
  ```
- **问题分析**：`PlayerInput.Triggers` 运行期内不为 null；即便为 null，新建的空 TriggersSet 读不出任何输入，兜底分支等于"功能静默失效"，`CopyInto` 无意义。
- **修复建议**：直接删除兜底或返回（视为不可用）。

### P3-06 MinionMemoryTracker 锁使用不一致与死字段

- **严重度**：P3（当前全部调用均在主线程，无实害）
- **位置**：QoL/MinionMemoryTracker.cs:45（`_itemIsSentry` 只写不读）、:52（锁外读 `_lookupInitialized`/`_buffToItem.Count`）、:297/:452（锁外读 `_activeMemory`）、:134/:149（锁外写 `_projToItem`）、:256（`_isDirty` 仅在 force 保存路径生效，形同虚设）
- **问题分析**：类内混用加锁/不加锁访问同一批静态字段；调用方（Patch_RespawnAndMinion 各 Hook、SavePlayer 前缀）经查证均在主线程，故无实际竞争，但代码意图（防御多线程）未贯彻，双检锁亦未用 volatile。
- **修复建议**：要么去掉锁并注明"仅主线程"，要么补齐所有访问点的锁。

### P3-07 SyncActiveMinions 对全部弹幕做反查（首次帧全量遍历）

- **严重度**：P3
- **位置**：QoL/MinionMemoryTracker.cs:368-398（:373 对每个 owner 弹幕调用 FindItemIdForProjectile）
- **问题分析**：`FindItemIdForProjectile` 未命中缓存时兜底全量遍历 `ContentSamples.ItemsByType`（约数千条）。每 30 帧的同步会对玩家**所有**弹幕（含箭矢、子弹等非仆从弹幕）做反查；新弹幕类型首次出现当帧有数千次循环（有缓存，之后 O(1)），且非仆从弹幕的结果也被写入 `_projToItem` 永久缓存。
- **影响**：偶发微卡顿；缓存表含大量非召唤条目（无功能危害，因 `p.minion/p.sentry` 过滤在计数处）。
- **修复建议**：先判 `p.minion || p.sentry` 再反查；兜底遍历限定 `IsMinionSummonItem`。

### P3-08 SendData 魔法数字消息号（单人下均为 no-op）

- **严重度**：P3（可维护性）
- **位置**：Function1/Function_fly2.cs:85、Function2/Function_playToPlay.cs:50、Function2/Function_newItemToPlay.cs:45、Function2/Function_chestAddAll.cs:64、Function2/Function_chestDelAll.cs:53、Function2/Function_chestAutoOpen.cs:55、Function1/Function_mapTeleport（无）
- **问题分析**：使用裸消息号 `13/21/31/32/65`。已对照原版 `MessageID`（1.4.5）：13=PlayerControls、21=SyncItem、31=RequestChestOpen、32=SyncChestItem、65=TeleportEntity，语义均正确；且 `SendData` 首行 `if (Main.netMode == 0) return;`，单人下这些调用全部无效（无副作用）。风险仅在于原版消息号变更（1.4.4→1.4.5 已大幅重排，如 PlayerHurt 26→117）时静默失效。
- **修复建议**：替换为 `MessageID.PlayerControls` 等常量。

### 备注（不计入问题编号的确认结论）

以下曾怀疑、经查证**不构成问题**的点，记录以免复查：
1. **Patch_InstantRecall 触发条件成立**：`itemAnimation == itemAnimationMax` 在 `Player.Update` 的 Prefix 中可见——原版 `ItemCheck` 内递减（Player.cs:43143）先于"使用开始"分支调用（:43935 `ItemCheck_UseBossSpawners` 等），使用开始帧结束时 `itemAnimation == itemAnimationMax`，下一帧 Prefix 命中；瞬传后将 itemAnimation/itemTime 清零可抑制原版传送分支二次触发，消耗品由本补丁单独扣减，不重复消耗。
2. **Harmony 签名核对通过**：`ShakeTree(int,int)`（private static，numTreeShakes 为私有字段，Publicizer 直连合法）、`KillMe(PlayerDeathReason,double,int,bool)`、`Teleport(Vector2,int,int)`、`ExplodeTiles(Vector2,int,int,int,int,int,bool,...)`、`SmartSelect_GetToolStrategy(int,int,out int,out bool)`（out 用 ref 接收合法，toolStrategy=2 确为斧策略）、`SmartSelect_GetAvailableToolRanges(out×6)`（-10 哨兵值与原版一致，Player.cs:17795 起）。`PatchInit.cs` 通过 `harmony.PatchAll(Assembly)` 注册，内部 `[HarmonyPatch]` 类均可生效。
3. **RespawnAndMinion 的 respawnTimer 钳制有效**：`respawnTimer` 递减位于 `Player.UpdateDead()`（Player.cs:17161-17177），而 `UpdateDead()` 在 `Player.Update` 内部调用（:24943），故 Player.Update 的 Prefix 在死亡期间每帧运行。
4. **PlayerModify 的 damage/endurance/maxMinions 模式正确**：`magicDamage = 1f` 等在 `ResetEffects()`（:18453）每帧重置，`UpdateArmorSets` Postfix 中 `+=` 是原版扩展的标准模式；`endurance > 1` 由原版伤害下限兜底。
5. **HeldItemModify 存档安全**：`SavePlayerPrefix` 在角色存盘前 `ResetItemProperties` 还原被改物品（SetDefaults + 前缀 + 堆叠 + 收藏），不会把作弊数值写入官方角色存档。
6. **ClientUUIDSetting 合规**：经 `ModSetting`/`ModFile` 写入 `文档\My Games\Terraria\...\Config\`，属规范允许的全局偏好存储，非零散外置文件；无废弃旧日志、无反射访问原版成员逻辑（除 P2-10 的补丁目标查找）、热路径无 LINQ。
7. **ForEachHook 吞异常**：tContentPatch `ForTry` 逐 Hook try/catch（Utils.cs:34-55），因此上述多数问题表现为"功能失效 + 日志刷屏"而非进程崩溃——但这也会掩盖问题，建议排查时开启异常日志。

---

## 总体评价

**代码质量印象**：整体框架意识良好——统一走 tContentPatch 的 PatchPlayer/PatchMain Hook、作弊数值经 GetSetReset 集中管理、Harmony 补丁多用 nameof 强类型绑定、Publicizer 强类型直连访问（未发现反射读写原版成员的逻辑、未发现废弃旧日志、未发现零散持久化文件）、持久化正确使用 TPML Sidecar。多数 P3 问题是"能跑但糙"的死代码与防御缺失。

**共性风险**：
1. **后台线程纪律缺失**：三个耗时扫描功能（displayInfected/mapReveler）直接 `Task.Run` 内读写游戏状态与网络层，与项目"涉及游戏状态/UI/背包的操作必须主线程执行"的铁律相悖，是本目录最需要优先收敛的一类问题。
2. **"用 A 数组做 B 数组的边界/索引"类笔误**：Deprecated[i]、OutputNPCName 的 player 边界、clearBuff 的 maxBuffs-1，均属同一类下标混淆，建议以 `IndexInRange(list, i)` 之类的统一工具收敛。
3. **异常吞噬面较大**：ForTry + 各 Task 内空 catch，让逻辑错误静默退化为"功能不生效"，问题暴露滞后；建议至少在调试开关下记录完整堆栈。
4. **输入钳制不统一**：同一目录内部分数值有 GetIntFunc 上下限、部分裸奔，建议按字段逐一补齐。

**问题计数**：P0 × 0；P1 × 3；P2 × 8；P3 × 10（含 2026-08-30 复核调整）。
