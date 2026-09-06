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
    /// 召唤物索敌范围提升、隔墙透视、发射物穿墙与仆从本体穿墙放行
    /// 作者: SaintCirno9
    /// </summary>
    public static class MinionPhasingAndTargetingHooks
    {
        private static bool _registered = false;

        // 线程局部上下文：标记当前线程正在执行召唤物/哨兵的 AI
        [ThreadStatic]
        private static Projectile _currentSummonProjectile;

        // 标记投射物是否是由仆从/哨兵发射的子弹
        private static readonly bool[] _isMinionShot = new bool[Main.maxProjectiles + 1];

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
            ProjectileID.ClayPotMinion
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

        public static bool IsMinion(Projectile proj)
        {
            if (proj == null || !proj.active) return false;
            if (proj.sentry) return false; // 哨兵为固定炮台，绝不开启本体物理穿墙，防止坠落虚空
            if (proj.minion) return true;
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
            if (QoLValSet.minionPhasing.val)
            {
                skipIfCannotHitWithOwnBody = false;
            }
            if (QoLValSet.minionRangeBoost.val && startAttackRange < 1800)
            {
                startAttackRange = 1800;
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

                // 在原版 AI 执行后进行物理穿墙放行，防止原版 AI_xxx 覆盖 tileCollide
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
                // 1. 仆从与哨兵发射的子弹持续保持穿墙
                if (_isMinionShot[self.whoAmI])
                {
                    if (QoLValSet.minionPhasing.val)
                    {
                        self.tileCollide = false;
                    }
                }
                // 2. 飞行类仆从前置穿墙设置
                else if (IsMinion(self) && QoLValSet.minionPhasing.val)
                {
                    if (!IsWalkingMinion(self))
                    {
                        self.tileCollide = false;
                    }
                }
            }

            orig(self, i);
        }

        private static void PostAIPhasingHandler(Projectile self)
        {
            if (self == null || !self.active) return;
            if (self.sentry || !IsMinion(self)) return; // 哨兵绝对不穿墙，保持原版站立地面

            // 1. 飞行类仆从：完全穿墙移动
            if (!IsWalkingMinion(self))
            {
                self.tileCollide = false;
                return;
            }

            // 2. 走地仆从：攻击时全向飞行穿墙突刺，脱战开阔地落回地面跟随
            HandleWalkingMinionPhasing(self);
        }

        private static void HandleWalkingMinionPhasing(Projectile self)
        {
            Player player = Main.player[self.owner];
            if (player == null || !player.active) return;

            float distToPlayer = Vector2.Distance(self.Center, player.Center);
            bool insideSolid = Collision.SolidCollision(self.position, self.width, self.height);
            bool hasLineOfSightToPlayer = Collision.CanHitLine(self.position, self.width, self.height, player.position, player.width, player.height);

            // 1. 目标获取（优先鞭子指定目标，其次主人身边 1200 像素内的有效敌怪）
            NPC whipTarget = self.OwnerMinionAttackTargetNPC;
            bool hasWhipTarget = whipTarget != null && whipTarget.active && whipTarget.CanBeChasedBy(self);
            NPC target = whipTarget;

            if (target == null && self.ai[0] != 1f)
            {
                float closestDist = QoLValSet.minionRangeBoost.val ? 1800f : 1000f;
                int found = -1;
                for (int n = 0; n < Main.maxNPCs; n++)
                {
                    NPC npc = Main.npc[n];
                    if (npc != null && npc.active && npc.CanBeChasedBy(self))
                    {
                        if (Vector2.Distance(player.Center, npc.Center) <= 1200f)
                        {
                            float d = Vector2.Distance(self.Center, npc.Center);
                            if (d < closestDist)
                            {
                                closestDist = d;
                                found = n;
                            }
                        }
                    }
                }
                if (found >= 0)
                {
                    target = Main.npc[found];
                }
            }

            // 2. 状态 A：攻击状态（有攻击目标）-> 全向飞行穿墙扑击！
            if (target != null && target.active && target.CanBeChasedBy(self))
            {
                self.tileCollide = false;

                Vector2 toTarget = target.Center - self.Center;
                Vector2 dir = toTarget.SafeNormalize(Vector2.UnitY);
                float speed = 14f;

                // 朝向目标全向飞掠，彻底打破地形与重力束缚
                self.velocity = Vector2.Lerp(self.velocity, dir * speed, 0.28f);

                // 应用该走地仆从原版对应的飞行帧与姿态
                ApplyWalkingMinionFlightVisuals(self);

                // 蘑菇小伙伴特殊爆炸机制（接近目标 50 像素内引爆）
                if (self.type == ProjectileID.DeadCellsMushroomBoiMinion && toTarget.Length() < 50f && self.ai[2] >= 0f)
                {
                    self.ai[2] = -120f;
                    if (self.owner == Main.myPlayer)
                    {
                        Projectile.NewProjectile(self.GetProjectileSource_FromThis(), self.Center, Vector2.Zero, ProjectileID.DeadCellsMushroomBoiMinionExplosion, (int)(self.damage * 1.33f), self.knockBack * 3f, self.owner, 0f, 2f);
                    }
                    self.velocity = new Vector2(-2f + Main.rand.NextFloat() * 4f, 1f + Main.rand.NextFloat());
                    self.netUpdate = true;
                }
                return;
            }

            // 3. 状态 B：脱战状态（无攻击目标）
            // 若已回到主人身边开阔地面，平稳降落，恢复原版地面奔跑与跳跃物理
            if (distToPlayer < 90f && !insideSolid && hasLineOfSightToPlayer)
            {
                self.ai[0] = 0f;
                self.tileCollide = true;
                return;
            }

            // 若距离主人较远、身处墙内或隔墙，穿墙飞回主人身边
            self.tileCollide = false;
            Vector2 toPlayer = player.Center - self.Center;
            Vector2 returnDir = toPlayer.SafeNormalize(Vector2.UnitY);
            float returnSpeed = (distToPlayer > 600f) ? 14f : 10f;
            self.velocity = Vector2.Lerp(self.velocity, returnDir * returnSpeed, 0.25f);
            ApplyWalkingMinionFlightVisuals(self);
        }

        private static void ApplyWalkingMinionFlightVisuals(Projectile self)
        {
            if (self.velocity.X != 0f)
            {
                self.spriteDirection = Math.Sign(self.velocity.X);
            }

            int type = self.type;

            // 1. 蘑菇小伙伴 (Dead Cells Mushroom Boi)
            if (type == ProjectileID.DeadCellsMushroomBoiMinion)
            {
                self.frame = 1;
                self.rotation = self.velocity.X * 0.1f;
            }
            // 2. 小雪怪 (Flinx)
            else if (type == ProjectileID.FlinxMinion)
            {
                self.frameCounter++;
                if (self.frameCounter > 3)
                {
                    self.frame++;
                    self.frameCounter = 0;
                }
                if (self.frame < 2 || self.frame >= Main.projFrames[type])
                {
                    self.frame = 2;
                }
                self.rotation = self.rotation.AngleTowards(self.rotation + 0.25f * (float)self.spriteDirection, 0.25f);
            }
            // 3. 海盗系列 (Pirates)
            else if (type == ProjectileID.OneEyedPirate || type == ProjectileID.SoulscourgePirate || type == ProjectileID.PirateCaptain)
            {
                self.frameCounter++;
                if (self.frameCounter > 3)
                {
                    self.frame++;
                    self.frameCounter = 0;
                }
                if (self.frame < 10 || self.frame > 13)
                {
                    self.frame = 10;
                }
                self.rotation = self.velocity.X * 0.1f;
            }
            // 4. 吸血鬼青蛙 (Vampire Frog)
            else if (type == ProjectileID.VampireFrog)
            {
                if (++self.frameCounter >= 12)
                {
                    self.frameCounter = 0;
                }
                self.frame = 14 + self.frameCounter / 3;
                self.rotation = self.velocity.X * 0.15f;
            }
            // 5. 沙漠虎系列 (Storm Tiger)
            else if (type == ProjectileID.StormTigerTier1 || type == ProjectileID.StormTigerTier2 || type == ProjectileID.StormTigerTier3)
            {
                self.frame = (type == ProjectileID.StormTigerTier2 || type == ProjectileID.StormTigerTier3) ? 10 : 8;
                self.rotation += 0.6f * (float)self.spriteDirection;
            }
            // 6. 矮人系列 (Pygmy)
            else if (type >= ProjectileID.Pygmy && type <= ProjectileID.Pygmy4)
            {
                if (self.frame < 12 || self.frame > 17)
                {
                    self.frame = 12;
                }
                self.rotation = self.velocity.X * 0.1f;
            }
            // 7. 小史莱姆 (Baby Slime)
            else if (type == ProjectileID.BabySlime)
            {
                if (++self.frameCounter > 4)
                {
                    self.frame++;
                    self.frameCounter = 0;
                }
                if (self.frame < 7 || self.frame > 10)
                {
                    self.frame = 7;
                }
                self.rotation = self.velocity.X * 0.1f;
            }
            // 8. 帕鲁系列 (Palworld Cattiva & Foxsparks)
            else if (type == ProjectileID.PalworldMinionCattiva || type == ProjectileID.PalworldMinionTrustyCattiva ||
                     type == ProjectileID.PalworldMinionFoxsparks || type == ProjectileID.PalworldMinionTrustyFoxsparks)
            {
                self.frame = 1;
                self.rotation = self.velocity.X * 0.05f;
            }
            // 9. 黏土盆仆从 (Clay Pot)
            else if (type == ProjectileID.ClayPotMinion)
            {
                if (++self.frameCounter >= 9)
                {
                    self.frameCounter = 0;
                }
                self.frame = 17 + self.frameCounter / 3;
                self.rotation = self.velocity.X * 0.1f;
            }
            // 10. 蜘蛛系列 (VenomSpider, JumperSpider, DangerousSpider)
            else if (type == ProjectileID.VenomSpider || type == ProjectileID.JumperSpider || type == ProjectileID.DangerousSpider)
            {
                if (self.spriteDirection == -1)
                {
                    self.rotation = (float)Math.Atan2(self.velocity.Y, self.velocity.X);
                }
                else
                {
                    self.rotation = (float)Math.Atan2(self.velocity.Y, self.velocity.X) + 3.14159265f;
                }
            }
            // 10. 通用/其他走地仆从
            else
            {
                self.rotation = self.velocity.X * 0.1f;
            }
        }

        #endregion
    }
}
