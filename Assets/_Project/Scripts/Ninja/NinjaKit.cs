using FourShadows.Audio;
using FourShadows.Combat;
using FourShadows.Data;
using FourShadows.Player;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Ninja
{
    // Base of the four ninja kits (brief 7.3): primary attack, special and the special's resource.
    // NinjaActor calls Step once per physics step with the frame's input.
    public abstract class NinjaKit : MonoBehaviour
    {
        protected NinjaActor actor;
        protected PlayerController ctrl;
        protected Health health;
        protected Hitbox hitbox;
        protected readonly AttackRunner attack = new AttackRunner();

        public string CurrentAction { get; protected set; }  // for the visual: "attack1", "dash", "phase", "block"...
        public bool Attacking => attack.Running;
        public float AttackElapsed => attack.Elapsed;
        public float AttackDuration => attack.Duration;

        public virtual void Init(NinjaActor owner)
        {
            actor = owner;
            ctrl = owner.Controller;
            health = owner.Health;
            hitbox = GetComponentInChildren<Hitbox>();
            if (hitbox == null)
            {
                var go = new GameObject("Hitbox");
                go.transform.SetParent(transform, false);
                hitbox = go.AddComponent<Hitbox>();
            }
            hitbox.Init(Team.Player, transform, ctrl);
            attack.Bind(hitbox, gameObject);
            hitbox.Landed += (target, dealt) =>
            {
                if (dealt <= 0f) return;
                if (HitSfx != null) Sfx.Play(HitSfx, target.transform.position);
                Vfx.Play("vfx_hit_spark", (Vector2)target.transform.position + Vector2.up * 0.8f, ctrl.Facing, Palette.ForNinja(owner.Id));
            };
        }

        // Extra sound when this kit's melee hit lands (the target plays its own hurt sound).
        protected virtual string HitSfx => null;

        public abstract void Step(InputFrame input, float dt);

        // Spirit Orb (D6): refill this ninja's special.
        public abstract void RefillSpecial();

        // 0..1 for the HUD indicator (1 = ready / full).
        public abstract float SpecialFraction { get; }

        public virtual void ResetForSpawn()
        {
            attack.Cancel();
            ctrl.MoveMultiplier = 1f;
            ctrl.SpeedMultiplier = 1f;
            ctrl.FacingLocked = false;
            CurrentAction = null;
        }

        // A hit that dealt damage cancels the current attack.
        public virtual void Interrupt()
        {
            attack.Cancel();
            ctrl.MoveMultiplier = 1f;
            ctrl.FacingLocked = false;
            CurrentAction = null;
        }

        protected static AttackBalance A(string id) => Balance.Values.Attack(id);

        protected Vector2 Point(float x, float y) => (Vector2)transform.position + new Vector2(ctrl.Facing * x, y);
    }

    // Runs one attack's timeline: hitbox on at startup, off after active, done at duration;
    // the next input may cancel it from cancelAt (B4 cancel_window).
    public class AttackRunner
    {
        Hitbox hitbox;
        GameObject owner;
        AttackBalance current;
        float elapsed;
        bool hitOn, hitDone;

        public bool Running => current != null;
        public string Id => current?.id;
        public float Elapsed => elapsed;
        public float Duration => current != null ? current.duration : 0f;
        public bool CanCancel => current == null || (current.cancelAt > 0f && elapsed >= current.cancelAt);

        public void Bind(Hitbox box, GameObject source) { hitbox = box; owner = source; }

        public void Start(AttackBalance a)
        {
            current = a;
            elapsed = 0f;
            hitOn = hitDone = false;
            hitbox.Off();
        }

        // Returns true on the step the attack ends.
        public bool Tick(float dt)
        {
            if (current == null) return false;
            elapsed += dt;
            if (!hitOn && !hitDone && elapsed >= current.startup && current.box != null && current.box.Length == 4)
            {
                hitOn = true;
                var info = new DamageInfo
                {
                    amount = current.damage, heavy = current.heavy, source = owner,
                    tags = DamageTags.Melee, attackId = current.id,
                };
                hitbox.On(current.box, info, current.knockback);
            }
            if (hitOn && elapsed >= current.startup + current.active)
            {
                hitbox.Off();
                hitOn = false;
                hitDone = true;
            }
            if (elapsed >= current.duration)
            {
                Cancel();
                return true;
            }
            return false;
        }

        public void Cancel()
        {
            current = null;
            hitOn = false;
            hitbox?.Off();
        }
    }

    // A thrown grenade: flies in an arc, bounces, and explodes with area damage after its fuse (7.3 GunsKit).
    public class Grenade : MonoBehaviour
    {
        float fuse;
        DamageInfo info;
        float radius, knockback;
        float lastBounce;

        public static Grenade Throw(Vector2 position, Vector2 velocity, float fuseSeconds, float radius, DamageInfo info, float knockback)
        {
            var go = new GameObject("Grenade");
            go.layer = 0;
            go.transform.position = position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Sprite("proj_grenade");
            sr.sortingLayerName = "Projectiles";
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2.2f;
            rb.linearVelocity = velocity;
            rb.angularVelocity = -360f * Mathf.Sign(velocity.x);
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.15f;
            col.sharedMaterial = new PhysicsMaterial2D("Grenade") { bounciness = 0.4f, friction = 0.6f };
            var g = go.AddComponent<Grenade>();
            g.fuse = fuseSeconds;
            g.radius = radius;
            g.info = info;
            g.knockback = knockback;
            return g;
        }

        void FixedUpdate()
        {
            fuse -= Time.fixedDeltaTime;
            if (fuse > 0f) return;
            Vector2 at = transform.position;
            AreaDamage.Apply(at, radius, Team.Player, info, knockback);
            Vfx.Play("vfx_grenade_explosion", at);
            Sfx.Play("sfx_guns_grenade_explosion", at);
            Destroy(gameObject);
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            if (Time.time - lastBounce < 0.15f) return;
            lastBounce = Time.time;
            Sfx.Play("sfx_guns_grenade_bounce", transform.position, 0.7f);
        }
    }
}
