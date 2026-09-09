# “更好的体验”(ImproveGame) 迁移至 tPlainModLoader (tpml) 架构设计与对照指南

> **文档版本**：v2.0（已对照现有 12 个模组源码）　**更新日期**：2026-08-23　**作者**：SaintCirno9  
> **源模组版本**：`ImproveGame v2026.3`（Steam Workshop ID: `2797518634`）  
> **目标运行环境**：`tPlainModLoader`（Terraria 1.4.5.x 原版 / `net472` / Harmony IL Hooking / XNA 4.0）

---

## 1. 现有 12 个模组功能对照与划去清单 (Existing Mods Deduplication)

经过对当前 `tPlainModLoader/Mods/` 目录下现有 12 个附加模组的源码分析，以下功能在 tpml 中**已有成熟实现或完全等价替代，本次迁移直接划去 / 豁免开发**：

| 源模组对应功能 | ImproveGame 对应项 | 现有承接模组 | 状态 | 说明与现有实现 |
|---|---|---|:---:|---|
| ~~**空间几何魔杖**~~ | `SpaceWand` | `WandsTool` | ✅ **已实现** | 已支持直线、矩形、圆形、4 向坡度与半砖平滑、线框实时预览 |
| ~~**像素画生成**~~ | 外部工具 | `PixelArt` | ✅ **已实现** | 本地 PNG/JPG 图片色彩映射物块与背景墙生成 |
| ~~**创造模式物品栏**~~ | 调取物品 | `CreativeInventory` | ✅ **已实现** | 全物品分类检索、提取数量设定、分页、快捷呼出 |
| ~~**无限饰品收纳箱**~~ | 饰品管理 | `AccessoryBox` | ✅ **已实现** | 无限饰品收纳槽、点击放入/复制、右键删除槽位 |
| ~~**全图透视与开图**~~ | `WorldGlobe` / 透视 | `SundryTool` | ✅ **已实现** | `Function_mapRevealer` 一键点亮全图与小地图透视 |
| ~~**强光夜视 / 光照穿透**~~ | `LightNotBlocked` | `SundryTool` / `OptimizeAndTool` | ✅ **已实现** | `Function_lightHack` 与 `Patch_Lighting` 透视照明 |
| ~~**地图任意位置点击传送**~~ | 虫洞 / 地图传送 | `SundryTool` | ✅ **已实现** | `Function_mapTeleport` 地图点击直接瞬间传送 |
| ~~**同屏/跨屏传送到队友**~~ | `NoConditionTP` | `SundryTool` | ✅ **已实现** | `Function_playToPlay` 传送至指定玩家坐标 |
| ~~**阻止邪恶环境与感染蔓延**~~ | 净化 / 阻止感染 | `SundryTool` | ✅ **已实现** | `Function_stopTileConvert` 拦截环境转化 |
| ~~**物品磁吸拾取范围放大**~~ | `GrabDistance` | `SundryTool` | ✅ **已实现** | `PlayerModify.grabRange` 玩家自定义吸附范围倍率 |
| ~~**手持工具/武器攻速与距离加成**~~ | `TileRange` / `ExtraToolSpeed` | `SundryTool` | ✅ **已实现** | `HeldItemModify.tileBoost` 与 `useTime` 加速 |
| ~~**玩家无敌 / 锁血不死**~~ | `GodMode` | `SundryTool` | ✅ **已实现** | `Function.noDead` 与 `Function_noDead2` |
| ~~**高刷新率低延迟鼠标优化**~~ | 无 | `ReduceMouseLag` | ✅ **已实现** | 独有 Win32 硬件级光标高频采样，解除 60Hz 限制 |
| ~~**聊天防刷屏与一键复制**~~ | 无 | `OptimizeAndTool` | ✅ **已实现** | `CleanRepeatChat` 与 `CopyChat` |
| ~~**游戏内快捷设置与悬浮工具栏**~~ | `ModConfig` / `MasterControl` | `QuickButton` / `QuickSetting` | ✅ **已实现** | 完整的抽屉设置菜单与可拖拽快捷悬浮栏基座 |

---

## 2. 精简后【待迁移】功能全景矩阵

排除已实现的功能后，ImproveGame 中真正需要我们集中精力移植的 **高价值差异化功能** 汇总如下：

### 2.1 规则与背包优化（Patch 类）

| 功能名称 | 源模组配置项 | 实施复杂度 | 推荐承接位置 | 核心实现原理 |
|---|---|:---:|---|---|
| **物品最大堆叠 9999** | `ItemMaxStack` | 🟢 低 | `OptimizeAndTool` | Hook `Item.SetDefaults`，修改 `maxStack = 9999`（钱币与不可堆叠除外） |
| **便携制作站与水源** | `PortableCraftingStation` | 🟡 中 | `OptimizeAndTool` | Hook `Player.AdjTiles`，将背包/存钱罐/熔炉内的制作站直接生效；水桶视作水源 |
| **便携制作站队内共享** | `ShareCraftingStation` | 🟢 低 | `OptimizeAndTool` | 遍历同队玩家制作站合并入当前玩家 `adjTile` |
| **药剂无尽续杯** | `NoConsume_Potion` | 🟡 中 | `OptimizeAndTool` | 背包/存钱罐中增益药水堆叠 $\ge 30$ 时常驻提供 Buff，可隐藏 Buff 图标 |
| **随身增益站与旗帜** | `NoPlace_BUFFTile*` | 🟡 中 | `OptimizeAndTool` | 背包内携带篝火、心灯、巴斯特雕像、磨刀石、水晶球、怪物旗帜直接生效 |
| **无限弹药/投掷物/电线** | `NoConsume_Ammo` 等 | 🟢 低 | `SundryTool` | Hook `ItemCheck_ConsumeItem`，堆叠达到阈值跳过扣除 |
| **Boss 召唤物不消耗** | `NoConsume_SummonItem` | 🟢 低 | `OptimizeAndTool` | Hook 召唤物使用逻辑跳过消耗 |
| **死亡保存增益** | `DontDeleteBuff` | 🟢 低 | `OptimizeAndTool` | Hook `Player.KillMe` 拦截 `ClearBuffs` |
| **中键打开便携收纳** | `MiddleEnableBank` | 🟢 低 | `OptimizeAndTool` | 监听背包中键点击猪猪存钱罐/保险箱，直接触发打开收纳 |
| **提炼机超高速提炼** | `FasterExtractinator` | 🟢 低 | `OptimizeAndTool` | 移除提炼机物品放入冷却间隔 |
| **可追溯重铸** | `ImprovePrefix` | 🟡 中 | `OptimizeAndTool` | 记录装备历史刷出的前缀，UI 提供下拉重选 |
| **自动垃圾桶** | `QoLAutoTrash` | 🟡 中 | `OptimizeAndTool` | 背包挂载过滤列表，拾取自动销毁，保留 6 格最近撤回 |
| **全图晶塔无限制** | `Pylon*` 全套 | 🟢 低 | `SundryTool` | 绕过晶塔放置与传送限制（无视 NPC、危险、群落、全图任意传送） |
| **魔镜/回程药水瞬传** | `MagicMirrorInstantTp` | 🟢 低 | `SundryTool` | 消除魔镜使用前摇动画，直接触发传送 |
| **脱战 1.5s 极速复活** | `QuickRespawn` | 🟢 低 | `SundryTool` | 无 Boss 存活时将复活倒计时重设为 90 帧 |
| **复活自动召唤仆从** | `AutoSummon` | 🟢 低 | `SundryTool` | 记录死前最后召唤的仆从 ItemID，复活自动重新召唤 |
| **非玩家爆炸防破坏** | `BombsNotDamage` 等 | 🟢 低 | `SundryTool` | 拦截小丑/机械骷髅王/炸弹投掷物对地形图格的破坏 |

---

### 2.2 NPC、生物与世界生态

| 功能名称 | 源模组配置项 | 实施复杂度 | 推荐承接位置 | 核心实现原理 |
|---|---|:---:|---|---|
| **NPC 快速自动入住** | `TownNPCGetTFIntoHouse` | 🟢 低 | `OptimizeAndTool` | 满足条件直接入住无需寻找；允许夜晚与邪恶环境入住 |
| **NPC 快乐度锁定最低价** | `NPCHappiness` | 🟢 低 | `OptimizeAndTool` | Hook 商店折算比率锁定为最优（75%价格买入，133%卖出） |
| **城镇 NPC 一键全员回家** | `TownNPCHome` | 🟢 低 | `OptimizeAndTool` | 右键房屋按钮直接将所有 NPC 坐标瞬移至分配的床位 |
| **旅商不离开 & 手动刷新** | `TravellingMerchant*` | 🟢 低 | `OptimizeAndTool` | 阻止旅商傍晚离开；对话面板增加手动刷新商品按钮 |
| **快捷护士一键满血** | `QuickNurse` | 🟢 低 | `OptimizeAndTool` | 右键护士直接扣费回满血，跳过冗长对话 |
| **图鉴一杀全开** | `BestiaryQuickUnlock` | 🟢 低 | `OptimizeAndTool` | 只要解锁条目直接强制返回最高研究等级 |
| **渔夫无冷却刷新 & 任务鱼堆叠** | `NoCD_FishermanQuest` | 🟢 低 | `OptimizeAndTool` | 提交任务鱼立即刷新，任务鱼解除唯一限制支持堆叠 |
| **水池无渔力惩罚** | `NoLakeSizePenalty` | 🟢 低 | `OptimizeAndTool` | 钓鱼判定强制按 300 格满渔力水域计算 |
| **草药/生命果极速生长与开花** | `AlchemyGrass*` 等 | 🟢 低 | `SundryTool` | 提高植被生长刻跃迁概率，解除生命果生成密度限制 |
| **再生法杖收获自动补种** | `StaffOfRegen*` | 🟢 低 | `OptimizeAndTool` | 收获成熟草药时自动原地重新种植对应种子 |
| **摇树必出水果 & 宝石树必出宝石** | `TreeGrowFaster` 等 | 🟢 低 | `SundryTool` | 修改摇树掉落权重必掉水果，宝石树全段必掉宝石 |
| **移除墓地特效/迷雾/音乐** | `RemoveGraveyard*` | 🟢 低 | `OptimizeAndTool` | 拦截墓地计数器对屏幕着色器、雾气与 BGM 的影响 |

---

### 2.3 建筑魔杖拓展（完善 WandsTool）

| 功能名称 | 对应源魔杖 | 实施复杂度 | 推荐承接位置 | 核心实现原理 |
|---|---|:---:|---|---|
| **法爆 / 星爆区域破坏模式** | MagickWand / Starburst | 🟢 低 | `WandsTool` | 在现有几何选择器上新增“破坏/清空”模式，批量调用 `WorldGen.KillTile` |
| **科技魔杖（框选批量铺墙）** | WallPlace | 🟢 低 | `WandsTool` | 框选矩形区域一键填充背景墙或进行方块替换 |
| **液体魔杖（吸取/放置/无限液体）** | LiquidWand | 🟡 中 | `WandsTool` | 新增液体工具面板：吸收水/岩浆/蜂蜜/微光，或一键无限铺设液体 |
| **漆涂魔杖（区域批量刷漆）** | PaintWand | 🟢 低 | `WandsTool` | 框选区域批量上漆、去漆与涂层 |
| **建筑蓝图导出与粘贴** | ConstructWand | 🔴 高 | `WandsTool` | 框选区域结构导出为 JSON 文件，跨存档导入与一键复制粘贴 |

---

### 2.4 自动化、信息透视与大型收纳

| 功能名称 | 对应源功能 | 实施复杂度 | 推荐承接位置 | 核心实现原理 |
|---|---|:---:|---|---|
| **简单连锁挖矿 (VeinMining)** | SimpleVeinMining | 🟢 低 | 新建 `VeinMining` 模组 | 挖矿时 BFS 递归检索相邻同类矿石（上限 200 格）批量挖掘 |
| **角色全属性面板 (PlayerStats)** | PlayerStats | 🟡 中 | 新建 `PlayerStats` 或并入 `OptimizeAndTool` | 实时计算并展示真实伤害、暴击、真实减伤、攻速、移速、幸运值等 |
| **合成配方拼音/汉字搜索** | RecipeSearch | 🟡 中 | `OptimizeAndTool` | 在原版合成表挂载输入框，通过拼音/汉字实时过滤可合成配方 |
| **摸彩袋掉落明细预览** | GrabBagLoot | 🟡 中 | `OptimizeAndTool` | 悬浮宝藏袋/礼盒时解析掉落表，追加显示掉落物明细与概率 |
| **结构精准定位标记** | GlobeBase 系列 | 🟢 低 | `SundryTool` | 遍历世界图格，在小地图精准标记金字塔、世纪之花花苞、剑冢、蜂巢、微光湖坐标 |
| **背包快速微光嬗变** | QuickShimmer | 🟢 低 | `OptimizeAndTool` | 背包界面提供微光转化槽，直接调用 `ShimmerTransformToItem` |
| **100格大背包与集中存储** | SuperVault / ExtremeStorage | 🔴 高 | 新建 `SuperVault` | 独立 100 格收纳 UI，本地 JSON 存储，支持跨箱搜索与集中分类整理 |

---

## 3. 待办落地的 3 个迭代阶段 (Sprint Plan)

```mermaid
graph LR
    subgraph Sprint_1["第 1 期: 核心 QoL 规则补丁 (极速落地)"]
        S1_1["物品 9999 堆叠 & 随身制作站"]
        S1_2["无尽药水 & 随身增益站/旗帜"]
        S1_3["晶塔无限制 & 魔镜瞬传 & 快捷护士"]
        S1_4["NPC 自动入住 & 快乐度最低价"]
    end

    subgraph Sprint_2["第 2 期: 建筑与挖掘自动化"]
        S2_1["VeinMining 连锁挖矿模组"]
        S2_2["WandsTool 法爆破坏 & 液体吸放"]
        S2_3["合成配方搜索 & 摸彩袋明细"]
        S2_4["草药极速生长 & 再生法杖自动补种"]
    end

    subgraph Sprint_3["第 3 期: 高级面板与收纳系统"]
        S3_1["PlayerStats 角色全属性面板"]
        S3_2["SundryTool 关键结构地图标记"]
        S3_3["SuperVault 独立大背包与集中存储"]
        S3_4["WandsTool 建筑蓝图导出粘贴"]
    end

    Sprint_1 --> Sprint_2 --> Sprint_3
```

---

## 4. 总结

- 现有 12 个模组已经为我们完成了 **几何魔杖、像素画、创造物品栏、无限饰品箱、高刷鼠标优化、全图透视、光照穿透、地图传送、防感染蔓延** 等一系列硬核功能；
- 剩下的迁移重心高度集中在 **日常游玩体验的 QoL 补丁**（随身制作站、无尽药水、9999堆叠、NPC入住、晶塔瞬传、连锁挖矿），这些功能代码轻量、见效极快，非常适合快速分批实施！
