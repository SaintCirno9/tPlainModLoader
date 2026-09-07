using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;

namespace OptimizeAndTool.Content.QoL
{
    /// <summary>
    /// 哨兵循环轮换与严格先进先出 (FIFO) 队列淘汰门控
    /// 解决在 infiniteSentry 锁定存活时间或槽位复用时，原版按 timeLeft 误杀刚召唤最新哨兵（退化为后进先出栈）的问题
    /// 作者: SaintCirno9
    /// </summary>
    public static class SentryQueueHooks
    {
        private static bool _registered = false;
        private static long _sentryBirthCounter = 0;
        private static readonly long[] _sentryBirthOrder = new long[Main.maxProjectiles + 1];

        public static void RegisterAll()
        {
            if (_registered) return;

            On_Player.UpdateMaxTurrets += Hook_UpdateMaxTurrets;
            On_Projectile.NewProjectile_IEntitySource_float_float_float_float_int_int_float_int_float_float_float_NewProjectileModifier += Hook_NewProjectile;
            On_Projectile.Kill += Hook_Kill;

            _registered = true;
        }

        public static void UnregisterAll()
        {
            if (!_registered) return;

            On_Player.UpdateMaxTurrets -= Hook_UpdateMaxTurrets;
            On_Projectile.NewProjectile_IEntitySource_float_float_float_float_int_int_float_int_float_float_float_NewProjectileModifier -= Hook_NewProjectile;
            On_Projectile.Kill -= Hook_Kill;

            ResetQueue();

            _registered = false;
        }

        /// <summary>
        /// 清空出生队列状态（角色切换、退出世界或模组卸载时调用）
        /// </summary>
        public static void ResetQueue()
        {
            _sentryBirthCounter = 0;
            Array.Clear(_sentryBirthOrder, 0, _sentryBirthOrder.Length);
        }

        private static int Hook_NewProjectile(
            On_Projectile.orig_NewProjectile_IEntitySource_float_float_float_float_int_int_float_int_float_float_float_NewProjectileModifier orig,
            IEntitySource spawnSource, float X, float Y, float SpeedX, float SpeedY, int Type, int Damage, float KnockBack, int Owner, float ai0, float ai1, float ai2, NewProjectileModifier modifier)
        {
            int result = orig(spawnSource, X, Y, SpeedX, SpeedY, Type, Damage, KnockBack, Owner, ai0, ai1, ai2, modifier);

            if (result >= 0 && result < Main.maxProjectiles)
            {
                Projectile proj = Main.projectile[result];
                if (proj != null && proj.active && proj.sentry && proj.owner == Main.myPlayer)
                {
                    _sentryBirthOrder[result] = ++_sentryBirthCounter;
                }
            }

            return result;
        }

        private static void Hook_Kill(On_Projectile.orig_Kill orig, Projectile self)
        {
            if (self != null && self.whoAmI >= 0 && self.whoAmI < Main.maxProjectiles)
            {
                _sentryBirthOrder[self.whoAmI] = 0;
            }

            orig(self);
        }

        /// <summary>
        /// 接管原版 Player.UpdateMaxTurrets，执行严格 FIFO 队列淘汰与循环轮换移动
        /// </summary>
        private static void Hook_UpdateMaxTurrets(On_Player.orig_UpdateMaxTurrets orig, Player self)
        {
            if (Main.myPlayer != self.whoAmI)
            {
                return;
            }

            List<Projectile> list = new List<Projectile>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p != null && p.active && p.WipableTurret)
                {
                    // 兜底保障：若尚未打上出生序号，赋予当前序号
                    if (_sentryBirthOrder[p.whoAmI] == 0)
                    {
                        _sentryBirthOrder[p.whoAmI] = ++_sentryBirthCounter;
                    }

                    list.Add(p);
                }
            }

            int safetyCount = 0;
            while (list.Count > self.maxTurrets && ++safetyCount < 1000)
            {
                // 严格 FIFO 淘汰：寻找出生序号最小（最早诞生）的哨兵杀掉
                Projectile oldest = list[0];
                long minBirth = _sentryBirthOrder[oldest.whoAmI];

                for (int j = 1; j < list.Count; j++)
                {
                    long order = _sentryBirthOrder[list[j].whoAmI];
                    if (order < minBirth)
                    {
                        minBirth = order;
                        oldest = list[j];
                    }
                }

                _sentryBirthOrder[oldest.whoAmI] = 0;
                oldest.Kill();
                list.Remove(oldest);
            }
        }
    }
}
