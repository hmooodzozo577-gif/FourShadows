using System;
using FourShadows.Audio;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Ninja;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Bosses
{
    public enum BossState { Waiting, Intro, Idle, Windup, Active, Recover, Transition, Staggered, Dead }

    // Boss 1, The Lord's Finest Ninja (brief 7.3 Boss). Phases and attack tables come from
    // specs/bosses/boss_finest_ninja.json: the phase changes every 150 HP with a 1 s invulnerable transition,
    // and a hit never skips a phase (HP stops at the phase boundary). Every attack has a telegraph of at
    // least the boss minimum (0.5 s) and a punishable recovery. Each phase favours a different ninja:
    //   P1 dash_cut / triple_slash (Sword), P2 kunai_fan / teleport_strike (Smoke's phase),
    //   P3 ledge_hop + shuriken_barrage (Guns' range), P4 charge_slash and ground_slam with a gold parry glint (Giant).
    // D2: a Life-Swap does not reset the boss; BossArena puts him in Waiting and he keeps his HP and phase.
    public class BossBrain : MonoBehaviour, IFacing, IParryable
    {
        public BossSpec Spec { get; private set; }
        public Health Health { get; private set; }
        public Figure Figure { get; private set; }
        public BossState State { get; private set; } = BossState.Waiting;
        public int Phase { get; private set; }               // 0-based
        public string CurrentAttack => attack != null ? attack.id : null;
        public int Facing { get; private set; } = -1;
        public event Action<int> PhaseChanged;               // new 0-based phase
        public event Action<BossBrain> Defeated;
        public event Action<string> AttackStarted;           // tests and QA logs

        Rigidbody2D rb;
        CapsuleCollider2D body;
        Hurtbox hurtbox;
        Hitbox hitbox;
        Rect arena;
        float floorY;
        Vector2 home;
        System.Random rng = new System.Random(600);
        BossAttackSpec attack;
        float stateTime, stateLength, travelled, nextPulse;
        int pulsesDone;
        string queued;
        Vector2 hopFrom, hopTo;
        bool onLedge;

        public static BossBrain Create(BossSpec spec, Vector2 at, Rect arena, float floorY, Transform parent = null)
        {
            var go = new GameObject(spec.id) { layer = Layers.Enemy };
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = at;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.freezeRotation = true;
            rb.gravityScale = 3f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var body = go.AddComponent<CapsuleCollider2D>();
            body.size = new Vector2(0.7f, 1.85f);
            body.offset = new Vector2(0f, 0.925f);
            body.sharedMaterial = new PhysicsMaterial2D("BossBody") { friction = 0f };

            var hb = new GameObject("Hurtbox") { layer = Layers.EnemyHurtbox };
            hb.transform.SetParent(go.transform, false);
            var box = hb.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(0.95f, 1.9f);
            box.offset = new Vector2(0f, 0.95f);

            var boss = go.AddComponent<BossBrain>();
            boss.Spec = spec;
            boss.rb = rb;
            boss.body = body;
            boss.arena = arena;
            boss.floorY = floorY;
            boss.home = at;
            boss.Health = go.AddComponent<Health>();
            boss.Health.team = Team.Enemy;
            boss.Health.ResetFull(spec.hp);
            boss.hurtbox = hb.AddComponent<Hurtbox>();
            boss.hurtbox.owner = boss.Health;
            var hitGo = new GameObject("Hitbox");
            hitGo.transform.SetParent(go.transform, false);
            boss.hitbox = hitGo.AddComponent<Hitbox>();
            boss.hitbox.Init(Team.Enemy, go.transform, boss);
            boss.Figure = Figure.Build(go.transform, new FigureStyle
            {
                width = 0.72f, height = 1.9f, rim = Palette.EnemyRim, eye = Palette.Gold, armor = Palette.Vermilion,
                weapon = WeaponShape.BossBlade, sortingLayer = "Enemies",
                rig = "boss_finest_ninja",
            });
            boss.Health.Damaged += boss.OnDamaged;
            boss.Health.Died += boss.OnDied;
            return boss;
        }

        // ---- control from BossArena ----

        public void Engage()
        {
            if (State == BossState.Dead) return;
            gameObject.SetActive(true);
            rb.simulated = true;
            Enter(BossState.Intro, 1.2f);
            Vfx.Play("vfx_boss_teleport", (Vector2)transform.position + Vector2.up, Facing, Palette.EnemyRim);
        }

        // After a Life-Swap: back to the arena's spawn point, idle, keeping HP and phase (D2).
        public void Disengage()
        {
            if (State == BossState.Dead) return;
            hitbox.Off();
            attack = null;
            queued = null;
            onLedge = false;
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.position = home;
            transform.position = home;
            rb.linearVelocity = Vector2.zero;
            Figure.SetAlpha(1f);
            Enter(BossState.Waiting);
        }

        // ---- loop ----

        NinjaActor Target
        {
            get
            {
                var a = SquadManager.Active;
                return a != null && !a.IsDead && a.gameObject.activeInHierarchy ? a : null;
            }
        }

        void Enter(BossState s, float length = 0f)
        {
            State = s;
            stateTime = 0f;
            stateLength = length;
        }

        void FixedUpdate()
        {
            if (State == BossState.Dead || State == BossState.Waiting) { UpdateFigure(0f); return; }
            float dt = Time.fixedDeltaTime;
            stateTime += dt;
            var target = Target;
            Vector2 me = transform.position;
            Vector2 to = target != null ? (Vector2)target.transform.position - me : Vector2.zero;
            float dist = Mathf.Abs(to.x);
            float move = 0f;
            bool keepVelocity = false;

            switch (State)
            {
                case BossState.Intro:
                case BossState.Transition:
                case BossState.Staggered:
                    if (target != null && State != BossState.Staggered) Facing = to.x >= 0 ? 1 : -1;
                    if (stateTime >= stateLength) Enter(BossState.Idle, IdleLength());
                    break;

                case BossState.Idle:
                    if (target == null) break;
                    Facing = to.x >= 0 ? 1 : -1;
                    bool ranged = Phase == 1 || Phase == 2;
                    if (!onLedge)
                    {
                        if (!ranged && dist > 3f) move = Facing * 3.2f;
                        else if (ranged && dist < 5f) move = -Facing * 3.0f;
                        else if (ranged && dist > 9f) move = Facing * 3.0f;
                    }
                    if (stateTime >= stateLength) StartWindup(PickAttack(dist));
                    break;

                case BossState.Windup:
                    if (target != null && attack.id != "dash_cut" && attack.id != "charge_slash") Facing = to.x >= 0 ? 1 : -1;
                    if (attack.id == "teleport_strike") TeleportWindup(target);
                    if (stateTime >= stateLength) StartActive(target);
                    break;

                case BossState.Active:
                    keepVelocity = ActiveStep(target, dt, out move);
                    if (stateTime >= stateLength) EndActive();
                    break;

                case BossState.Recover:
                    if (stateTime >= stateLength)
                    {
                        // From a ledge he throws once, then comes down: every ninja can reach him (D7, "beatable by every ninja").
                        if (onLedge) DropFromLedge();
                        Enter(BossState.Idle, IdleLength());
                    }
                    break;
            }

            if (!keepVelocity && rb.bodyType == RigidbodyType2D.Dynamic)
                rb.linearVelocity = new Vector2(move, rb.linearVelocity.y);
            ClampToArena();
            UpdateFigure(move);
        }

        float IdleLength()
        {
            var p = Spec.phases[Phase];
            return Mathf.Lerp(p.idleMin, p.idleMax, (float)rng.NextDouble());
        }

        BossAttackSpec PickAttack(float dist)
        {
            if (!string.IsNullOrEmpty(queued))
            {
                var q = Spec.Attack(queued);
                queued = null;
                if (q != null) return q;
            }
            var p = Spec.phases[Phase];
            float total = 0f;
            foreach (var w in p.weights) total += w;
            float roll = (float)rng.NextDouble() * total;
            for (int i = 0; i < p.attacks.Length; i++)
            {
                roll -= p.weights[i];
                if (roll <= 0f) return Spec.Attack(p.attacks[i]);
            }
            return Spec.Attack(p.attacks[p.attacks.Length - 1]);
        }

        void StartWindup(BossAttackSpec a)
        {
            attack = a;
            float min = Balance.Values.feel.bossTelegraphMinSeconds;
            Enter(BossState.Windup, Mathf.Max(a.windup, min));
            AttackStarted?.Invoke(a.id);
            Debug.Log($"[Boss] phase {Phase + 1} {a.id}");
            bool parryCue = a.parryable && (a.telegraphTint == "gold" || a.id == "charge_slash");
            Color glint = parryCue ? Palette.Gold : Palette.EnemyEye;
            if (a.telegraph == "vfx_boss_teleport")
                Vfx.Play("vfx_boss_teleport", (Vector2)transform.position + Vector2.up, Facing, Palette.EnemyRim);
            else
                Vfx.Play(string.IsNullOrEmpty(a.telegraph) ? "vfx_telegraph_glint" : a.telegraph,
                    (Vector2)transform.position + new Vector2(Facing * 0.3f, 1.65f), Facing, glint);
            Sfx.Play(parryCue ? "sfx_boss_parry_glint" : "sfx_boss_telegraph_glint", transform.position);
            Figure.Flash(0.08f);
            if (onLedge && (a.id == "dash_cut" || a.id == "charge_slash" || a.id == "ground_slam" || a.id == "triple_slash")) DropFromLedge();
        }

        // Teleport strike: he vanishes in smoke during the first half of the windup and reappears behind
        // the target for the second half, so the strike is always seen before it lands.
        void TeleportWindup(NinjaActor target)
        {
            float half = stateLength * 0.5f;
            if (stateTime < half) { Figure.SetAlpha(Mathf.Clamp01(1f - stateTime / half)); return; }
            if (stateTime - Time.fixedDeltaTime < half && target != null)
            {
                float side = -target.Controller.Facing;
                var dest = new Vector2(target.transform.position.x + side * 1.4f, Mathf.Max(target.transform.position.y, floorY));
                dest.x = Mathf.Clamp(dest.x, arena.xMin + 0.8f, arena.xMax - 0.8f);
                rb.position = dest;
                transform.position = dest;
                rb.linearVelocity = Vector2.zero;
                Facing = target.transform.position.x >= dest.x ? 1 : -1;
                Vfx.Play("vfx_boss_teleport", dest + Vector2.up, Facing, Palette.EnemyRim);
                Sfx.Play("sfx_boss_teleport", dest);
            }
            Figure.SetAlpha(1f);
        }

        void StartActive(NinjaActor target)
        {
            Enter(BossState.Active, Mathf.Max(0.05f, attack.active));
            travelled = 0f;
            pulsesDone = 0;
            nextPulse = 0f;
            Figure.SetAlpha(1f);
            switch (attack.id)
            {
                case "dash_cut":
                case "charge_slash":
                    HitOn(new[] { 0.2f, 0.2f, 1.5f, 1.6f }, attack.id == "charge_slash");
                    Sfx.Play(attack.id == "charge_slash" ? "sfx_boss_heavy_charge" : "sfx_boss_dash", transform.position);
                    break;
                case "ground_slam":
                {
                    // A shock wave along the ground on both sides (P1: 1.75 u each side, 0.6 u high): jump it,
                    // block it, or parry the slam at the gold flash.
                    float half = attack.waveHalfWidth > 0f ? attack.waveHalfWidth : attack.range * 0.5f;
                    float high = attack.waveHeight > 0f ? attack.waveHeight : 0.6f;
                    HitOn(new[] { -half, 0f, half * 2f, high }, true);
                    Sfx.Play("sfx_boss_heavy_charge", transform.position);
                    Vfx.Play("vfx_boss_slam", transform.position, Facing);
                    Vfx.Play("vfx_dust_land", transform.position + Vector3.right * half * 0.6f, 1);
                    Vfx.Play("vfx_dust_land", transform.position - Vector3.right * half * 0.6f, -1);
                    CombatFeel.ShakeScreen(0.25f, 0.2f);
                    break;
                }
                case "teleport_strike":
                    HitOn(new[] { 0.1f, 0.2f, attack.range, 1.5f }, false);
                    Sfx.Play("sfx_enemy_swing", transform.position);
                    Vfx.Play("vfx_slash_enemy", (Vector2)transform.position + new Vector2(Facing * 1f, 0.9f), Facing, Palette.EnemyRim);
                    break;
                case "kunai_fan":
                    ThrowFan(target);
                    break;
                case "ledge_hop":
                    BeginHop();
                    break;
            }
        }

        // Returns true when the attack sets the velocity itself.
        bool ActiveStep(NinjaActor target, float dt, out float move)
        {
            move = 0f;
            switch (attack.id)
            {
                case "dash_cut":
                case "charge_slash":
                    if (travelled < attack.range && !WallAhead())
                    {
                        float v = attack.speed;
                        rb.linearVelocity = new Vector2(Facing * v, rb.linearVelocity.y);
                        travelled += v * dt;
                        return true;
                    }
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    hitbox.Off();
                    return true;

                case "triple_slash":
                {
                    int count = Mathf.Max(1, attack.count);
                    float every = attack.active / count;
                    if (pulsesDone < count && stateTime >= nextPulse)
                    {
                        HitOn(new[] { 0.1f, 0.2f, attack.range, 1.5f }, false);
                        Sfx.Play("sfx_enemy_swing", transform.position);
                        Vfx.Play("vfx_slash_enemy", (Vector2)transform.position + new Vector2(Facing * 0.9f, 0.9f), Facing, Palette.EnemyRim);
                        pulsesDone++;
                        nextPulse = pulsesDone * every;
                    }
                    else if (stateTime >= nextPulse - every + 0.12f) hitbox.Off();
                    move = Facing * 1.5f;
                    return false;
                }

                case "teleport_strike":
                    if (stateTime > 0.12f) hitbox.Off();
                    return false;

                case "shuriken_barrage":
                {
                    int count = Mathf.Max(1, attack.count);
                    float every = attack.active / count;
                    if (pulsesDone < count && stateTime >= nextPulse)
                    {
                        Throw(target, "proj_shuriken", 0f);
                        pulsesDone++;
                        nextPulse = pulsesDone * every;
                    }
                    if (target != null) Facing = target.transform.position.x >= transform.position.x ? 1 : -1;
                    return false;
                }

                case "ledge_hop":
                {
                    float t = Mathf.Clamp01(stateTime / stateLength);
                    var p = Vector2.Lerp(hopFrom, hopTo, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 3f);
                    rb.MovePosition(p);
                    return true;
                }
            }
            return false;
        }

        void EndActive()
        {
            hitbox.Off();
            if (attack.id == "ledge_hop")
            {
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.linearVelocity = Vector2.zero;
                onLedge = true;
                queued = "shuriken_barrage";
                Enter(BossState.Idle, 0.15f);   // the barrage follows from the ledge after its own telegraph
                return;
            }
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            float min = Balance.Values.boss != null ? Balance.Values.boss.attackRecoverMinSeconds : 0.6f;
            Enter(BossState.Recover, Mathf.Max(attack.recover, min));
        }

        void HitOn(float[] box, bool heavy)
        {
            var info = new DamageInfo
            {
                amount = attack.damage, source = gameObject, heavy = heavy,
                tags = attack.parryable ? DamageTags.Melee | DamageTags.Parryable : DamageTags.Melee, attackId = Spec.id + "." + attack.id,
            };
            hitbox.On(box, info, attack.knockback);
        }

        void ThrowFan(NinjaActor target)
        {
            // P1 gives the fan's angles; without them the kunai spread evenly over 36 degrees.
            if (attack.angles != null && attack.angles.Length > 0)
            {
                foreach (var a in attack.angles) Throw(target, "proj_kunai", a);
                return;
            }
            int count = Mathf.Max(1, attack.count);
            float spread = 36f;
            for (int i = 0; i < count; i++)
            {
                float offset = count == 1 ? 0f : -spread * 0.5f + spread * i / (count - 1);
                Throw(target, "proj_kunai", offset);
            }
        }

        void Throw(NinjaActor target, string sprite, float angleOffset)
        {
            Vector2 from = (Vector2)transform.position + new Vector2(Facing * 0.5f, 1.2f);
            Vector2 aim = target != null ? (Vector2)target.transform.position + Vector2.up * 0.7f - from : new Vector2(Facing, 0f);
            float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg + angleOffset;
            var dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            var info = new DamageInfo { amount = attack.damage, source = gameObject, tags = DamageTags.Projectile, attackId = Spec.id + "." + attack.id };
            var p = Projectile.Spawn(sprite, from, dir * attack.speed, attack.range, 0.15f, Team.Enemy, info, attack.knockback,
                "vfx_hit_spark", "sfx_enemy_arrow_hit");
            var sr = p.GetComponent<SpriteRenderer>();
            sr.color = Palette.Gold;
            p.transform.localScale = new Vector3(0.45f, 0.12f, 1f);
            p.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            Sfx.Play(sprite == "proj_shuriken" ? "sfx_boss_shuriken_throw" : "sfx_boss_kunai_throw", from, 0.8f);
        }

        void BeginHop()
        {
            hopFrom = transform.position;
            var ledges = Spec.ledges;
            Vector2 best = hopFrom;
            if (ledges != null && ledges.Length > 0)
            {
                // the ledge furthest from the target, so he throws from range
                var t = Target;
                float tx = t != null ? t.transform.position.x : hopFrom.x;
                float bestScore = -1f;
                foreach (var l in ledges)
                {
                    var c = new Vector2(arena.xMin + l.x + l.z * 0.5f, floorY + l.y);
                    float score = Mathf.Abs(c.x - tx) + (float)rng.NextDouble();
                    if (score > bestScore) { bestScore = score; best = c; }
                }
            }
            hopTo = best;
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = Vector2.zero;
            Sfx.Play("sfx_boss_jump", transform.position);
        }

        void DropFromLedge()
        {
            onLedge = false;
            rb.bodyType = RigidbodyType2D.Dynamic;
            // fall through the one-way ledge to the arena floor
            var floor = new Vector2(transform.position.x, floorY);
            rb.position = floor;
            transform.position = floor;
            Vfx.Play("vfx_dust_land", floor, Facing, Palette.Paper);
        }

        bool WallAhead()
        {
            float x = transform.position.x + Facing * 0.6f;
            return x <= arena.xMin + 0.6f || x >= arena.xMax - 0.6f;
        }

        void ClampToArena()
        {
            if (arena.width <= 0f) return;
            var p = rb.position;
            float cx = Mathf.Clamp(p.x, arena.xMin + 0.6f, arena.xMax - 0.6f);
            if (!Mathf.Approximately(cx, p.x))
            {
                rb.position = new Vector2(cx, p.y);
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            }
            if (p.y < floorY - 2f) { rb.position = new Vector2(cx, floorY + 0.05f); rb.linearVelocity = Vector2.zero; }
        }

        // ---- damage ----

        void OnDamaged(DamageInfo info, float dealt)
        {
            if (dealt <= 0f || State == BossState.Dead) return;
            Figure.Flash(0.1f);
            Sfx.Play("sfx_enemy_hit", transform.position, 1f);
            int next = Spec.PhaseForHp(Health.current);
            if (next > Phase && !Health.IsDead)
            {
                // A hit never skips a phase: HP stops at the boundary and the transition starts.
                Health.current = Mathf.Max(Health.current, Spec.phases[Phase].hpTo);
                BeginTransition(Phase + 1);
            }
        }

        void BeginTransition(int next)
        {
            Phase = next;
            hitbox.Off();
            attack = null;
            queued = null;
            if (onLedge) DropFromLedge();
            rb.bodyType = RigidbodyType2D.Dynamic;
            float inv = Spec.transitionInvulnerable > 0f ? Spec.transitionInvulnerable : 1f;
            Health.SetInvulnerable(inv);
            Enter(BossState.Transition, inv);
            Vfx.Play(string.IsNullOrEmpty(Spec.transitionVfx) ? "vfx_boss_phase_change" : Spec.transitionVfx,
                (Vector2)transform.position + Vector2.up, Facing, Palette.Gold);
            Sfx.Play("sfx_boss_phase_change", transform.position);
            Debug.Log($"[Boss] phase {Phase + 1} at {Health.current:0} HP");
            PhaseChanged?.Invoke(Phase);
        }

        // D4: a parry staggers a boss for 0.6 s.
        public void OnParried(float enemyStunSeconds, float bossStaggerSeconds)
        {
            if (State == BossState.Dead || State == BossState.Transition) return;
            hitbox.Off();
            attack = null;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            Enter(BossState.Staggered, bossStaggerSeconds);
            Vfx.Play("vfx_stun_stars", (Vector2)transform.position + Vector2.up * 2.1f, Facing, Palette.Gold);
            Debug.Log("[Boss] parried: staggered " + bossStaggerSeconds + " s");
        }

        void OnDied(DamageInfo info)
        {
            Enter(BossState.Dead);
            hitbox.Off();
            hurtbox.SetVulnerable(false);
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
            body.enabled = false;
            Vfx.Play("vfx_defeat_smoke", (Vector2)transform.position + Vector2.up * 0.9f, Facing, Palette.Smoke);
            Sfx.Play("sfx_boss_defeat", transform.position);
            Debug.Log("[Boss] defeated");
            Defeated?.Invoke(this);
            StartCoroutine(Fade());
        }

        System.Collections.IEnumerator Fade()
        {
            float t = 0f;
            while (t < 1.2f)
            {
                t += Time.unscaledDeltaTime;
                Figure.SetAlpha(1f - t / 1.2f);
                yield return null;
            }
            gameObject.SetActive(false);
        }

        BossState lastState = BossState.Waiting;
        string lastAttack;

        // The design rig's clips (B4 boss set): <attack>_windup, <attack>, <attack>_recover for each attack,
        // fitted to the state's length from the spec; intro, phase_transition, stagger and defeat.
        void AnimateRig(float move)
        {
            string id = attack != null ? attack.id : null;
            bool restart = State != lastState || id != lastAttack;
            lastState = State;
            lastAttack = id;
            string clip;
            switch (State)
            {
                case BossState.Intro: clip = "intro"; break;
                case BossState.Windup: clip = id + "_windup"; break;
                case BossState.Active: clip = id; break;
                case BossState.Recover: clip = id + "_recover"; break;
                case BossState.Transition: clip = "phase_transition"; break;
                case BossState.Staggered: clip = "stagger"; break;
                case BossState.Dead: clip = "defeat"; break;
                default: clip = Mathf.Abs(move) > 0.1f ? "run" : "idle"; break;
            }
            var data = Figure.Rig.Find(clip);
            if (data == null) { Figure.Play(Mathf.Abs(move) > 0.1f ? "run" : "idle"); return; }
            float speed = 1f;
            if (!data.loop && stateLength > 0.05f) speed = Mathf.Clamp(data.length / stateLength, 0.4f, 3f);
            Figure.Play(clip, speed, restart && !data.loop);
        }

        void UpdateFigure(float move)
        {
            Figure.SetFacing(Facing);
            if (Figure.Rig != null) { AnimateRig(move); return; }
            float arm = 25f, lean = 0f;
            switch (State)
            {
                case BossState.Windup: arm = 130f; lean = -10f; break;
                case BossState.Active: arm = -75f; lean = 18f; break;
                case BossState.Recover: arm = -45f; lean = 6f; break;
                case BossState.Staggered: arm = -30f; lean = -12f + Mathf.Sin(Time.time * 10f) * 6f; break;
                case BossState.Transition: arm = 90f; lean = Mathf.Sin(Time.time * 20f) * 4f; break;
                case BossState.Intro: arm = 60f; break;
                default:
                    if (Mathf.Abs(move) > 0.1f) { arm = 15f + Mathf.Sin(Time.time * 12f) * 22f; lean = 6f; }
                    break;
            }
            Figure.SetArm(arm);
            Figure.SetLean(lean);
        }
    }
}
