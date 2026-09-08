using System;
using System.Collections.Generic;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Creative;
using TPML.Core.Pinyin;

namespace TPML.ModPatch
{
    /// <summary>
    /// 原版制作系统、向导配方查询与旅程模式物品搜索的拼音多模匹配强类型门面调度类
    /// 作者: SaintCirno9
    /// </summary>
    public static class CreativeAndCraftingSearchHooks
    {
        private static bool _hooksInitialized = false;

        /// <summary>集中注册搜索过滤器强类型 HookGen 钩子</summary>
        public static void RegisterAll()
        {
            if (_hooksInitialized) return;

            On_ItemFilters.BySearch.FitsFilter += Hook_ItemSearchFitsFilter;
            On_Filters.BySearch.FitsFilter += Hook_BestiarySearchFitsFilter;
            On_ItemFilters.MiscFallback.ctor += Hook_MiscFallback_Ctor;
            On_ItemFilters.MiscFallback.FitsFilter += Hook_MiscFallback_FitsFilter;

            _hooksInitialized = true;
        }

        private static void Hook_MiscFallback_Ctor(On_ItemFilters.MiscFallback.orig_ctor orig, ItemFilters.MiscFallback self, List<IItemEntryFilter> otherFiltersToCheckAgainst)
        {
            orig(self, otherFiltersToCheckAgainst);
            int targetCapacity = Math.Max(TPML.Content.ItemLoader.ItemCount + 64, TextureAssets.Item?.Length ?? 64);
            EnsureMiscFallbackCapacity(self, targetCapacity);
        }

        private static bool Hook_MiscFallback_FitsFilter(On_ItemFilters.MiscFallback.orig_FitsFilter orig, ItemFilters.MiscFallback self, Item entry)
        {
            if (entry != null)
            {
                EnsureMiscFallbackCapacity(self, entry.type + 1);
            }
            return orig(self, entry);
        }

        private static void EnsureMiscFallbackCapacity(ItemFilters.MiscFallback self, int requiredSize)
        {
            if (self._fitsFilterByItemType == null)
            {
                self._fitsFilterByItemType = new bool?[Math.Max(requiredSize, 64)];
                return;
            }

            if (self._fitsFilterByItemType.Length < requiredSize)
            {
                int newLen = Math.Max(requiredSize + 64, self._fitsFilterByItemType.Length * 2);
                Array.Resize(ref self._fitsFilterByItemType, newLen);
            }
        }

        private static bool Hook_ItemSearchFitsFilter(On_ItemFilters.BySearch.orig_FitsFilter orig, ItemFilters.BySearch self, Item entry)
        {
            return FitsFilterPrefix(self, entry);
        }

        private static bool Hook_BestiarySearchFitsFilter(On_Filters.BySearch.orig_FitsFilter orig, Filters.BySearch self, BestiaryEntry entry)
        {
            return BestiaryFitsFilterPrefix(self, entry);
        }

        /// <summary>
        /// 拦截原版 ItemFilters.BySearch.FitsFilter，支持制作系统、向导配方和旅程模式物品的拼音与首字母搜索
        /// </summary>
        public static bool FitsFilterPrefix(ItemFilters.BySearch __instance, Item entry)
        {
            string search = __instance._search;
            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            // 1. 优先匹配物品名称与本地化中文名称（支持拼音全拼与首字母缩写）
            string localizedName = Lang.GetItemNameValue(entry.type);
            if (PinyinHelper.Matches(localizedName, search) || PinyinHelper.Matches(entry.Name, search))
            {
                return true;
            }

            // 2. 匹配物品详细描述与 Tooltip 文本行
            int numLines = 1;
            float knockBack = entry.knockBack;
            int stack = entry.stack;
            entry.stack = 1;
            Main.MouseText_DrawItemTooltip_GetLinesInfo(entry, ref __instance._unusedYoyoLogo, knockBack, ref numLines, __instance._toolTipLines, __instance._unusedColor);
            entry.stack = stack;

            for (int i = 0; i < numLines; i++)
            {
                if (__instance._toolTipLines[i] != null && PinyinHelper.Matches(__instance._toolTipLines[i], search))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 拦截原版怪物图鉴 Bestiary.Filters.BySearch.FitsFilter，支持怪物图鉴的拼音与首字母搜索
        /// </summary>
        public static bool BestiaryFitsFilterPrefix(Filters.BySearch __instance, BestiaryEntry entry)
        {
            string search = __instance._search;
            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            BestiaryUICollectionInfo info = entry.UIInfoProvider.GetEntryUICollectionInfo();
            for (int i = 0; i < entry.Info.Count; i++)
            {
                if (entry.Info[i] is IProvideSearchFilterString provideSearchFilterString)
                {
                    string searchString = provideSearchFilterString.GetSearchString(ref info);
                    if (searchString != null && PinyinHelper.Matches(searchString, search))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
