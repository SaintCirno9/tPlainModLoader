# 物块感知驱动的生态刷怪雷达与地面诊断重构实施总结

## 1. 核心改进背景与原理解析

用户实测与源码查证（`NPC.cs: L3864-3950, L4039-4065`）揭示了《泰拉瑞亚》官方底层的生成机制：
- **落脚物块（Spawn Tile）拥有主导权**：丛林怪（如巨型陆龟、食人花）只认物块 `tileType == 60`（丛林草），排在神圣怪之前且**完全不检查 `ZoneJungle`**；因此在地下神圣环境铺丛林草，刷出来的依然是巨型陆龟！
- **神圣与中立怪的物块硬约束**：混沌精强硬绑定必须落脚在神圣物块（珍珠石/神圣草/珍珠沙/神圣冰）；迷失女孩（宁芙）则排在后方兜底分支，落脚方块如果是黑檀石/猩红石会被提前截流并 `return`。
- **环境（Zone）的核心职责**：主要提供刷怪速率（spawnRate）、刷怪上限（maxSpawns）以及全局战利品（魂、钥匙）。

因此，本轮重构将生态雷达从“纯宏观环境驱动”彻底升级为**“落脚物块微生态感知驱动”**。

---

## 2. 修改与交付清单

### 1. 数据模型与物块分类 (`BiomeData.cs`)
- **`TileCategory` 枚举**：涵盖 `Normal`（普通未感染石/泥/土/木平台）、`JungleGrass`（丛林草）、`MushroomGrass`（发光蘑菇草）、`Hallow`（神圣物块）、`Corruption`、`Crimson`、`SnowIce`、`Desert`、`Dungeon`、`Temple`、`Granite`、`Marble`、`Underworld`、`Water`、`Air`（高空悬浮）。
- **`TileDistributionData`**：记录有效刷怪位总数 `TotalValidPoints`、各分类物块数量与占比，并提取排名前 3 的主导物块（`TopCategories`）。
- **`BiomeSpawnMobInfo` 扩展**：增加 `RequiredTileCategory`、`RequiredTileDesc`、`HasValidTile`、`TileRatio`、`MissingTileDiagnostic`。
- **`SpawnRateRadarData` 扩展**：挂载 `TileDistribution`。

### 2. 物块感知推导引擎 (`BiomeSpawnRadarEngine.cs`)
- **刷怪环带几何扫描器 `ScanSpawnAreaTiles(Player player)`**：
  - 严格按照原版 168×94 矩形扣除屏幕安全区 84×47 范围遍历；
  - 判定有效地面（实心块或木平台，且上方至少 2 格非实心、非熔岩、非玩家安全住宅墙）；
  - 配备 0.5s / 4格位移阈值的高性能缓存，避免每帧重复计算。
- **动态怪池注入与加权**：
  - **丛林怪**：检测到 `JungleGrass` 存在（即使没有 `ZoneJungle`）即在地下注入巨型陆龟、食人花、黄蜂、飞狐；
  - **神圣怪**：在地下神圣检测神圣方块，若缺失则置 `HasValidTile = false` 并给出诊断；
  - **迷失女孩（宁芙）**：在邪恶地下若周围全为邪恶方块（普通方块为 0），标记为被邪恶截流并置灰；
  - **实际生成期望**：结合基础权重与该类方块在刷怪面中的占比加权计算。

### 3. UI 呈现与诊断交互 (`BiomeAnalyzerWindow.cs`)
- **【刷怪平台构成与落脚点实况】条**：
  - 位于顶部三联仪表盘下方，高度 24px；
  - 直观展示主导物块及占比（如：`🌿 丛林草 45%  ·  💎 神圣方块 55%`）与 `🎯 有效刷怪面: 136 格`；
  - 若周围无有效方块，红字警示 `⚠️ 周围刷怪带未检测到有效实体刷怪面 (当前实际刷怪率为 0)`。
- **生物网格双态呈现**：
  - `HasValidTile == true`：正常高亮，显示其实际综合加权刷新率；
  - `HasValidTile == false`：暗灰半透明背景，头像灰显，右上角醒目暗红角标 `✕`，底部标签 `[缺物块 0%]`。
- **强化 Tooltip**：
  - 显示 `【落脚需求】: 丛林草 (周围占比: ~45%)` 或 `(周围现存: 0 格 ❌)`；
  - 若无法生成，直接红字展示精准诊断：`⚠️ 处于地下神圣环境，但刷怪平台缺少【珍珠石/神圣草】，混沌精无法生成！`

---

## 3. 构建与部署验证

- **构建命令**：
  `dotnet build tPlainModLoader/Mods/OptimizeAndTool/OptimizeAndTool/OptimizeAndTool.csproj -c Release`
- **构建结果**：
  `0 个警告，0 个错误，耗时 5.07s`
- **部署状态**：
  已自动热部署至 `C:\Games\Steam\steamapps\common\Terraria\tPlainModLoader\Mods\OptimizeAndTool\OptimizeAndTool.dll`。