using System;
using FourShadows.Audio;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.Pickups;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Enemies
{
    public enum EnemyState { Idle, Patrol, Alert, Chase, Windup, Attack, Recover, BackOff, Hurt, Stunned, Dead }

    // Brief 7.3: the enemy state machine (Idle, Patrol, Alert, Chase, Windup, Attack, Recover, Hurt, Stunned,
    // Dead), parameterised by specs/enemies/<id>.json. Melee enemies chase and slash; ranged enemies
    // ("keepDistance" in the spec) hold their distance and shoot straight arrows. Telegraphs use
    // vfx_telegraph_glint and last at least the minimum in balance.json.
    public class EnemyBrain : MonoBehaviour, IFacing, IParryable
    {
        public EnemySpec Spec { get; private set; }
        public EnemyState State { get; private set; } = EnemyState.Idle;
        public Health Health { get; private set; }
        public Figure Figure { get; private set; }
        public int Facing { get; private set; } = 1;
        public bool Ranged => Spec != null && Spec.keepDistanceMax > 0f;
        public event Action<EnemyBrain> Defeated;
        public event Action<EnemyBrain, EnemyState> StateChanged;

        Rigidbody2D rb;
        CapsuleCollider2D body;
        Hurtbox hurtbox;
        Hitbox hitbox;
        SpriteRenderer alertMark;
        Vector2 spawnPos;
        int spawnFacing;
        float stateTime, stateLength, cooldownLeft, knockUntil, idleUntil;
        int patrolDir = 1;
        EnemyAttackSpec attack;

        public static EnemyBrain Create(EnemySpec spec, Vector2 at, int facing, Transform parent = null)
        {
            var go = new GameObject(spec.id) { layer = Layers.Enemy };
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = at;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.freezeRotation = true;
            rb.gravityScale = 3f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var body = go.AddComponent<CapsuleCollider2D>();
            body.size = new Vector2(0.6f, 1.55f);
            body.offset = new Vector2(0f, 0.775f);
            body.sharedMaterial = new PhysicsMaterial2D("EnemyBody") { friction = 0f };

            var hb = new GameObject("Hurtbox") { layer = Layers.EnemyHurtbox };
            hb.transform.SetParent(go.transform, false);
            var box = hb.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(0.8f, 1.6f);
            box.offset = new Vector2(0f, 0.8f);

            var brain = go.AddComponent<EnemyBrain>();
            brain.Health = go.AddComponent<Health>();
            brain.Health.team = Team.Enemy;
            brain.hurtbox = hb.AddComponent<Hurtbox>();
            brain.hurtbox.owner = brain.Health;
            var hitGo = new GameObject("Hitbox");
            hitGo.transform.SetParent(go.transform, false);
            brain.hitbox = hitGo.AddComponent<Hitbox>();
            brain.Init(spec, facing);
            return brain;
        }

        public void Init(EnemySpec spec, int facing)
        {
            Spec = spec;
            rb = GetComponent<Rigidbody2D>();
            body = GetComponent<CapsuleCollider2D>();
            if (Health == null) Health = GetComponent<Health>();
            if (hurtbox == null) hurtbox = GetComponentInChildren<Hurtbox>();
            if (hitbox == null) hitbox = GetComponentInChildren<Hitbox>();
            hitbox.Init(Team.Enemy, transform, this);
            spawnPos = transform.position;
            spawnFacing = facing >= 0 ? 1 : -1;
            attack = spec.attacks != null && spec.attacks.Length > 0 ? spec.attacks[0] : null;
            if (Figure == null)
            {
                Figure = Figure.Build(transform, new FigureStyle
                {
                    width = 0.62f, height = 1.6f, rim = Palette.EnemyRim, eye = Palette.EnemyEye, armor = Palette.GiantArmor,
                    weapon = Ranged ? WeaponShape.Bow : WeaponShape.EnemyBlade, sortingLayer = "Enemies",
                    rig = string.IsNullOrEmpty(spec.rig) ? spec.id : spec.rig,
                });
                alertMark = ShapeArt.Add(transform, "Alert", ShapeArt.Triangle(0.3f, 0.36f), Palette.EnemyEye, new Vector2(0f, 2.05f), "Enemies", 20);
                alertMark.transform.localRotation = Quaternion.Euler(0, 0, -90f);
                alertMark.enabled = false;
            }
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
            ResetToSpawn();
        }

        // D2: after a Life-Swap every non-boss enemy returns to its spawn state.
        public void ResetToSpawn()
        {
            StopAllCoroutines();
            gameObject.SetActive(true);
            transform.position = spawnPos;
            rb.position = spawnPos;
            rb.linearVelocity = Vector2.zero;
            rb.simulated = true;
            body.enabled = true;
            Health.ResetFull(Spec.hp);
            hurtbox.SetVulnerable(true);
            hitbox.Off();
            Facing = spawnFacing;
            cooldownLeft = 0f;
            knockUntil = 0f;
            Figure.SetAlpha(1f);
            Figure.SetLean(0f);
            alertMark.enabled = false;
            Enter(Spec.patrolRange > 0f ? EnemyState.Patrol : EnemyState.Idle);
        }

        void Enter(EnemyState s, float length = 0f)
        {
            State = s;
            stateTime = 0f;
            stateLength = length;
            StateChanged?.Invoke(this, s);
        }

        NinjaActor Target
        {
            get
            {
                var a = SquadManager.Active;
                return a != null && !a.IsDead && a.gameObject.activeInHierarchy ? a : null;
            }
        }

        void FixedUpdate()
        {
            if (State == EnemyState.Dead) return;
            float dt = Time.fixedDeltaTime;
            stateTime += dt;
            cooldownLeft -= dt;
            if (transform.position.y < LevelBounds.KillY) { Health.Kill(DamageInfo.Simple(0f, null, DamageTags.Pit)); return; }

            var target = Target;
            Vector2 me = transform.position;
            Vector2 to = target != null ? (Vector2)target.transform.position - me : Vector2.zero;
            float dist = target != null ? Mathf.Abs(to.x) : float.MaxValue;
            float move = 0f;

            switch (State)
            {
                case EnemyState.Idle:
                    if (Sees(target, to)) { Alert(); break; }
                    break;

                case EnemyState.Patrol:
                    if (Sees(target, to)) { Alert(); break; }
                    if (Time.time < idleUntil) break;
                    float offset = me.x - spawnPos.x;
                    if ((patrolDir > 0 && offset > Spec.patrolRange) || (patrolDir < 0 && offset < -Spec.patrolRange) || !GroundAhead(patrolDir) || WallAhead(patrolDir))
                    {
                        patrolDir = -patrolDir;
                        idleUntil = Time.time + 1f;
                        break;
                    }
                    Facing = patrolDir;
                    move = patrolDir * Spec.speed * 0.4f;
                    break;

                case EnemyState.Alert:
                    if (target != null) Facing = to.x >= 0 ? 1 : -1;
                    if (stateTime >= stateLength) { alertMark.enabled = false; Enter(EnemyState.Chase); }
                    break;

                case EnemyState.Chase:
                    if (target == null || dist > Spec.loseSight || Mathf.Abs(to.y) > 6f) { Enter(EnemyState.Patrol); break; }
                    Facing = to.x >= 0 ? 1 : -1;
                    if (Ranged) move = RangedMove(to, dist);
                    else if (dist > attack.reach * 0.8f) move = Facing * Spec.speed;
                    if (move != 0f && (!GroundAhead(Math.Sign(move)) || WallAhead(Math.Sign(move)))) move = 0f;
                    bool inRange = Ranged ? dist <= Mathf.Max(Spec.keepDistanceMax, attack.range) && Mathf.Abs(to.y) < 3f
                                          : dist <= attack.reach && Mathf.Abs(to.y) < 1.4f;
                    if (inRange && cooldownLeft <= 0f) StartWindup();
                    break;

                case EnemyState.Windup:
                    if (target != null && Ranged) Facing = to.x >= 0 ? 1 : -1;
                    if (stateTime >= stateLength) StartAttack(target);
                    break;

                case EnemyState.Attack:
                    if (stateTime >= stateLength)
                    {
                        hitbox.Off();
                        Enter(EnemyState.Recover, Mathf.Max(0.05f, attack.recover));
                    }
                    break;

                case EnemyState.Recover:
                    if (stateTime >= stateLength)
                    {
                        if (!Ranged && Spec.backOffSeconds > 0f) Enter(EnemyState.BackOff, Spec.backOffSeconds);
                        else Enter(EnemyState.Chase);
                    }
                    break;

                case EnemyState.BackOff:
                    if (target != null) Facing = to.x >= 0 ? 1 : -1;
                    move = -Facing * Spec.speed * 0.5f;
                    if (!GroundAhead(Math.Sign(move)) || WallAhead(Math.Sign(move))) move = 0f;
                    if (stateTime >= stateLength) Enter(EnemyState.Chase);
                    break;

                case EnemyState.Hurt:
                case EnemyState.Stunned:
                    if (stateTime >= stateLength) Enter(target != null ? EnemyState.Chase : EnemyState.Patrol);
                    break;
            }

            if (Time.time >= knockUntil)
                rb.linearVelocity = new Vector2(move, rb.linearVelocity.y);
            UpdateFigure(move);
        }

        float RangedMove(Vector2 to, float dist)
        {
            if (dist < Spec.keepDistanceMin) return -Facing * Spec.speed;
            if (dist > Spec.keepDistanceMax) return Facing * Spec.speed;
            return 0f;
        }

        bool Sees(NinjaActor target, Vector2 to)
        {
            if (target == null) return false;
            if (Mathf.Abs(to.x) > Spec.sight || Mathf.Abs(to.y) > 3.5f) return false;
            Vector2 eye = (Vector2)transform.position + Vector2.up * 1.3f;
            Vector2 aim = (Vector2)target.transform.position + Vector2.up * 0.8f;
            return !Physics2D.Linecast(eye, aim, Layers.Solid);
        }

        void Alert()
        {
            alertMark.enabled = true;
            Sfx.Play("sfx_enemy_alert", transform.position, 0.8f);
            Enter(EnemyState.Alert, Spec.alertSeconds);
        }

        bool GroundAhead(int dir)
        {
            Vector2 probe = (Vector2)transform.position + new Vector2(dir * 0.55f, 0.2f);
            return Physics2D.Raycast(probe, Vector2.down, 1.2f, Layers.Walkable);
        }

        bool WallAhead(int dir)
        {
            Vector2 probe = (Vector2)transform.position + new Vector2(0f, 0.6f);
            return Physics2D.Raycast(probe, new Vector2(dir, 0f), 0.5f, Layers.Solid);
        }

        void StartWindup()
        {
            float windup = Mathf.Max(attack.windup, Balance.Values.feel.enemyTelegraphMinSeconds);
            cooldownLeft = attack.cooldown; // measured from the start of the windup: an archer shoots every 2 s
            Enter(EnemyState.Windup, windup);
            Vector2 glint = (Vector2)transform.position + new Vector2(Facing * 0.25f, 1.35f);
            Vfx.Play(string.IsNullOrEmpty(attack.telegraph) ? "vfx_telegraph_glint" : attack.telegraph, glint, Facing, Palette.EnemyEye);
            Sfx.Play(Ranged ? "sfx_enemy_arrow_draw" : "sfx_boss_telegraph_glint", transform.position, 0.6f);
            Figure.Flash(0.06f);
        }

        void StartAttack(NinjaActor target)
        {
            if (Ranged)
            {
                Vector2 from = (Vector2)transform.position + new Vector2(Facing * 0.45f, 1.1f);
                Vector2 dir = new Vector2(Facing, 0f);
                if (target != null)
                {
                    Vector2 aim = (Vector2)target.transform.position + Vector2.up * 0.75f - from;
                    if (Mathf.Sign(aim.x) == Facing)
                    {
                        float angle = Mathf.Clamp(Mathf.Atan2(aim.y, Mathf.Abs(aim.x)) * Mathf.Rad2Deg, -30f, 30f);
                        dir = new Vector2(Facing * Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                    }
                }
                var info = new DamageInfo { amount = attack.damage, source = gameObject, tags = DamageTags.Projectile, attackId = Spec.id + "." + attack.id };
                var p = Projectile.Spawn("proj_arrow", from, dir * attack.speed, attack.range > 0f ? attack.range : 14f, 0.1f,
                    Team.Enemy, info, attack.knockback, "vfx_hit_spark", "sfx_enemy_arrow_hit");
                p.GetComponent<SpriteRenderer>().color = Palette.EnemyRim;
                Sfx.Play(string.IsNullOrEmpty(attack.sfx) ? "sfx_enemy_arrow_release" : attack.sfx, from);
                Enter(EnemyState.Attack, 0.1f);
            }
            else
            {
                var info = new DamageInfo
                {
                    amount = attack.damage, source = gameObject, tags = DamageTags.Melee | DamageTags.Parryable,
                    attackId = Spec.id + "." + attack.id,
                };
                hitbox.On(new[] { 0.1f, 0.15f, attack.reach, 1.2f }, info, attack.knockback);
                Sfx.Play(string.IsNullOrEmpty(attack.sfx) ? "sfx_enemy_swing" : attack.sfx, transform.position);
                Vfx.Play("vfx_slash_enemy", (Vector2)transform.position + new Vector2(Facing * 0.9f, 0.8f), Facing, Palette.EnemyRim);
                Enter(EnemyState.Attack, Mathf.Max(0.05f, attack.active));
            }
        }

        void OnDamaged(DamageInfo info, float dealt)
        {
            if (dealt <= 0f || State == EnemyState.Dead) return;
            hitbox.Off();
            Figure.Flash(0.1f);
            Sfx.Play("sfx_enemy_hit", transform.position, 0.9f);
            if (info.knockback.sqrMagnitude > 0.01f)
            {
                rb.linearVelocity = info.knockback;
                knockUntil = Time.time + 0.18f;
            }
            if (State != EnemyState.Stunned) Enter(EnemyState.Hurt, 0.25f);
            alertMark.enabled = false;
        }

        // D4: a parried enemy is stunned for 2 s.
        public void OnParried(float enemyStunSeconds, float bossStaggerSeconds)
        {
            if (State == EnemyState.Dead) return;
            hitbox.Off();
            Enter(EnemyState.Stunned, enemyStunSeconds);
            Vfx.Play("vfx_stun_stars", (Vector2)transform.position + Vector2.up * 1.9f, Facing, Palette.Gold);
        }

        void OnDied(DamageInfo info)
        {
            Enter(EnemyState.Dead);
            Figure.Play("death", 1f, true);
            hitbox.Off();
            hurtbox.SetVulnerable(false);
            alertMark.enabled = false;
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
            body.enabled = false;
            Vfx.Play("vfx_defeat_smoke", (Vector2)transform.position + Vector2.up * 0.8f, Facing, Palette.Smoke);
            Sfx.Play("sfx_enemy_defeat", transform.position);
            if (!info.Has(DamageTags.Pit)) RollDrop();
            Defeated?.Invoke(this);
            StartCoroutine(Fade());
        }

        void RollDrop()
        {
            var rng = LevelDirector.Instance != null ? LevelDirector.Instance.Rng : new System.Random();
            var drop = DropTable.Roll(rng, Spec.dropScroll, Spec.dropOrb);
            if (drop == Drop.None) return;
            var parent = LevelDirector.Instance != null ? LevelDirector.Instance.DropParent : null;
            Pickup.Create(drop, (Vector2)transform.position + Vector2.up * 0.05f, parent, true);
        }

        System.Collections.IEnumerator Fade()
        {
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.deltaTime;
                Figure.SetAlpha(1f - t / 0.6f);
                yield return null;
            }
            gameObject.SetActive(false);
        }

        EnemyState lastState = EnemyState.Dead;

        // The design rig's clips (B4 enemy set). Windup, attack, recover and stun clips are fitted to the
        // state's length from the spec, so the pose and the hitbox stay in step.
        void AnimateRig(float move)
        {
            bool restart = State != lastState;
            lastState = State;
            string clip;
            switch (State)
            {
                case EnemyState.Alert: clip = "alert"; break;
                case EnemyState.Windup: clip = "attack_windup"; break;
                case EnemyState.Attack: clip = "attack"; break;
                case EnemyState.Recover: clip = "recover"; break;
                case EnemyState.Hurt: clip = "hurt"; break;
                case EnemyState.Stunned: clip = "stun"; break;
                case EnemyState.Dead: clip = "death"; break;
                default: clip = Mathf.Abs(move) > 0.1f ? "walk" : "idle"; break;
            }
            float speed = 1f;
            var data = Figure.Rig.Find(clip);
            if (data != null && !data.loop && stateLength > 0.05f) speed = data.length / stateLength;
            if (!Figure.Play(clip, speed, restart && !(data != null && data.loop))) Figure.Play("idle");
        }

        void UpdateFigure(float move)
        {
            Figure.SetFacing(Facing);
            if (Figure.Rig != null) { AnimateRig(move); return; }
            float arm = 20f, lean = 0f;
            switch (State)
            {
                case EnemyState.Windup: arm = Ranged ? 90f : 120f; lean = Ranged ? 0f : -8f; break;
                case EnemyState.Attack: arm = Ranged ? 90f : -70f; lean = Ranged ? 0f : 14f; break;
                case EnemyState.Recover: arm = Ranged ? 70f : -50f; lean = 4f; break;
                case EnemyState.Hurt: arm = 60f; lean = -14f; break;
                case EnemyState.Stunned: arm = -30f; lean = -10f + Mathf.Sin(Time.time * 9f) * 6f; break;
                case EnemyState.Alert: arm = 50f; break;
                default:
                    if (Mathf.Abs(move) > 0.1f) { arm = 15f + Mathf.Sin(Time.time * 12f) * 22f; lean = 5f; }
                    break;
            }
            Figure.SetArm(arm);
            Figure.SetLean(lean);
        }
    }
}
