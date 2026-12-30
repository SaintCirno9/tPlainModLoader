using System;
using System.Reflection;
using Terraria.ID;
using Terraria.DataStructures;
using Microsoft.Xna.Framework;

namespace TPML.Content
{
    /// <summary>
    /// 原版与模组静态 Sets 集合数组自动扩容工具类
    /// 作者: SaintCirno9
    /// </summary>
    public static class ArrayResizer
    {
        /// <summary>
        /// 递归遍历指定类型及其嵌套类型中的所有一维静态数组字段，当其长度在 [minMatchLen, required) 范围内时执行动态扩容
        /// </summary>
        /// <param name="type">目标宿主类型（例如 ItemID.Sets）</param>
        /// <param name="required">所需的最小容量</param>
        /// <param name="minMatchLen">匹配字段的原数组最小长度门槛（防止误扩容非相关小数组）</param>
        public static void ResizeSets(Type type, int required, int minMatchLen = 0)
        {
            if (type != null) ResizeSets(type, type, required, minMatchLen);
        }

        private static void ResizeSets(Type owner, Type type, int required, int minMatchLen)
        {

            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                if (field.FieldType.IsArray && field.FieldType.GetArrayRank() == 1)
                {
                    Array arr = field.GetValue(null) as Array;
                    if (arr != null && arr.Length >= minMatchLen && arr.Length < required)
                    {
                        int newLen = Math.Max(required, arr.Length * 2);
                        Array newArr = Array.CreateInstance(field.FieldType.GetElementType(), newLen);
                        Array.Copy(arr, newArr, arr.Length);
                        object initial = GetDefault(owner, field.Name);
                        if (initial != null)
                            for (int j = arr.Length; j < newLen; j++)
                                newArr.SetValue(initial, j);
                        field.SetValue(null, newArr);
                    }
                }
            }

            Type[] nestedTypes = type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < nestedTypes.Length; i++)
            {
                ResizeSets(owner, nestedTypes[i], required, minMatchLen);
            }
        }

        private static object GetDefault(Type owner, string name)
        {
            if (owner == typeof(BuffID.Sets))
                return name switch
                {
                    "SortingPriorityFoodBuffs" or
                    "MountType" => -1,
                    _ => null
                };
            if (owner == typeof(ItemID.Sets))
                return name switch
                {
                    "DerivedPlacementDetails" => new PlacementDetails { tileType = -1 },
                    "FoodParticleColors" or
                    "DrinkParticleColors" => Array.Empty<Color>(),
                    "BannerStrength" => new ItemID.BannerEffect(1f),
                    "ReceivesDiagonalCorrectionAsFakeFish" or
                    "WorksInVoidBag" or
                    "CanGetPrefixes" => true,
                    "AccessoryIncompatibilityType" or
                    "ShimmerTransformToItem" or
                    "ShimmerCountsAsItem" or
                    "ShimmerCountsAsItemForDecraft" or
                    "IsCrafted" or
                    "IsCraftedCrimson" or
                    "IsCraftedCorruption" or
                    "TextureCopyLoad" or
                    "ExtractinatorMode" or
                    "SortingPriorityMiscAcorns" or
                    "SortingPriorityMiscGems" or
                    "SortingPriorityMiscHerbsAndSeeds" or
                    "SortingPriorityMiscBossBags" or
                    "SortingPriorityToolsInstruments" or
                    "SortingPriorityToolsFishing" or
                    "SortingPriorityToolsGolf" or
                    "SortingPriorityToolsKites" or
                    "SortingPriorityToolsKeys" or
                    "SortingPriorityToolsMisc" or
                    "SortingPriorityWeaponsRanged" or
                    "SortingPriorityPotionsBuffs" or
                    "SortingPriorityPotionsDyeMaterial" or
                    "SortingPriorityMiscImportants" or
                    "SortingPriorityWiring" or
                    "SortingPriorityMaterials" or
                    "SortingPriorityExtractibles" or
                    "SortingPriorityRopes" or
                    "SortingPriorityPainting" or
                    "SortingPriorityTerraforming" => -1,
                    "ToolTipDamageMultiplier" or
                    "BonusMeleeSpeedMultiplier" => 1f,
                    "KillsToBanner" => ItemID.Sets.DefaultKillsForBannerNeeded,
                    "StaffMinionSlotsRequired" => 1,
                    _ => null
                };
            if (owner == typeof(NPCID.Sets))
                return name switch
                {
                    "TrailingMode" or
                    "DangerDetectRange" or
                    "ShimmerTransformToItem" or
                    "ShimmerTransformToNPC" or
                    "AttackTime" or
                    "AttackType" or
                    "PrettySafe" or
                    "BossHeadTextures" => -1,
                    "AllNPCs" or
                    "CanBeHurtByBees" or
                    "SkipUpdateInUnsyncedTiles" or
                    "UsesMultiplayerProximitySyncing" => true,
                    "StatueSpawnedDropRarity" => -1f,
                    "TrailCacheLength" => 10,
                    "AttackAverageChance" => 1,
                    "MagicAuraColor" => Color.White,
                    _ => null
                };
            if (owner == typeof(ProjectileID.Sets))
                return name switch
                {
                    "CharacterPreviewAnimations" => new SettingsForCharacterPreview(),
                    "DisplayDollDrawUseStyle" or
                    "TrailingMode" => -1,
                    "SummonTagDamageMultiplier" => 1f,
                    "YoyosLifeTimeMultiplier" => -1f,
                    "YoyosMaximumRange" => 200f,
                    "YoyosTopSpeed" => 10f,
                    "CanDistortWater" or
                    "TrackMinionSpawnFromItemUse" => true,
                    "TrailCacheLength" => 10,
                    "DrawScreenCheckFluff" => 480,
                    _ => null
                };
            if (owner == typeof(TileID.Sets))
                return name switch
                {
                    "IgnoreDontHurtNature" or
                    "AllowsSaveCompressionBatching" or
                    "ResetsHalfBrickPlacementAttempt" or
                    "AllTiles" or
                    "GeneralPlacementTiles" or
                    "CanBeClearedDuringGeneration" => true,
                    "CritterCageLidStyle" => -1,
                    _ => null
                };
            return null;
        }
    }
}
