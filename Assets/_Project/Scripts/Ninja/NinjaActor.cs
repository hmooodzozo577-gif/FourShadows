using System;
using FourShadows.Audio;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Level;
using FourShadows.Player;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Ninja
{
    // One ninja of the squad: body, controller, kit, health, hurtbox, pit recovery and the figure.
    // Only the active ninja's object is active. Each physics step it reads the latched input, moves,
    // runs the kit and then tells the input hub that the presses were used.
    public class NinjaActor : MonoBehaviour
    {
        public string Id { get; private set; }
        public NinjaBalance Stats { get; private set; }
        public PlayerController Controller { get; private set; }
        public Health Health { get; private set; }
        public Hurtbox Hurtbox { get; private set; }
        public NinjaKit Kit { get; private set; }
        public PitRecovery Pit { get; private set; }
        public Figure Figure { get; private set; }

        public bool Controllable { get; set; } = true;
        public bool IsDead => Health.IsDead;
        public event Action<NinjaActor> Died;
        public event Action Parried;

        float hurtUntil;
        float footstepDistance;

        public static NinjaActor Create(string id, Transform parent = null)
        {
            var stats = Balance.Values.Ninja(id);
            if (stats == null) throw new ArgumentException("No ninja with id " + id);
            var go = new GameObject("Ninja_" + id) { layer = Layers.Player };
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);

            var actor = go.AddComponent<NinjaActor>();
            actor.Id = id;
            actor.Stats = stats;
            actor.Controller = go.AddComponent<PlayerController>();
            var body = go.GetComponent<CapsuleCollider2D>();
            body.direction = CapsuleDirection2D.Vertical;
            body.size = new Vector2(stats.bodyWidth, stats.bodyHeight);
            body.offset = new Vector2(0f, stats.bodyHeight * 0.5f);
            body.sharedMaterial = new PhysicsMaterial2D("NinjaBody") { friction = 0f, bounciness = 0f };
            var rb = go.GetComponent<Rigidbody2D>();
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

            actor.Kit = id switch
            {
                "sword" => go.AddComponent<SwordKit>(),
                "smoke" => go.AddComponent<SmokeKit>(),
                "guns" => go.AddComponent<GunsKit>(),
                "giant" => (NinjaKit)go.AddComponent<GiantKit>(),
                _ => throw new ArgumentException("No kit for " + id),
            };
            actor.Health = go.AddComponent<Health>();
            actor.Health.team = Team.Player;
            actor.Health.hitInvulnerableSeconds = Balance.Values.feel.hitInvulnerableSeconds;
            actor.Health.ResetFull(stats.hp);
            actor.Health.RefreshFilters();

            var hb = new GameObject("Hurtbox") { layer = Layers.PlayerHurtbox };
            hb.transform.SetParent(go.transform, false);
            var box = hb.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(stats.bodyWidth * 0.9f, stats.bodyHeight * 0.92f);
            box.offset = new Vector2(0f, stats.bodyHeight * 0.48f);
            actor.Hurtbox = hb.AddComponent<Hurtbox>();
            actor.Hurtbox.owner = actor.Health;

            actor.Pit = go.AddComponent<PitRecovery>();
            actor.Figure = Figure.Build(go.transform, StyleFor(id, stats));

            actor.Controller.Init(stats);
            actor.Kit.Init(actor);
            actor.Health.Damaged += actor.OnDamaged;
            actor.Health.Died += actor.OnDied;
            actor.Controller.Jumped += actor.OnJumped;
            actor.Controller.Landed += actor.OnLanded;
            return actor;
        }

        public static FigureStyle StyleFor(string id, NinjaBalance stats) => new FigureStyle
        {
            width = stats.bodyWidth,
            height = id == "giant" ? 2.8f : 1.5f,
            rim = Palette.ForNinja(id),
            eye = Palette.ForNinja(id),
            armor = Palette.GiantArmor,
            weapon = id switch
            {
                "sword" => WeaponShape.Katana,
                "smoke" => WeaponShape.SmokeOrb,
                "guns" => WeaponShape.Pistols,
                _ => WeaponShape.Kanabo,
            },
            shield = id == "giant",
            armorPlates = id == "giant",
            sortingLayer = "Player",
            rig = "ninja_" + id,
        };

        // Life-Swap (D2): appear at the respawn point with full HP and a period of invulnerability.
        public void Spawn(Vector2 at, float invulnerableSeconds)
        {
            gameObject.SetActive(true);
            Controller.Teleport(at);
            Controller.ClearStun();
            Health.ResetFull(Stats.hp);
            if (invulnerableSeconds > 0f) Health.SetInvulnerable(invulnerableSeconds);
            Hurtbox.SetVulnerable(true);
            Kit.ResetForSpawn();
            Pit.ResetSafe(at);
            Figure.SetAlpha(1f);
            Figure.SetLean(0f);
            Figure.Play("swap_in", 1f, true);
            Controllable = true;
            hurtUntil = 0f;
            landedAt = -1f;
            oneShot = null;
        }

        void FixedUpdate()
        {
            if (IsDead) return;
            float dt = Time.fixedDeltaTime;
            var input = Controllable ? InputHub.Current : default;
            Controller.Step(input, dt);
            Kit.Step(input, dt);
            if (Controllable) InputHub.ConsumePresses();
            Pit.Step(this);
        }

        void Update()
        {
            if (IsDead) return;
            UpdateFigure();
        }

        void UpdateFigure()
        {
            var c = Controller;
            Figure.SetFacing(c.Facing);
            Figure.SetBlink(Health.IsInvulnerable && Time.time >= hurtUntil - 0.45f);
            string action = Kit.CurrentAction;
            float arm = 20f, lean = 0f, alpha = 1f;
            var v = c.Velocity;
            if (Figure.Rig != null)
            {
                AnimateRig(action, c, v);
                Figure.SetAlpha(action == "phase" ? 0.3f : 1f);
                if (Figure.Shield != null)
                    Figure.Shield.localPosition = new Vector2(Stats.bodyWidth * (action == "block" ? 0.62f : 0.42f), Figure.Height * 0.42f);
                Footsteps(c, v);
                return;
            }

            if (Time.time < hurtUntil) { arm = 60f; lean = -12f; }
            else if (action != null && action.StartsWith("attack"))
            {
                // Combo swing: the arm sweeps from raised to low over the attack.
                float t = Mathf.Clamp01(KitAttackProgress());
                arm = Mathf.Lerp(action == "attack2" ? -60f : 110f, action == "attack2" ? 110f : -70f, t);
                lean = 8f;
            }
            else if (action == "dash") { arm = -80f; lean = 25f; }
            else if (action == "smash")
            {
                float t = Mathf.Clamp01(KitAttackProgress() / 0.6f);
                arm = Mathf.Lerp(130f, -90f, t * t);
                lean = t < 0.55f ? -6f : 10f;
            }
            else if (action == "phase") alpha = 0.3f;
            else if (action == "cast") arm = 85f;
            else if (action == "shoot" || action == "shoot_air") arm = 90f;
            else if (action == "throw") arm = 140f;
            else if (action == "reload") arm = -20f;
            else if (action == "block") { arm = 70f; }
            else if (action == "guard_break") { arm = -40f; lean = -15f; }
            else if (!c.Grounded)
            {
                arm = v.y > 0f ? 50f : 35f;
                if (c.WallSliding) { arm = 90f; lean = -10f; }
                if (c.Hovering) { arm = 100f; lean = 0f; }
            }
            else if (Mathf.Abs(v.x) > 0.5f)
            {
                arm = 15f + Mathf.Sin(Time.time * 14f) * 25f;
                lean = 6f;
            }
            Figure.SetArm(arm);
            Figure.SetLean(lean);
            Figure.SetAlpha(alpha);
            if (Figure.Shield != null)
                Figure.Shield.localPosition = new Vector2(Stats.bodyWidth * (action == "block" ? 0.62f : 0.42f), Figure.Height * 0.42f);

            Footsteps(c, v);
        }

        // The design rig's clips (B4) for what the ninja is doing. Attack clips are fitted to the kit's attack
        // time; one-shot clips (double jump, parry, land) finish unless something more important starts.
        string lastAction;
        float lastElapsed, landedAt = -1f;
        string oneShot;

        void AnimateRig(string action, PlayerController c, Vector2 v)
        {
            float elapsed = KitAttackElapsed();
            bool restart = action != null && (action != lastAction || elapsed < lastElapsed - 0.01f);
            lastAction = action;
            lastElapsed = elapsed;

            string clip = null;
            float speed = 1f;
            if (Time.time < hurtUntil) clip = "hurt";
            else if (action != null)
            {
                clip = action switch
                {
                    "attack1" => "combo_1", "attack2" => "combo_2", "attack3" => "combo_3",
                    "dash" => "dash_slash", "smash" => "smash", "phase" => "phase_loop", "cast" => "cast_bolt",
                    "shoot" => "shoot", "shoot_air" => "shoot_air", "throw" => "throw_grenade", "reload" => "reload",
                    "block" => "block_hold", "guard_break" => "guard_break", _ => action,
                };
                if (action.StartsWith("attack") || action == "dash" || action == "smash")
                {
                    var data = Figure.Rig.Find(clip);
                    float d = KitAttackDuration();
                    if (data != null && d > 0.05f && d < 5f) speed = data.length / d;
                }
                else if (action == "reload" && Kit is GunsKit g && g.Mag != null && g.Mag.ReloadSeconds > 0.05f)
                {
                    var data = Figure.Rig.Find(clip);
                    if (data != null) speed = data.length / g.Mag.ReloadSeconds;
                }
                // a parry plays over the guard it came from
                if (action == "block" && oneShot == "parry" && !(Figure.ClipName == "parry" && Figure.ClipDone)) clip = "parry";
                else oneShot = null;
            }
            else if (oneShot != null && !(Figure.ClipName == oneShot && Figure.ClipDone)) clip = oneShot;
            else
            {
                oneShot = null;
                if (!c.Grounded)
                {
                    if (c.WallSliding) clip = "wall_slide";
                    else if (c.Hovering) clip = "hover";
                    else clip = v.y > 1.5f ? "jump_up" : v.y > -1.5f ? "apex" : "fall";
                }
                else if (Time.time - landedAt < 0.2f && Mathf.Abs(v.x) < 0.5f) clip = "land";
                else if (Mathf.Abs(v.x) > 0.5f)
                {
                    clip = "run";
                    speed = Mathf.Clamp(Mathf.Abs(v.x) / Mathf.Max(1f, Stats.runSpeed), 0.6f, 1.4f);
                }
                else clip = "idle";
            }
            if (!Figure.Play(clip, speed, restart && action != null)) Figure.Play("idle");
        }

        void PlayOneShot(string clip)
        {
            if (Figure.Rig == null || !Figure.HasClip(clip)) return;
            oneShot = clip;
            Figure.Play(clip, 1f, true);
        }

        void Footsteps(PlayerController c, Vector2 v)
        {
            // Footsteps and run dust.
            if (c.Grounded && Mathf.Abs(v.x) > 1f)
            {
                footstepDistance += Mathf.Abs(v.x) * Time.deltaTime;
                float stride = Id == "giant" ? 1.6f : 1.1f;
                if (footstepDistance >= stride)
                {
                    footstepDistance = 0f;
                    bool wood = c.GroundCollider != null && c.GroundCollider.GetComponentInParent<BreakableBridge>() != null;
                    Sfx.Play(wood ? "sfx_move_footstep_wood" : "sfx_move_footstep_grass", transform.position, Id == "giant" ? 1f : 0.6f);
                    Vfx.Play("vfx_dust_run", transform.position, c.Facing);
                }
            }
        }

        float KitAttackProgress()
        {
            return Kit is SwordKit || Kit is GiantKit ? KitAttackElapsed() / Mathf.Max(0.01f, KitAttackDuration()) : 0f;
        }

        float KitAttackElapsed() => Kit != null ? Kit.AttackElapsed : 0f;
        float KitAttackDuration() => Kit != null ? Kit.AttackDuration : 1f;

        void OnJumped(string kind)
        {
            if (Figure.Rig == null) Figure.Squash(0.8f, 1.2f, 0.12f);
            if (kind == "double_jump") PlayOneShot("double_jump");
            Sfx.Play(kind == "double_jump" ? "sfx_move_double_jump" : "sfx_move_jump", transform.position, 0.8f);
            if (kind == "double_jump") Vfx.Play("vfx_dust_land", transform.position, Controller.Facing, Palette.Sword);
        }

        void OnLanded()
        {
            if (Figure.Rig == null) Figure.Squash(1.2f, 0.82f, 0.1f);
            landedAt = Time.time;
            Sfx.Play("sfx_move_land", transform.position, Id == "giant" ? 1f : 0.7f);
            Vfx.Play("vfx_dust_land", transform.position, Controller.Facing);
        }

        void OnDamaged(DamageInfo info, float dealt)
        {
            if (dealt <= 0f) return;
            if (!info.Has(DamageTags.Pit))
            {
                Controller.ApplyKnockback(info.knockback);
                if (info.stunSeconds > 0f) Controller.Stun(info.stunSeconds);
                Kit.Interrupt();
                hurtUntil = Time.time + 0.2f;
            }
            Figure.Flash(0.1f);
            Vfx.Play("vfx_player_hurt", (Vector2)transform.position + Vector2.up * Figure.Height * 0.55f, Controller.Facing);
            Sfx.Play("sfx_player_hurt", transform.position);
        }

        void OnDied(DamageInfo info)
        {
            Controllable = false;
            Kit.Interrupt();
            Hurtbox.SetVulnerable(false);
            Sfx.Play("sfx_player_fall", transform.position);
            Vfx.Play("vfx_defeat_smoke", (Vector2)transform.position + Vector2.up * Figure.Height * 0.5f, Controller.Facing, Palette.ForNinja(Id));
            oneShot = null;
            Figure.Play("death", 1f, true);
            StartCoroutine(FadeOut());
            Died?.Invoke(this);
        }

        System.Collections.IEnumerator FadeOut()
        {
            var rb = GetComponent<Rigidbody2D>();
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            float t = 0f;
            while (t < 0.8f)
            {
                t += Time.unscaledDeltaTime;
                Figure.SetAlpha(1f - t / 0.8f);
                Figure.SetLean(-30f * (t / 0.8f));
                yield return null;
            }
            Figure.SetAlpha(0f);
        }

        public void NotifyParry()
        {
            PlayOneShot("parry");
            Parried?.Invoke();
        }
    }

    // D8: falling into a pit costs 15 % of max HP and returns the ninja to the last safe ground with 0.5 s
    // of invulnerability; reaching 0 HP this way counts as a death. Safe ground is static ground (not a
    // moving platform or a bridge plank) with support under both edges of the body.
    public class PitRecovery : MonoBehaviour
    {
        public Vector2 LastSafe { get; private set; }
        public int Falls { get; private set; }
        public event Action<Vector2> Recovered;

        public void ResetSafe(Vector2 at) => LastSafe = at;

        public void Step(NinjaActor actor)
        {
            var c = actor.Controller;
            if (c.Grounded && c.GroundCollider != null && IsStatic(c.GroundCollider))
            {
                var b = actor.GetComponent<CapsuleCollider2D>().bounds;
                bool left = Physics2D.Raycast(new Vector2(b.min.x - 0.15f, b.min.y + 0.05f), Vector2.down, 0.3f, Layers.Walkable);
                bool right = Physics2D.Raycast(new Vector2(b.max.x + 0.15f, b.min.y + 0.05f), Vector2.down, 0.3f, Layers.Walkable);
                if (left && right) LastSafe = actor.transform.position;
            }
            if (actor.transform.position.y < LevelBounds.KillY) Fall(actor);
        }

        static bool IsStatic(Collider2D col) =>
            col.GetComponentInParent<MovingPlatform>() == null && col.GetComponentInParent<BreakableBridge>() == null;

        public void Fall(NinjaActor actor)
        {
            Falls++;
            var pits = Balance.Values.pits;
            var info = new DamageInfo
            {
                amount = actor.Health.max * pits.damagePercentOfMaxHp,
                tags = DamageTags.Pit, ignoreInvulnerability = true, attackId = "pit",
            };
            actor.Health.TakeDamage(info);
            if (actor.Health.IsDead) return;
            actor.Controller.Teleport(LastSafe + Vector2.up * 0.05f);
            actor.Health.SetInvulnerable(pits.invulnerableSeconds);
            Recovered?.Invoke(LastSafe);
        }
    }
}
