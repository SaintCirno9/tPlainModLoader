# FishingMachine & PixelArt 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）
- 日期：2026-08-29
- 审查方式：只读静态审查，未修改任何源码。钓鱼公式、消息协议等关键结论均对照反编译原版源码（`GameSource/Terraria`，1.4.4）逐条验证。

## 审查范围与规模

| 模组 | 位置 | 文件数 | 行数 |
| --- | --- | --- | --- |
| FishingMachine（自动钓鱼机） | `tPlainModLoader/Mods/FishingMachine/FishingMachine/` | 6 个 .cs | 2261 行 |
| PixelArt（像素画/图片转方块） | `tPlainModLoader/Mods/PixelArt/PixelArt/PixelArt/` | 35 个 .cs | 2198 行 |

排除 `bin/`、`obj/`。另查阅 `tPlainModLoader/tContentPatch`、`TPML.Content` 框架代码与 `GameSource/` 原版源码用于语义求证。

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
| --- | --- | --- | --- | --- |
| FM-1 | P1 | FishingMachineTile.cs:77、:83、:234-250 | 用原版铁砧瓦片（frame-important 2x1）冒充 2x2 机器，原版瓦片框架校验触发 KillTile → 被 Prefix 拦截转成 DestroyMachine，机器放置即自毁 | 已作废 |
| FM-2 | P2 | TEFishingMachine.cs:53、:310-321、:595-606 | 伪装玩家 `_biomePlayer` 从不更新：luck 恒 0（幸运机制失效）、cratePotion 恒 false、HasItem 恒 false（任务鱼无视玩家是否已拥有，可无限产出） | 未复核 |
| FM-3 | P2 | FishingMachineMod.cs:215-226、TEFishingMachine.cs:730-843 | 多人模式零同步：机器仅客户端本地模拟，自动存箱直改本地宝箱、LootAll 直改本地背包 → 物品复制/回档 | 未复核 |
| FM-4 | P3 | TEFishingMachine.cs:303-307、:359、:570-577 | 水质折算后 `fishingLevel` 可为 0 时 `150 / fishingLevel` 会除零；当前因数值下限不可达，但缺乏原版式防御 | 未复核 |
| FM-5 | P3 | TEFishingMachine.cs:698-725、:426-431 | AddItemToInventory 部分入库后仍返回 false：提示"渔获已丢失"与实际不符，且不消耗鱼饵 | 未复核 |
| FM-6 | P3 | FishingMachineTileManager.cs:237-249 | KillTile Prefix 未检查 `noItem`，`noItem=true` 的破坏路径也会掉落机器与全部仓内物品 | 未复核 |
| FM-7 | P3 | FishingMachineMod.cs:73-83 | UpdatePrefix 无 `Main.gameMenu`/`CanUpdateGameplay` 防护，仅依赖退出世界时 OnEnterWorldPrefix 清空兜底 | 未复核 |
| FM-8 | P3 | TEFishingMachine.cs:180-204 | FindNearbyWater 未找到水体时每帧全区域扫描（约 2.3 万瓦片/台/帧），无降频 | 未复核 |
| FM-9 | P3 | FishingMachineMod.cs:59-62、FishingMachineSave.cs:206-222 | 入口 Load 吞异常仅记日志；DeserializeItem catch-all 返回空物品，存档损坏时静默丢失装备 | 未复核 |
| PA-1 | P1 | PixelArt.cs:209-259、:227-230 | 后台线程（SwitchPath STA 线程 / Task.ContinueWith）直接调用 `Main.NewText`、写 `LoadPath.val` 触发 UI 元素更新，无主线程调度 | 已落地 |
| PA-2 | P2 | PixelArtUtils.cs:24-46 | 图片加载无尺寸上限（x86 2GB 地址空间下大图必 OOM）且逐像素 GetPixel 性能极差 | 已落地 |
| PA-3 | P2 | Get1.cs:37 | 最近色查找从索引 1 开始遍历，`cws[0]` 永不参与比较 → 颜色映射系统性偏差 | 已落地 |
| PA-4 | P2 | TileUtils.cs:35-49 | PlaceWall 的放置回调恒返回 true，WorldGen.PlaceWall/ReplaceWall 实际失败不可感知 → 失败像素被静默跳过成"缺块" | 未复核 |
| PA-5 | P2 | PixelArt.cs:262-319、:348-355、:371-394 | 后台加载任务与主线程状态机竞态：ClearPixelInfo 与任务内写 `pixelInfo`/`PixelInfoLoaded` 交错 → Draw 空引用窗口 | 未复核 |
| PA-7 | P3 | PixelArtControl.cs:125-137、PixelArt.cs:323-340 | StartSpaw 不校验是否已选定生成位置，未选位时默认在世界 (0,0) 生成 | 未复核 |
| PA-8 | P3 | PixelArt.cs:146 | 选位判定 `mouseLeft && !mouseLeftRelease`（按住帧而非点击帧），与"点击"直觉不符且点击事件未消费 | 未复核 |

> 复核剔除：PA-6——原报告算术错误，(32+4)*2+8=**80**（非 104），采样矩形完全落在合法墙变体 (72,36) 内部，无缝隙无越界；原版 `Tile.wallFrameX/wallFrameY` 均为 36 的倍数、每变体 32×32（Tile.cs:461,491），(80,44) 为该变体内缩 8px 的居中采样（见详情节复核标注）。

严重度统计：**P0 = 0；P1 = 2（FM-1、PA-1）；P2 = 6（FM-2、FM-3、PA-2、PA-3、PA-4、PA-5）；P3 = 8（FM-4 ~ FM-9、PA-7 ~ PA-8）**。共 16 条。（含 2026-08-30 复核调整）

---

## 问题详情（FishingMachine）

### FM-1 机器瓦片使用原版铁砧导致放置即被原版框架校验"拆毁"（KillTile 拦截链）

- 严重度：P1（核心功能完全不可用）
- 位置：`Mods/FishingMachine/FishingMachine/Content/Tiles/FishingMachineTile.cs:77`、`:83`、`:143-154`、`:234-250`

代码摘录（Place，将 2x2 瓦片全部置为 `TileID.Anvils` 且 frame 全 0）：

```csharp
for (int i = 0; i < 2; i++)
{
    for (int j = 0; j < 2; j++)
    {
        Tile t = Framing.GetTileSafely(x + i, y + j);
        t.active(true);
        t.type = TileID.Anvils;
        t.frameX = 0;
        t.frameY = 0;
    }
}
WorldGen.SquareTileFrame(x, y);
```

KillTile Prefix（拦截机器瓦片破坏并转为 DestroyMachine）：

```csharp
[HarmonyPrefix]
public static bool Prefix(int i, int j, bool fail, bool effectOnly, bool noItem)
{
    if (!fail && !effectOnly)
    {
        if (FishingMachineTileManager.GetMachineAt(i, j, out _, out Point16 origin))
        {
            FishingMachineTileManager.DestroyMachine(origin);
            return false;
        }
    }
    return true;
}
```

问题分析（已对照原版源码逐步验证）：

1. `TileID.Anvils == 16`（`GameSource/Terraria/Terraria.ID/TileID.cs:469`），且 `Main.tileFrameImportant[16] = true`（`GameSource/Terraria/Main.cs:7832`），即铁砧是 frame-important 瓦片。
2. 原版 `WorldGen.TileFrame` → `TileFrameImportant(i, j, 16, ...)` → 巨型 switch 中 `case 16: Check2x1(i, j, 16); return;`（`WorldGen.cs:86888-86893`，该 case 之前不存在其它 `case 16` 分支）。
3. `Check2x1`（`WorldGen.cs:47387`）要求同排右邻瓦片 `frameX == 左瓦片.frameX + 18` 且两瓦片下方为实心。机器的 2x2 瓦片 frameX 全为 0（0 != 0+18），下排又是铁砧瓦片（非实心）→ 两项校验全部失败 → `destroyObject = true; KillTile(num, y); KillTile(num+1, y)`。
4. `Place()` 末尾的 `WorldGen.SquareTileFrame(x, y)`（`WorldGen.cs` 对 3x3 区域逐格调用 `TileFrame`）会在**放置当帧**即对机器瓦片触发上述校验；任意相邻方块变化（挖方块、沙落、液体等）也会触发。
5. KillTile Prefix 不检查 `destroyObject`，对 `fail=false, effectOnly=false` 的原版多方块孤儿清理调用照单全收 → 转 `DestroyMachine` → 掉落机器本体与全部仓内物品、清除瓦片。

影响：机器在放置的瞬间（或首次相邻瓦片更新时）就会"自毁"为掉落物，自动钓鱼完全无法运行。`IsStructureIntact`（仅检查 `t.active()`，不校验瓦片类型）也无法防御此类破坏。

修复建议：
- 不要复用原版铁砧瓦片。TPML 生态下应注册自定义瓦片 ID（或至少改用原版未占用且 frame 布局可控的瓦片）；
- 若坚持复用铁砧，必须按原版 Check2x1 的要求摆放合法 2x1 组合（frameX 0/18），并重新设计机器外形与贴图；
- KillTile Prefix 至少应增加 `noItem` / `WorldGen.destroyObject` 语义判断，且 `IsStructureIntact`/`GetMachineAt` 应校验瓦片类型是否属于本机器。

### FM-2 伪装玩家 `_biomePlayer` 从不更新，钓鱼语义与原版出现多处偏差

- 严重度：P2
- 位置：`Mods/FishingMachine/FishingMachine/Content/Tiles/TEFishingMachine.cs:53`、`:310-321`、`:595-606`

代码摘录：

```csharp
private readonly Player _biomePlayer = new Player();
...
Player player = _biomePlayer;
if (player.luck < 0f) { ... }                // luck 恒为 0，分支永假
else if (Main.rand.NextFloat() < player.luck) { ... }  // 永假
...
if (!player.HasItem(quest))                  // 空背包恒 false → questFish 恒被设置
{
    fisher.questFish = quest;
}
```

问题分析：`RefreshBiome()` 只设置 `width/height/position` 并调用 `UpdateBiomes()`，从未调用 `UpdateLuck()` 等，因此：

- `luck` 恒为 0 → 原版幸运/霉运对渔获等级的 ±10%~30% 修正完全失效（原版 `Projectile.TryBuildFishingContext` 使用真实玩家 `player.luck`，`GameSource/Terraria/Projectile.cs:20785-20800`）；
- `cratePotion` 恒 false → 宝匣掉率永远不含宝匣药水加成（原版 `FishingCheck_RollDropLevels` 的 `num6 += 15` 分支永不生效）；
- 原版 `FishingCheck_ProbeForQuestFish`（`Projectile.cs:20862-20874`）在玩家 `HasItem(questFish)`、无渔夫 NPC、或当日任务已完成时取消任务鱼；机器的空背包玩家使 `HasItem` 恒 false → 只要渔夫在场且任务未交，机器可无限产出任务鱼，即便玩家背包/猪猪罐中已有一只。

影响：渔获分布与原版不一致；任务鱼刷取绕过原版"每日一只"约束。若为有意设计，建议注释显式声明；否则应基于 `Main.LocalPlayer` 的幸运/库存判定。

### FM-3 多人模式下机器与宝箱状态零同步

- 严重度：P2（TPML 面向单人，多人属兼容隐患，但后果包含物品复制）
- 位置：`Mods/FishingMachine/FishingMachine/FishingMachineMod.cs:215-226`；`TEFishingMachine.cs:730-843`；`FishingMachineTileManager.cs:64-86`

代码摘录（AutoDepositManipulation 直接修改本地 `Main.chest`，无任何 NetMessage）：

```csharp
Chest chest = Main.chest[chestIndex];
...
cItem.stack += add;
fish[i].stack -= add;
...
chest.item[j] = fish[i].Clone();
```

问题分析：`FishingMachineTileManager.ActiveEntities` 与机器的全部模拟（咬钩、渔获、自动存箱、LootAll）都只在客户端本地进行。`Place()` 仅通过 `SendTileSquare` 同步了 2x2 瓦片外形；宝箱内容与玩家背包变更没有走原版 `MessageID.SyncEquipment`（5）或宝箱物品消息。多人下每个客户端各自模拟各自得渔获、`SaveMachines` 各端各写一份侧车存档，重启后必然出现物品复制或回档。

影响：多人场景下物品复制与存档不一致；单人不受影响。

修复建议：模组入口检测 `Main.netMode != 0` 时禁用并提示，或补齐物品流转的服务端同步（TPMLBridge 已有主线程队列与网络工具可复用）。

### FM-4 `150 / fishingLevel` 除零边界缺防御

- 严重度：P3（当前数值下限不可达，但无防御且与原版不一致）
- 位置：`Mods/FishingMachine/FishingMachine/Content/Tiles/TEFishingMachine.cs:303-307`、`:359`、`:570-577`

代码摘录：

```csharp
if (quality < 1f)
{
    fisher.fishingLevel = (int)(fisher.fishingLevel * quality);   // 折算后可能为 0，且无再检查
}
...
FishingCheck_RollDropLevels(fisher.fishingLevel, player, ...);
...
int num = 150 / fishingLevel;                                     // fishingLevel == 0 → DivideByZeroException
```

问题分析：`GetFisher` 在 `if (fisher.fishingLevel <= 0) return fisher;`（TEFishingMachine.cs:294）之后才做水质折算与幸运折算，`FishingCheck_RollDropLevels` 再以折算后的 `fishingLevel` 做除法。按当前原版最低渔力组合（杆 5 + 饵 5，倍率下限约 0.72）折算后最小为 1，暂不可达；但该安全性完全依赖隐式数值下限。一旦后续接入真实玩家 luck（见 FM-2）或加入低渔力杆/饵，luck 惩罚 `(int)(fishingLevel * (0.9 - r*0.3))` 会把 1 变 0，触发 Update 主循环内未捕获的 `DivideByZeroException`（直接崩溃到游戏）。原版在 `fishingLevel == 0` 时提前 return（`Projectile.cs:20752-20754`）。

修复建议：折算后增加 `if (fisher.fishingLevel <= 0) return fisher;` 再调用 RollDropLevels。

### FM-5 AddItemToInventory 部分入库后返回 false，提示与实际不符

- 严重度：P3
- 位置：`Mods/FishingMachine/FishingMachine/Content/Tiles/TEFishingMachine.cs:698-725`、`:426-431`

代码摘录：

```csharp
for (int i = 0; i < fish.Length; i++) { /* 并入已有堆，stack 递减 */ }
for (int i = 0; i < fish.Length; i++)
{
    if (fish[i] == null || fish[i].IsAir)
    { /* 新槽放入剩余 stack */ return true; }
}
return false;   // 第一轮已并入一部分，仍返回 false
```

问题分析：当部分渔获已并入已有堆但剩余无处安放时返回 false，调用方报"战利品仓已满，本次渔获已丢失"并跳过 `TryConsumeBait()`。实际上前一部分已入仓，消息失真且本次渔获不耗饵。

修复建议：返回"部分成功"状态（如返回实际入库数），提示与耗饵随之调整。

### FM-6 KillTile Prefix 未检查 noItem

- 严重度：P3
- 位置：`Mods/FishingMachine/FishingMachine/Content/Tiles/FishingMachineTileManager.cs`（`FishingMachineTile.cs:237-249`）

问题分析：原版存在 `noItem=true` 的瓦片销毁路径（世界生成清理、部分多方块孤儿清理等）。Prefix 仅检查 `fail/effectOnly`，此类路径下也会 `DestroyMachine` 并掉落机器与全部仓内物品（原版语义应为无掉落销毁）。与 FM-1 叠加时还会把原版"孤儿清理"放大成"整机自毁掉落"。

修复建议：Prefix 增加 `noItem` 判断，并考虑检查 `WorldGen.destroyObject`。

### FM-7 UpdatePrefix 缺少主菜单/游戏内状态防护

- 严重度：P3
- 位置：`Mods/FishingMachine/FishingMachine/FishingMachineMod.cs:73-83`

代码摘录：

```csharp
public override void UpdatePrefix(GameTime gameTime)
{
    FishingMachineTileManager.UpdateAll();      // 无 gameMenu / CanUpdateGameplay 判断
    if (!_texturesLoaded && Main.instance?.GraphicsDevice != null) { ... }
}
```

问题分析：`PatchMain.UpdatePrefix` 挂在 `Main.Update` 上，主菜单也会每帧调用。目前依赖框架在"离开世界"时回调 `OnEnterWorldPrefix → ClearAll()` 兜底（框架在状态翻转同帧先触发 OnEnterWorldPrefix 再广播 UpdatePrefix，时序上恰好安全），但这属于脆弱的隐式耦合：若 `CanUpdateGameplay` 状态翻转出现异常路径（或未来框架调整回调时机），机器会在主菜单继续结算（含 `NPC.NewNPC`、掉落物生成、音效）。对比 PixelArt 使用 `DoUpdateInWorldPrefix`（框架在 `Main.DoUpdateInWorld` 中调用，天然仅世界内生效），写法更安全。

修复建议：`UpdateAll` 前加 `if (Main.gameMenu || !Main.CanUpdateGameplay) return;`。

### FM-8 FindNearbyWater 无水体时每帧全区域扫描

- 严重度：P3（性能）
- 位置：`Mods/FishingMachine/FishingMachine/Content/Tiles/TEFishingMachine.cs:180-204`

代码摘录：

```csharp
for (int r = 1; r <= 20; r++)
{
    for (int x = originX - r; x <= originX + r; x++)
    {
        for (int y = originY - r; y <= originY + r; y++)
        { ... }   // 逐层全方形重复扫描，总计约 2.3 万瓦片
    }
}
```

问题分析：机器周围没有水时，`Update()` 每 tick 都调用 `FindNearbyWater()`（无失败降频），每台机器每帧约 2.3 万次瓦片访问与 `WorldGen.SolidTile` 判定；数十台机器叠加会成为热路径。另外环形搜索以"逐层全方形"实现，同一瓦片会被重复检查。

修复建议：失败后设置 60~120 tick 冷却再重试；或记录候选水体，仅在 `locatePoint` 失效时重扫。

### FM-9 Load/Deserialize 吞异常，存档损坏静默丢装备

- 严重度：P3
- 位置：`Mods/FishingMachine/FishingMachine/FishingMachineMod.cs:59-62`；`FishingMachineSave.cs:206-222`

代码摘录：

```csharp
catch (Exception ex)
{
    Logger.Error("FishingMachine 载入失败", ex);   // 之后模组继续以半初始化状态运行，无用户提示
}
...
catch
{
    return new Item();    // DeserializeItem：任何异常 → 返回空物品，杆/饵/饰品静默丢失
}
```

问题分析：入口 `Load` 失败只写日志，Harmony 补丁是否已挂上不明，后续运行行为不可预期；`DeserializeItem` 对 `SetDefaults/Prefix` 的任何异常一律吞掉并返回空物品，玩家侧表现为"机器里的钓竿不见了"而无任何线索。日志本身符合 TPML 规范（`LogManager`），但缺少用户可见提示。

修复建议：Load 失败时禁用对应功能并提示；DeserializeItem 失败时记录具体物品 Type 日志。

---

## 问题详情（PixelArt）

### PA-1 后台线程直接调用 Main.NewText / 触发 UI 更新（确定的线程安全违规）

- 严重度：P1
- 位置：`Mods/PixelArt/PixelArt/PixelArt/Content/PixelArt.cs:209-259`、`:227-230`

代码摘录（SwitchPath 的 STA 后台线程中直接操作游戏状态与 UI）：

```csharp
Thread t = new Thread(() =>
{
    try
    {
        string path = Utils1.Utils.GetFileName();
        if (path == null) { Main.NewText("取消选择"); return; }   // 后台线程
        LoadPath.val = path;                                      // 触发 UI 绑定 SetUIVal → UITextBoxBind.Text = ...
        Main.NewText($"位置:{LoadPath.val}");                     // 后台线程
        fun?.Invoke();                                            // 继续在后台线程执行 CtlLoadPixelInfo 等
    }
    ...
});
...
_ = LoadPixelInfoAsync(gcw).ContinueWith(t =>
{
    ...
    Main.NewText($"{t.Result}");          // ContinueWith 无调度器 → 线程池线程
});
```

问题分析：`Main.NewText` 内部是 `chatMonitor.NewText(...)` + `SoundEngine.PlaySound`（`GameSource/Terraria/Main.cs`），聊天消息列表由主线程在更新/渲染中消费，后台线程并发写入存在撕裂/遍历时修改集合的崩溃窗口；`LoadPath.val = path` 经 `BindUIAVal.Bind`（BindUIAVal.cs:24-30）联动 `uv.SetUIVal(v) → Text = ...`，在非主线程修改 `UITextBox`（UIElement）状态，与 `ui.Update/Draw` 并发。这违反"涉及游戏状态/UI 的操作必须主线程执行"的项目铁律。此外后台线程链路还会调用 `ClearPixelInfo()` 等主线程状态接口（见 PA-5）。

影响：偶发聊天列表/UI 状态损坏甚至崩溃，难以复现定位。

修复建议：线程内只取结果，回到主线程后再 `Main.NewText`、赋值 `LoadPath.val`、调用 `CtlLoadPixelInfo`（可经 `MainThreadQueue.EnqueueAsync`）。

### PA-2 图片加载无尺寸上限 + GetPixel 性能问题（x86 必 OOM 路径）

- 严重度：P2
- 位置：`Mods/PixelArt/PixelArt/PixelArt/Content/PixelArtUtils.cs:24-46`

代码摘录：

```csharp
using (System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap(filePath))
{
    width = bitmap.Width;
    height = bitmap.Height;
    for (int y = 0; y < height; ++y)
    {
        for (int x = 0; x < width; ++x)
        {
            System.Drawing.Color c = bitmap.GetPixel(x, y);
            PixelInfo pi = null;
            if (c.A == byte.MaxValue) { ... pi = new PixelInfo(color, x, y); }
            pixelInfos.Add(pi);
        }
    }
}
```

问题分析：Terraria.exe 为 x86（32 位，约 2GB 可用地址空间）。每个 `PixelInfo` 是堆对象（Color 16B + x/y/item/wall/paint + 对象头，约 48B），List 另需 8B/引用。4096x4096 图即约 1600 万对象、900MB 级内存，大概率 `OutOfMemoryException`；更大的图片直接耗尽地址空间。异常虽被上层 catch 显示"加载失败"，但 GDI+ 大位图分配失败本身可能连带进程不稳定。同时 `Bitmap.GetPixel` 是逐像素慢调用，100 万像素需数十秒（应使用 `LockBits`/`BitmapData` 一次拷贝后遍历）。加载中无进度提示。

修复建议：加载前校验 `width * height` 上限（例如 ≤ 512x512 或按世界尺寸约束）；改用 LockBits 批量读取；显示加载进度。

### PA-3 Get1 最近色查找跳过 `cws[0]`

- 严重度：P2
- 位置：`Mods/PixelArt/PixelArt/PixelArt/Content/ColorToWall/Get1.cs:37-54`

代码摘录：

```csharp
private ColorWall LookupColorSimilarWallItem(Color color)
{
    int difference = -1;
    ColorWall? cw = null;
    for (int i = 1; i < cws.Count; ++i)      // 从 1 开始，cws[0] 永不参与比较
    {
        int s = ColorDifference(color, cws[i].color);
        ...
    }
    if (cw == null) return cws[0];           // 仅当列表只有 1 个元素才会走到这里
    return cw.Value;
}
```

问题分析：循环下界应为 0。当 `cws[0]` 恰好是某像素的最优匹配时，会返回一个次优色（差值更大）。"普通"（LoadType=0）加载模式全部走此路径，导致成画颜色与原图存在可感知的系统性偏差，且同样输入两次生成结果一致（稳定地错）。

修复建议：`for (int i = 0; ...)`。

### PA-4 PlaceWall 放置失败不可感知，失败像素静默丢失

- 严重度：P2
- 位置：`Mods/PixelArt/PixelArt/PixelArt/Content/Utils/TileUtils.cs:35-49`；`Content/PixelArt.cs:159-187`

代码摘录：

```csharp
return ActionSetItem(player, item, setItem, () =>
{
    if (replace)
    {
        WorldGen.ReplaceWall(x, y, wall);
        ...
    }
    else
    {
        WorldGen.PlaceWall(x, y, wall, true);
        ...
    }
    return true;                      // 无条件返回 true，忽略 WorldGen 的实际结果
});
```

问题分析：`WorldGen.PlaceWall/ReplaceWall` 均返回 bool 表示成败，被忽略。`Update_spaw_Place` 以"PlaceWall 返回 false（失败）"作为继续重试/推进的依据（`return !PlaceWall(...)`），由于恒真，失败像素（如背后有实心方块、环境限制）被当作已放置跳过 → 成画出现无提示的缺块，且 `Update_spaw` 的"失败后继续尝试后续像素"的 2000 次循环语义失效。同时每次 `Update_spaw` 实际只放置 1 个像素，SpawSpeed=1 时 512x512 图需约 73 分钟，配合失败静默很难排查。

修复建议：透传 `WorldGen.PlaceWall/ReplaceWall` 的返回值；对最终失败像素计数并在完成后汇报。

### PA-5 加载任务与主线程状态竞态（PixelInfoLoaded / pixelInfo 交错）

- 严重度：P2
- 位置：`Mods/PixelArt/PixelArt/PixelArt/Content/PixelArt.cs:262-319`、`:348-355`、`:371-394`

代码摘录（后台任务内直接写主线程消费的静态状态）：

```csharp
return await Task<string>.Factory.StartNew((token) =>
{
    try
    {
        List<PixelInfo> v = LoadImgToPixelInfo(...);
        ...
        pixelInfo = v;               // 后台线程写
        PixelInfoLoading = false;
        PixelInfoLoaded = true;      // 后台线程写
        ...
    }
    catch (Exception ex)
    {
        PixelInfoLoading = false;    // 后台线程写
        ...
    }
}, pixelInfoLoad_cts.Token);
```

问题分析：主线程可在加载期间调用 `Close()/InitPixelArt()/ClearPixelInfo()`（如切换"加载时使用油漆"开关会 `InitPixelArt → Close → ClearPixelInfo`）。若清除发生在后台任务 `pixelInfo = v` 与 `PixelInfoLoaded = true` 之间，主线程会在 `pixelInfo == null` 时看到 `PixelInfoLoaded == true`，随后 `DrawWall → GetIntersectsTile(rect1, rect2, pixelInfo=null)` 内 `pis.IndexInRange(index)` 直接 NRE（Draw 异常会打断当帧渲染层）。同理，`InitPixelArt` 重建 `gcw` 后，在途任务仍持有旧 gcw 并继续写 `pixelInfo`，可能残留已被"关闭"的数据。标志位无 volatile、无锁，仅靠 x86 强内存序掩盖。

修复建议：所有状态落定（pixelInfo/PixelInfoLoaded/PixelInfoLoading）统一回主线程提交（TPMLBridge 主线程队列），或给状态机加简单互斥。

### PA-6 【已复核剔除·误报】DrawWall 预览源矩形与原版墙体贴图布局不符（待确认）

- 严重度：P3
- 位置：`Mods/PixelArt/PixelArt/PixelArt/Content/PixelArt.cs:391`

代码摘录：

```csharp
Rectangle src = new Rectangle((32 + 4) * 2 + 8, (32 + 4) * 1 + 8, 16, 16);   // = (104, 44, 16, 16)
Main.spriteBatch.Draw(asset.Value, pos, src, Color.White * 0.5f);
```

问题分析：原版墙体绘制使用 `sourceRectangle = new Rectangle(tile.wallFrameX(), tile.wallFrameY() + Main.wallFrame[wall] * 180, 32, 32)`（`GameSource/Terraria/Terraria.GameContent.Drawing/WallDrawing.cs:76,104-105`），基础变体为 32x32、水平步进 36。`(104, 44)` 落在第 3 列（72..104）末尾与第 4 列（108..）之间的缝隙附近，且只采 16x16，既不在变体基准点，也不足 32x32 完整块，绘制结果很可能是墙体变体的边缘碎片，或（对部分 46x46 老式墙贴图）完全越界不绘制。属预览视觉问题，不影响实际生成。不确定点：未逐墙核对贴图实际尺寸，标记为待确认。

修复建议：采样 `(36 * 2, 0, 32, 32)` 一类的标准基准块，并按 `wallFrameX/Y` 规则对齐。

> **【2026-08-30 复核】结论：误报，整条剔除。**原报告算术错误：`(32+4)*2+8 = 36*2+8 = 72+8 = 80`（非 104），实际源矩形为 `(80, 44, 16, 16)`；原版墙体布局中 `Tile.wallFrameX/wallFrameY` 存储值均为 36 的倍数（Tile.cs:461,491 的 `bTileHeader2 = ... | ((wallFrameX / 36) & 0xF)`，Y 同理），每变体 32×32，随机变体行走 `Main.wallFrame[wall] * 180`（WallDrawing.cs:119-126）。该矩形完整落在合法墙变体起点 `(72, 36)` 的 32×32 范围（x: 72..104，y: 36..68）内部，是该变体的居中 16×16 内采样（内缩 8px）——无缝隙、无越界、无错误变体；越界亦不可能，原版自身最大采样到 `wallFrameX=108..140`、`wallFrameY=144+wallFrame*180`，凡能被原版正常绘制的墙贴图必然覆盖 `(80,44,16,16)`。

### PA-7 StartSpaw 未校验生成位置已选定

- 严重度：P3
- 位置：`Mods/PixelArt/PixelArt/PixelArt/Content/PixelArtControl.cs:125-137`；`Content/PixelArt.cs:323-340`

代码摘录：

```csharp
public static void CtlStartSpaw()
{
    if (NoControl()) return;
    if (foo(PixelInfoLoading == true, ...)) return;
    if (foo(PixelInfoLoaded == false, ...)) return;
    if (foo(SpawPosSelecting == true, ...)) return;
    if (foo(SpawIng == true, ...)) return;
    Main.NewText("开始生成");
    StartSpaw();     // spawPos 未选择时为 Point16.Zero（世界 0,0）
}
```

问题分析：`spawPos` 初始为 `Point16.Zero`，用户跳过"生成位置"直接点"生成"会从世界左上角 (0,0) 开始铺墙（超出世界的部分仅提示跳过）。缺少"尚未选定位置"的前置校验与提示。

修复建议：增加 `spawPosSet` 标志（选位成功才置位），未设置时提示"请先设置生成位置"。

### PA-8 选位交互使用"按住帧"而非"点击帧"

- 严重度：P3
- 位置：`Mods/PixelArt/PixelArt/PixelArt/Content/PixelArt.cs:146`

代码摘录：

```csharp
if (Main.mouseLeft == true && Main.mouseLeftRelease == false && player.mouseInterface == false)
{
    SpawPosSelecting = false;
    CombatText.NewText(..., $"在{spawPos.X}, {spawPos.Y}生成", true, false);
}
```

问题分析：原版语义中 `mouseLeftRelease=true` 出现在点击帧（按下当帧）与松开状态（对照 `GameSource/Terraria/Main.cs:52750-52760`：按住时置 false）。因此该条件命中的是"按住后的第 2 帧起"，点击瞬间反而不生效；且触发后未消费本次点击（未置 `Main.mouseLeftRelease = false`），该次点击还会继续传入原版瓦片交互（挖矿/放置等）。FishingMachine 的同类交互（`mouseLeft && mouseLeftRelease` + 消费标志，FishingMachineMod.cs:171-196）才是标准模式。

修复建议：改为 `Main.mouseLeft && Main.mouseLeftRelease` 并消费释放标志。

---

## 验证为正确的易疑点（供复核参考）

以下写法初看可疑，已对照原版源码确认无误：

1. **蜂蜜水域 1.5 倍计数**（TEFishingMachine.cs:251-254）与原版 `GetFishingPondState` 的 `numWaters * 1.5` 一致（`Projectile.cs:21727-21730`）。
2. **咬钩率 `(fishingLevel + 75) / 2`、junk 三重判定、dropLevel 公式、heightLevel/atmo/waterNeededToFish、月相与时段倍率**（TEFishingMachine.cs:140-149、:296-361、:477-497、:570-593）与原版 `Projectile.FishingCheck`/`Player.Fishing_GetPowerMultiplier` 完全一致。
3. **PixelArt 手写网络消息**（ClientSendToServer.cs）：`SyncEquipment(5)` 的 wire 格式（byte plr / short slot / short stack / byte prefix / short type / BitsByte）与原版 `NetMessage.cs` case 5 一致；`TileManipulation(17)` 的子命令 3（PlaceWall）与 22（ReplaceWall）均有对应服务端处理（`MessageBuffer.cs:1181`、`:1269`）；`PlayerControls(13)` 四个 BitsByte 结构与原版一致（仅少写 controlDash 等非关键位）。
4. **UI 槽位使用 `ItemSlot.Draw` context=14（ChatItem）**：原版 `PickItemMovementAction` 对该上下文返回 -1，不会与自写的交换逻辑双重处理。
5. **FishingMachineSave 使用 `SidecarSaveManager` 伴随存档**，符合 TPML 持久化规范；未发现反射访问原版成员（ModQuickButton 的反射目标是可选联动的外部模组 QuickButton，不属于"原版成员"违例，但失败静默，建议留日志）；未使用已废弃旧日志（FishingMachine 使用 `TPML.Core.Logging`）。

## 其他次要观察（不计入问题编号）

- `TEFishingMachine.Update` 中"仓内 Bass 数量越多钓鱼越快（最多 +5 速度）"（TEFishingMachine.cs:152-154、:867-878）为自定义正反馈机制，若非有意设计建议移除；`CountBassStack` 每帧全仓扫描可顺带优化。
- `FishingMachinePatchMain.LoadEmbeddedTextures` 加载的 `Texture2D` 从不 Dispose（一次性生命周期资源，影响极小）。
- `PixelArtControl.OnUnload : Mod` 从未注册，属死代码；Get2 的早停启发式（`bestDist2 <= cellSize² * 3`，Get2.cs:117-121）为"快速"模式的刻意取舍，非全局最近色；`Get2.Init` 不校验 `colors.Count == 0`（Get1 有校验），空调色板时 `Get` 会 `palette[-1]` 越界（原版世界不可能为空，仅提示）。
- `LinkageSetting.Load` 中 JSON 提供的 `List<bool>` 比配置项长时多余项被保留，无实际影响。
- PixelArt 首次进入世界时 `InitPixelArt` 会遍历全部 ItemID 并为每个墙面物品 × 32 种油漆构建映射色（约 2 万次 `GetMapTileXnaColor`），一次性主线程卡顿可接受但可考虑缓存。

## 总体评价

- **FishingMachine**：钓鱼核心公式的原版复刻质量很高（渔力倍率、水域判定、掉落分级、血月敌怪、任务鱼探测均逐条对齐原版），侧车存档与日志也符合 TPML 规范。但**瓦片承载方案是致命伤**：以原版铁砧（frame-important 2x1）冒充 2x2 机器，与自身 KillTile 拦截补丁形成"放置即自毁"的连锁（FM-1），必须在真实游戏内回归验证一次；多人同步完全缺失，建议先明确"仅单人"并做入口拦截。
- **PixelArt**：整体结构清晰（调色板抽象 Get1/Get2、UI 绑定、快速构建），网络消息手写格式与原版一致。主要风险集中在**线程纪律**：文件对话框线程与 Task.ContinueWith 直接触碰聊天/UI/共享静态状态，违反主线程铁律（PA-1、PA-5），在大图加载（OOM 与性能，PA-2）叠加下更易暴露；颜色映射与放置成败回传的两处小逻辑错误（PA-3、PA-4）会直接体现在成画质量上。
- **共性风险**：① 多处 catch-all 吞异常后静默继续（FM-9 等），故障被推迟到难以关联的表象；② 与原版多方块/瓦片框架机制耦合的地方缺少 `TileFrame`/`Check2x1` 级别的对抗验证；③ 后台任务与主线程共享状态的边界没有统一约定（PixelArt 尤甚）。建议两模组各做一次 GABS 实机回归（重点：FM-1 放置链路、PA 大图加载与取消加载）后再发布。
