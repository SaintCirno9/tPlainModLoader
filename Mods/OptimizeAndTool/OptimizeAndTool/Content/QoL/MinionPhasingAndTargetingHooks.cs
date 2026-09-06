using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using TPML;

namespace OptimizeAndTool.Content.QoL
{
    /// <summary>
    /// 召唤物与哨兵穿墙、智能透视索敌、发射物穿墙与防拉回脱战机制
    /// 作者: SaintCirno9
    /// </summary>
    public static class MinionPhasingAndTargetingHooks
    {
        private static bool _registered = false;

        // 线程局部上下文：标记当前线程正在执行召唤物/哨兵的 AI 索敌
        [ThreadStatic]
        private static Projectile _currentSummonProjectile;

        // 标记投射物是否是由仆从/哨兵发射的攻击子弹（如小鬼火球、黄蜂毒针、哨兵弹幕等）
        private static readonly bool[] _isMinionShot = new bool[Main.maxProjectiles + 1];

        // 走地仆从正在进行相位突进状态
        private static readonly bool[] _isPhasingDash = new bool[Main.maxProjectiles + 1];

        // 走地仆从已知集合
        private static readonly HashSet<int> WalkingMinionTypes = new HashSet<int>
        {
            ProjectileID.BabySlime,
            ProjectileID.VenomSpider,
            ProjectileID.JumperSpider,
            ProjectileID.DangerousSpider,
            ProjectileID.OneEyedPirate,
            ProjectileID.SoulscourgePirate,
            ProjectileID.PirateCaptain,
            ProjectileID.Pygmy,
            ProjectileID.Pygmy2,
            ProjectileID.Pygmy3,
            ProjectileID.Pygmy4,
            ProjectileID.StormTigerTier1,
            ProjectileID.StormTigerTier2,
            ProjectileID.StormTigerTier3,
            ProjectileID.DeadCellsMushroomBoiMinion,
            ProjectileID.FlinxMinion,
            ProjectileID.VampireFrog,
            ProjectileID.PalworldMinionCattiva,
            ProjectileID.PalworldMinionTrustyCattiva,
            ProjectileID.PalworldMinionFoxsparks,
            ProjectileID.PalworldMinionTrustyFoxsparks,
            ProjectileID.ClayPotMinion,
            ProjectileID.AbigailMinion
        };

        public static void RegisterAll()
        {
            if (_registered) return;

            On_Projectile.Update += Hook_Update;
            On_Projectile.AI += Hook_AI;
            On_Projectile.Kill += Hook_Kill;
            On_Projectile.CanHitWithOwnBody += Hook_CanHitWithOwnBody;
            On_Projectile.Minion_FindTargetInRange += Hook_Minion_FindTargetInRange;
            On_Projectile.NewProjectile_IEntitySource_float_float_float_float_int_int_float_int_float_float_float_NewProjectileModifier += Hook_NewProjectile;

            On_Collision.CanHitLine += Hook_CanHitLine;
            On_Collision.CanHit_Vector2_int_int_Vector2_int_int += Hook_CanHit_Vector2;
            On_Collision.CanHit_Entity_Entity += Hook_CanHit_Entity;

            _registered = true;
        }

        public static void UnregisterAll()
        {
            if (!_registered) return;

            On_Projectile.Update -= Hook_Update;
            On_Projectile.AI -= Hook_AI;
            On_Projectile.Kill -= Hook_Kill;
            On_Projectile.CanHitWithOwnBody -= Hook_CanHitWithOwnBody;
            On_Projectile.Minion_FindTargetInRange -= Hook_Minion_FindTargetInRange;
            On_Projectile.NewProjectile_IEntitySource_float_float_float_float_int_int_float_int_float_float_float_NewProjectileModifier -= Hook_NewProjectile;

            On_Collision.CanHitLine -= Hook_CanHitLine;
            On_Collision.CanHit_Vector2_int_int_Vector2_int_int -= Hook_CanHit_Vector2;
            On_Collision.CanHit_Entity_Entity -= Hook_CanHit_Entity;

            Array.Clear(_isMinionShot, 0, _isMinionShot.Length);
            Array.Clear(_isPhasingDash, 0, _isPhasingDash.Length);

            _registered = false;
        }

        public static bool IsMinionOrSentry(Projectile proj)
        {
            if (proj == null || !proj.active) return false;
            if (proj.minion || proj.sentry) return true;
            if (ProjectileID.Sets.MinionSacrificable[proj.type] || ProjectileID.Sets.MinionTargetingFeature[proj.type]) return true;
            if (proj.minionSlots > 0f) return true;
            return false;
        }

        public static bool IsWalkingMinion(Projectile proj)
        {
            if (proj == null) return false;
            if (WalkingMinionTypes.Contains(proj.type)) return true;
            if (proj.aiStyle == 67) return true;
            if (proj.aiStyle == 26)
            {
                switch (proj.type)
                {
                    case ProjectileID.FlyingImp:
                    case ProjectileID.Hornet:
                    case ProjectileID.Retanimini:
                    case ProjectileID.Spazmamini:
                    case ProjectileID.DeadlySphere:
                    case ProjectileID.UFOMinion:
                    case ProjectileID.Tempest:
                        return false;
                    default:
                        return true;
                }
            }
            return false;
        }

        #region Collision & LoS Hooks (透视索敌门控)

        private static bool Hook_CanHitLine(On_Collision.orig_CanHitLine orig, Vector2 Position1, int Width1, int Height1, Vector2 Position2, int Width2, int Height2)
        {
            if (_currentSummonProjectile != null && QoLValSet.minionPhasing.val)
            {
                return true;
            }
            return orig(Position1, Width1, Height1, Position2, Width2, Height2);
        }

        private static bool Hook_CanHit_Vector2(On_Collision.orig_CanHit_Vector2_int_int_Vector2_int_int orig, Vector2 Position1, int Width1, int Height1, Vector2 Position2, int Width2, int Height2)
        {
            if (_currentSummonProjectile != null && QoLValSet.minionPhasing.val)
            {
                return true;
            }
            return orig(Position1, Width1, Height1, Position2, Width2, Height2);
        }

        private static bool Hook_CanHit_Entity(On_Collision.orig_CanHit_Entity_Entity orig, Entity source, Entity target)
        {
            if (_currentSummonProjectile != null && QoLValSet.minionPhasing.val)
            {
                return true;
            }
            return orig(source, target);
        }

        private static bool Hook_CanHitWithOwnBody(On_Projectile.orig_CanHitWithOwnBody orig, Projectile self, Entity ent)
        {
            if (IsMinionOrSentry(self) && QoLValSet.minionPhasing.val)
            {
                float maxDist = QoLValSet.minionRangeBoost.val ? 1800f : self.ownerHitCheckDistance;
                if (self.Distance(ent.Center) <= maxDist)
                {
                    return true;
                }
                return false;
            }
            return orig(self, ent);
        }

        private static void Hook_Minion_FindTargetInRange(
            On_Projectile.orig_Minion_FindTargetInRange orig,
            Projectile self,
            int startAttackRange,
            ref int attackTarget,
            bool skipIfCannotHitWithOwnBody,
            Func<Entity, int, bool> customEliminationCheck,
            bool respectOwnerTarget)
        {
            if (QoLValSet.minionRangeBoost.val && startAttackRange < 1800)
            {
                startAttackRange = 1800;
            }
            if (QoLValSet.minionPhasing.val)
            {
                skipIfCannotHitWithOwnBody = false;
            }
            orig(self, startAttackRange, ref attackTarget, skipIfCannotHitWithOwnBody, customEliminationCheck, respectOwnerTarget);
        }

        #endregion

        #region Projectile Lifecycle & Phasing Hooks (移动穿墙与弹幕穿墙)

        private static int Hook_NewProjectile(
            On_Projectile.orig_NewProjectile_IEntitySource_float_float_float_float_int_int_float_int_float_float_float_NewProjectileModifier orig,
            IEntitySource spawnSource, float X, float Y, float SpeedX, float SpeedY, int Type, int Damage, float KnockBack, int Owner, float ai0, float ai1, float ai2, NewProjectileModifier modifer)
        {
            int result = orig(spawnSource, X, Y, SpeedX, SpeedY, Type, Damage, KnockBack, Owner, ai0, ai1, ai2, modifer);
            if (result >= 0 && result < Main.maxProjectiles)
            {
                // 若当前正在仆从/哨兵的 AI 期间发射子弹，标记该投射物为仆从衍生弹幕
                if (_currentSummonProjectile != null && QoLValSet.minionPhasing.val)
                {
                    _isMinionShot[result] = true;
                    Projectile proj = Main.projectile[result];
                    if (proj != null && proj.active)
                    {
                        proj.tileCollide = false;
                    }
                }
            }
            return result;
        }

        private static void Hook_Kill(On_Projectile.orig_Kill orig, Projectile self)
        {
            if (self.whoAmI >= 0 && self.whoAmI < Main.maxProjectiles)
            {
                _isMinionShot[self.whoAmI] = false;
                _isPhasingDash[self.whoAmI] = false;
            }
            orig(self);
        }

        private static void Hook_AI(On_Projectile.orig_AI orig, Projectile self)
        {
            bool isSummon = IsMinionOrSentry(self);
            if (isSummon && QoLValSet.minionPhasing.val)
            {
                _currentSummonProjectile = self;
                try
                {
                    orig(self);
                }
                finally
                {
                    _currentSummonProjectile = null;
                }

                // AI 执行后立即执行后置相位穿墙逻辑，防止原版 AI (如 AI_067) 重置覆盖 tileCollide
                PostAIPhasingHandler(self);
            }
            else
            {
                orig(self);
            }
        }

        private static void Hook_Update(On_Projectile.orig_Update orig, Projectile self, int i)
        {
            if (self != null && self.active)
            {
                // 1. 仆从发射的子弹持续保持穿墙
                if (_isMinionShot[self.whoAmI])
                {
                    if (QoLValSet.minionPhasing.val)
                    {
                        self.tileCollide = false;
                    }
                }
                // 2. 仆从本体前置管理
                else if (IsMinionOrSentry(self))
                {
                    if (QoLValSet.minionPhasing.val)
                    {
                        if (!IsWalkingMinion(self))
                        {
                            // 飞行类仆从与哨兵：前置设置穿墙
                            self.tileCollide = false;
                        }
                    }
                    else
                    {
                        _isPhasingDash[self.whoAmI] = false;
                    }
                }
            }

            orig(self, i);
        }

        private static void PostAIPhasingHandler(Projectile self)
        {
            if (self == null || !self.active) return;

            if (!IsWalkingMinion(self))
            {
                // 飞行类仆从与哨兵：确保完全穿墙移动（防止原版 AI 内部把 tileCollide 改回 true）
                self.tileCollide = false;
                return;
            }

            // 走地仆从智能穿墙突进与回防处理
            HandleWalkingMinionPhasing(self);
        }

        private static void HandleWalkingMinionPhasing(Projectile self)
        {
            int whoAmI = self.whoAmI;
            Player player = Main.player[self.owner];
            if (player == null || !player.active) return;

            // 1. 尝试获取索敌目标
            NPC target = self.OwnerMinionAttackTargetNPC;
            if (target == null || !target.CanBeChasedBy(self))
            {
                float closestDist = QoLValSet.minionRangeBoost.val ? 1800f : 1000f;
                int found = -1;
                for (int n = 0; n < Main.maxNPCs; n++)
                {
                    NPC npc = Main.npc[n];
                    if (npc != null && npc.active && npc.CanBeChasedBy(self))
                    {
                        float d = Vector2.Distance(self.Center, npc.Center);
                        if (d < closestDist)
                        {
                            closestDist = d;
                            found = n;
                        }
                    }
                }
                if (found >= 0)
                {
                    target = Main.npc[found];
                }
            }

            bool insideSolid = Collision.SolidCollision(self.position, self.width, self.height);

            // 2. 有敌怪目标：突进攻击逻辑
            if (target != null && target.active && target.CanBeChasedBy(self))
            {
                // 此时 _currentSummonProjectile 为 null，CanHitLine 进行真实障碍检测
                bool hasLineOfSight = Collision.CanHitLine(self.position, self.width, self.height, target.position, target.width, target.height);

                if (!hasLineOfSight || insideSolid)
                {
                    // 激活虚化幽灵突进模式
                    _isPhasingDash[whoAmI] = true;
                    self.tileCollide = false;
                    self.friendly = true;

                    // 朝向目标直线飞掠穿墙，接管原有走地重力下坠
                    Vector2 dir = (target.Center - self.Center).SafeNormalize(Vector2.UnitY);
                    float targetSpeed = 13.5f;
                    self.velocity = Vector2.Lerp(self.velocity, dir * targetSpeed, 0.28f);

                    ApplyPhasingVisuals(self);
                    return;
                }

                // 离开物块且视线畅通时，平滑退出虚化突进并恢复地面碰撞物理
                if (!insideSolid)
                {
                    if (_isPhasingDash[whoAmI])
                    {
                        _isPhasingDash[whoAmI] = false;
                        self.alpha = 0;
                    }
                    self.tileCollide = true;
                }
                return;
            }

            // 3. 无敌怪目标（脱战状态）：智能穿墙回防逻辑
            float distToPlayer = Vector2.Distance(self.Center, player.Center);
            if (distToPlayer > 70f)
            {
                bool hasLineOfSightToPlayer = Collision.CanHitLine(self.position, self.width, self.height, player.position, player.width, player.height);

                if (!hasLineOfSightToPlayer || insideSolid)
                {
                    // 隔墙回防飞掠
                    _isPhasingDash[whoAmI] = true;
                    self.tileCollide = false;

                    Vector2 dir = (player.Center - self.Center).SafeNormalize(Vector2.UnitY);
                    float targetSpeed = 12f;
                    self.velocity = Vector2.Lerp(self.velocity, dir * targetSpeed, 0.22f);

                    ApplyPhasingVisuals(self);
                    return;
                }
            }

            // 回到主人同室且离开物块
            if (!insideSolid)
            {
                if (_isPhasingDash[whoAmI])
                {
                    _isPhasingDash[whoAmI] = false;
                    self.alpha = 0;
                }
                self.tileCollide = true;
            }
        }

        private static void ApplyPhasingVisuals(Projectile self)
        {
            // 半透明虚化
            self.alpha = Math.Max(self.alpha, 110);

            // 朝向更新
            if (self.velocity.X != 0f)
            {
                self.spriteDirection = Math.Sign(self.velocity.X);
            }

            // 微弱粒子残影特效（每 3 帧产生 1 个残影粒子）
            if (Main.rand.Next(3) == 0)
            {
                int dustType = DustID.PinkCrystalShard;
                if (self.type == ProjectileID.DeadCellsMushroomBoiMinion)
                {
                    dustType = DustID.PurpleCrystalShard;
                }
                Dust d = Dust.NewDustDirect(self.position, self.width, self.height, dustType, 0f, 0f, 150, default, 1f);
                d.noGravity = true;
                d.velocity *= 0.15f;
            }
        }

        #endregion
    }
}
