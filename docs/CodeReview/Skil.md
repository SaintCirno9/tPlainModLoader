# Skil 代码审查报告

- 审查人：SaintCirno9（AI 辅助审查）；日期：2026-08-29
- 审查范围：`tPlainModLoader/Mods/Skil/`（排除 bin/、obj/），共 41 个 .cs 文件 + csproj/info.json/loadConfig.json，约 4600 行
- 审查方式：只读人工通读全部源码；用 `rg` 只读核对 tContentPatch（PatchPlayer/PatchMain/ModSetting/UI 基类、Hook 点）、CommandHelp（CommandValue/CommandInt）与 GameSource 反编译原版源码（NewProjectile/Kill/timeLeft/ParticleOrchestraType/VisualizeChestTransfer/BuffID 等）语义
- 严重度定义：P0=崩溃/存档损坏/数据丢失；P1=功能错误/逻辑 bug/确定线程安全问题/内存泄漏；P2=边界条件/性能/罕见路径/兼容隐患/规范违例；P3=轻微质量问题

## 问题汇总表

> 状态（2026-08-31）：**已作废** 机制已不存在；**已落地** 当前代码已改掉原缺陷模式；**仍有效** 对照当前代码仍成立且未改；**未复核** 未对照当前树逐条核验。正文 `file:line` 仍是审查快照。

| 编号 | 严重度 | 位置 | 标题 | 状态 |
|---|---|---|---|---|
| S-01 | P1 | Content/Utils.cs:162-197 | aimAdvance 预瞄用"到原点距离差"代替两点距离，预瞄功能严重失准 | 已落地 |
| S-02 | P1 | Content/action_skil12.cs:68-70 | 玩家死亡/失活时重置被同帧覆盖，死亡期间持续生成伤害射弹 | 已落地 |
| S-03 | P1 | Utils/BindUIAVal.cs:24-30 | 设置页每次打开重建 UI 并向静态 GetSetReset 追加订阅，委托累积导致 UI 树内存泄漏 | 已落地 |
| S-04 | P2 | Content/action_skil13.cs:52 | 死亡/失活分支调用 false 后缺 return，死亡点击仍可触发技能 | 已落地 |
| S-05 | P2 | Content/action_skil1.cs:88 | Count.val=0 时除零得 Infinity→NaN，射弹坐标被写坏 | 已落地 |
| S-06 | P2 | Content/action_skil8.cs:49,115-133,195-203 | 法阵近乎无 CD 连发、长按大量占用射弹池；关闭技能不清理已生成法阵射弹 | 未复核 |
| S-07 | P2 | Content/action_skil8.cs:613-657 | type2 分裂雷旧射弹未 Kill，残留在场且重复造成伤害 | 未复核 |
| S-08 | P3 | Content/skil15/skil15_4.cs:81-101、skil15_2.cs:29-30 | 传送落点无 solid 检查，玩家可被置入实心方块 | 未复核 |
| S-09 | P2 | ModLinkage/ModQuickSetting.cs:26-33,61-66 | 反射调用外部模组方法，类型/方法名硬编码，加载顺序与版本兼容隐患（规范边界） | 未复核 |
| S-10 | P2 | Content/action_skil14.cs:45-93、skil15/skil15_3.cs:30-58、skil15_2.cs:23-31 | 死亡状态无检查：死亡期间仍可触发猛冲/砸锤/被锤子瞬移 | 未复核 |
| S-11 | P2 | Content/action_skil1.cs:97、action_skil4.cs:225、action_skil6.cs:97、action_skil12.cs:208 | 每帧对每个射弹 SendData(27)，多人游戏网络流量浪费 | 未复核 |
| S-12 | P3 | Content/skil15/skil15.cs:13,36-38 | IsGoHome 数组长度 Main.projectile.Length-1，漏掉最后一个射弹槽位 | 未复核 |
| S-13 | P3 | Content/action_skil11.cs:103-107 | skil11_attack_cd 恒为 0，CD 逻辑为死代码 | 未复核 |
| S-14 | P3 | Content/action_skil10.cs:68,75；skil15/skil15_4.cs:146 | (ParticleOrchestraType)25 语义存疑；(int)MathHelper.TwoPi 截断为 6，角度非全圆 | 未复核 |
| S-15 | P3 | Content/action_skil14.cs:71,98 | 用 BuffID.10(Invisibility) 做标记，关闭技能时 ClearBuff 会误清玩家自身隐身 buff | 未复核 |
| S-16 | P3 | Content/action_skil8.cs:675 | type2 雷伤害硬编码 700，不吃 SkilListControl1.damage 配置 | 未复核 |
| S-17 | P3 | Content/Utils.cs:21-33,63-72 | CDTime/cdTime 以 ms 计、每调用固定减 16ms，cd_max<16 时退化为 1-2 tick，语义易误用 | 未复核 |
| S-18 | P3 | Content/action_skil6.cs:94-95 | p.Center==player.Center 时 Normalize 得 NaN（罕见边界） | 未复核 |
| S-19 | P3 | Content/action_skil5.cs:38-49,71 | shootName 初次变更前为 null，UI 悬停提示显示 "null"；GetSetReset setter 装箱比较（Utils/GetSetReset.cs:14-15）有轻微 GC 开销 | 未复核 |

计数：P0 = 0，P1 = 3，P2 = 7，P3 = 9（含 2026-08-30 复核调整）。

## 问题详情

### S-01 aimAdvance 预瞄用"到原点距离差"代替两点距离，预瞄功能严重失准
- 严重度：P1
- 位置：`Skil/Skil/Content/Utils.cs:162-197`（关键 166、176、182-188）
- 代码摘录：
```csharp
Vector2 targetP2 = targetP;
float len = 0;
float lenT = Math.Abs(position.Length() - targetP2.Length());   // ← 两向量"模长之差"，不是 position 与目标点的距离
for (int i = 0; i < 120; ++i)
{
    if (len < lenT)
    {
        len += velocity;              // 射弹每 tick 飞行距离
        targetP2 += targetV;          // 目标每 tick 位移
        lenT = Math.Abs(position.Length() - targetP2.Length());
    }
    else if (len > lenT - 5)
    {
        ...
        Vector2 targetP2_old = targetP2 -= targetV;  // ← targetP2_old 与 targetP2 赋值后恒为同值
        ...
        return gap < gap_old ? targetP2 : targetP2_old; // "择优"返回的两个值完全一样
    }
    ...
}
```
- 问题分析：预瞄的收敛判据应是 `Vector2.Distance(position, targetP2)`（射弹起点到预测点的距离），而代码用的是 `Math.Abs(position.Length() - targetP2.Length())`（两点各自到世界原点的模长之差），仅在 position 与目标同方位时碰巧近似。收敛后"回退一步比较取近点"的逻辑中 `targetP2_old = targetP2 -= targetV;` 使两变量同值，比较与返回完全失效；`else` 分支（`len >= lenT && len <= lenT-5`）为不可达死代码。
- 影响：技能 2（action_skil2.cs:77-95）、技能 8（action_skil8.cs:220-246）、技能 9（action_skil9.cs:104-125）在开启"预瞄"后瞄准点系统性偏离，功能基本无效；未开启时行为正常，故日常不易察觉。
- 修复建议：将两处 `Math.Abs(position.Length() - targetP2.Length())` 改为 `Vector2.Distance(position, targetP2)`；回退分支改为保存上一步的预测点再比较（`Vector2 targetP2_old = targetP2; targetP2 -= targetV;` 并用 old 计算对应距离）；删除不可达分支。

### S-02 玩家死亡/失活时重置被同帧覆盖，死亡期间持续生成伤害射弹（技能 12）
- 严重度：P1
- 位置：`Skil/Skil/Content/action_skil12.cs:65-92,130-189`（关键 68-70、139）
- 代码摘录：
```csharp
public static void a1_skil12(Player player)
{
    if (player == null) return;
    if (player.active == false || player.dead == true) a1_skil12_false(player);  // 无 return
    if (skil12_ps == null) skil12_ps = new List<Projectile>();   // 立即把刚清空的列表重建
    ...
    a1_skil12_update_proj(player);   // 死亡时照样重生 459 射弹
```
- 问题分析：`a1_skil12_false()` 杀掉全部射弹并置 `skil12_ps = null` 后函数没有返回，紧接着 `skil12_ps == null` 条件成立重建列表，`a1_skil12_update_proj` 发现所有槽位 `projExist == false` 又全部重新生成（`Projectile.NewProjectile(... 459, SkilListControl1.damage.val ...)`）。“死亡清场”在同一 tick 内被完全撤销，死亡/失活期间技能照常运转。
- 影响：死亡后尸体位置持续存在并补满一圈旋转伤害射弹；与同类技能（skil1/skil2/skil3/skil10 均为 `false(...); return;`）行为不一致，属明显逻辑疏漏。
- 修复建议：在该行之后补 `return;`（或改为 `if (...) { a1_skil12_false(player); return; }`）。

### S-03 设置页每次打开重建 UI 并向静态 GetSetReset 追加订阅，委托累积导致 UI 树内存泄漏
- 严重度：P1
- 位置：`Skil/Skil/Utils/BindUIAVal.cs:22-40`（关键 28-29）；消费点 `tContentPatch/Content/Menus/ModSet/UIModSet.cs:153-156`（每次 `SetItem` 调 `ms_this?.GetUI()` 前先 `RemoveAllChildren()`）
- 代码摘录（BindUIAVal.cs）：
```csharp
public static void Bind<T>(GetSetReset<T> gsr, IBindUIAVal<T> uv)
{
    uv.SetUIVal(gsr.val);
    uv.OnUIUpdate += v => gsr.val = v;
    gsr.OnValUpdate += v => uv.SetUIVal(v);   // ← 订阅挂在"静态" GetSetReset 上
}
```
- 问题分析：所有技能配置项（`skilN.Enable/Count/Range...`、`SkilListControl1.damage` 等）都是 static 的 `GetSetReset<T>`。`ModSetting.GetUI()`（SettingUI.cs、各 `UIItemTextBoxBind/UIItemSwitchBind/UITextBoxBind` 构造函数）每次被调用都会 new 全套控件并在构造中调用 `BindUIAVal.Bind`，向同一个静态实例的 `OnValUpdate` 追加一个绑定旧 UI 实例的委托（`uv.SetUIVal` 为实例方法委托，直接根住旧控件）。UIModSet 每次打开模组设置页、每次翻页（5 个技能列表页）都会重建，旧 UI 树被静态委托链持有，无法 GC。
- 影响：会话内每打开/翻动一次设置页泄漏一棵 UI 树；`gsr.val` 变更时还会对全部已分离的旧控件调用 `SetUIVal`（白做字符串赋值），订阅列表随时间无界增长。无崩溃风险，属确定性内存泄漏。
- 修复建议：三选一：控件销毁时退订（给 IBindUIAVal 加 Unbind/OnDispose）；或在 UIItem/UIItemMouseText 基类回调中统一移除；或将 Bind 改为弱事件/每次 GetUI 时先清空 `OnValUpdate`。注意 `ModQuickSetting.Loaded()` 那份 UI 是一次性注册，不受影响，修复时需保留。

### S-04 死亡/失活分支调用 false 后缺 return（技能 13）
- 严重度：P2
- 位置：`Skil/Skil/Content/action_skil13.cs:48-56`（关键 52）
- 代码摘录：
```csharp
if (player.active == false || player.dead == true) a1_skil13_false(player);  // 无 return
if (Sequence.val == null) Sequence.val = "200011";
if (skil13_spawning == false)
{
    if (Main.mouseLeft && player.mouseInterface == false) { ... skil13_spawning = true; }
```
- 问题分析：与 S-02 同型但后果较轻：重置后未返回，死亡状态下按住左键仍可重新进入生成序列（连招 射弹 932 等）。
- 影响：死亡期间可继续施放技能 13，清理逻辑形同虚设。
- 修复建议：补 `return;`。

### S-05 Count.val=0 时除零得 Infinity→NaN（技能 1）
- 严重度：P2
- 位置：`Skil/Skil/Content/action_skil1.cs:16,86-95`
- 代码摘录：
```csharp
public static GetSetReset<int> Count = new GetSetReset<int>(5, 5, GetSetReset.GetIntFunc(0, 64)); // 允许 0
...
float radians = MathHelper.TwoPi / Count.val;   // Count.val==0 → Infinity
float angle = radians * i;
Vector2 p = Vector2.UnitX.RotatedBy(angle) * Range.val;  // RotatedBy(Infinity) → NaN
skil1_ps[i].Center = p;
```
- 问题分析：`GetIntFunc(0, 64)` 下限为 0，通过指令（`skil1 count 0`）或 UI 输入即可设为 0；`TwoPi/0 = +Infinity`，`RotatedBy(±Infinity)` 产生 NaN 坐标并直接写入射弹 `Center`。碰撞/AI 对 NaN 行为未定义。
- 影响：设 0 后残留的环绕射弹坐标被写坏（通常表现为射弹消失/不再正常判定），直到自然到期或关闭技能被 Kill；不会崩溃。
- 修复建议：把钳制下限改为 1（`GetIntFunc(1, 64)`），或在计算前 `if (Count.val < 1) return;`。

### S-06 法阵近乎无 CD 连发、长按大量占用射弹池；关闭技能不清理已生成法阵射弹（技能 8）
- 严重度：P2
- 位置：`Skil/Skil/Content/action_skil8.cs:49,115-133,163-170,195-203`
- 代码摘录：
```csharp
private static CDTime skil8_cd = new CDTime(10);  // 10ms，每次 next() 减 16ms → 实际 CD ≈ 2 tick
...
if (skil8_spawning == false)
{
    if (Main.mouseLeft && player.mouseInterface == false && skil8_cd.Ok) { skil8_spawning = true; ... skil8_cd.resume(); }
...
public static void a1_skil8_false(Player player)
{
    skil8_spawning = false;
    skil8_ps.Clear();          // 仅清列表，法阵实体射弹不 Kill
    a1_skil8_type2_attack_update_ps.Clear();
}
```
- 问题分析：`CDTime(10)` 配合"next() 每次 -16ms"实现，完成一个法阵后约 2 帧即可再发；长按左键会以每秒约 20+ 个法阵（每个 21~41 发射弹）的速度生成。原版池满时走 `FindOldestProjectile()` 回收最旧射弹（Projectile.cs NewProjectileSetup，已核对），不会崩溃，但会挤占整池、覆盖正常射弹。`a1_skil8_false` 只清静态列表：中途关闭技能后，已生成的 876/443/45/967/712 等实体射弹留在场上，靠原生 `timeLeft=3600`（60s）自然消亡。
- 影响：性能与玩法层面（射弹池饱和、大量残留几乎静止的激光段）；无崩溃。
- 修复建议：增大 skil8_cd 或在生成完成时才 resume 的基础上加冷却帧；`a1_skil8_false` 改为 `foreach (var ps in skil8_ps) foreach (var p in ps) p?.Kill();` 后再 Clear。

### S-07 type2 分裂雷旧射弹未 Kill，残留在场且重复造成伤害（技能 8）
- 严重度：P2
- 位置：`Skil/Skil/Content/action_skil8.cs:612-657`（关键 644-657）
- 代码摘录：
```csharp
for (int i = 0; i < ps.Count; ++i)
{
    Projectile p = ps[i];
    Vector2 v = (p.Center - new Vector2(p.ai[0], p.ai[1])).RotatedBy(...);
    ...
    int id = Projectile.NewProjectile(null, p.Center, v, p.type, p.damage - 100, p.knockBack, player.whoAmI);
    ps[i] = Main.projectile[id];        // 列表槽位替换为“新雷”
    ps[i].localAI[2] = p.localAI[2] - 1;
    ps[i].tileCollide = false;          // ← 旧射弹 p 未 Kill，仍 active 且带原伤害
}
```
- 问题分析：分裂本意是"用新雷替换旧雷"，但旧雷只是从列表里被顶掉，本体仍 active（434 原生 timeLeft 3600）。每个逻辑雷在其 `localAI[2]=getRand(2,4)` 存续期内每 tick 分裂一次，最终留下约 2~4 发带 700/600/500/… 伤害的孤儿雷 + 最后一发也未 Kill（第一循环移除列表时同样不 Kill，仅补发 978）。孤儿雷飞行途中会真实命中敌人。
- 影响：单次施放的实际伤害倍增且不可控；场上射弹残留（视觉噪音与池占用）。
- 修复建议：替换前 `p.Kill()`（`Kill()` 对 inactive 幂等，已核对 Projectile.cs:71753）；第一循环移除槽位时同样 Kill。

### S-08 传送落点无 solid 检查，玩家可被置入实心方块
- 严重度：P3
- 位置：`Skil/Skil/Content/skil15/skil15_4.cs:81-101`；`skil15/skil15_2.cs:23-31`
- 代码摘录（skil15_4.AddY）：
```csharp
pos.Y += 15;
Point p = Terraria.Utils.ToTileCoordinates(pos);
player.fallStart = player.fallStart2 = p.Y;
player.Center = pos;                       // 先移动
if (WorldGen.InWorld(p.X, p.Y) == false ||
    Main.tile[p.X, p.Y]?.active() == true ||   // 后检测（且只测单点，不测玩家 hitbox）
    count > 120)
{
    return true;
}
```
- 代码摘录（skil15_2.Update）：
```csharp
localPlayer.Center = proj.Center;          // 直接瞬移到回旋锤位置，无落点 solid 检查
```
- 问题分析：猛冲先 `player.Center = pos` 再做命中检测，命中方块时玩家已进入方块内部（且仅检测一个坐标点，不检测玩家宽高范围）；随后仅设 `velocity = UnitY * -8` 上抛。原版对"玩家已在实心块内"没有可靠的自动脱困逻辑（原版 Rod of Discord 类传送都是先验证落点再移动），待确认实际卡死概率——若卡死需回忆药水/重进才能脱困。技能 14（action_skil14.cs:73-88）只做地图边界钳制、完全不做方块检查，若为"穿越地形"设计则属预期，但同样存在卡死路径。
- 影响：罕见路径下玩家卡入方块（软锁倾向），非崩溃。
- 修复建议：落点检测改为覆盖玩家 hitbox（`Collision.SolidCollision(pos - hitbox/2, width, height)`）；检测失败时沿反方向回退一步再判，确认最终 `player.Center` 不在实心块内。

> **【2026-08-30 复核】结论：调整（P2 → P3）。**嵌入实为"下半身部分嵌入"，头部未入块、无窒息风险：skil15_4 检测步进 15px 小于 16px 图格尺寸，中心点不会跳过任何图格行，停止时玩家中心刚进入第一个 active 图格，头部（中心上方 21px）仍处于此前已验证空闲的图格；窒息（buff 68，`lifeRegen -= 40`，Player.cs:19179-19185）仅在头部位于实心块内时施加，下半身嵌入不触发。原版横向行走、挖掘、回忆药水与原版无空间传送（`PlayerNoSpaceTeleport` → `TeleportHelpers.FindClosestTeleportSpotNoSpace`，Player.cs:6013-6030）等多条脱困路径可用——且原版 `Player.Teleport` 本体同样直接置 `position` 无 solid 检查（Player.cs:37696-37766），落点校验历来由调用方自行负责，"永久卡死软锁"不成立。skil15_2 的锤子落点因 Paladins Hammer 带 tileCollide 必然处于自由空间邻域，瞬移后至多产生同级部分嵌入；该功能为"向下猛冲撞地反弹"类作弊技能，非穿墙设计。

### S-09 反射调用外部模组方法，类型/方法名硬编码（规范边界/兼容隐患）
- 严重度：P2
- 位置：`Skil/Skil/ModLinkage/ModQuickSetting.cs:26-33,61-66`
- 代码摘录：
```csharp
tContentPatch.ModLoad.ModObject mo = mos.FirstOrDefault(i => i.config.key == "StaticTile.QuickSetting");
if (mo == null) return;
Type type = mo.assembly.GetType("QuickSetting.QuickSetting.QuickSetting");
if (type == null) return;
System.Reflection.MethodInfo mi = type.GetMethod("AddItem", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
if (mi == null) return;
...
foreach (UIElement ui in uis) mi.Invoke(null, new object[] { texture, text, ui });
```
- 问题分析：项目规范 §4.1 明确"严禁使用反射访问原版成员"，此处反射目标是**另一个模组**（QuickSetting）的静态方法，属规范灰色地带；但类型全名 `"QuickSetting.QuickSetting.QuickSetting"`、方法名 `"AddItem"`、模组 key `"StaticTile.QuickSetting"` 全部硬编码，且依赖 QuickSetting 先于 Skil 完成加载（`Loaded()` 时检索 ModObjects），任一变化即静默失效（连续 return 吞掉失败，无日志提示）。
- 影响：联动功能脆弱、失败无感知；跨模组反射与公共化强类型直连的项目方向相悖。
- 修复建议：为失败路径补日志（`LogManager.GetLogger("Skil").Warn(...)`）；若 QuickSetting 侧可控，改为暴露公共接口程序集/强类型引用，消除字符串反射。

### S-10 死亡状态无检查：死亡期间仍可触发猛冲/砸锤/被锤子瞬移
- 严重度：P2
- 位置：`Skil/Skil/Content/action_skil14.cs:45-93`；`skil15/skil15_3.cs:30-58`；`skil15/skil15_2.cs:23-31`
- 代码摘录（skil15_3.UpdatePostfix）：仅检查 `Enable/LocalPlayer/mouseInterface/mouseRight`，无 `This.dead` 检查即 `Projectile.NewProjectile(... PaladinsHammerFriendly ...)`；skil15_2 无 `localPlayer.dead` 检查即 `localPlayer.Center = proj.Center`；skil14 的 `a1_particleSkil1` 无 dead 检查即持续 `player.Center = spawnPos` 位移并 `AddBuff`。
- 问题分析：死亡玩家仍能触发位移/攻击技能（与 skil1/2/3/10 都有 dead 检查形成不一致）。
- 影响：尸体被反复传送/施法，表现异常；无崩溃。
- 修复建议：各入口统一补 `if (player.dead) { 对应 _false(player); return; }`。

### S-11 每帧对每个受控射弹 SendData(27)，多人游戏网络流量浪费
- 严重度：P2
- 位置：`action_skil1.cs:97`、`action_skil4.cs:225`、`action_skil6.cs:97`、`action_skil12.cs:208`（另 skil2/skil11 有节流版本）
- 代码摘录：
```csharp
for (int i = 0; i < skil1_ps.Count; ++i)
{
    ...
    skil1_ps[i].Center = p;
    NetMessage.SendData(27, -1, -1, null, skil1_ps[i].whoAmI);   // 每 tick 每射弹一条
}
```
- 问题分析：单机下 `Main.netMode==0` 时为近似空操作；多人（netMode==1）时每帧每射弹一条 MessageID.Projectile（27）同步包。技能 1/4/6/12 满配时同时维持数十发射弹，每秒数千条小包。另注意所有技能仅在 `Main.LocalPlayer` 上模拟（`if (This != Main.LocalPlayer) return;`），多人下其他客户端看到的是这些 SendData 驱动的" ghost "状态，表现本就不完整——属模组设计限制。
- 影响：多人带宽/CPU 浪费；单人无感知。
- 修复建议：节流（如每 5~10 tick 一条，参照 skil2 的 `% 60` 做法），或改用原生 `projectile.netUpdate = true` 让原版统一节流同步。

### S-12 IsGoHome 数组长度漏掉最后一个射弹槽位
- 严重度：P3
- 位置：`Skil/Skil/Content/skil15/skil15.cs:13,36-43`
- 代码摘录：
```csharp
private static readonly bool[] IsGoHome = new bool[Main.projectile.Length - 1];   // 999，应为 Length
...
for (int i = 0; i < IsGoHome.Length; ++i)
{
    Projectile proj = Main.projectile[i];   // 槽位 999 永不处理
```
- 问题分析：`Main.projectile.Length` 为 1000，`-1` 使最后一个槽位（whoAmI=999）的圣骑士锤不参与"回旋触发"逻辑。
- 影响：极小概率该槽位上的锤子无闪电/瞬移效果。
- 修复建议：去掉 `- 1`。

### S-13 skil11_attack_cd 恒为 0，CD 逻辑为死代码（技能 11）
- 严重度：P3
- 位置：`Skil/Skil/Content/action_skil11.cs:101-107`
- 代码摘录：
```csharp
if (skil11_attack_p == null)
{
    --skil11_attack_cd;
    if (skil11_attack_cd < 1 && (Utils.getRand(0, 60) == 0 || (Main.mouseLeft && ...)))
    {
        skil11_attack_cd = 0;    // 永远写 0，从未被设为正值
```
- 问题分析：`skil11_attack_cd` 只有 `--` 和 `= 0` 两个写法，条件 `< 1` 恒真，随机落雷频率实际只由 `getRand(0,60)==0` 与鼠标决定，"cd"字段无任何节流作用。
- 影响：仅代码意图与实现不符；若原意是两次落雷间隔，当前未生效。
- 修复建议：删除该字段，或落雷后赋真实间隔（如 `skil11_attack_cd = 60;`）。

### S-14 (ParticleOrchestraType)25 语义存疑；(int)MathHelper.TwoPi 截断为 6，角度非全圆
- 严重度：P3
- 位置：`Skil/Skil/Content/action_skil10.cs:68,75`；`skil15/skil15_4.cs:146`
- 代码摘录：
```csharp
ParticleOrchestrator.BroadcastOrRequestParticleSpawn((ParticleOrchestraType)25, ...);  // 1.4.5 枚举 25 = ShimmerArrow
...
v = v.RotatedBy(Utils.getRand(0, (int)MathHelper.TwoPi) + Utils.getRandFloat());       // (int)6.283=6 → 角度仅 0~6 rad
```
- 问题分析：已核对 1.4.5 反编译枚举（GameSource/Terraria/Terraria.GameContent.Drawing/ParticleOrchestraType.cs）：10=NightsEdge、14=TrueExcalibur（skil8 使用，正确）、25=ShimmerArrow、24=ItemTransfer、61=StormLightning、67=CattivaHit、32/33=ShimmerTownNPC(Send)。技能 10 想要"物品聚合"特效时，若本意是 24(ItemTransfer) 则差一；若是微光箭火花则正确——**待确认**。`(int)MathHelper.TwoPi` 截断为 6，随机角覆盖 0~6 rad（差 0.28 rad 即 ~16°），非完整圆周。
- 影响：视觉细节偏差，无功能性错误。
- 修复建议：改用具名枚举（`ParticleOrchestraType.ItemTransfer` 等）并确认意图；角度用 `MathHelper.TwoPi * Main.rand.NextFloat()`。

> **【2026-08-30 复核】结论：维持 P3（枚举 24/25 子点判误报解除）。**枚举核对（0 起）确认 `ItemTransfer=24`、`ShimmerArrow=25`；技能 10 的 state 1 同时做两件事——在聚合点广播 `(ParticleOrchestraType)25`，以及调用原版 `Chest.VisualizeChestTransfer`，而该原版方法内部已经广播 ItemTransfer(24)（Chest.cs:312-321），"物品飞行"特效已由后者完整提供。25 = ShimmerArrow 在 `PositionInWorld` 处生成彩虹色 `PrettySparkleParticle` 高光爆发（ParticleOrchestrator.cs:2605+），与"聚合点闪光"语义互补，属有意高光而非 24 笔误——若本意是 24 反而会与 VisualizeChestTransfer 重复且 MovementVector 为默认零向量，视觉上错误。TwoPi 截断属实、维持 P3：`getRand(0, (int)6.283)` = `Next(0,6)` ∈ 0..5，加 `getRandFloat()`（0..1）后角度仅覆盖 0..6.0 rad，缺失约 0.28 rad（~16°）楔形（Utils.cs:47-50 证实 `Next(min,max)` 上界不含）。

### S-15 用 BuffID.10(Invisibility) 做标记，关闭技能时 ClearBuff 会误清玩家自身隐身 buff
- 严重度：P3
- 位置：`Skil/Skil/Content/action_skil14.cs:71,94-100`
- 代码摘录：
```csharp
if (one) player.AddBuff(10, Len.val);          // 10 = Invisibility（已核对 BuffID）
...
public static void a1_particleSkil1_false(Player player)
{
    if (particleSkil1_lenCount > 0) player.ClearBuff(10);   // 可能误清其他来源的隐身
```
- 问题分析：猛冲期间加隐身做视觉标记，禁用技能时无条件清除。若隐身来自其他来源（模组/物品），会被一起清掉。
- 影响：罕见路径下误清 buff。
- 修复建议：记录 buff 剩余时间仅在自己添加时清除，或改用 buffKey/私有标记。

### S-16 type2 雷伤害硬编码 700，不吃全局伤害配置
- 严重度：P3
- 位置：`Skil/Skil/Content/action_skil8.cs:675`
- 代码摘录：
```csharp
int id = Projectile.NewProjectile(null, position, velocity, 434, 700, 1, player.whoAmI);
```
- 问题分析：其他技能均用 `SkilListControl1.damage.val`，type2 首发雷固定 700（后续分裂 -100 递减）。
- 影响：全局"技能伤害"设置对技能 8 法阵类型 2 的首发雷无效，配置不一致。
- 修复建议：改为 `SkilListControl1.damage.val`（保持后续 `-100` 递减逻辑）。

### S-17 CDTime/cdTime 以 ms 计、每调用固定减 16ms，语义易误用
- 严重度：P3
- 位置：`Skil/Skil/Content/Utils.cs:21-45,63-72`
- 代码摘录：
```csharp
public void next()
{
    if (cd > cd_max) cd = cd_max;
    if (cd > 0) { Ok = false; cd -= (int)(1000 / 60f); return; }   // 每次调用固定减 16ms
    cd = cd_max; Ok = true;
}
```
- 问题分析：cd 单位实为"毫秒（60fps 假设）"，`new CDTime(10)`（skil8）这类小于 16 的值实际只有 1~2 tick 冷却；不同技能对同一工具的"单位"理解不一（skil2 的 `CD.val=100` 实际 ~6 tick，UI 文案未说明单位）。
- 影响：非错误，但配置语义易误用，后续维护易踩坑。
- 修复建议：统一改为 tick 计数（`cd -= 1`）并在 UI 文案标注单位。

### S-18 p.Center==player.Center 时 Normalize 得 NaN（技能 6，罕见边界）
- 严重度：P3
- 位置：`Skil/Skil/Content/action_skil6.cs:90-95`
- 代码摘录：
```csharp
p.Center = player.MountedCenter;
p.Center += (player.MountedCenter.DirectionTo(skil6_ps_p[i]) * ...).RotatedBy(...);
p.velocity = p.Center - player.Center;
p.velocity.Normalize();      // p.Center == player.Center 时 → NaN
```
- 问题分析：仅当环绕点恰好与玩家中心重合（`skil6_ps_p[i]` 被移动向量叠加后与 Center 重合）时发生，概率极低。
- 影响：单帧 NaN 速度，下一帧即被重写，无实际危害。
- 修复建议：`if (p.velocity != Vector2.Zero) p.velocity.Normalize();`。

### S-19 shootName 初次变更前为 null；GetSetReset setter 装箱比较
- 严重度：P3
- 位置：`Skil/Skil/Content/action_skil5.cs:38-49,71`；`Skil/Skil/Utils/GetSetReset.cs:14-17`
- 代码摘录：
```csharp
type.OnUpdate += _ => type.MouseText = $"{shootName}<int>";   // shootName 初始为 null → 显示 “null<int>”
...
if (_val == null && value == null) return;
if (_val?.Equals(value) == true) return;                      // 值类型每次 set 装箱
```
- 问题分析：静态构造器里 `ShootId.OnValUpdate` 订阅发生在字段初始化之后，构造内的首次赋值不触发回调，`shootName` 保持 null；`GetSetReset.val` setter 对值类型走 `object.Equals` 装箱比较，技能 6/12 等每 tick 写 `proj.ai[1]`/Center 的热路径中凡经过 setter 均有轻微 GC 压力（多数直接赋值给射弹字段，不经过 setter，实际影响小）。
- 影响：UI 文案瑕疵 + 微小 GC 开销。
- 修复建议：订阅后手动补一次 `shootName` 初始化；热路径避免经过 GetSetReset setter（现无问题，留意即可）。

## 已核查、确认无问题的事项

- **玩家数据/Sidecar**：Skil 不读写任何角色/世界级持久化数据（无 `SavePlayer/LoadPlayer` 覆写、无直接文件 IO），技能配置全部为会话内静态内存，**不受 TPML Sidecar 非原子写入/同名角色交叉污染问题影响**；`LinkageSetting.json` 走 `ModSetting` 全局开关通道（Load→Save、ProcessExit/退世界 `SaveAllDirty`），属规范允许的路径。
- **Harmony**：Skil 自身无直接 Harmony patch，全部经 tContentPatch 的 `PatchPlayer.UpdatePrefix/UpdatePostfix`、`PatchMain.OnEnterWorld/DoUpdateInWorldPostfix` 基类挂钩（HarmonyPatch("Update") Prefix/Postfix 已核对 Patch_Player.cs/Patch_Main.cs）；异常被 `ForTry` 逐项捕获，不会击穿原版循环。
- **线程安全**：所有逻辑都在主线程（Player.Update / Main.Update / UI 回调）执行，无后台线程、无跨线程访问游戏状态。
- **嵌套 PatchMain 可被发现**：`skil4.enterWorld`、`skil15_4.enterWorld` 为私有嵌套类，已实测 `assembly.GetTypes()` 包含嵌套私有类且默认构造函数 IL 为 Public，`Activator.CreateInstance` 可正常实例化。
- **原版 API 语义**：`Projectile.Kill()` 对 inactive 幂等（Projectile.cs:71753 `if (!active) return;`）；`NewProjectile` 池满时 `FindOldestProjectile()` 回收，不会越界崩溃；`Chest.VisualizeChestTransfer(Vector2, Vector2, int, ItemTransferVisualizationSettings)`、`Projectile.GemStaffFeatures`、`NewProjectileModifier modifer`（Projectile.cs:11097 `modifer?.Invoke`）均为 1.4.5 原版存在的成员，调用签名正确。
- **规范其余项**：未使用反射访问原版成员（仅 S-09 的跨模组反射）；未引用已废弃旧日志（`tContentPatch.Utils.Log`/`DualWriter` 等零出现）；无特效资源（Texture2D 等需手动释放的资源，贴图均走 `Main.Assets.Request` 由资源管理器管理）。

## 总体评价

**代码质量印象**：Skil 是典型"技能效果堆叠"型娱乐模组，结构清晰（每个技能一个 `PatchPlayer` 子类 + 静态状态 + Command/UI 快速构建工具），静态状态机模式统一、入口有统一的 `This != Main.LocalPlayer` 门禁与 `false()` 清理路径，整体可读性尚可。主要短板是：① 状态清理的一致性差——skil12/13 的"死亡重置"被同帧覆盖、skil8 的清理只清列表不清实体，反映清理路径缺少统一约定；② 几何/数学工具函数（aimAdvance）缺少正确性验证，导致整个"预瞄"特性实际失效；③ 配置/特效细节（伤害硬编码、枚举裸转换、CD 单位）在多技能间不一致。

**共性风险**：
1. **静态可变状态遍布全局**——所有技能状态（含 CDTime、列表、游标）都是 static，依赖"仅 LocalPlayer 模拟"这一前提；一旦未来支持多人同场模拟或多名玩家，这些状态会立即互相污染，且无任何注释声明该约束。
2. **清理语义分散**——"关技能"有三种不同实现（Kill 全部/只清列表/什么都不做），建议抽出统一的 Reset 模式。
3. **UI 绑定与静态配置耦合**（S-03）是唯一确定的资源泄漏点，根源在于"静态配置 + 每次重建 UI + 双向委托绑定"的组合，建议在框架层（BindUIAVal）一次性解决，而不是逐个控件修补。
4. 本次审查未发现 P0 级问题：模组不触碰存档数据，崩溃面被 tContentPatch 的逐项异常捕获兜住。
