# tML → TPML API Manifest

> 由 `Scripts/inventory_tml_patches.py` 自动生成。只做差异发现，不实现。
> 作者: SaintCirno9

## 汇总

| 指标 | 数量 |
| :--- | ---: |
| 去重后公开成员 | 2089 |
| 原版已有 | 160 |
| TPML 已有 | 49 |
| 仍缺 | 1880 |
| 方法体改动 hunk（非新增声明） | 884 |

### 形态分布

| kind | 数量 |
| :--- | ---: |
| field | 1355 |
| method | 551 |
| property | 171 |
| event | 12 |

### 仍缺成员的建议手段

| suggested | 数量 |
| :--- | ---: |
| prepatcher | 1438 |
| extension | 251 |
| facade | 138 |
| framework | 53 |

## 扩展方法候选（高频类型，零框架依赖）

下一步若补 API，只从这里挑，不要按 patch 数量扫。

| 类型 | 成员 | 形态 | 说明 |
| :--- | :--- | :--- | :--- |
| `Item` | `CopyNetStateTo` | method | 纯方法调用，可扩展方法承载 |
| `Item` | `NetStateChanged` | method | 纯方法调用，可扩展方法承载 |
| `NPC` | `BecomeImmuneTo` | method | 纯方法调用，可扩展方法承载 |
| `NPC` | `ClearImmuneToBuffs` | method | 纯方法调用，可扩展方法承载 |
| `NPC` | `GetPartyHatGore` | method | 纯方法调用，可扩展方法承载 |
| `NPC` | `RandomFromCategory` | method | 纯方法调用，可扩展方法承载 |
| `NPC` | `SetDefaultsKeepPlayerInteraction` | method | 纯方法调用，可扩展方法承载 |
| `NPC` | `SitDown` | method | 纯方法调用，可扩展方法承载 |
| `NPC` | `StrikeOtherNPC` | method | 纯方法调用，可扩展方法承载 |
| `NPC` | `VanillaAI` | method | 纯方法调用，可扩展方法承载 |
| `NPC` | `VanillaFindFrame` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `AddImmuneTime` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `CanAutoReuseItem` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `ChooseAmmo` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `DropFromItem` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `DropItem` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `GetHealLife` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `GetHealMana` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `GetManaCost` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `GetWeaponArmorPenetration` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `GetWeaponAttackSpeed` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `InZonePurity` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `IsAmmoFreeThisShot` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `PayCurrency` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `SetCCed` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `UseHealthMaxIncreasingItem` | method | 纯方法调用，可扩展方法承载 |
| `Player` | `UseManaMaxIncreasingItem` | method | 纯方法调用，可扩展方法承载 |
| `Point` | `ToWorldCoordinates` | method | 纯方法调用，可扩展方法承载 |
| `Point16` | `Deconstruct` | method | 纯方法调用，可扩展方法承载 |
| `Point16` | `ToWorldCoordinates` | method | 纯方法调用，可扩展方法承载 |
| `Projectile` | `GetDefaultDrawData` | method | 纯方法调用，可扩展方法承载 |
| `Projectile` | `HurtPlayer` | method | 纯方法调用，可扩展方法承载 |
| `Projectile` | `VanillaAI` | method | 纯方法调用，可扩展方法承载 |
| `Recipe` | `AddConsumeIngredientCallback` | method | 纯方法调用，可扩展方法承载 |
| `Recipe` | `AddConsumeItemCallback` | method | 纯方法调用，可扩展方法承载 |
| `Recipe` | `AddDecraftCondition` | method | 纯方法调用，可扩展方法承载 |
| `Recipe` | `AddOnCraftCallback` | method | 纯方法调用，可扩展方法承载 |
| `Recipe` | `ApplyConditionsAsDecraftConditions` | method | 纯方法调用，可扩展方法承载 |
| `Recipe` | `Clone` | method | 纯方法调用，可扩展方法承载 |
| `Recipe` | `Register` | method | 纯方法调用，可扩展方法承载 |
| … | 6 条见 CSV | | |

## 属性/字段候选（必须 Prepatcher，扩展方法做不到）

| 类型 | 成员 | 形态 | 说明 |
| :--- | :--- | :--- | :--- |
| `Item` | `AllowReforgeForStackableItem` | property | 扩展方法无法表达属性/字段/事件 |
| `Item` | `ChangePlayerDirectionOnShoot` | field | 扩展方法无法表达属性/字段/事件 |
| `Item` | `DESERIALIZER` | field | 扩展方法无法表达属性/字段/事件 |
| `Item` | `EntityGlobals` | field | 扩展方法无法表达属性/字段/事件 |
| `Item` | `Globals` | field | 扩展方法无法表达属性/字段/事件 |
| `Item` | `InterruptChannelOnHurt` | property | 扩展方法无法表达属性/字段/事件 |
| `Item` | `NetStateVersion` | property | 扩展方法无法表达属性/字段/事件 |
| `Item` | `StatsModifiedBy` | field | 扩展方法无法表达属性/字段/事件 |
| `Item` | `StopAnimationOnHurt` | property | 扩展方法无法表达属性/字段/事件 |
| `Item` | `attackSpeedOnlyAffectsWeaponAnimation` | property | 扩展方法无法表达属性/字段/事件 |
| `Item` | `cloningDisabled` | property | 扩展方法无法表达属性/字段/事件 |
| `Item` | `consumeAmmoOnFirstShotOnly` | property | 扩展方法无法表达属性/字段/事件 |
| `Item` | `consumeAmmoOnLastShotOnly` | property | 扩展方法无法表达属性/字段/事件 |
| `Item` | `master` | field | 扩展方法无法表达属性/字段/事件 |
| `Item` | `masterOnly` | field | 扩展方法无法表达属性/字段/事件 |
| `Item` | `useLimitPerAnimation` | property | 扩展方法无法表达属性/字段/事件 |
| `Item` | `useTurnOnAnimationStart` | property | 扩展方法无法表达属性/字段/事件 |
| `Main` | `ActiveItems` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `ActiveNPCs` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `ActivePlayers` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `ActiveProjectiles` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `CurrentPlayer` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `DefaultDamageVariationPercent` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `DiscoColor` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `MouseTextColorReal` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `NPCInteractionDB` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `PlayerLoaded` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `Support8K` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `ambientError` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `desiredWorldEventsUpdateRate` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `gameTipsProvider` | property | 扩展方法无法表达属性/字段/事件 |
| `Main` | `hidePlayerCraftingMenu` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `mouseMiddle` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `mouseMiddleRelease` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `mouseXButton1` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `mouseXButton1Release` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `mouseXButton2` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `mouseXButton2Release` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `showServerConsole` | field | 扩展方法无法表达属性/字段/事件 |
| `Main` | `soundError` | field | 扩展方法无法表达属性/字段/事件 |
| … | 90 条见 CSV | | |

## 框架依赖（DamageClass / GlobalX / ModBiome…）— 不要塞进扩展层

| 类型 | 成员 | 形态 | 说明 |
| :--- | :--- | :--- | :--- |
| `Item` | `CountsAsClass` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Item` | `GetPrefixCategories` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Item` | `GetPrefixCategory` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Item` | `GetVanillaPrefixes` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Item` | `SerializeData` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Item` | `TryGetGlobalItem` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `NPC` | `CalculateHitInfo` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `NPC` | `GetIncomingStrikeModifiers` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `NPC` | `TryGetGlobalNPC` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `AnyExtraJumpUsable` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `ApplyBannerDefenseBuff` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `ApplyBannerOffenseBuff` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `ConsumeAllExtraJumps` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `GetKnockback` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `GetTotalArmorPenetration` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `GetTotalAttackSpeed` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `GetTotalKnockback` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `InModBiome` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `RefreshExtraJumps` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `StopExtraJumpInProgress` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Player` | `StrikeNPCDirect` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |
| `Projectile` | `CountsAsClass` | method | 依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等） |

## 方法体改动最多的 vanilla 文件（类别 4，需按模组 triage）

| 文件 | 疑似改体 hunk |
| :--- | ---: |
| `Player.cs.patch` | 150 |
| `Main.cs.patch` | 89 |
| `WorldGen.cs.patch` | 83 |
| `Projectile.cs.patch` | 48 |
| `NPC.cs.patch` | 38 |
| `PlayerDrawLayers.cs.patch` | 34 |
| `NetMessage.cs.patch` | 26 |
| `TileDrawing.cs.patch` | 22 |
| `ItemSlot.cs.patch` | 17 |
| `Recipe.cs.patch` | 15 |
| `MessageBuffer.cs.patch` | 14 |
| `EmoteBubble.cs.patch` | 11 |
| `Item.cs.patch` | 10 |
| `WorldFile.cs.patch` | 10 |
| `AWorkshopPublishInfoState.cs.patch` | 10 |
| `SmartCursorHelper.cs.patch` | 9 |
| `FancyClassicPlayerResourcesDisplaySet.cs.patch` | 8 |
| `Mount.cs.patch` | 7 |
| `Tile.cs.patch` | 7 |
| `TileObject.cs.patch` | 7 |

处理策略见 `TML_PATCH_EXTENSION_ARCHITECTURE.md` §5：先问模组是否依赖，入口/出口用 `On_`，中间改逻辑才 `IL_`/Cecil。
