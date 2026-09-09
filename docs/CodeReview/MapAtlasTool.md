# MapAtlasTool 代码审查报告

- **审查人**：SaintCirno9（AI 辅助审查）
- **日期**：2026-08-29
- **审查范围**：`C:\Users\loris\Documents\Cirno9TerrariaMods\tPlainModLoader\Mods\MapAtlasTool\`（排除 bin/、obj/），共 13 个 .cs 文件、3018 行。
- **查证方式**：只读审查。对原版 API 语义（`Main.DrawMap` 坐标系、`mapFullscreenPos` 单位、`mouseX` 恢复时机、`Main.tile`/`Main.chest` 生命周期、`PanTargetMapFullscreen`、地图图标缩放公式等）逐条对照 `GameSource/Terraria` 反编译源验证；对框架钩子时机对照 `tContentPatch/ModPatch/Patch_Main.cs` 验证。以下 file:line 以 `Mods\MapAtlasTool\MapAtlasTool\MapAtlasTool\` 为根。

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| P1-1 | P1 | Content/StructureMarker.cs:124-127, 130-156, 417-424 | 切换世界时重扫请求被 `_isScanning` 去抖丢弃，且后台扫描与新世界 tile 数据竞态 | 已落地 |
| P2-1 | P2 | Content/StructureMarker.cs:864-868; Content/ChestItemIndex.cs:27-71; Content/UI/MapAtlasPanel.cs:31-37 | 世界切换不清理静态缓存与搜索命中状态（跨世界污染） | 已落地 |
| P2-2 | P2 | Content/StructureMarker.cs:1283-1297, 1344-1370 | 小地图(mapStyle==1)图钉坐标系与原版绘制变换不一致（UIScale≠1 / 世界边缘错位） | 未复核 |
| P2-3 | P2 | Content/StructureMarker.cs:1014-1045, 1191-1201 | 每帧为视口内全部图钉构建 tooltip 字符串（未悬停也构建），热路径 GC 压力 | 未复核 |
| P2-4 | P2 | Content/StructureMarker.cs:130-136, 382, 422-424; Content/ChestItemIndex.cs:42-63 | 后台扫描线程并发读取 live `Main.tile`/箱子内容，与"主线程快照"注释不符 | 未复核 |
| P3-1 | P3 | Content/StructureMarker.cs:586-592 | 微光统计分支缺 null/active 防护，一旦异常导致整场扫描作废 | 未复核 |
| P3-2 | P3 | Content/StructureMarker.cs:114, 1437-1443; Content/UI/MapAtlasPanel.cs:273-285 | `Console.WriteLine` 记录异常 + 多处空 catch 吞异常 | 未复核 |
| P3-3 | P3 | Content/UI/UIDrawer.cs、UIBuild.cs、UIItemButton.cs、UITextButton.cs、UIItemSwitchBind.cs、Utils/BindUIAVal.cs | UI 重构遗留死代码：6 文件约 211 行无任何外部引用 | 未复核 |
| P3-4 | P3 | IMPLEMENTATION_PLAN.md / WALKTHROUGH.md vs Content/UI/MapAtlasPanel.cs:297-308 | 文档声称"双击地图图钉飞至目标"，代码未实现（仅结果列表条目支持双击） | 未复核 |
| P3-5 | P3 | Content/ChestItemIndex.cs:141-149 | Query 结果对已 null 箱子回填坐标 (0,0)，双击定位飞往世界左上角 | 未复核 |
| P3-6 | P3 | Content/StructureMarker.cs:1155-1167, 1217-1263, 1316-1333 | 周期性全量 CheckActive、每帧每 NPC 分配 StructurePin、全屏分支重复裁剪等微性能杂项 | 未复核 |

无 P0 级问题（未发现可导致崩溃/存档损坏/数据丢失的确定性路径）。

## 问题详情

### P1-1 切换世界时重扫请求被去抖丢弃，后台扫描与新世界 tile 数据竞态

- **严重度**：P1（功能错误 + 时序竞态）
- **位置**：Content/StructureMarker.cs:124-127（去抖）、130-136（主线程快照）、138-155（Task.Run）、417-424（live 读 `Main.tile`）、864-868（发布结果）
- **代码摘录**：
  ```csharp
  public static void TriggerRescan()
  {
      if (_isScanning) return; // 去抖
      _isScanning = true;
      int maxX = Main.maxTilesX; int maxY = Main.maxTilesY; ...
      Chest[] chestSnapshot = Main.chest;
      _ = Task.Run(() => { ... ScanWorldStructures(maxX, maxY, worldSurface, rockLayer, dungeonX, dungeonY, chestSnapshot); ...
  ```
  以及后台循环（line 417-424）直接读 live 图格：
  ```csharp
  for (int x = 10; x < maxX - 10; x++) { ... Tile tile = Main.tile[x, y]; ...
  ```
- **问题分析**：
  1. **去抖丢弃请求**：`OnEnterWorld`（经 `Patch_Main.UpdatePrefix_CanUpdateGameplay`，世界就绪时触发）调用 `TriggerRescan()`。若上一个世界的扫描仍在后台执行（大世界 8400×2400 ≈ 2000 万图格单遍扫描通常需要约 0.5~2s），`_isScanning == true` 使新世界的重扫请求被直接丢弃且不入队。结果：新世界**永远不会被自动扫描**，面板统计与图钉停留在旧世界数据（旧图钉随后被 CheckActive 逐步清空），直到玩家手动点击"重扫"。
  2. **扫描跨世界竞态**：进行中的扫描持有旧世界的 `maxX/maxY/worldSurface/rockLayer` 快照，但循环体读取的是 live `Main.tile`。玩家切到较小的新世界后，旧 `maxX/maxY` 范围内超出新世界活动区域的图格内容为旧世界残留（或未初始化），扫描会基于"旧边界 + 新/残留混合图格"产出错误 pins；若新世界更小且图格为 null，`tile.active()`（line 427 等）将抛 NRE，被外层 catch 捕获后**整场扫描作废**，仅弹一条"扫描失败"。
- **影响**：快速切换世界（或大世界扫描未完成即退出）后，图鉴可能显示旧世界结构/宝箱数据、或完全无数据且不自动恢复；多点开一次"重扫"可绕过，但用户无感知提示。
- **修复建议**：以"代次/世界标识"代替布尔去抖——记录 `_scanWorldId`（如 `Main.worldID`），`TriggerRescan` 发现世界变化时允许打断/排队新一轮扫描；扫描结束发布结果前校验世界标识，不一致则丢弃。同时在离开世界钩子（`OnEnterWorldPrefix`）将 `_pins/_pinsSnapshot` 置空。

### P2-1 世界切换不清理静态缓存与搜索命中状态（跨世界污染）

- **严重度**：P2（罕见路径功能错误，部分可自愈）
- **位置**：Content/StructureMarker.cs:69-71, 864-868；Content/ChestItemIndex.cs:27-31, 66-71；Content/UI/MapAtlasPanel.cs:31-37
- **代码摘录**（MapAtlasPanel.cs:33-37，注释明确"永久保留"）：
  ```csharp
  /// <summary>当前生效的搜索词(防抖后)</summary>
  internal static string ActiveQuery = "";
  /// <summary>搜索命中: 箱子索引集合 / 结构与NPC名称集合(供 StructureMarker 高亮判定; 搜索权威, 无视分类开关)</summary>
  internal static HashSet<int> HitChestIndexes = new HashSet<int>();
  ```
- **问题分析**：全部扫描结果与搜索状态都是 `static`，且没有任何"离开世界"清理钩子（框架有 `OnEnterWorldPrefix` 可用但未使用；`OnEnterWorld` 仅触发异步重扫）。进入新世界后到重扫完成前（或重扫被 P1-1 丢弃时无上限）：
  - `HitChestIndexes` 中的**旧世界箱子索引**继续作为"搜索权威"参与判定（StructureMarker.cs:1105 `MapAtlasPanel.HitChestIndexes.Contains(pin.ChestIndex)`），由于搜索态高亮"无视分类开关"（line 1198 `ignoreToggles: searching`），新世界中索引恰好相同的箱子会被错误高亮，其余全部被调暗，且**不会自行恢复**（只有重新搜索才重建命中集）；
  - `ChestItemIndex` 的 `_itemToChests/_indexedChests/_totalChests` 保持旧世界数据，面板统计行"已索引 N/M"显示错误；
  - `_pins/_pinsSnapshot` 旧图钉依赖 `CheckActive` 在新世界 tile 上失配后由 60 帧清理逐步移除（可自愈，但期间悬停 tooltip 可能读到新世界同坐标 tile 的类型/内容，产出混合信息）。
- **影响**：跨世界后出现错误高亮/调暗、错误统计、短暂混合 tooltip；配合 P1-1 时污染时间不定。
- **修复建议**：在离开世界钩子中统一清理：`_pins/_pinsSnapshot` 置空、`ChestItemIndex` 重置、`ActiveQuery/HitChestIndexes/HitTexts` 与搜索框文本重置（或按世界标识失效）。

### P2-2 小地图(mapStyle==1)图钉坐标系与原版绘制变换不一致

- **严重度**：P2（视觉错位，非默认 UI 设置下必现；已对照原版源码推演，建议实机复核偏移量）
- **位置**：Content/StructureMarker.cs:1283-1297（IsPositionInViewport 小地图分支）、1344-1370（RenderSinglePinOnCurrentMap 小地图分支）
- **代码摘录**（line 1346-1352）：
  ```csharp
  Vector2 worldCenter = Main.screenPosition;
  worldCenter.X += Main.screenWidth / 2f;
  worldCenter.Y += Main.screenHeight / 2f;
  Vector2 offset = pin.PositionInTiles * 16f - worldCenter;
  Vector2 drawPos = new Vector2(Main.miniMapX + Main.miniMapWidth / 2f, Main.miniMapY + Main.miniMapHeight / 2f);
  drawPos += (offset / 16f) * Main.mapMinimapScale;
  ```
- **问题分析**（对照 GameSource/Terraria/Terraria/Main.cs:56173-56186, 56375-56452, 56923-56956 及 MapRenderer.cs:393-470）：
  1. **UIScale/MapScale 变换缺失**：原版小地图内容（`MapRenderer.DrawMap` 与小地图框）绘制于 `UIScaleMatrix × Scale(MapScale)` 变换下（`miniMapX` 仅预除以 `MapScale`），即小地图整体随"UI 缩放"设置放大/平移；而 `DrawMapPostfix` 执行时原版已将 spriteBatch 重置为无变换的默认 `Begin()`（Main.cs:56956），且 `mouseX/mouseY` 已恢复为原始背缓冲坐标（Main.cs:56923）。本模组图钉在该默认批中按 `Main.miniMapX`（未乘 UIScale）定位与悬停判定 → **UIScale≠1 时（设置里可调 0.8~1.25+，且默认取系统缩放）图钉相对小地图整体偏移**，悬停判定同样错位。MapScale<1（配置项，范围 0.5~1）时 `miniMapX` 被预除而模组未补偿，进一步偏移。
  2. **世界边缘 origin clamp 未实现**：原版在玩家靠近世界左/上边缘时平移绘制原点（`if (num12 < num6) num -= (num12 - num6) * num5`，Main.cs:56454-56460），模组公式未包含该修正 → 玩家距世界左边缘约 130 图格/上边缘约 120 图格以内时，图钉与地图像素错位。
  3. 次要：原版小地图中心对世界坐标做 `(int)` 截断并用 `xOff/yOff` 补偿分数部分，且以 `PlayerInput.RealScreenWidth` 计算中心；模组用 float 中心与 `Main.screenWidth`，存在至多 1 图格（scale 像素）级差异。
  - 对照验证：**全屏大地图（mapFullscreen）与悬浮地图（mapStyle==2）两种模式的坐标公式、图标缩放公式 `(scale*0.25/0.2*2+1)/3` 均与原版逐项一致，无此问题**（Ping 反算式 Main.cs:56374 佐证全屏公式正确）。
- **影响**：非默认 UI 缩放或世界边缘场景下，小地图图钉/悬停与地图内容错位；全屏地图与悬浮地图不受影响。
- **修复建议**：小地图分支按原版逻辑补齐：以 `(int)` 截断中心 + `xOff/yOff` 补偿、实现 `num12<num6` 的 origin 平移；UIScale≠1 时将 `miniMapX/Y` 与 `drawPos` 乘以 `Main.UIScale`（或改为在 UIScale 变换批中绘制）；`MapScale≠1` 时补乘 `MapScale`。

### P2-3 每帧为视口内全部图钉构建 tooltip 字符串（未悬停也构建）

- **严重度**：P2（性能/热路径）
- **位置**：Content/StructureMarker.cs:1014-1045（ShouldDrawPin）、1025（CountValidItems）、1035（BuildChestContentTooltip）、1191-1201（每帧主绘制循环）
- **代码摘录**（line 1197-1200）：
  ```csharp
  if (!IsPositionInViewport(pin.PositionInTiles)) continue;
  if (!ShouldDrawPin(pin, out string pinTooltip, buildTooltip: true, ignoreToggles: searching)) continue;
  RenderSinglePinOnCurrentMap(pin, pinTooltip, ref hoveredTooltip, searching ? SearchVis.Hit : SearchVis.None);
  ```
- **问题分析**：`ShouldDrawPin(buildTooltip: true)` 对**每个视口内图钉、每一帧**都执行 `CountValidItems`（40 个物品槽扫描）并拼接完整 tooltip 字符串（`AffixName()`、`string.Join`、坐标插值等），而 `pinTooltip` 只有鼠标悬停到该图钉时才会被使用（`hoveredTooltip == null` 才采纳）。地牢/基地等图钉密集场景（视口内数十至上百个箱子）每帧产生大量字符串分配，60fps 下 GC 压力显著。悬停态只取第一个命中者，其余字符串全部丢弃。搜索态调暗轮（line 1185）虽 `buildTooltip:false`，但仍需为空箱过滤执行物品槽扫描（搜索态下 `ignoreToggles:true` 时该过滤结果实际不生效，属纯浪费）。
- **影响**：图钉密集 + 地图常开场景的帧耗时与 GC 波动；不致崩溃。
- **修复建议**：将 tooltip 构建延迟到 `isHovered` 判定为真时（`RenderSinglePinOnCurrentMap` 内悬停才构建一次）；空箱过滤所需的有效物品数可轻量计数（不建字符串）。搜索态 `ignoreToggles:true` 时跳过空箱统计。

### P2-4 后台扫描线程并发读取 live Main.tile / 箱子内容，与"快照"注释不符

- **严重度**：P2（罕见路径；单世界内风险低，跨世界风险已并入 P1-1）
- **位置**：Content/StructureMarker.cs:128-136（注释与快照）、382、422-424（live 读）、568-673（live 读 liquid/wall）；Content/ChestItemIndex.cs:42-63（后台读 `c.item`）
- **代码摘录**（line 129-136 注释 vs line 422）：
  ```csharp
  // ---- 主线程内快照（读取游戏状态，避免后台线程并发读取引发撕裂）----
  ...
  Chest[] chestSnapshot = Main.chest;
  ...
  Tile tile = Main.tile[x, y];   // 后台线程 live 读取，非快照
  ```
- **问题分析**：仅标量参数（maxX/maxY/worldSurface/dungeonX/chest 数组引用）在主线程快照，扫描循环本体在 `Task.Run` 线程池线程上直接遍历 live `Main.tile`，而主线程同时在进行挖掘、液体、NPC 等 tile 写入。经查证 `Main.tile` 为静态初始化的最大尺寸数组（Main.cs:1689，`rightWorld=134400 → 8401×2401`），世界切换**不重建**该数组（无数组替换导致的越界/崩溃风险），`Chest[]` 亦为固定 8000 槽（Main.cs:1709），因此并发访问的后果限于：字段级读到瞬时不一致状态（如箱子刚被破坏时 style 与 type 错配、正在熔化的微光计数偏差），无越界与撕裂崩溃。但代码注释声称"避免后台线程并发读取引发撕裂"与实现不符，容易误导后续维护者放松警惕（真正的撕裂面就是 tile 内容本身）。
- **影响**：极小概率的瞬时不一致标记（自愈）；跨世界时升级为 P1-1 的数据混合问题。
- **修复建议**：修正注释以反映真实语义；如需严格一致，可在扫描前对 tile 做行级快照，或接受现状并在文档注明"雷达允许瞬时误差"。

### P3-1 微光统计分支缺 null/active 防护，异常导致整场扫描作废

- **严重度**：P3
- **位置**：Content/StructureMarker.cs:586-592
- **代码摘录**：
  ```csharp
  // 4.10 微光液体统计
  if (tile.liquidType() == LiquidID.Shimmer && tile.liquid > 150)
  ```
- **问题分析**：同一循环内其它所有分支均带 `tile.active()` 或 `t == null` 防护，仅此分支直接解引用 `tile`（以及 4.15 的 `tile.wall` 前无 null 判断，line 631）。虽然活动世界边界内图格按原版约定非 null（原版代码同样直接解引用），但一旦为 null（如 P1-1 描述的跨世界场景），异常会被 `TriggerRescan` 外层 catch 吞掉并**丢弃整场扫描结果**，其余全部标记失效。
- **修复建议**：补 `tile != null` 或与其它分支一致的防护；或把"单点异常导致整场作废"改为按阶段隔离。

### P3-2 Console.WriteLine 记录异常 + 多处空 catch 吞异常

- **严重度**：P3（规范/可观测性）
- **位置**：Content/StructureMarker.cs:114（`Console.WriteLine($"[结构标记] 主线程任务异常: {ex}")`）、1437-1443（`catch { }`）、Content/UI/MapAtlasPanel.cs:276-284（`catch { return null; }`）
- **问题分析**：项目规范要求统一使用 `TPML.Core.Logging`（`Logger.*` / `LogManager`）；`Console.WriteLine` 在原版窗口环境下通常不可见，等于静默吞掉主线程调度任务异常。`Main.instance.LoadItem` 周边的空 catch 对素材加载属可接受兜底，但建议至少 `Logger.Debug` 留痕。
- **修复建议**：改用 `LogManager.GetLogger("MapAtlasTool").Error(...)`；空 catch 视情况降级为日志记录。另查证：全模组无反射访问原版成员、无废弃旧日志（`tContentPatch.Utils.Log`/`DualWriter` 等），无 P2 级规范违例。

### P3-3 UI 重构遗留死代码：6 文件约 211 行无任何外部引用

- **严重度**：P3（可维护性）
- **位置**：Content/UI/UIDrawer.cs（50 行）、Utils/quickBuild/UIBuild.cs（65 行）、Content/UI/UIItemButton.cs（20 行）、Content/UI/UITextButton.cs（21 行）、Content/UI/UIItemSwitchBind.cs（29 行）、Utils/BindUIAVal.cs（42 行）
- **问题分析**：rg 全模组检索确认这 6 个文件仅被彼此引用（UIBuild→UIItemButton/UIItemSwitchBind→BindUIAVal→GetSetReset；UITextButton 仅被 UIItemButton 引用；UIDrawer 无引用者），没有任何入口（MapAtlasPanel/StructureMarker/SettingUIAtlas）使用。系从 OptimizeAndTool 整体复制基建后在面板重构（自带 CategoryToggleButton/CompactButton）后遗留的孤儿代码。
- **修复建议**：确认无后续使用计划后删除；或在文件头注释标注"预留基建"。

### P3-4 文档声称"双击地图图钉飞至目标"未实现

- **严重度**：P3（文档与实现不符，或 UI 重构丢失的功能）
- **位置**：IMPLEMENTATION_PLAN.md（"双击列表项**或图钉**使地图视图飞到目标"）、WALKTHROUGH.md 冒烟清单第 4 条（"双击地图命中图钉 → 同样飞至"）对照 Content/UI/MapAtlasPanel.cs:297-308 与 Content/StructureMarker.cs:1316-1398
- **问题分析**：双击飞视图仅存在于结果列表条目（`ResultEntry.OnLeftDoubleClick` → `FlyMapFullscreenTo`）；`RenderSinglePinOnCurrentMap` 对地图图钉只有悬停 tooltip 逻辑，无任何双击/单击处理，全屏地图上也不存在接收图钉点击的 UI 层。
- **修复建议**：要么补实现（在 DrawMapPostfix 中检测命中图钉的 mouseLeftRelease 双击 → `FlyMapFullscreenTo`），要么修订两份文档的表述。

### P3-5 Query 结果对已 null 箱子回填坐标 (0,0)

- **严重度**：P3（罕见路径）
- **位置**：Content/ChestItemIndex.cs:141-149
- **代码摘录**：
  ```csharp
  Chest c = Main.chest[kv.Key];
  result.Add(new AtlasChestHit
  {
      ChestIndex = kv.Key,
      X = c?.x ?? 0,
      Y = c?.y ?? 0,
      ...
  ```
- **问题分析**：命中字典建立后箱子被移除（`Main.chest[kv.Key]` 置 null）时，条目仍进入结果列表且坐标回退为 (0,0)，双击该条目 `FlyMapFullscreenTo(new Vector2(0.5f, 0.5f))` 会飞往世界左上角。同函数前面部分已有 `if (c == null) continue;` 防护（line 114），此处遗漏。另注：WALKTHROUGH 声称"渲染/悬停实时校验箱子当前内容防陈旧"——悬停 tooltip 确为实时读取，但搜索命中高亮（`HitChestIndexes`）在两次搜索之间不会逐帧再校验，表述与实现有细微偏差。
- **修复建议**：line 141 后补 `if (c == null) continue;`。

### P3-6 微性能杂项（少量收录）

- **严重度**：P3
- **位置与摘录**：
  - Content/StructureMarker.cs:1155-1167：每 60 帧对全量 `_pins`（大世界可达约 8000+）执行 `RemoveAll(p => p.CheckActive != null && !p.CheckActive())`，单帧周期性全量 tile 读取尖峰（量级小，可接受；可分帧分片）。
  - Content/StructureMarker.cs:1251-1259：`DrawDynamicNPCs` 每帧为每个匹配 NPC `new StructurePin`（含委托字段），持续 GC 微分配；可复用或栈化。
  - Content/StructureMarker.cs:1326-1330：`RenderSinglePinOnCurrentMap` 全屏分支重复执行 `IsPositionInViewport` 已完成的视口裁剪计算（同式复算），可删减。
- **影响**：均为可测但轻微的开销，不构成功能问题。

## 已验证无问题的重点项（审查维度覆盖说明）

- **Harmony Patch**：本模组未自行编写任何 Harmony patch，全部通过框架 `PatchMain` 虚方法（`UpdatePostfix`=Main.Update 后、`DrawMapPostfix`=Main.DrawMap 后、`OnEnterWorld`=CanUpdateGameplay 上升沿）挂接，无签名/Prefix 返回值/优先级风险；框架 `ForTry` 逐项捕获异常，模组异常不会击穿游戏主循环。
- **全屏大地图与悬浮地图坐标换算**：与原版 `Main.DrawMap` 逐项对照一致（含 `mapFullscreenPos` 为图格单位、Ping 反算式、`num39/num48` 图标缩放式）；`Main.PanTargetMapFullscreenEnd` 单位（图格）与 `FlyMapFullscreenTo` 传参匹配。
- **RenderTarget2D / 资源泄漏**：模组未创建任何 RenderTarget2D/Texture2D（全部使用 `TextureAssets` 共享资产与 MagicPixel），无设备重置风险面；`UIWindow.Open/Close` 与 `_root` 挂接对称；`AtlasValSet.OnCategoryStateChanged += RefreshCategoryButtons` 为静态事件挂单个静态窗口实例，不构成泄漏。
- **输入吞咽设计**（MapAtlasPanel.cs:61-144）：UpdatePostfix 吞、DrawMapPostfix 恢复的时序与原版"全屏地图拖拽在 DrawMap 内读取 mouseLeft"（Main.cs:56163-56177）吻合，可正确防止面板穿透拖图/双击 Ping，且原版帧末 `mouseLeftRelease` 归一化（Main.cs:63169-63174）位于恢复之后，不会造成输入卡死。
- **每帧重绘开销**：有视口预裁剪（`IsPositionInViewport`）+ 三种地图形态分支，扫描全部后台化（`Task.Run` + 主线程队列 `RunOnMainThread` 回填 UI），主线程只承担绘制与 tooltip 构建（后者见 P2-3）。
- **图鉴数据与原版同步**：箱子图标/名称按 live `Main.tile` 与 `Main.chest` 实时读取；附魔剑冢 `LargePiles2(187)` frameX 306~342、水之书 `Books` frameX==90（WorldGen.cs:66182 掉落 case 佐证）等帧号判定经原版源码抽查一致。
- **项目规范**：无反射访问原版成员（强类型直连）；无废弃旧日志；日志/计时用 `TPML.Core`（ScopedTimer/LogManager）；无外置散落持久化（仅 ModSetting setting.json，符合"跨世界全局偏好"约定）。

## 总体评价

代码整体质量**中上**。重构后的结构清晰（扫描/索引/面板/标记四层分离），"快照发布 + 主线程队列 + 视口预裁剪 + 输入吞咽恢复"等关键设计都有明确意图且大部分与原版行为逐项对齐，规范遵守情况好（零反射、零旧日志、无 RenderTarget 风险面）。

共性风险集中在两处：

1. **世界生命周期意识不足**：所有扫描结果、索引、搜索命中集都是静态且"永久保留"，但模组没有利用框架提供的离开世界钩子做清理，配合 `_isScanning` 去抖这一"丢弃请求"式实现，跨世界场景构成了本报告唯一的 P1 与最主要的两条 P2。建议引入"扫描代次/世界标识"并在离开世界时统一失效缓存，可同时消除 P1-1、P2-1。
2. **小地图模式未与原版绘制变换完全对齐**：全屏/悬浮地图的坐标公式经验证精确一致，唯独 mapStyle==1 缺少 UIScale/MapScale/边缘 clamp 三个修正，属于"三种地图形态统一"目标的实际缺口，建议实机在 UIScale=1.1+ 与世界边缘两个场景各核对一次。

其余为性能细节（tooltip 延迟构建收益最大）与可维护性清理（6 个孤儿文件、文档表述修订）。
