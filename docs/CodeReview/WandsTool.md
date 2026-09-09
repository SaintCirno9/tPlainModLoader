# WandsTool 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）；日期：2026-08-29
- 审查范围：`tPlainModLoader/Mods/WandsTool/`（排除 `bin/`、`obj/`、`packages/`），共 29 个 `.cs` 文件、约 7897 行
- 审查方式：全量逐文件通读 + 对照 `GameSource/Terraria`（1.4.4/1.4.5 反编译源）核实原版 API 语义（`Tile.slope()/halfBrick()`、`WorldGen.SlopeTile/PlaceTile/PlaceWall/MassWireOperation`、`NetMessage.SendData`（netMode==0 直接 return；消息 20 尺寸按 byte 写入）、`Main.tile` 为 `Tile[,]`（元素可为 null）、`Main.item` 为 `WorldItem[401]`、`MapOverlayDrawContext` 期望世界坐标等），并对照 `TPML.Content/Fusion` 确认扣料交互
- 本报告为只读审查产物，未修改任何源码

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| WT-01 | P1 | Content/Wands/WandHistory.cs:106,236,266 | 撤销快照丢失 halfBrick（半砖）状态：还原错误且变化检测失效 | 已落地 |
| WT-02 | P1 | Content/Wands/WandAction.cs:666-695; Wands.cs:272,289-309 | 电线框选铺设/拆除完全零扣料，直线模式却按原版扣线，扣料口径不一致 | 已落地 |
| WT-03 | P2 | Content/Wands/WandAction.cs:819-825 | DelWire 未做 Tile 空引用防御，未加载图格上 NRE 崩溃 | 已落地 |
| WT-04 | P2 | Content/Structure/StructureData.cs:278-350 | 蓝图放置区域超出世界边界时照常全额扣料，落格阶段却跳过 | 未复核 |
| WT-05 | P2 | Content/Wands/WandAction.cs:238-242,294-298 | 替换回退路径先 Kill 后 Place 失败：原方块/墙被毁但不扣料不退款 | 未复核 |
| WT-06 | P2 | Content/Structure/StructureCraftingEngine.cs:376-385,417-426 | 二级级联合成的中间产物余数未返还，原材料多耗 | 未复核 |
| WT-07 | P2 | WandHistory.cs:207; StructurePlacement.cs:242,597; Wands.cs:185 | SendTileSquare 尺寸按 byte 序列化，>255 截断导致联机同步损坏 | 未复核 |
| WT-08 | P2 | Content/Structure/StructurePlacement.cs:130-154,204-214 | 剪切平移发起即同步清空原区域，作业中止后原建筑无法恢复 | 未复核 |
| WT-09 | P2 | Content/Structure/StructurePreview.cs:228,441,268-282 | 蓝图放置悬停时每帧全量 GetRequiredItems，大蓝图帧率骤降 | 未复核 |
| WT-10 | P2 | Content/Structure/StructureStorage.cs:94,201-205 | 蓝图重命名重名时静默覆盖已存在的蓝图文件 | 未复核 |
| WT-11 | P2 | Content/Wands/WandAction.cs:728-741 | 直线电线模式只统计主背包线材，Fusion 容器材料不可用且静默不铺 | 未复核 |
| WT-12 | P3 | Content/Wands/WandAction.cs:784-789 | Main.Pings 传入格坐标，应为世界坐标（差 16 倍），未加载区标记错位 | 未复核 |
| WT-13 | P3 | Wands.cs:547-548; WandPreview.cs:47-48; WandUtils.cs:199 | 绘制热路径每帧全背包+融合源扫描、每帧新建 HashSet | 未复核 |
| WT-14 | P3 | Content/Wands/WandUtils.cs:81-86 | 空心圆生成 O(n²) `points.Contains` 去重 | 未复核 |
| WT-15 | P3 | Content/Structure/UI/UIBlueprintManager.cs:137-155; UIBlueprintCard.cs:53 | 蓝图搜索/卡片每次全量 JSON 反序列化所有文件 | 未复核 |
| WT-16 | P3 | Content/Wands/Wands.cs:159-209 | 结构删除模式无 WandHistory 记录（不可撤销）且单帧同步执行 | 未复核 |
| WT-17 | P3 | Content/Structure/StructureStorage.cs:126-135 | 加载截断文件时缺省 TileSnapshot 默认 TileType=0，粘出泥土块 | 未复核 |
| WT-18 | P3 | Content/Structure/UI/UIBlueprintCard.cs:140-155 | 蓝图删除无二次确认，File.Delete 不可恢复 | 未复核 |
| WT-19 | P3 | Content/Wands/WandAction.cs:200; Command.cs:74-84 | Update 递归深度无上限，命令可设超大 updateCount 致栈溢出 | 未复核 |
| WT-20 | P3 | feces.cs:83-91,172-188 | 回主菜单不清撤销历史/队列，进新世界首帧同帧开杖可复用旧世界快照 | 未复核 |
| WT-21 | P3 | Content/Wands/WandAction.cs:215-219,646-664 | 同类方块仅调坡路径无 updateData 同步；HalfBlock 不清 slope | 未复核 |
| WT-22 | P2 | Patch_UnifiedInventoryFusion.ItemCheck 与 WandsTool 前缀执行顺序 | 融合源"幻影扣 1"：TPML 前缀必先执行构成确定危险顺序 | 已作废 |

## 问题详情

### WT-01 撤销快照丢失 halfBrick（半砖）状态：还原错误且变化检测失效
- 严重度：P1
- 位置：`Content/Wands/WandHistory.cs:106`、`WandHistory.cs:236-237`、`WandHistory.cs:266`
- 代码摘录：
  ```csharp
  Slope = tile.slope(),          // 快照仅存 slope 位（原版 0-4）
  ...
  if (tile.slope() != snap.Slope) return true;   // IsDifferent 未比较 halfBrick
  ...
  tile.slope(snap.Slope); // 0-4 斜坡 / 5 半砖   // Restore 从不调用 halfBrick()
  ```
- 问题分析：原版 `Tile.slope()` 返回 `sTileHeader` 3-bit 坡度字段（0-4），`halfBrick()` 是独立的 0x400 位（GameSource/Terraria/Tile.cs:674,708）。`WandTileSnapshot` 没有 halfBrick 字段，快照/比较/还原三个环节都绕开了它（注释"5=半砖"仅是本模组自造编码，且只有 `TileSnapshot.cs:85` 的蓝图快照正确编码了 `tile.halfBrick() ? 5 : slope()`）。而魔杖本身会写 halfBrick（`WandAction.SetSlopeFor` 的 `tile?.halfBrick(true)`，WandAction.cs:658）。
- 影响：
  1. 选区内已有半砖 → 快照丢 halfBrick → 撤销后半砖变整块；
  2. 对已有半砖做"改回实体/半砖"等仅影响 halfBrick 的操作 → `IsDifferent` 判定"无变化" → 整条撤销记录被丢弃（CheckFinalize），该操作完全不可撤销。
- 修复建议：`WandTileSnapshot` 增加 `WasHalfBrick`，BeginRecord 捕获 `tile.halfBrick()`，`IsDifferent` 参与比较，`Restore` 写回 `tile.halfBrick(...)`；或快照统一改用 TileSnapshot.cs:85 的 5=半砖编码并在 Restore 中解码。

### WT-02 电线框选铺设/拆除完全零扣料，与直线模式扣料口径不一致
- 严重度：P1（扣料正确性）
- 位置：`Content/Wands/WandAction.cs:666-695`（placeWire）、`WandAction.cs:697-726`（killWire）；`Content/Wands/Wands.cs:272`、`Wands.cs:289-309`
- 代码摘录：
  ```csharp
  // placeWire：直接 WorldGen.PlaceWire，无任何 FirstItem/ConsumeMaterial/线材检查
  WorldGen.PlaceWire(t.x, t.y);
  NetMessage.SendData(MessageID.TileManipulation, -1, -1, null, 5, t.x, t.y);
  ```
- 问题分析：物块/墙壁/液体路径均受 `ModConfig.IsConsumablesItem()` 与 `ConsumeMaterial` 约束，但电线放置（红/绿/蓝/黄/促动器）完全跳过扣料——不需要背包有 Wire/促动器，也不消耗。而矩形形状走 `AddWireLine`→`wireLineAction`→`Wiring.MassWireOperation`（WandAction.cs:739），后者按原版逻辑统计并 `master.ConsumeItem(530/849)` 扣线。同一"铺电线"功能两种形状扣料行为完全不同，证明框选零扣料并非统一设计。
- 影响：框选模式可无限免费铺线/促动器（与"消耗物品"开关语义冲突）；直线模式正常扣料，用户感知不一致。
- 修复建议：placeWire 入口按格数检查并消耗 `ItemID.Wire`/`ItemID.Actuator`（可复用 `TryConsumeLiquidBucket`/`ConsumeItemFromPlayer` 的背包+融合源模式），并与 `IsConsumablesItem()` 开关联动。

### WT-03 DelWire 未做 Tile 空引用防御
- 严重度：P2（崩溃，罕见路径）
- 位置：`Content/Wands/WandAction.cs:819-825`
- 代码摘录：
  ```csharp
  Tile T = Main.tile[t.x, t.y];
  if (!(T.wire() && toolMode.HasFlag(...)) && ...   // T 可能为 null
  ```
- 问题分析：`canTile` 只做边界检查；本仓库目标版本 `Main.tile` 为 `Tile[,]` 普通数组，元素可为 null（原版 WorldGen 内大量 `Main.tile[i, j] == null` 防御）。同文件 `DelTile`（WandAction.cs:767-776）与 `killTile`（:326）、`WandHistory.BeginRecord`（:95）都做了 null 防御并注明"未加载区域"，唯独 `DelWire` 直接解引用。`placeWall` 对 null tile 调 `WorldGen.PlaceWall` 原版内部会自建 Tile（WorldGen.cs:75741），无碍。
- 影响：拆除电线选区覆盖未加载图格时客户端 NRE 崩溃（实际能否触发取决于运行期图格分配，标待确认）。
- 修复建议：与 DelTile 一致补 `if (T == null) continue;`。

> **【2026-08-30 复核】结论：维持 P2。**单人（netMode==0）下世界加载即全量分配——WorldGen.cs:7104-7118 的 `if (Main.netMode != 1)` 分支对全图逐格 `Main.tile[l, m] = new Tile()`，运行期任何界内图格均非 null，不可能 NRE。联机客户端（netMode==1）图格按 section（200×150）增量到达后才分配（WorldGen.cs:45718、59858、60876 等处的判空自建），未加载 section 的元素保持 null——原版自身大量 `Main.tile[i, j] == null` 防御（WorldGen.cs:27402、32107、37991 等）即为佐证。选区可覆盖未加载区：`DelWire` 坐标来自 `Main.MouseWorld` 拖拽框选（Wands.cs:307），`canTile` 只查世界边界（WandAction.cs:862-865）；同文件 `DelTile`（WandAction.cs:767-789）对 null 有完整防御并弹"部分方块未加载"提示，证明选区触及未加载区是模组自己已承认的可达场景，唯独 `DelWire` 缺失——联机客户端 `T.wire()` 解引用 null 的 NRE 真实。

### WT-04 蓝图放置区域超出世界边界时照常全额扣料
- 严重度：P2（扣料正确性/边界条件）
- 位置：`Content/Structure/StructureData.cs:278`、`:282-350`；`Content/Structure/StructurePlacement.cs:166-169,410`
- 代码摘录：
  ```csharp
  bool inWorldBounds = originWorldTile.HasValue && wx >= 0 && wx < Main.maxTilesX && wy >= 0 && wy < Main.maxTilesY;
  Tile worldTile = inWorldBounds ? Main.tile[wx, wy] : null;
  // worldTile == null → 不做差量免除，照常 addItem(...) 计料
  ```
- 问题分析：`GetRequiredItems` 对出界格（worldTile==null）不会免除计料，墙壁（:287 `overwrite || worldTile == null || worldTile.wall == 0`）与方块（:298 `isSame = inWorldBounds && ...`）都会照常计入需求并扣料；而 `PlaceRoutine` 每阶段 `if (!InBounds(wx, wy)) continue;` 直接跳过出界格。`BeginPlace` 仅 clamp MinX/MinY/MaxX/MaxY 用于同步包围盒，`StartX/StartY` 本身可负。
- 影响：在世界边缘/顶部粘贴大蓝图时，出界部分材料被扣但永不落格。
- 修复建议：`GetRequiredItems` 对 `!inWorldBounds` 的格子跳过计料，或 `BeginPlace` 前置校验完整入界。

### WT-05 替换回退路径先 Kill 后 Place 失败：原方块/墙被毁但不扣料不退款
- 严重度：P2（逻辑错误/扣料一致性）
- 位置：`Content/Wands/WandAction.cs:238-242`（placeTile）、`WandAction.cs:294-298`（placeWall）
- 代码摘录：
  ```csharp
  if (!replaced)
  {
      WorldGen.KillTile(t.x, t.y, fail: false, effectOnly: false, noItem: false);
      replaced = WorldGen.PlaceTile(t.x, t.y, item.createTile, true, true, player.whoAmI, item.placeStyle);
  }
  if (replaced) { ConsumeMaterial(player, item); ... }
  ```
- 问题分析：`ReplaceTile` 失败后的回退流程先无条件摧毁原方块（`noItem:false` 会原样掉落旧方块），再尝试放置；若 `PlaceTile` 返回 false（位置校验失败等），旧方块已被破坏、新材料未扣、也无任何回滚，与 `t.isReplace/Wand_BlockReplace` 的"替换"语义不符。placeWall 的 `KillWall + PlaceWall` 同理（`PlaceWall` 为 void，失败后 `tile.wall == item.createWall` 不成立即静默放弃）。
- 影响：替换模式下可能出现"旧块没了、新块没来、材料没扣"的中间态；多人下还伴随旧方块掉落物。
- 修复建议：先校验可放性或改用"失败即重建原 tile"的回滚（可借助 WandTileSnapshot）；至少将 KillTile 放到 PlaceTile 成功预期确定之后。

### WT-06 二级级联合成的中间产物余数未返还
- 严重度：P2（扣料正确性/罕见路径）
- 位置：`Content/Structure/StructureCraftingEngine.cs:376-385`（仅合并 IngredientConsumes 与 CraftedCounts）、`:417-426`
- 代码摘录：
  ```csharp
  foreach (var ing in subPlan.IngredientConsumes) { ... }   // 合并原料
  foreach (var c in subPlan.CraftedCounts) { ... }          // 合并产出
  // subPlan.RefundItems 被丢弃！
  ```
- 问题分析：`TryResolveCrafting` 二级级联中，子配方按 `ceil(subDeficit / stack)` 产出（必然 ≥ 缺口），多余部分记入 `subPlan.RefundItems`；但合并进父计划时只搬了 IngredientConsumes/CraftedCounts，RefundItems 未搬，`ExecutePlan` 因此不会返还。顶级产物余数（:421-426）有处理，仅中间层丢失。
- 影响：例：玻璃配方 2 沙→2 玻璃、需 5 块玻璃墙时，第 3 次合成多余的 1 块玻璃对应的原料被扣而产物蒸发（原料级损失）。
- 修复建议：级联合并处同步合并 `subPlan.RefundItems`（等价中间产物按余数折算返还或减少上层 craftTimes）。

### WT-07 SendTileSquare 尺寸按 byte 序列化，>255 截断
- 严重度：P2（联机兼容隐患）
- 位置：调用点 `Content/Wands/WandHistory.cs:207`、`Content/Structure/StructurePlacement.cs:242,597`、`Content/Wands/Wands.cs:185`；原版序列化 `GameSource/Terraria/NetMessage.cs:576-579`
- 代码摘录（原版）：
  ```csharp
  writer.Write((short)num12);   // x
  writer.Write((short)num13);   // y
  writer.Write((byte)num14);    // xSize —— 仅 1 字节
  writer.Write((byte)num15);    // ySize
  ```
- 问题分析：项目文档声称支持 500×500 蓝图（StructurePlacement.cs:87 注释），但 Phase 7/Abort、`WandHistory.Undo`、结构删除模式都以整区域宽高调用 `SendTileSquare`；宽或高 >255 时 `(byte)` 截断（500→244），接收端按错误尺寸解码后续字节，整包错位。
- 影响：netMode==1 联机时大蓝图/大撤销/大删除的区域同步损坏（画面错乱或断连）；单机无影响（netMode==0 时 SendData 直接 return）。
- 修复建议：分块发送（≤64×64 网格分片），或逐 TileSquare 分段。

### WT-08 剪切平移发起即同步清空原区域，作业中止后原建筑无法恢复
- 严重度：P2（含真实数据丢失窗口，注释自认部分限制）
- 位置：`Content/Structure/StructurePlacement.cs:130-154`（BeginPlace 内同步清空）、`:204-214`（死亡/回菜单/模式切换直接 Abort，材料不回滚）
- 代码摘录：
  ```csharp
  // 0.1 若为剪切平移，在发起落下的瞬间，原子性清除原区域建筑
  tile.ClearTile();
  tile.wall = 0;
  ...
  // 安全卫语句：玩家死亡或回到主菜单时中止作业（已落格部分保留，材料不回滚）
  Abort();
  ```
- 问题分析："原子性"只覆盖了单帧内的清空动作，不覆盖整条放置协程：清空发生在协程落格之前，若随后玩家死亡（`player.dead` 卫语句立即中止）、回菜单、或面板切换模式，原区域已成废墟而目标区仅部分落格。`StructureStorage.Clipboard` 仍持有副本可手动重贴，但世界状态不可一键回退，蓝图放置已扣材料亦不随 Abort 返还。
- 影响：大蓝图搬运途中死亡 → 原地一片空地 + 半成品，需手工善后。
- 修复建议：将原区域清空改为协程末段（所有目标格写完之后）执行，或先对原区域做 TileSnapshot 并在 Abort 时回写。

### WT-09 蓝图放置悬停时每帧全量 GetRequiredItems
- 严重度：P2（性能）
- 位置：`Content/Structure/StructurePreview.cs:228`（Draw 每帧调 DrawMaterialTooltip）、`:441`、`:268-282`
- 代码摘录：
  ```csharp
  Dictionary<int, int> req = data.GetRequiredItems(mouseTile, overwrite);   // 每帧全图 W×H 扫描
  ...
  if (_cachedPlan == null || ... || _lastMouseTile != mouseTile) {
      _cachedPlan = StructureCraftingEngine.BuildPlan(data, player, ...);   // 鼠标每移动一格重建
  ```
- 问题分析：`TryGetPlan` 有缓存，但缓存键含 `_lastMouseTile`，鼠标逐格移动即逐帧重建（每次含全图扫描 + 背包快照 + 配方模拟）；`DrawMaterialTooltip` 里的 `GetRequiredItems` 则完全无缓存，500×500 蓝图为每帧 25 万次格子处理（含 `TileObjectData.GetTileData`）。
- 影响：粘贴大蓝图时悬停阶段明显掉帧（与 WALKTHROUGH 宣称的"60 帧丝滑"目标冲突）。
- 修复建议：tooltip 的 `GetRequiredItems` 结果并入 TryGetPlan 同一缓存键；`_lastMouseTile` 改为仅在离开/入界边缘变化时失效（或按 hash 分桶降频）。

### WT-10 蓝图重命名重名时静默覆盖已存在文件
- 严重度：P2（数据丢失）
- 位置：`Content/Structure/StructureStorage.cs:199-205`、`:94`
- 代码摘录：
  ```csharp
  string newFilePath = Path.Combine(BlueprintDirectory, newFileName);
  bool ok = Save(data, newFileName);   // File.WriteAllText 直接覆盖同名文件
  ```
- 问题分析：`Save` 用 `File.WriteAllText` 无存在性检查；`Rename` 只比较新旧路径是否相同，不检查新路径是否已有其他蓝图。将 A 重命名为 B 时，B 蓝图被静默删除。
- 影响：他人蓝图文件无提示丢失（非回收站删除）。
- 修复建议：Rename 前 `File.Exists(newFilePath)` 检查并报错/要求改名。

### WT-11 直线电线模式只统计主背包，Fusion 容器材料不可用且静默不铺
- 严重度：P2（扣料正确性/与融合系统口径不一致）
- 位置：`Content/Wands/WandAction.cs:728-741`；原版 `GameSource/Terraria/Wiring.cs:421-429,455-460`
- 代码摘录（原版 MassWireOperation）：
  ```csharp
  for (int i = 0; i < 58; i++) { if (master.inventory[i].type == 530) wireCount += ...; }  // 仅主背包
  ...
  if (wiresLeftToConsume <= 0) { return false; }   // MassWireOperationStep：无线即整线中止
  ```
- 问题分析：`wireLineAction` 单机路径直接调 `Wiring.MassWireOperation`，其线材计数硬编码主背包 0-57；TPML 的融合穿透只挂在 `Player.ConsumeItem` Postfix 上，计数处未接。主线包（Fusion 容器）有线、主背包无线时 `wireCount=0`，整条线静默不铺也不消耗。
- 影响：与 WT-02 相反方向的口径差：框选模式免耗、直线模式只认主背包——外部容器材料在电线功能两条路径上都不可用/不一致。
- 修复建议：调用前按线长自 行做"背包+融合源"计数与扣除（走 `InventoryFusionManager`），或仅在确认线材充足时调用原版函数。

### WT-12 Main.Pings 传入格坐标，应为世界坐标
- 严重度：P3
- 位置：`Content/Wands/WandAction.cs:784-789`
- 代码摘录：
  ```csharp
  oldP = new Vector2(t.x, t.y);   // 格坐标
  ...
  Main.Pings.Add(oldP);           // PingMapLayer.Draw 以世界像素投影（差 16 倍）
  ```
- 问题分析：原版 `Main.TriggerPing` 传入的是由屏幕坐标反算的世界像素坐标（Main.cs:56363），`MapOverlayDrawContext.Draw` 内部做 `position - _mapPosition` 的世界坐标运算。此处直接传 `t.x, t.y`，标记会落在地图原点附近而非未加载区域（提示文案却称"大致范围已在地图上标记"）。
- 修复建议：`new Vector2(t.x * 16 + 8, t.y * 16 + 8)`。

### WT-13 绘制热路径每帧全量扫描与分配
- 严重度：P3（性能）
- 位置：`Content/Wands/Wands.cs:547-548`（光标提示每帧 `FirstItem_Tile/FirstItem_Wall` 全背包+融合源扫描）、`Content/Wands/WandPreview.cs:47-48`（同上，拖拽期间每帧）、`Content/Wands/WandUtils.cs:199`（DrawShapes 每帧 `new HashSet<Point>(shapes)`）
- 问题分析：`FirstItem_TileOrWall` 每次调用最多扫 58 主背包 + 全部 Fusion 容器槽位；绘制层每帧至少 1-2 次全扫。副作用上还有 `_lastFusionSource` 被绘制路径反复改写（当前无害，但耦合脆弱——见"与 TPML P1 的交互"）。大选区下 `DrawShapes` 每帧重建 HashSet 亦造成 GC 压力。
- 修复建议：绘制路径用轻量的"是否有材料"缓存（按背包指纹失效，类似 StructureMaterialSummary 的做法）。

### WT-14 空心圆生成 O(n²) 去重
- 严重度：P3（性能）
- 位置：`Content/Wands/WandUtils.cs:81-86`
- 代码摘录：
  ```csharp
  for (int i2 = 0; i2 < ps?.Count; ++i2)
      if (points.Contains(ps[i2]) == true) continue;   // List.Contains 线性查找
  ```
- 问题分析：361 次采样 × 每段采样点在 List 上线性去重，大半径圆周点集数千时每次生成（Wands.Draw 每 5 帧一次）代价显著。
- 修复建议：以 `HashSet<Point>` 收集后转 List。

### WT-15 蓝图库搜索/卡片全量反序列化
- 严重度：P3（性能/IO）
- 位置：`Content/Structure/UI/UIBlueprintManager.cs:137-155`（过滤时对每个文件 `StructureStorage.Load` 完整 JSON 反序列化）、`Content/Structure/UI/UIBlueprintCard.cs:53`（每张卡片构造时再 Load 一次）
- 问题分析：搜索框每敲一个字符 `RefreshList()` → 全部蓝图文件整本解析（含 FlatTiles 数组），文件多/蓝图大时 UI 卡顿明显；卡片与搜索重复解析同一文件。
- 修复建议：文件名/内置 Name 的轻量元数据缓存（首次解析后按文件写时间失效）；卡片与搜索共享 `_loadedData`。

### WT-16 结构删除模式无撤销记录且单帧同步执行
- 严重度：P3（一致性/性能）
- 位置：`Content/Wands/Wands.cs:159-209`
- 代码摘录：删除分支直接循环 `WorldGen.KillTile/KillWall`，未调用 `WandHistory.BeginRecord`。
- 问题分析：普通破坏模式（DelTile）有完整撤销与分帧批处理，结构删除却是单帧同步 + 不可撤销，同一模组内语义割裂；大区域删除有明显卡顿尖峰且误操作不可回退。
- 修复建议：删除路径接入 WandHistory（快照→队列→归档），或复用 DelTile 管线。

### WT-17 截断蓝图文件缺省格为"泥土"
- 严重度：P3（罕见路径）
- 位置：`Content/Structure/StructureStorage.cs:126-135`
- 代码摘录：
  ```csharp
  if (index < model.FlatTiles.Count) { data.Tiles[x, y] = model.FlatTiles[index++]; }
  // 缺格保持 default(TileSnapshot)：TileType=0（泥土）→ HasTile == true
  ```
- 问题分析：`TileSnapshot` 默认值 `TileType=0` 且 `HasTile => TileType >= 0`，损坏/截断文件加载后缺失格会被当作"有泥土方块"参与扣料与放置。
- 修复建议：加载后校验 `FlatTiles.Count == W*H`，不足则拒绝加载。

### WT-18 蓝图删除无二次确认
- 严重度：P3
- 位置：`Content/Structure/UI/UIBlueprintCard.cs:140-155`
- 问题分析：删除按钮单击即 `File.Delete`，无确认 UI、无回收站，误触即永久丢失。
- 修复建议：加一次点击确认（再次点击生效）或移入回收站（`Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile` RecycleOption）。

### WT-19 Update 递归深度无上限
- 严重度：P3
- 位置：`Content/Wands/WandAction.cs:200`、`Command.cs:74-84`
- 代码摘录：
  ```csharp
  if (--updateCount > 0) Update(updateCount);   // 递归批处理
  ```
- 问题分析：`updateCount` 命令可设置任意 int（含 10 万级），每帧递归深度等于该值，可能 StackOverflow；`gameMain.Wand_UpdateCount < 1` 有下限保护但无上限。
- 修复建议：改为循环而非递归，并对命令值做上限钳制。

### WT-20 撤销历史/队列跨世界残留窗口
- 严重度：P3（罕见路径）
- 位置：`feces.cs:83-91`（gameMenu 分支只关 UI/Abort，不清 WandHistory/WandAction）、`feces.cs:172-188`（仅"杖关闭时"的世界帧才清理）
- 问题分析：开着魔杖退出到主菜单时 `Wand_isEnable` 被置 false 但历史与队列未清；进入新世界后的首个世界帧 `DoUpdateInWorldPostfix` else 分支会清理——除非玩家在同一首帧按下开杖键（Toggle 判定先于 else 分支），旧世界的撤销快照与新世界队列即被复用，撤销可能把 A 世界的图格写入 B 世界。
- 修复建议：`UpdateUIStatesPostfix` 的 gameMenu 分支同步 `WandHistory.Clear(); WandAction.Clear();`；或在 `OnEnterWorld` 钩子里清理。

> **【2026-08-30 复核】结论：维持 P3。**`UpdateUIStatesPostfix` 的 gameMenu 分支（feces.cs:85-91）仅执行 `Wand_isEnable = false; UI?.Close(); StructurePlacement.Abort();`，不清 WandHistory/WandAction/Wands。`DoUpdateInWorldPostfix` 中 ToggleWand 按键判定（feces.cs:108-112）先于模式分支执行：进新世界首帧同帧按下开杖键即经 `gameMain.ToggleWand()` 置 `Wand_isEnable = true` 并走 114 行的启用分支，跳过 else 分支（feces.cs:172-188）的 `Wands.Reset(); WandAction.Clear(); WandHistory.Clear(); StructurePlacement.Abort();`。此后 `WandAction.Update()` 会处理旧世界的 tileKill/wireKill 等队列，`WandHistory.Undo` 可把旧世界快照写进新世界图格。从第二个世界帧起 else 分支恢复清理，故窗口仅为"进入新世界的第一帧且同帧按下开杖键"，触发极窄，P3 定级恰当。

### WT-21 坡度调整的联机同步缺口
- 严重度：P3
- 位置：`Content/Wands/WandAction.cs:215-219`（同类方块仅 SetSlopeFor 后直接 return，无 `action.updateData_*`）、`WandAction.cs:646-664`（HalfBlock 分支只设 halfBrick 不清 slope）
- 问题分析：`WorldGen.SlopeTile` 默认 `quiet:true` 不发包（WorldGen.cs:82072），放置路径靠 `action.updateData_placeTile` 补发，但"同类型仅调坡度"分支没有补发，联机下坡度/半砖变化不同步；HalfBlock 分支遗留旧 slope 位虽渲染无碍，但快照/同步语义含混。
- 修复建议：该分支也调用 `action.updateData_placeTile`；HalfBlock 时同时 `tile.slope(0)`。

### WT-22 TPML Patch_UnifiedInventoryFusion.ItemCheck 与 WandsTool 前缀执行顺序：融合源"幻影扣 1"
- 严重度：P2（罕见路径静默扣料，方向为玩家受损）
- 位置：TPML `Patch_UnifiedInventoryFusion.cs:151-188`（ItemCheckPrefix/Postfix）与 WandsTool `Patch_PlayerAction.cs:17-32`（ItemCheck_Prefix），同挂 `Player.ItemCheck`，分属两个 Harmony 实例
- 问题分析：两前缀均为默认 Priority.Normal，项目使用 Lib.Harmony 2.4.1，其 `PatchInfoSerialization.PriorityComparer` 在优先级相同时按应用顺序执行（先应用的先执行）。应用时序上：TPML 的 ItemCheck patch 随第一个内容模组注册应用（ContentHost.Register → ContentHookDispatcher.Initialize），WandsTool 的 patch 经 `PatchInit.Load → harmony.PatchAll()`（PatchInit.cs:18）在模组加载循环内应用，必然晚于前者——**顺序确定且恰为危险顺序**（修正原"执行顺序不定"的表述）。开杖首帧链路：`UpdateUIStatesPostfix` 置 `Wand_isEnable = true` → 同帧 `Player.ItemCheck` 中 TPML 前缀先执行，手持经典魔杖（tileWand>0）且 `itemTime == itemTimeMax != 0`（上帧使用残留）时记录 `__state` → WandsTool 前缀后执行 `return false` 跳过原版并清零 itemTime/animation → TPML Postfix 依据 `state.shouldCheckWand && !hadInInventory` 从融合源 `ConsumeItem` 扣 1，而原版本 tick 未执行、无放置发生。Harmony 前缀返回 false 仅置 runOriginal=false、不阻断后续前缀，该链路必然成立。
- 影响：触发窗口极窄（仅开杖单帧，且需手持经典魔杖、上帧使用残留、背包 0-57 无材料、外部融合源有材料同时满足），但后果为静默幻影扣料。
- 修复建议：WandsTool 前缀显式声明 `[HarmonyPriority(Priority.First)]`（其先执行清零 itemTime 后，TPML 前缀条件自然不成立），或 TPML 侧在 Postfix 校验原版本 tick 是否实际执行/放置是否实际发生（根治，同时消除 TPML 侧 P1-1 的同源时序问题）。

> **【2026-08-30 复核】结论：维持（确认为真实问题，P2）。**执行顺序并非"不定"，而是可静态确定为"TPML 先、WandsTool 后"：项目实际引用 Lib.Harmony 2.4.1（见 TPML.Content.csproj 的 PackageReference），其 `PatchInfoSerialization.PriorityComparer` 语义为优先级相同时按应用顺序执行（先应用的先执行），两前缀均为默认 Priority.Normal。应用时序上 TPML 的 ItemCheck patch 随第一个内容模组注册应用（ContentHost.Register → ContentHookDispatcher.Initialize），WandsTool 经 `PatchInit.Load → harmony.PatchAll()` 在模组加载循环内应用、必然晚于前者——恰构成"TPML Postfix 幻影扣 1"的危险顺序（完整链路证据见上方 WT-22 详情段）。

## 与 TPML.Content 已知 P1（外部源扣料时序错位）的交互影响面

- **主扣料路径不经由该 P1**：WandsTool 的物块/墙/蓝图扣料全部走自有 `WandAction.ConsumeMaterial`（WandAction.cs:991-1008，直接对 `FirstItem_TileOrWall` 返回的物品引用减 stack）与 `StructureCraftingEngine.ConsumeItemFromPlayer`（:550-602，主背包+融合源自行扣除），不经过原版 `Player.ItemCheck`/`Player.ConsumeItem`，因此 TPML 已收录的"经典魔杖捕获时序错位"不会经由 WandsTool 的方块/蓝图放置触发。
- **魔杖启用时整体屏蔽原版路径**：`Patch_PlayerAction.ItemCheck_Prefix`（Patch_PlayerAction.cs:17-32）在 `Wand_isEnable` 时对本地玩家 `return false` 整体跳过 `Player.ItemCheck`，原版经典魔杖（tileWand）扣料与 TPML 的 ItemCheck 前后缀捕获链路同时被抑制——即开着 WandsTool 魔杖时该 P1 无触发条件；关杖后 WandsTool 不参与。
- **残余交互（2026-08-30 复核确认为真实问题，立为正式条目 WT-22）**：TPML `Patch_UnifiedInventoryFusion.ItemCheckPrefix/Postfix` 与 WandsTool 前缀同挂 `Player.ItemCheck`，顺序确定且恰为危险顺序（TPML 前缀必先执行），融合源"幻影扣 1"成立——详见问题详情 WT-22。
- **直线电线模式**（`Wiring.MassWireOperation`→`Player.ConsumeItem`）会走 TPML `ConsumeItemPostfix` 融合穿透，但由于原版计数仅主背包（见 WT-11），融合穿透实际永远不会被该路径触达。

## 其他审查维度结论

- **Harmony Patch 正确性**：4 个前缀签名与目标均与原版核对无误（`ItemCheck()`、`TileInteractionsCheck(int,int)`、`TileInteractionsCheckLongDistance(int,int)`、`DropSelectedItem()` 空参重载），前缀返回值语义正确；`PatchInit` 以独立 ID `PatchAll/UnpatchAll`，卸载干净。轻微违规：`TileInteractionsCheckLongDistance`/`DropSelectedItem` 目标用字符串而非 `nameof`（Patch_PlayerAction.cs:52,68），与项目"Harmony 方法名优先 nameof"约定不符。
- **线程安全**：所有游戏状态/UI/背包操作均位于 `Main.UpdateUIStates`、`Main.DoUpdateInWorld`、接口层绘制回调（tContentPatch Patch_Main.cs 挂载），单主线程执行；`InventoryFusionManager.GetActiveSources` 内部有锁。未发现跨线程访问。
- **存档安全**：未使用 Sidecar——蓝图是跨角色/跨世界的全局设计数据，统一存放于 `SavePath/tPlainModLoader/Config/WandsTool/Blueprints` 中心目录（用户可手动分享），按项目规范"跨角色跨世界全局数据"口径判定为基本合规而非零散外置文件；`KeyBind.json` 为 ModSetting 框架文件但 `Load` 实际不读取其内容（WandsKeybind.cs:18 注释自认），属无效落盘。选区/世界修改不落任何自定义盘上状态。
- **资源与内存泄漏**：未发现事件订阅未退订（模组 UI 均随界面重建）；静态缓存（`_recipesByResult`、`_cachedPlan`、`WandHistory` 上限 30 步、`WandPreview._cachedSet` 按引用失效）均有界或随引用更换回收；`PingMapLayer.Add` 有容量上限。唯一只增不减的是 `WandHistory` 跨世界残留（WT-20）。
- **异常处理**：绘制路径大量 `catch { }` 静默吞异常（WandPreview.cs:58-61、StructurePreview.cs:79,194,491-494、Wands.cs:622）——为保帧而设计、可接受，但会掩盖逻辑错误，建议至少 Debug 断言；`BeginPlace`/`ExecutePlan` 异常后状态可能半完成（扣料已发生，无回滚）。
- **规范违例**：未发现反射访问原版成员（`ModQuickButton.cs:26-46` 的反射目标是 QuickButton 模组程序集，属跨模组可选联动，非原版成员，备注收录）；未发现旧日志（`tContentPatch.Utils.Log`/`DualWriter` 等）使用。

## 总体评价

WandsTool 整体结构清晰：八阶段放置流水线、快照式撤销、差量扣料与自动合成计划（BuildPlan/ExecutePlan 两段式模拟-执行）都是同类模组中少见的完整设计；绘制层有视口裁剪与缓存意识，Harmony 面小而克制，主线程纪律良好。代码自注释充分，关键取舍（如放置中止不回滚）有明示。

共性风险集中在三点：**其一，扣料口径分裂**——物块/墙/液体/直线电线/框选电线各走一套扣料逻辑（WT-02/04/05/06/11），是本模组最值得收敛的系统性问题，建议抽一个"背包+融合源统一计数与扣除"的唯一入口（`StructureCraftingEngine.ConsumeItemFromPlayer` 已是现成雏形）供全部路径复用。**其二，快照/还原的完备性**——halfBrick 丢失（WT-01）与剪切中止不可回滚（WT-08）说明"操作前快照"机制尚未覆盖自己引入的全部可变状态。**其三，联机路径基本未经验证**——`SendTileSquare` 截断（WT-07）、坡度不同步（WT-21）都只在 netMode==1 暴露；若产品定位含联机，建议做一轮 GABS 双端回归。

本次共收录 P1×2、P2×10、P3×10，无 P0（含 2026-08-30 复核调整）。
