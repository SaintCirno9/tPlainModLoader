# tModLoader 模组移植至 TPML 指南 (Track B)

本文档归纳将独立 tModLoader (tML) 模组移植到 **tPlainModLoader (TPML)** 原版轻量加载器生态的标准范式与核心避坑要点。
- **目标环境**：.NET Framework 4.7.2 (x86) / Terraria 官方原版；
- **核心定位**：强类型零反射、MonoMod 门面、原生 UI 图层与企业级轻量化。

---

## 1. 工程结构与 `.csproj` 模板

新建模组工程置于 `tPlainModLoader/Mods/<ModName>/<ModName>/`：
- **框架版本**：`<TargetFramework>net472</TargetFramework>`；
- **平台与 XNA**：引用 XNA GAC 程序集（`Microsoft.Xna.Framework`、`Game`、`Graphics`）；
- **核心依赖**：引用 `TPML.Content`、`TPML.Runtime` 与 `Terraria.exe`（`TerrariaHooks` 强类型门面已由根目录 `Directory.Build.props` 全局自动注入，无需手动添加；全量原版成员通过 `Krafs.Publicizer` 强类型直连，**严禁使用 `FieldInfo`/`MethodInfo` 反射**）；
- **自动部署**：配置 `DeployToGameDir` MSBuild Target，构建后自动输出至 `$(TerrariaDir)\tPlainModLoader\Mods\<ModName>`；
- **资源嵌入**：
  ```xml
  <ItemGroup>
    <EmbeddedResource Include="Assets\*.rawimg;Assets\*.png" />
    <EmbeddedResource Include="Localization\*.hjson" />
  </ItemGroup>
  ```

---

## 2. 生命周期与自动内容发现

- **模组主类**：继承 `TPML.Content.Mod`，可覆写 `Load()`、`Unload()`、`PostSetupContent()`；
- **内容子类**：继承 `ModPlayer`、`ModSystem`、`ModItem`，`TPML.Content.Engine.ContentHost` 在启动期会自动扫描程序集并自动实例化、注册并调用 `Load()`；
- **模组查找**：使用 `ModLoader.TryGetMod("ModName", out Mod mod)` 或 `ModContent.GetInstance<T>()`。

---

## 3. MonoMod HookGen 门面挂钩规范

- **统一门面**：使用 `TerrariaHooks` 提供的 `On_<Class>.<Method>` 与 `IL_<Class>.<Method>` 事件（完全对齐 tModLoader 1.4 官方 `HookGenTask` 规范，如 `On_Player.QuickHeal_GetItemToUse`）；
- **事件订阅范式**（直接 `using Terraria;` 即可无二义性直连）：
  ```csharp
  public override void Load()
  {
      On_Player.QuickHeal_GetItemToUse += PickLifeSlot;
  }
  private Item PickLifeSlot(On_Player.orig_QuickHeal_GetItemToUse orig, Player self)
  {
      if (HasCustomPotion(self)) return GetCustomPotion(self);
      return orig(self); // 调用原方法
  }
  ```
- **生命周期安全与自动回收**：推荐在 `Unload()` 中执行 `-=` 注销委托；同时 TPML 框架核心已对齐 tML 全局 `MonoModHooks` 自动追踪机制，在模组卸载或 `ContentHost.UnloadAll()` 时会自动对所有未解绑的 Detour 执行 `Undo()` 彻底回收防泄漏。

---

## 4. UI 界面与图层机制（核心避坑）

### 4.1 图层持久化复用与动态可见性
* **机制差异**：tML 每一帧都会重建图层列表；而原版 Terraria 的 `_gameInterfaceLayers` 列表在启动时仅构建一次并在每帧复用；
* **❌ 错误写法（静态闭包捕获）**：
  ```csharp
  // 错误：visible 参数捕获了启动时的 false，后续开背包时图层永远判定为不可见
  AddLayer(layers, uiState, index, uiState.Visible, scale);
  ```
* **✅ 标准写法（委托内动态求值）**：
  ```csharp
  layers.Insert(index, new LegacyGameInterfaceLayer(layerName, delegate
  {
      if (uiState != null && uiState.Visible) // 动态读取实时状态（如 Main.playerInventory）
      {
          uiState.UserInterface?.Draw(Main.spriteBatch, new GameTime());
      }
      return true;
  }, uiState.Scale));
  ```

### 4.2 UIElement 事件方法裁剪
* 原版 `Terraria.UI.UIElement` 仅支持标准鼠标左右键与滚轮事件；
* 必须移除 tML 特有的 `XButton1*`、`XButton2*`（侧键）以及 `Middle*`（中键）虚方法重写。

### 4.3 UI 激活与尺寸预计算
* 实例化 `UIState` 并挂入 `UserInterface` 后，显式调用一次 `uiState.Activate()` 与 `uiState.Recalculate()`，确保初始几何尺寸与绝对坐标正确计算。

---

## 5. 资产管线与 Hjson 本地化

- **贴图加载**：统一使用 `ModContent.Request<Texture2D>("ModName/Assets/filename")`，框架会自动优先从嵌入资源中解析 `.png` 或 `.rawimg`（已内置 rawimg 解码器）；
- **Hjson 本地化**：将 `zh-Hans_Mods.<ModName>.hjson` 与 `en-US_Mods.<ModName>.hjson` 放入 `Localization/` 并设为嵌入资源，`LocalizationLoader` 启动时会自动解析多层嵌套并注入原版 `LanguageManager`。

---

## 6. 数据持久化与伴随存档 (Sidecar)

- **角色与世界数据**：覆写 `ModPlayer.SaveData(TagCompound tag)` 与 `ModPlayer.LoadData(TagCompound tag)`；
- **物品序列化**：使用 `TPML.Content.IO.ItemIO.Save(item)` / `ItemIO.Load(tag)` 或 `tag.Add("slot", item)` / `tag.Get<Item>("slot")` 实现 100% 无损读写。
