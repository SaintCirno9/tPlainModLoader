using CommandHelp;
using OptimizeAndTool.Content.Storage.Core;
using OptimizeAndTool.Content.Storage.ItemContainer;
using OptimizeAndTool.Utils;
using OptimizeAndTool.Utils.quickBuild;
using System.Collections.Generic;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.UI;

namespace OptimizeAndTool.Content.QoL
{
    /// <summary>
    /// 旗帜与图鉴规则门控（对齐 ImproveGame 语义，基于 HookGen 强类型 On_ 门控）：
    /// 1. 旗帜杀敌数倍率：获得旗帜所需击杀数 = 原版需求 × 倍率（0.1 = 10%，10 = 1000%）；
    /// 2. 图鉴一次击杀全解锁：击杀一次即显示该条目的全部信息（掉落/简介等）；
    /// 3. 随身旗帜盒自动制造/领取：身上持有旗帜盒时，击杀达标或历史未领取的旗帜自动制成并存入盒内。
    /// 作者: SaintCirno9
    /// </summary>
    internal static class BannerAndBestiaryHooks
    {
        public static GetSetReset<bool> EnableBannerRequirement = new GetSetReset<bool>(false, false);
        public static GetSetReset<float> BannerRequirementMultiplier = new GetSetReset<float>(1f, 1f, v => v < 0.05f ? 0.05f : (v > 20f ? 20f : v));
        public static GetSetReset<bool> EnableBestiaryQuickUnlock = new GetSetReset<bool>(false, false);
        public static GetSetReset<bool> EnableAutoCraftBanners = new GetSetReset<bool>(true, true);

        private static bool _registered = false;

        public static void RegisterAll()
        {
            if (_registered) return;
            On_NPC.CountKillForBannersAndDropThem += Hook_CountKillForBannersAndDropThem;
            On_NPCKillsTracker.RegisterKill += Hook_RegisterKill;
            Terraria.GameContent.On_BannerSystem.AddClaimableBanner += Hook_AddClaimableBanner;
            Terraria.GameContent.On_BannerSystem.HandleBannerClaimResponse += Hook_HandleBannerClaimResponse;
            On_Player.Update += Hook_Player_Update;
            _registered = true;
        }

        public static void UnregisterAll()
        {
            if (!_registered) return;
            On_NPC.CountKillForBannersAndDropThem -= Hook_CountKillForBannersAndDropThem;
            On_NPCKillsTracker.RegisterKill -= Hook_RegisterKill;
            Terraria.GameContent.On_BannerSystem.AddClaimableBanner -= Hook_AddClaimableBanner;
            Terraria.GameContent.On_BannerSystem.HandleBannerClaimResponse -= Hook_HandleBannerClaimResponse;
            On_Player.Update -= Hook_Player_Update;
            _registered = false;
        }

        public static List<CommandObject> GetCO()
        {
            return new List<CommandObject>
            {
                CommandBuild.get1("bannerRequirement", EnableBannerRequirement, BannerRequirementMultiplier),
                CommandBuild.get2("bestiaryQuickUnlock", EnableBestiaryQuickUnlock),
                CommandBuild.get2("autoCraftBanners", EnableAutoCraftBanners)
            };
        }

        public static List<UIElement> GetUI()
        {
            return new List<UIElement>
            {
                UIBuild.get1(EnableBannerRequirement, BannerRequirementMultiplier, float.Parse, "获得旗帜所需击杀数倍率：0.1=10%（5 只蓝史莱姆即可），1=原版，10=1000%<float>", "Images/Item_2990", "旗帜杀敌数倍率"),
                UIBuild.get2(EnableBestiaryQuickUnlock, "生物图鉴条目只需击杀 1 次即显示全部信息（掉落/简介等）", "Images/Item_2843", "图鉴一次击杀全解锁"),
                UIBuild.get2(EnableAutoCraftBanners, "随身携带旗帜盒时自动制造/领取击杀解锁的旗帜并存入盒中", "Images/Item_2990", "旗帜盒自动制造旗帜")
            };
        }

        private static void Hook_CountKillForBannersAndDropThem(On_NPC.orig_CountKillForBannersAndDropThem orig, NPC self)
        {
            int modifiedBannerItem = -1;
            int originalKills = 0;

            if (EnableBannerRequirement.val)
            {
                int bannerItem = BannerSystem.BannerToItem(BannerSystem.NPCtoBanner(self.BannerID()));
                if (bannerItem > 0)
                {
                    modifiedBannerItem = bannerItem;
                    originalKills = ItemID.Sets.KillsToBanner[bannerItem];
                    int newKills = (int)(originalKills * BannerRequirementMultiplier.val);
                    ItemID.Sets.KillsToBanner[bannerItem] = newKills < 1 ? 1 : newKills;
                }
            }

            try
            {
                orig(self);
            }
            finally
            {
                if (modifiedBannerItem >= 0)
                {
                    ItemID.Sets.KillsToBanner[modifiedBannerItem] = originalKills;
                }
            }

            if (Main.netMode != 2 && EnableAutoCraftBanners.val)
            {
                Player player = Main.LocalPlayer;
                if (player != null && player.active && !player.dead)
                {
                    AutoClaimBannersToCarriedChests(player);
                }
            }
        }

        private static void Hook_AddClaimableBanner(Terraria.GameContent.On_BannerSystem.orig_AddClaimableBanner orig, int banner)
        {
            orig(banner);

            if (Main.netMode != 2 && EnableAutoCraftBanners.val)
            {
                Player player = Main.LocalPlayer;
                if (player != null && player.active && !player.dead)
                {
                    AutoClaimBannersToCarriedChests(player);
                }
            }
        }

        private static void Hook_Player_Update(On_Player.orig_Update orig, Player self, int i)
        {
            orig(self, i);

            if (self == null || self.whoAmI != Main.myPlayer || !self.active || self.dead) return;
            if (!EnableAutoCraftBanners.val || Main.netMode == 2) return;

            // 低频心跳检测（每 30 帧检查一次），自动处理历史累积或刚获得旗帜盒时待领取的旗帜
            if (Main.GameUpdateCount % 30 == 0)
            {
                AutoClaimBannersToCarriedChests(self);
            }
        }

        private static void Hook_HandleBannerClaimResponse(Terraria.GameContent.On_BannerSystem.orig_HandleBannerClaimResponse orig, int banner, ushort amount, bool granted)
        {
            if (granted && EnableAutoCraftBanners.val && Main.netMode == 1)
            {
                Player localPlayer = Main.LocalPlayer;
                var chests = CarriedBagCacheManager.GetCarriedBags<BannerChestItem>(localPlayer);
                if (chests != null && chests.Count > 0)
                {
                    int itemType = BannerSystem.BannerToItem(banner);
                    FakeCursorItem.Remove(itemType, amount);

                    int remaining = amount;
                    for (int c = 0; c < chests.Count; c++)
                    {
                        BannerChestItem chest = chests[c];
                        if (chest == null || !chest.AutoCraftBanners) continue;

                        Item temp = new Item();
                        temp.SetDefaults(itemType);
                        temp.stack = remaining;

                        chest.TryDeposit(temp, sort: true);
                        int deposited = remaining - temp.stack;
                        remaining = temp.stack;

                        if (deposited > 0)
                        {
                            Item visual = new Item();
                            visual.SetDefaults(itemType);
                            visual.stack = deposited;
                            PopupText.NewText(PopupTextContext.RegularItemPickup, visual, localPlayer.Center, deposited, false, false);
                            SoundEngine.PlaySound(SoundID.Grab);
                        }

                        if (remaining <= 0) break;
                    }

                    // 若盒子满溢无法全部容纳，剩余数量安全走原版处理（放鼠标或掉落地上）
                    if (remaining > 0)
                    {
                        int amountLeftToAdd = remaining;
                        if ((!Main.playerInventory || localPlayer.dead || !Main.mouseItem.TryAddStack(itemType, ref amountLeftToAdd)) && amountLeftToAdd > 0)
                        {
                            localPlayer.QuickSpawnItem(localPlayer.GetItemSource_InventoryOverflow(), itemType, amountLeftToAdd);
                        }
                    }
                    return;
                }
            }

            orig(banner, amount, granted);
        }

        private static bool ChestCanAccept(BannerChestItem chest, int itemType)
        {
            if (chest == null || !chest.AutoCraftBanners || chest.Slots == null) return false;
            for (int i = 0; i < chest.Slots.Length; i++)
            {
                Item s = chest.Slots[i];
                if (s == null || s.IsAir) return true;
                if (s.type == itemType && s.stack < s.maxStack) return true;
            }
            return false;
        }

        /// <summary>
        /// 随身旗帜盒自动制造/领取待领取的击杀旗帜
        /// </summary>
        public static void AutoClaimBannersToCarriedChests(Player player)
        {
            if (Main.netMode == 2) return;
            if (player == null || !player.active || player.dead || player.whoAmI != Main.myPlayer) return;
            if (!EnableAutoCraftBanners.val) return;

            ushort[] claimable = BannerSystem.GetClaimableBannerCounts();
            if (claimable == null) return;

            var chests = CarriedBagCacheManager.GetCarriedBags<BannerChestItem>(player);
            if (chests == null || chests.Count == 0) return;

            bool claimedAny = false;

            for (int bannerId = 1; bannerId < claimable.Length; bannerId++)
            {
                if (claimable[bannerId] <= 0) continue;

                int itemType = BannerSystem.BannerToItem(bannerId);
                if (itemType <= 0) continue;

                // 联机客户端模式：向服务端发起 Claim 请求，由 Hook_HandleBannerClaimResponse 拦截入盒
                if (Main.netMode == 1)
                {
                    bool anyCanAccept = false;
                    for (int c = 0; c < chests.Count; c++)
                    {
                        if (ChestCanAccept(chests[c], itemType))
                        {
                            anyCanAccept = true;
                            break;
                        }
                    }

                    if (anyCanAccept)
                    {
                        BannerSystem.RequestBannerClaim(bannerId, claimable[bannerId]);
                    }
                    continue;
                }

                // 单人模式 / 本地世界：直接扣除并在本地安全入盒
                int availableAmount = claimable[bannerId];
                int remainingToClaim = availableAmount;

                for (int c = 0; c < chests.Count; c++)
                {
                    BannerChestItem chest = chests[c];
                    if (chest == null || !chest.AutoCraftBanners) continue;

                    Item itemToDeposit = new Item();
                    itemToDeposit.SetDefaults(itemType);
                    itemToDeposit.stack = remainingToClaim;

                    chest.TryDeposit(itemToDeposit, sort: true);

                    int deposited = remainingToClaim - itemToDeposit.stack;
                    remainingToClaim = itemToDeposit.stack;

                    if (deposited > 0)
                    {
                        claimedAny = true;

                        // 扣除领取的数量
                        claimable[bannerId] -= (ushort)deposited;
                        if (claimable[bannerId] == 0)
                        {
                            BannerSystem.ClearNewBanner(bannerId);
                        }

                        // 视听反馈：弹出绿色拾取飘字与拾取音效
                        Item visualItem = new Item();
                        visualItem.SetDefaults(itemType);
                        visualItem.stack = deposited;
                        PopupText.NewText(PopupTextContext.RegularItemPickup, visualItem, player.Center, deposited, false, false);
                        SoundEngine.PlaySound(SoundID.Grab);
                    }

                    if (remainingToClaim <= 0)
                    {
                        break;
                    }
                }
            }

            if (claimedAny)
            {
                BannerSystem.RefreshAnyNewClaimableBanners();
            }
        }

        private static void Hook_RegisterKill(On_NPCKillsTracker.orig_RegisterKill orig, NPCKillsTracker self, NPC npc)
        {
            orig(self, npc);

            if (!EnableBestiaryQuickUnlock.val || npc == null) return;
            string id = npc.GetBestiaryCreditId();
            int needed = CommonEnemyUICollectionInfoProvider.GetKillCountNeeded(id);
            Main.BestiaryTracker.Kills.SetKillCountDirectly(id, needed);
        }
    }

    /// <summary>
    /// 兼容别名类
    /// </summary>
    internal static class BannerAndBestiary
    {
        public static GetSetReset<bool> EnableBannerRequirement => BannerAndBestiaryHooks.EnableBannerRequirement;
        public static GetSetReset<float> BannerRequirementMultiplier => BannerAndBestiaryHooks.BannerRequirementMultiplier;
        public static GetSetReset<bool> EnableBestiaryQuickUnlock => BannerAndBestiaryHooks.EnableBestiaryQuickUnlock;
        public static GetSetReset<bool> EnableAutoCraftBanners => BannerAndBestiaryHooks.EnableAutoCraftBanners;

        public static List<CommandObject> GetCO() => BannerAndBestiaryHooks.GetCO();
        public static List<UIElement> GetUI() => BannerAndBestiaryHooks.GetUI();
    }
}
