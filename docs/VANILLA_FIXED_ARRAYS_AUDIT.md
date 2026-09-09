# 原版 Terraria 定长数组审计清单与模组越界防爆参考

> **文档定位**：本文件由 `Scripts/audit_vanilla_fixed_arrays.py` 自动化全量扫描 `GameSource/Terraria/` 生成，用于检索原版中所有依赖 `*ID.Count`、实体上限或魔数大小初始化的定长数组，指导 TPML 核心框架与模组动态扩容，防止发生静默截断异常（`IndexOutOfRangeException`）。

- **扫描产物生成时间**: 2026-09-03
- **捕获定长数组初始化总数**: `3434` 处
- **完整结构化数据源**: [`VANILLA_FIXED_ARRAYS_AUDIT.csv`](VANILLA_FIXED_ARRAYS_AUDIT.csv)

## 1. 风险全景概览

| 风险等级 | 判定依据 | 计数 | 处置策略 |
| :--- | :--- | :---: | :--- |
| `CRITICAL` | `Player` / `NPC` / `Main` / `SceneMetrics` 等核心运行实体中以 `*ID.Count` 为容量的实例/静态数组 | **87** | **框架核心必须动态扩容**（在 Loader 或 Hook 处巡检扩容，否则模组 ID 必导致更新循环腰斩崩溃） |
| `HIGH` | 其它业务类中以 `*ID.Count` 初始化的数组（如 `Lang` 缓存、`MapHelper` 查找表等） | **40** | 视调用频率挂载扩容或访问边界防御 |
| `SETS` | `*ID.Sets` 类静态配置布尔/属性数组 | **2** | 由 TPML 公用工具 `ArrayResizer.ResizeSets` 在启动期全量递归扩容覆盖 |
| `SLOT` | 基于背包、Buff、实体总数等固定上限初始化的数组（如 58 槽、22 Buff） | **19** | 维持原版结构，通过 Sidecar 伴随存档与虚拟扩展槽位管理 |
| `MEDIUM/LOW` | 静态魔数或局部临时大数组 | **3286** | 参考查验，绝大多数无需干预 |

## 2. ID 家族分布速查（涉及模组新增内容）

| ID 体系家族 | 出现频次 | 模组常见扩展场景 | 对应 TPML Loader |
| :--- | :---: | :--- | :--- |
| `TileID` | **57** | 模组新增 `Tile` 实例 | `TileLoader` |
| `EntityCap` | **19** | 模组新增 `EntityCap` 实例 | `EntityCapLoader` |
| `BuffID` | **15** | 模组新增 `Buff` 实例 | `BuffLoader` |
| `NPCID` | **14** | 模组新增 `NPC` 实例 | `NPCLoader` |
| `ItemID` | **13** | 模组新增 `Item` 实例 | `ItemLoader` |
| `WallID` | **12** | 模组新增 `Wall` 实例 | `WallLoader` |
| `ProjectileID` | **8** | 模组新增 `Projectile` 实例 | `ProjectileLoader` |
| `PlayerItemSlotID` | **2** | 模组新增 `PlayerItemSlot` 实例 | `PlayerItemSlotLoader` |
| `PrefixID` | **1** | 模组新增 `Prefix` 实例 | `PrefixLoader` |
| `EmoteID` | **1** | 模组新增 `Emote` 实例 | `EmoteLoader` |
| `MountID` | **1** | 模组新增 `Mount` 实例 | `MountLoader` |
| `TorchID` | **1** | 模组新增 `Torch` 实例 | `TorchLoader` |
| `ImmunityCooldownID` | **1** | 模组新增 `ImmunityCooldown` 实例 | `ImmunityCooldownLoader` |
| `LiquidID` | **1** | 模组新增 `Liquid` 实例 | `LiquidLoader` |
| `PlayerTeamID` | **1** | 模组新增 `PlayerTeam` 实例 | `PlayerTeamLoader` |
| `GoreID` | **1** | 模组新增 `Gore` 实例 | `GoreLoader` |
| `MessageID` | **1** | 模组新增 `Message` 实例 | `MessageLoader` |

## 3. `CRITICAL` 绝密高危清单（重点防御对象）

以下数组直接运行在原版核心更新管线中。若模组 ID 超过原版上限，直接导致游戏静默吞掉异常或主循环截断：

| 宿主类 | 字段 / 变量名 | 数组类型 | 容量表达式 | 文件位置 | 已知防御状态 / 风险指引 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `Item` | `claw` | `bool[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria/Item.cs:107`](file:///GameSource/Terraria/Terraria/Item.cs#L107) | 待排查 |
| `Item` | `staff` | `bool[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria/Item.cs:105`](file:///GameSource/Terraria/Terraria/Item.cs#L105) | 待排查 |
| `Main` | `buffAlpha` | `float[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1001`](file:///GameSource/Terraria/Terraria/Main.cs#L1001) | 待排查 |
| `Main` | `buffDoubleApply` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:795`](file:///GameSource/Terraria/Terraria/Main.cs#L795) | 待排查 |
| `Main` | `buffNoSave` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:791`](file:///GameSource/Terraria/Terraria/Main.cs#L791) | 高危候选: 模组 Buff 存档保留判定 |
| `Main` | `buffNoTimeDisplay` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:793`](file:///GameSource/Terraria/Terraria/Main.cs#L793) | 待排查 |
| `Main` | `debuff` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:789`](file:///GameSource/Terraria/Terraria/Main.cs#L789) | 高危候选: 模组 Buff 减益判定 |
| `Main` | `itemAnimations` | `DrawAnimation[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1717`](file:///GameSource/Terraria/Terraria/Main.cs#L1717) | 待排查 |
| `Main` | `lightPet` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:785`](file:///GameSource/Terraria/Terraria/Main.cs#L785) | 待排查 |
| `Main` | `meleeBuff` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:787`](file:///GameSource/Terraria/Terraria/Main.cs#L787) | 待排查 |
| `Main` | `npcCatchable` | `bool[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1669`](file:///GameSource/Terraria/Terraria/Main.cs#L1669) | 待排查 |
| `Main` | `persistentBuff` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:781`](file:///GameSource/Terraria/Terraria/Main.cs#L781) | 高危候选: 模组 Buff 死亡保留判定 |
| `Main` | `projFrames` | `int[]` | `ProjectileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1299`](file:///GameSource/Terraria/Terraria/Main.cs#L1299) | 待排查 |
| `Main` | `projHook` | `bool[]` | `ProjectileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:777`](file:///GameSource/Terraria/Terraria/Main.cs#L777) | 高危候选: 模组钩爪弹幕属性 |
| `Main` | `projHostile` | `bool[]` | `ProjectileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:775`](file:///GameSource/Terraria/Terraria/Main.cs#L775) | 高危候选: 模组弹幕敌对属性 |
| `Main` | `projPet` | `bool[]` | `ProjectileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1301`](file:///GameSource/Terraria/Terraria/Main.cs#L1301) | 待排查 |
| `Main` | `pvpBuff` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:779`](file:///GameSource/Terraria/Terraria/Main.cs#L779) | 高危候选: 模组 Buff 属性判定 |
| `Main` | `slimeRainNPC` | `bool[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1133`](file:///GameSource/Terraria/Terraria/Main.cs#L1133) | 待排查 |
| `Main` | `tileAlch` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1445`](file:///GameSource/Terraria/Terraria/Main.cs#L1445) | 待排查 |
| `Main` | `tileAxe` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1461`](file:///GameSource/Terraria/Terraria/Main.cs#L1461) | 待排查 |
| `Main` | `tileBlendAll` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1509`](file:///GameSource/Terraria/Terraria/Main.cs#L1509) | 待排查 |
| `Main` | `tileBlockLight` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1471`](file:///GameSource/Terraria/Terraria/Main.cs#L1471) | 待排查 |
| `Main` | `tileBouncy` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1483`](file:///GameSource/Terraria/Terraria/Main.cs#L1483) | 待排查 |
| `Main` | `tileBrick` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1493`](file:///GameSource/Terraria/Terraria/Main.cs#L1493) | 待排查 |
| `Main` | `tileContainer` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1513`](file:///GameSource/Terraria/Terraria/Main.cs#L1513) | 待排查 |
| `Main` | `tileCracked` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1501`](file:///GameSource/Terraria/Terraria/Main.cs#L1501) | 待排查 |
| `Main` | `tileCut` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1443`](file:///GameSource/Terraria/Terraria/Main.cs#L1443) | 待排查 |
| `Main` | `tileDungeon` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1475`](file:///GameSource/Terraria/Terraria/Main.cs#L1475) | 待排查 |
| `Main` | `tileFlame` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1667`](file:///GameSource/Terraria/Terraria/Main.cs#L1667) | 待排查 |
| `Main` | `tileFrame` | `int[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1671`](file:///GameSource/Terraria/Terraria/Main.cs#L1671) | 待排查 |
| `Main` | `tileFrameCounter` | `int[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1673`](file:///GameSource/Terraria/Terraria/Main.cs#L1673) | 待排查 |
| `Main` | `tileFrameImportant` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1505`](file:///GameSource/Terraria/Terraria/Main.cs#L1505) | 待排查 |
| `Main` | `tileGlowMask` | `short[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1511`](file:///GameSource/Terraria/Terraria/Main.cs#L1511) | 待排查 |
| `Main` | `tileHammer` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1463`](file:///GameSource/Terraria/Terraria/Main.cs#L1463) | 待排查 |
| `Main` | `tileLargeFrames` | `byte[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1487`](file:///GameSource/Terraria/Terraria/Main.cs#L1487) | 待排查 |
| `Main` | `tileLavaDeath` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1467`](file:///GameSource/Terraria/Terraria/Main.cs#L1467) | 待排查 |
| `Main` | `tileLighted` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1439`](file:///GameSource/Terraria/Terraria/Main.cs#L1439) | 待排查 |
| `Main` | `tileMerge` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1517`](file:///GameSource/Terraria/Terraria/Main.cs#L1517) | 待排查 |
| `Main` | `tileMergeDirt` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1441`](file:///GameSource/Terraria/Terraria/Main.cs#L1441) | 待排查 |
| `Main` | `tileMoss` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1495`](file:///GameSource/Terraria/Terraria/Main.cs#L1495) | 待排查 |
| `Main` | `tileNoAttach` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1497`](file:///GameSource/Terraria/Terraria/Main.cs#L1497) | 待排查 |
| `Main` | `tileNoFail` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1499`](file:///GameSource/Terraria/Terraria/Main.cs#L1499) | 待排查 |
| `Main` | `tileNoSunLight` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1473`](file:///GameSource/Terraria/Terraria/Main.cs#L1473) | 待排查 |
| `Main` | `tileObsidianKill` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1503`](file:///GameSource/Terraria/Terraria/Main.cs#L1503) | 待排查 |
| `Main` | `tileOreFinderPriority` | `short[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1485`](file:///GameSource/Terraria/Terraria/Main.cs#L1485) | 待排查 |
| `Main` | `tilePile` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1507`](file:///GameSource/Terraria/Terraria/Main.cs#L1507) | 待排查 |
| `Main` | `tileRope` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1491`](file:///GameSource/Terraria/Terraria/Main.cs#L1491) | 待排查 |
| `Main` | `tileSand` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1665`](file:///GameSource/Terraria/Terraria/Main.cs#L1665) | 待排查 |
| `Main` | `tileShine` | `int[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1447`](file:///GameSource/Terraria/Terraria/Main.cs#L1447) | 待排查 |
| `Main` | `tileShine2` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1449`](file:///GameSource/Terraria/Terraria/Main.cs#L1449) | 待排查 |
| `Main` | `tileSign` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1515`](file:///GameSource/Terraria/Terraria/Main.cs#L1515) | 待排查 |
| `Main` | `tileSolid` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1481`](file:///GameSource/Terraria/Terraria/Main.cs#L1481) | 待排查 |
| `Main` | `tileSolidTop` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1479`](file:///GameSource/Terraria/Terraria/Main.cs#L1479) | 待排查 |
| `Main` | `tileSpelunker` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1477`](file:///GameSource/Terraria/Terraria/Main.cs#L1477) | 待排查 |
| `Main` | `tileStone` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1459`](file:///GameSource/Terraria/Terraria/Main.cs#L1459) | 待排查 |
| `Main` | `tileTable` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1469`](file:///GameSource/Terraria/Terraria/Main.cs#L1469) | 待排查 |
| `Main` | `tileWaterDeath` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1465`](file:///GameSource/Terraria/Terraria/Main.cs#L1465) | 待排查 |
| `Main` | `townNPCCanSpawn` | `bool[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria/Main.cs:575`](file:///GameSource/Terraria/Terraria/Main.cs#L575) | 高危候选: 模组城镇 NPC 入住越界 |
| `Main` | `vanityPet` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Main.cs:783`](file:///GameSource/Terraria/Terraria/Main.cs#L783) | 待排查 |
| `Main` | `wallBlend` | `int[]` | `WallID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1457`](file:///GameSource/Terraria/Terraria/Main.cs#L1457) | 待排查 |
| `Main` | `wallDungeon` | `bool[]` | `WallID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1453`](file:///GameSource/Terraria/Terraria/Main.cs#L1453) | 待排查 |
| `Main` | `wallFrame` | `byte[]` | `WallID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1675`](file:///GameSource/Terraria/Terraria/Main.cs#L1675) | 待排查 |
| `Main` | `wallFrameCounter` | `byte[]` | `WallID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1677`](file:///GameSource/Terraria/Terraria/Main.cs#L1677) | 待排查 |
| `Main` | `wallHouse` | `bool[]` | `WallID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1451`](file:///GameSource/Terraria/Terraria/Main.cs#L1451) | 待排查 |
| `Main` | `wallLargeFrames` | `byte[]` | `WallID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1489`](file:///GameSource/Terraria/Terraria/Main.cs#L1489) | 待排查 |
| `Main` | `wallLight` | `bool[]` | `WallID.Count` | [`GameSource/Terraria/Terraria/Main.cs:1455`](file:///GameSource/Terraria/Terraria/Main.cs#L1455) | 待排查 |
| `NPC` | `ShimmeredTownNPCs` | `bool[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria/NPC.cs:6078`](file:///GameSource/Terraria/Terraria/NPC.cs#L6078) | 待排查 |
| `NPC` | `buffImmune` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/NPC.cs:6204`](file:///GameSource/Terraria/Terraria/NPC.cs#L6204) | 高危候选: NPC 模组 Buff 免疫越界 |
| `NPC` | `npcsFoundForCheckActive` | `bool[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria/NPC.cs:6436`](file:///GameSource/Terraria/Terraria/NPC.cs#L6436) | 待排查 |
| `Player` | `adjTile` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Player.cs:2521`](file:///GameSource/Terraria/Terraria/Player.cs#L2521) | ★ 已在 PlayerLoader 动态扩容修复 |
| `Player` | `buffImmune` | `bool[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Player.cs:1497`](file:///GameSource/Terraria/Terraria/Player.cs#L1497) | 高危候选: 模组 Buff 免疫越界 |
| `Player` | `hurtCooldowns` | `int[]` | `ImmunityCooldownID.Count` | [`GameSource/Terraria/Terraria/Player.cs:3143`](file:///GameSource/Terraria/Terraria/Player.cs#L3143) | 待排查 |
| `Player` | `nearbyTorch` | `bool[]` | `TorchID.Count` | [`GameSource/Terraria/Terraria/Player.cs:3037`](file:///GameSource/Terraria/Terraria/Player.cs#L3037) | 待排查 |
| `Player` | `npcTypeNoAggro` | `bool[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria/Player.cs:2977`](file:///GameSource/Terraria/Terraria/Player.cs#L2977) | 高危候选: 隐形/和平药水模组 NPC 判定 |
| `Player` | `ownedProjectileCounts` | `int[]` | `ProjectileID.Count` | [`GameSource/Terraria/Terraria/Player.cs:2975`](file:///GameSource/Terraria/Terraria/Player.cs#L2975) | ★ 已在 PlayerLoader 动态扩容修复 (本次事故) |
| `Projectile` | `perIDStaticNPCImmunity` | `uint[]` | `ProjectileID.Count, InitData.MaxNPCs` | [`GameSource/Terraria/Terraria/Projectile.cs:296`](file:///GameSource/Terraria/Terraria/Projectile.cs#L296) | 待排查 |
| `Recipe` | `TileCountsAs` | `List<int>[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Recipe.cs:64`](file:///GameSource/Terraria/Terraria/Recipe.cs#L64) | 待排查 |
| `Recipe` | `TileUsedInRecipes` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/Recipe.cs:62`](file:///GameSource/Terraria/Terraria/Recipe.cs#L62) | 待排查 |
| `SceneMetrics` | `ClosestNPCPosition` | `Vector2[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria/SceneMetrics.cs:138`](file:///GameSource/Terraria/Terraria/SceneMetrics.cs#L138) | 高危候选: 场景 NPC 距离判定 |
| `SceneMetrics` | `_liquidCounts` | `int[]` | `LiquidID.Count` | [`GameSource/Terraria/Terraria/SceneMetrics.cs:144`](file:///GameSource/Terraria/Terraria/SceneMetrics.cs#L144) | 待排查 |
| `SceneMetrics` | `_tileCounts` | `int[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/SceneMetrics.cs:142`](file:///GameSource/Terraria/Terraria/SceneMetrics.cs#L142) | ★ 已在 TileLoader 动态扩容修复 |
| `WorldGen` | `array` | `bool[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria/WorldGen.cs:5583`](file:///GameSource/Terraria/Terraria/WorldGen.cs#L5583) | 待排查 |
| `WorldGen` | `hasTile` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/WorldGen.cs:3047`](file:///GameSource/Terraria/Terraria/WorldGen.cs#L3047) | 待排查 |
| `WorldGen` | `hasWall` | `bool[]` | `WallID.Count` | [`GameSource/Terraria/Terraria/WorldGen.cs:3049`](file:///GameSource/Terraria/Terraria/WorldGen.cs#L3049) | 待排查 |
| `WorldGen` | `houseTile` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/WorldGen.cs:4201`](file:///GameSource/Terraria/Terraria/WorldGen.cs#L4201) | 待排查 |
| `WorldGen` | `tileCounts` | `int[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/WorldGen.cs:4079`](file:///GameSource/Terraria/Terraria/WorldGen.cs#L4079) | 待排查 |
| `WorldGen` | `tileTypeCounts` | `int[]` | `TileID.Count` | [`GameSource/Terraria/Terraria/WorldGen.cs:5813`](file:///GameSource/Terraria/Terraria/WorldGen.cs#L5813) | 待排查 |

## 4. `HIGH` 高危清单（业务与缓存层）

| 宿主类 | 字段 / 变量名 | 数组类型 | 容量表达式 | 文件位置 |
| :--- | :--- | :--- | :--- | :--- |
| `ArmorSetBonuses` | `SetsContaining` | `ArmorSetBonus[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria.DataStructures/ArmorSetBonuses.cs:489`](file:///GameSource/Terraria/Terraria.DataStructures/ArmorSetBonuses.cs#L489) |
| `ConditionalDialogue` | `_registry` | `List<ConditionalDialogue>[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria.GameContent/ConditionalDialogue.cs:60`](file:///GameSource/Terraria/Terraria.GameContent/ConditionalDialogue.cs#L60) |
| `DeadMansChestBiome` | `array` | `int[]` | `TileID.Count` | [`GameSource/Terraria/Terraria.GameContent.Biomes/DeadMansChestBiome.cs:238`](file:///GameSource/Terraria/Terraria.GameContent.Biomes/DeadMansChestBiome.cs#L238) |
| `EmoteBubble` | `CountNPCs` | `int[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria.GameContent.UI/EmoteBubble.cs:12`](file:///GameSource/Terraria/Terraria.GameContent.UI/EmoteBubble.cs#L12) |
| `ExtraSpawnPointManager` | `extraSpawnPoints` | `Point[]` | `PlayerTeamID.Count` | [`GameSource/Terraria/Terraria.GameContent/ExtraSpawnPointManager.cs:100`](file:///GameSource/Terraria/Terraria.GameContent/ExtraSpawnPointManager.cs#L100) |
| `ItemSlot` | `playerSlotPulseEffects` | `PulseEffect[]` | `PlayerItemSlotID.Count` | [`GameSource/Terraria/Terraria.UI/ItemSlot.cs:334`](file:///GameSource/Terraria/Terraria.UI/ItemSlot.cs#L334) |
| `ItemSorting` | `_layerIndexForItemType` | `int[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria.UI/ItemSorting.cs:1339`](file:///GameSource/Terraria/Terraria.UI/ItemSorting.cs#L1339) |
| `ItemVariants` | `_variants` | `List<VariantEntry>[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria.GameContent.Items/ItemVariants.cs:112`](file:///GameSource/Terraria/Terraria.GameContent.Items/ItemVariants.cs#L112) |
| `Lang` | `_buffDescriptionCache` | `LocalizedText[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Lang.cs:67`](file:///GameSource/Terraria/Terraria/Lang.cs#L67) |
| `Lang` | `_buffNameCache` | `LocalizedText[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria/Lang.cs:65`](file:///GameSource/Terraria/Terraria/Lang.cs#L65) |
| `Lang` | `_emojiNameCache` | `LocalizedText[]` | `EmoteID.Count` | [`GameSource/Terraria/Terraria/Lang.cs:71`](file:///GameSource/Terraria/Terraria/Lang.cs#L71) |
| `Lang` | `_itemNameCache` | `LocalizedText[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria/Lang.cs:57`](file:///GameSource/Terraria/Terraria/Lang.cs#L57) |
| `Lang` | `_itemTooltipCache` | `ItemTooltip[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria/Lang.cs:69`](file:///GameSource/Terraria/Terraria/Lang.cs#L69) |
| `Lang` | `_npcNameCache` | `LocalizedText[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria/Lang.cs:61`](file:///GameSource/Terraria/Terraria/Lang.cs#L61) |
| `Lang` | `_projectileNameCache` | `LocalizedText[]` | `ProjectileID.Count` | [`GameSource/Terraria/Terraria/Lang.cs:59`](file:///GameSource/Terraria/Terraria/Lang.cs#L59) |
| `Lang` | `prefix` | `LocalizedText[]` | `PrefixID.Count` | [`GameSource/Terraria/Terraria/Lang.cs:53`](file:///GameSource/Terraria/Terraria/Lang.cs#L53) |
| `LootSimulationItemCounter` | `_itemCountsObtained` | `long[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria.GameContent.LootSimulation/LootSimulationItemCounter.cs:9`](file:///GameSource/Terraria/Terraria.GameContent.LootSimulation/LootSimulationItemCounter.cs#L9) |
| `LootSimulationItemCounter` | `_itemCountsObtainedExpert` | `long[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria.GameContent.LootSimulation/LootSimulationItemCounter.cs:11`](file:///GameSource/Terraria/Terraria.GameContent.LootSimulation/LootSimulationItemCounter.cs#L11) |
| `MapHelper` | `array` | `Color[]` | `TileID.Count` | [`GameSource/Terraria/Terraria.Map/MapHelper.cs:211`](file:///GameSource/Terraria/Terraria.Map/MapHelper.cs#L211) |
| `MapHelper` | `array4` | `Color[]` | `WallID.Count` | [`GameSource/Terraria/Terraria.Map/MapHelper.cs:1279`](file:///GameSource/Terraria/Terraria.Map/MapHelper.cs#L1279) |
| `MapHelper` | `tileLookup` | `ushort[]` | `TileID.Count` | [`GameSource/Terraria/Terraria.Map/MapHelper.cs:1717`](file:///GameSource/Terraria/Terraria.Map/MapHelper.cs#L1717) |
| `MapHelper` | `tileOptionCounts` | `int[]` | `TileID.Count` | [`GameSource/Terraria/Terraria.Map/MapHelper.cs:1691`](file:///GameSource/Terraria/Terraria.Map/MapHelper.cs#L1691) |
| `MapHelper` | `wallLookup` | `ushort[]` | `WallID.Count` | [`GameSource/Terraria/Terraria.Map/MapHelper.cs:1736`](file:///GameSource/Terraria/Terraria.Map/MapHelper.cs#L1736) |
| `MapHelper` | `wallOptionCounts` | `int[]` | `WallID.Count` | [`GameSource/Terraria/Terraria.Map/MapHelper.cs:1702`](file:///GameSource/Terraria/Terraria.Map/MapHelper.cs#L1702) |
| `Mount` | `mounts` | `MountData[]` | `MountID.Count` | [`GameSource/Terraria/Terraria/Mount.cs:703`](file:///GameSource/Terraria/Terraria/Mount.cs#L703) |
| `NetDiagnosticsUI` | `_counterByMessageId` | `CounterForMessage[]` | `MessageID.Count + 1` | [`GameSource/Terraria/Terraria.UI/NetDiagnosticsUI.cs:46`](file:///GameSource/Terraria/Terraria.UI/NetDiagnosticsUI.cs#L46) |
| `NewCraftingUI` | `acceptTileTypes` | `bool[]` | `TileID.Count` | [`GameSource/Terraria/Terraria.GameContent.UI/NewCraftingUI.cs:141`](file:///GameSource/Terraria/Terraria.GameContent.UI/NewCraftingUI.cs#L141) |
| `QuickStacking` | `firstEntryForType` | `int[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria.GameContent/QuickStacking.cs:113`](file:///GameSource/Terraria/Terraria.GameContent/QuickStacking.cs#L113) |
| `ShopHelper` | `array` | `bool[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria.GameContent/ShopHelper.cs:156`](file:///GameSource/Terraria/Terraria.GameContent/ShopHelper.cs#L156) |
| `TextureAssets` | `Buff` | `Asset<Texture2D>[]` | `BuffID.Count` | [`GameSource/Terraria/Terraria.GameContent/TextureAssets.cs:360`](file:///GameSource/Terraria/Terraria.GameContent/TextureAssets.cs#L360) |
| `TextureAssets` | `Gore` | `Asset<Texture2D>[]` | `GoreID.Count` | [`GameSource/Terraria/Terraria.GameContent/TextureAssets.cs:370`](file:///GameSource/Terraria/Terraria.GameContent/TextureAssets.cs#L370) |
| `TextureAssets` | `HighlightMask` | `Asset<Texture2D>[]` | `TileID.Count` | [`GameSource/Terraria/Terraria.GameContent/TextureAssets.cs:380`](file:///GameSource/Terraria/Terraria.GameContent/TextureAssets.cs#L380) |
| `TextureAssets` | `Item` | `Asset<Texture2D>[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria.GameContent/TextureAssets.cs:362`](file:///GameSource/Terraria/Terraria.GameContent/TextureAssets.cs#L362) |
| `TextureAssets` | `ItemFlame` | `Asset<Texture2D>[]` | `ItemID.Count` | [`GameSource/Terraria/Terraria.GameContent/TextureAssets.cs:364`](file:///GameSource/Terraria/Terraria.GameContent/TextureAssets.cs#L364) |
| `TextureAssets` | `Npc` | `Asset<Texture2D>[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria.GameContent/TextureAssets.cs:366`](file:///GameSource/Terraria/Terraria.GameContent/TextureAssets.cs#L366) |
| `TextureAssets` | `Projectile` | `Asset<Texture2D>[]` | `ProjectileID.Count` | [`GameSource/Terraria/Terraria.GameContent/TextureAssets.cs:368`](file:///GameSource/Terraria/Terraria.GameContent/TextureAssets.cs#L368) |
| `TextureAssets` | `Tile` | `Asset<Texture2D>[]` | `TileID.Count` | [`GameSource/Terraria/Terraria.GameContent/TextureAssets.cs:406`](file:///GameSource/Terraria/Terraria.GameContent/TextureAssets.cs#L406) |
| `TextureAssets` | `Wall` | `Asset<Texture2D>[]` | `WallID.Count` | [`GameSource/Terraria/Terraria.GameContent/TextureAssets.cs:410`](file:///GameSource/Terraria/Terraria.GameContent/TextureAssets.cs#L410) |
| `TileMaterials` | `MaterialsByTileId` | `TileMaterial[]` | `TileID.Count` | [`GameSource/Terraria/Terraria.GameContent.Metadata/TileMaterials.cs:17`](file:///GameSource/Terraria/Terraria.GameContent.Metadata/TileMaterials.cs#L17) |
| `TownRoomManager` | `_hasRoom` | `bool[]` | `NPCID.Count` | [`GameSource/Terraria/Terraria.GameContent/TownRoomManager.cs:15`](file:///GameSource/Terraria/Terraria.GameContent/TownRoomManager.cs#L15) |

## 5. 模组开发者与 TPML 架构防爆准则

1. **严禁盲目直接使用原版定长数组**：访问 `Player.ownedProjectileCounts`、`Player.buffImmune`、`Player.adjTile`、`NPC.buffImmune` 等数组时，必须确保容量已经包含模组自定义 ID；
2. **核心 Loader 扩容范式**：在各实体的更新前夕或重置前夕（如 `ResetEffects`、`Update`），通过 `EnsureCapacity` 进行倍增拷贝扩容；
3. **Sets 扩容规范**：统一调用 `TPML.Content.ArrayResizer.ResizeSets(...)`，严禁私自反射遍历扩容；
4. **主循环异常守门员**：在 `PlayerLoader.Hook_Update` 等生命周期门面处包裹 `try ... catch`，防止原版静默吞掉异常导致雪崩。