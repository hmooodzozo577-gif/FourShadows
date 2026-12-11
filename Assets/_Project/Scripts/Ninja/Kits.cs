using FourShadows.Audio;
using FourShadows.Combat;
using FourShadows.Data;
using FourShadows.Player;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Ninja
{
    // Sword (blue): three-hit combo 12/12/20 with cancel windows, dash-slash 20 damage over 4 u in 0.18 s
    // with a 0.8 s cooldown. The double jump lives in the controller (doubleJumpHeight).
    public class SwordKit : NinjaKit
    {
        readonly ComboChain combo = new ComboChain();
        Cooldown dash;
        float dashLeft;

        public override void Init(NinjaActor owner)
        {
            base.Init(owner);
            dash = new Cooldown(Balance.Values.sword.dashCooldown);
        }

        protected override string HitSfx => "sfx_sword_hit";
        public float DashReady => 1f - dash.Fraction;
        public override float SpecialFraction => DashReady;
        public override void RefillSpecial() => dash.Reset();

        public override void ResetForSpawn()
        {
            base.ResetForSpawn();
            combo.Reset();
            dash.Reset();
            dashLeft = 0f;
        }

        public override void Step(InputFrame input, float dt)
        {
            dash.Tick(dt);
            combo.Tick(dt);
            var s = Balance.Values.sword;

            if (dashLeft > 0f)
            {
                dashLeft -= dt;
                attack.Tick(dt);
                if (dashLeft <= 0f) EndDash();
                return;
            }

            if (input.specialPressed && dash.Ready && !ctrl.Stunned)
            {
                attack.Cancel();
                var a = A("sword.dash_slash");
                dash.Start();
                dashLeft = s.dashSeconds;
                ctrl.OverrideVelocity(new Vector2(ctrl.Facing * s.dashDistance / s.dashSeconds, 0f), s.dashSeconds, true);
                attack.Start(a);
                CurrentAction = "dash";
                Vfx.Play("vfx_dash_trail", Point(0f, 0.75f), ctrl.Facing, Palette.Sword);
                Sfx.Play("sfx_sword_dash_slash", transform.position);
                return;
            }

            if (input.attackPressed && attack.CanCancel && !ctrl.Stunned)
            {
                var last = attack.Running ? A(attack.Id) : A("sword.combo_" + Mathf.Max(1, combo.Step));
                int step = combo.Next(s.comboResetSeconds, last != null ? last.duration : 0f);
                var a = A("sword.combo_" + step);
                attack.Start(a);
                CurrentAction = "attack" + step;
                ctrl.FacingLocked = true;
                ctrl.MoveMultiplier = ctrl.Grounded ? 0.25f : 1f;
                Sfx.Play("sfx_sword_swing", transform.position);
                Vfx.Play("vfx_slash_sword", Point(0.9f, 0.8f), ctrl.Facing, Palette.Sword);
            }

            if (attack.Running && attack.Tick(dt)) EndAttack();
        }

        void EndDash()
        {
            attack.Cancel();
            ctrl.EndOverride();
            CurrentAction = null;
        }

        void EndAttack()
        {
            ctrl.FacingLocked = false;
            ctrl.MoveMultiplier = 1f;
            CurrentAction = null;
        }

        public override void Interrupt()
        {
            base.Interrupt();
            if (dashLeft > 0f) { dashLeft = 0f; ctrl.EndOverride(); }
            combo.Reset();
        }
    }

    // Smoke (black), D3: Smoke Bolt 14 damage, 7 u range, one every 0.45 s; Phase 1 s invulnerable,
    // passes through enemies and projectiles, no attacks while phasing, 4 s cooldown, 1 charge;
    // charges max 3, +1 every 5 s, full on spawn. Hover lives in the controller (hoverSeconds).
    public class SmokeKit : NinjaKit
    {
        public SmokeCharges Charges { get; private set; }
        Cooldown phaseCooldown, boltCooldown;
        float phaseLeft, castDelay;
        bool castPending;
        Hurtbox hurtbox;

        public bool Phasing => phaseLeft > 0f;
        public override float SpecialFraction => Charges.Current / (float)Charges.Max;
        public override void RefillSpecial() => Charges.Refill();

        public override void Init(NinjaActor owner)
        {
            base.Init(owner);
            var s = Balance.Values.smoke;
            Charges = new SmokeCharges(s.maxCharges, s.chargeRegenSeconds);
            phaseCooldown = new Cooldown(s.phaseCooldown);
            boltCooldown = new Cooldown(A("smoke.bolt").interval);
            hurtbox = owner.Hurtbox;
        }

        public override void ResetForSpawn()
        {
            base.ResetForSpawn();
            Charges.Refill();
            phaseCooldown.Reset();
            boltCooldown.Reset();
            EndPhase();
            castPending = false;
        }

        public override void Step(InputFrame input, float dt)
        {
            Charges.Tick(dt);
            phaseCooldown.Tick(dt);
            boltCooldown.Tick(dt);
            var s = Balance.Values.smoke;

            if (phaseLeft > 0f)
            {
                phaseLeft -= dt;
                if (phaseLeft <= 0f) EndPhase();
                return; // cannot attack while phasing
            }

            if (input.specialPressed && phaseCooldown.Ready && !ctrl.Stunned && Charges.TrySpend(s.phaseChargeCost))
            {
                castPending = false;
                phaseLeft = s.phaseInvulnerableSeconds;
                phaseCooldown.Start();
                health.SetInvulnerable(s.phaseInvulnerableSeconds);
                hurtbox.SetVulnerable(false);
                CurrentAction = "phase";
                Vfx.Play("vfx_phase_in", Point(0f, 0.75f), ctrl.Facing);
                Sfx.Play("sfx_smoke_phase_in", transform.position);
                return;
            }

            var bolt = A("smoke.bolt");
            if ((input.attackPressed || input.attackHeld) && boltCooldown.Ready && !castPending && !ctrl.Stunned)
            {
                boltCooldown.Start();
                castPending = true;
                castDelay = bolt.startup;
                CurrentAction = "cast";
                Sfx.Play("sfx_smoke_bolt_cast", transform.position);
            }
            if (castPending)
            {
                castDelay -= dt;
                if (castDelay <= 0f)
                {
                    castPending = false;
                    var info = new DamageInfo { amount = bolt.damage, source = gameObject, tags = DamageTags.Projectile, attackId = bolt.id };
                    Projectile.Spawn("proj_smoke_bolt", Point(0.55f, 0.85f), new Vector2(ctrl.Facing * bolt.speed, 0f), bolt.range, 0.18f,
                        Team.Player, info, bolt.knockback, "vfx_smoke_bolt_hit", "sfx_smoke_bolt_hit");
                    Vfx.Play("vfx_smoke_bolt", Point(0.55f, 0.85f), ctrl.Facing);
                }
            }
            if (!castPending && CurrentAction == "cast" && boltCooldown.Remaining < bolt.interval - bolt.duration) CurrentAction = null;
        }

        void EndPhase()
        {
            if (phaseLeft > 0f || (hurtbox != null && !hurtbox.Collider.enabled))
            {
                Vfx.Play("vfx_phase_out", Point(0f, 0.75f), ctrl.Facing);
                Sfx.Play("sfx_smoke_phase_out", transform.position);
            }
            phaseLeft = 0f;
            if (hurtbox != null) hurtbox.SetVulnerable(true);
            if (CurrentAction == "phase") CurrentAction = null;
        }

        public override void Interrupt()
        {
            base.Interrupt();
            castPending = false;
        }
    }

    // Guns (red): shot 14 every 0.2 s from a six-round magazine, automatic reload when empty, manual
    // reload (R), and a grenade that flies in an arc and explodes after 1 s for 40 area damage (8 s cooldown).
    public class GunsKit : NinjaKit
    {
        public Magazine Mag { get; private set; }
        Cooldown fire, grenade;
        bool wasReloading;

        public float GrenadeReady => 1f - grenade.Fraction;
        public override float SpecialFraction => GrenadeReady;
        public override void RefillSpecial() => grenade.Reset();

        public override void Init(NinjaActor owner)
        {
            base.Init(owner);
            var g = Balance.Values.guns;
            Mag = new Magazine(g.magazine, g.reloadSeconds);
            fire = new Cooldown(A("guns.shot").interval);
            grenade = new Cooldown(g.grenadeCooldown);
        }

        public override void ResetForSpawn()
        {
            base.ResetForSpawn();
            Mag.Refill();
            fire.Reset();
            grenade.Reset();
        }

        public override void Step(InputFrame input, float dt)
        {
            fire.Tick(dt);
            grenade.Tick(dt);
            Mag.Tick(dt);
            if (wasReloading && !Mag.Reloading && CurrentAction == "reload") CurrentAction = null;
            wasReloading = Mag.Reloading;
            if (ctrl.Stunned) return;

            if (input.reloadPressed && Mag.StartReload())
            {
                CurrentAction = "reload";
                Sfx.Play("sfx_guns_reload", transform.position);
            }

            var shot = A("guns.shot");
            if ((input.attackPressed || input.attackHeld) && fire.Ready)
            {
                if (Mag.TryFire())
                {
                    fire.Start();
                    CurrentAction = ctrl.Grounded ? "shoot" : "shoot_air";
                    var muzzle = Point(0.65f, 0.95f);
                    var info = new DamageInfo { amount = shot.damage, source = gameObject, tags = DamageTags.Projectile, attackId = shot.id };
                    Projectile.Spawn("proj_bullet", muzzle, new Vector2(ctrl.Facing * shot.speed, 0f), shot.range, 0.08f,
                        Team.Player, info, shot.knockback, "vfx_hit_spark", "sfx_enemy_hit");
                    Vfx.Play("vfx_muzzle_guns", muzzle, ctrl.Facing, Palette.Guns);
                    Vfx.Play("vfx_tracer", muzzle, ctrl.Facing, Palette.Guns);
                    Sfx.Play("sfx_guns_shot", muzzle);
                    if (Mag.Reloading) Sfx.Play("sfx_guns_reload", transform.position);
                }
                else if (input.attackPressed)
                {
                    fire.Start();
                    Sfx.Play("sfx_guns_dry_fire", transform.position);
                    if (Mag.Reloading) CurrentAction = "reload";
                }
            }
            else if (!input.attackHeld && (CurrentAction == "shoot" || CurrentAction == "shoot_air") && fire.Ready) CurrentAction = null;

            if (input.specialPressed && grenade.Ready)
            {
                var a = A("guns.grenade");
                var g = Balance.Values.guns;
                grenade.Start();
                CurrentAction = "throw";
                var info = new DamageInfo { amount = a.damage, heavy = a.heavy, source = gameObject, tags = DamageTags.Area, attackId = a.id };
                Grenade.Throw(Point(0.4f, 1.1f), new Vector2(ctrl.Facing * g.grenadeThrowVelocity[0], g.grenadeThrowVelocity[1]),
                    g.grenadeFuseSeconds, a.radius, info, a.knockback);
                Sfx.Play("sfx_guns_grenade_throw", transform.position);
            }
        }
    }

    // Armored Giant (green and grey), D4: Kanabo Smash 30 damage over 0.8 s with strong knockback;
    // block (hold) takes 80 % less damage at half speed; guard meter 100, drained by blocked damage,
    // refilled 20 per second while not blocking; at 0 Guard Break stuns for 1.5 s; parry when block was
    // pressed at most 0.15 s before a hit lands: normal enemies are stunned 2 s, bosses staggered 0.6 s.
    public class GiantKit : NinjaKit, IDamageFilter
    {
        public GuardMeter Guard { get; private set; }
        public bool Blocking { get; private set; }
        public bool Broken => Time.time < brokenUntil;
        float blockPressedAt = -10f;
        float brokenUntil;

        public override float SpecialFraction => Guard.Fraction;
        public override void RefillSpecial() { Guard.Refill(); brokenUntil = 0f; }

        public override void Init(NinjaActor owner)
        {
            base.Init(owner);
            var g = Balance.Values.giant;
            Guard = new GuardMeter(g.guardMax, g.guardRefillPerSecond);
        }

        public override void ResetForSpawn()
        {
            base.ResetForSpawn();
            Guard.Refill();
            Blocking = false;
            brokenUntil = 0f;
            blockPressedAt = -10f;
        }

        public override void Step(InputFrame input, float dt)
        {
            var g = Balance.Values.giant;
            bool canAct = !ctrl.Stunned && !Broken;
            if (CurrentAction == "guard_break" && !Broken) CurrentAction = null;

            if (input.specialPressed && canAct) blockPressedAt = Time.time;
            bool wantBlock = input.specialHeld && canAct && !attack.Running;
            if (wantBlock != Blocking)
            {
                Blocking = wantBlock;
                CurrentAction = Blocking ? "block" : null;
            }
            ctrl.SpeedMultiplier = Blocking ? g.blockSpeedMultiplier : 1f;
            Guard.Tick(dt, Blocking);

            if (input.attackPressed && canAct && !Blocking && !attack.Running)
            {
                attack.Start(A("giant.smash"));
                CurrentAction = "smash";
                ctrl.FacingLocked = true;
                ctrl.MoveMultiplier = ctrl.Grounded ? 0f : 0.5f;
                Sfx.Play("sfx_giant_kanabo_whoosh", transform.position);
            }
            if (attack.Running)
            {
                bool hitStarted = attack.Elapsed < A("giant.smash").startup && attack.Elapsed + dt >= A("giant.smash").startup;
                if (hitStarted)
                {
                    Vfx.Play("vfx_kanabo_impact", Point(1.6f, 0.1f), ctrl.Facing, Palette.Giant);
                    Sfx.Play("sfx_giant_kanabo_impact", transform.position);
                }
                if (attack.Tick(dt))
                {
                    ctrl.FacingLocked = false;
                    ctrl.MoveMultiplier = 1f;
                    CurrentAction = null;
                }
            }
        }

        // Block and parry. Hazards and pits are never blocked.
        public bool Filter(ref DamageInfo info)
        {
            if (!isActiveAndEnabled || Broken) return true;
            if (info.Has(DamageTags.Hazard) || info.Has(DamageTags.Pit)) return true;
            var g = Balance.Values.giant;

            if (Blocking && BlockMath.IsParry(blockPressedAt, Time.time, g.parryWindowSeconds))
            {
                var target = info.source != null ? info.source.GetComponentInParent<IParryable>() : null;
                if (target != null && info.Has(DamageTags.Melee)) target.OnParried(g.parryEnemyStunSeconds, g.parryBossStaggerSeconds);
                Vfx.Play("vfx_parry_flash", (Vector2)transform.position + new Vector2(ctrl.Facing * 0.8f, 1.3f), ctrl.Facing, Palette.Gold);
                Sfx.Play("sfx_giant_parry", transform.position);
                actor.NotifyParry();
                blockPressedAt = -10f;
                return false;
            }
            if (!Blocking) return true;

            bool broke = Guard.Drain(info.amount);
            info.amount = BlockMath.Reduce(info.amount, g.blockDamageReduction);
            info.knockback *= 0.3f;
            info.heavy = false;
            Vfx.Play("vfx_block_spark", (Vector2)transform.position + new Vector2(ctrl.Facing * 0.8f, 1.3f), ctrl.Facing);
            Sfx.Play("sfx_giant_block_hit", transform.position);
            if (broke)
            {
                Blocking = false;
                brokenUntil = Time.time + g.guardBreakStunSeconds;
                ctrl.Stun(g.guardBreakStunSeconds);
                ctrl.SpeedMultiplier = 1f;
                CurrentAction = "guard_break";
                Vfx.Play("vfx_guard_break", (Vector2)transform.position + Vector2.up * 1.5f, ctrl.Facing);
                Sfx.Play("sfx_giant_guard_break", transform.position);
            }
            return true;
        }

        public override void Interrupt()
        {
            if (Blocking) return; // blocked hits do not cancel the block
            base.Interrupt();
        }
    }
}
