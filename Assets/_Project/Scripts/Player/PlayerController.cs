using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Level;
using UnityEngine;

namespace FourShadows.Player
{
    // Platforming for every ninja (brief 7.3): a Rigidbody2D with custom velocity. Runs with acceleration and
    // deceleration, variable jump height, coyote time, a jump buffer, a capped fall speed, wall slide and
    // wall jump per ninja, the Sword's double jump, the Smoke's hover and dropping through one-way platforms.
    // Gravity comes from the reference jump in balance.json and each launch speed from the ninja's own jump
    // height, so the heights in the ninja table are what the game produces. NinjaActor calls Step once per
    // physics step; the controller has no FixedUpdate of its own.
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class PlayerController : MonoBehaviour, IFacing
    {
        public NinjaBalance stats;
        MovementBalance m;
        Rigidbody2D rb;
        CapsuleCollider2D body;
        float gravity;        // u/s^2, positive
        float baseGravityScale;

        float selfVx;
        float coyoteTimer, bufferTimer, hoverUsed;
        bool jumpCutAvailable, doubleJumpUsed;
        float lockUntil, overrideUntil, dropUntil;
        Vector2 overrideVelocity;
        bool overrideNoGravity;
        Collider2D droppedThrough;

        public int Facing { get; private set; } = 1;
        public bool Grounded { get; private set; }
        public Collider2D GroundCollider { get; private set; }
        public int WallDir { get; private set; }
        public bool WallSliding { get; private set; }
        public bool Hovering { get; private set; }
        public float SpeedMultiplier { get; set; } = 1f;     // Giant's block
        public float MoveMultiplier { get; set; } = 1f;      // attacks slow the run
        public bool FacingLocked { get; set; }
        public bool Stunned => Time.time < lockUntil;
        public Vector2 Velocity => rb != null ? rb.linearVelocity : Vector2.zero;
        public float Gravity => gravity;
        public float HoverRemaining => stats != null ? Mathf.Max(0f, stats.hoverSeconds - hoverUsed) : 0f;
        public bool DoubleJumpUsed => doubleJumpUsed;
        public event System.Action<string> Jumped; // "jump", "double_jump", "wall_jump"
        public event System.Action Landed;

        public void Init(NinjaBalance ninja)
        {
            stats = ninja;
            m = Balance.Values.movement;
            rb = GetComponent<Rigidbody2D>();
            body = GetComponent<CapsuleCollider2D>();
            gravity = 2f * m.referenceJumpHeight / (m.jumpApexSeconds * m.jumpApexSeconds);
            baseGravityScale = gravity / Mathf.Abs(Physics2D.gravity.y);
            rb.gravityScale = baseGravityScale;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate; // brief 7.1
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        // Launch speed that reaches exactly the given height with semi-implicit Euler at the fixed step
        // (the integration Unity's 2D physics uses), so the measured apex matches balance.json.
        public static float LaunchSpeed(float height, float gravity, float dt) =>
            (gravity * dt + Mathf.Sqrt(gravity * gravity * dt * dt + 8f * gravity * height)) * 0.5f;

        public void Step(InputFrame input, float dt)
        {
            bool wasGrounded = Grounded;
            CheckGround();
            CheckWall(input.moveX);
            if (Grounded)
            {
                coyoteTimer = m.coyoteSeconds;
                doubleJumpUsed = false;
                hoverUsed = 0f;
                if (!wasGrounded) Landed?.Invoke();
            }
            else coyoteTimer -= dt;
            if (input.jumpPressed) bufferTimer = m.jumpBufferSeconds;
            else bufferTimer -= dt;

            Vector2 v = rb.linearVelocity;
            float platformVx = 0f;
            if (Grounded && GroundCollider != null)
            {
                var platform = GroundCollider.GetComponentInParent<MovingPlatform>();
                if (platform != null) platformVx = platform.Velocity.x;
            }

            if (Time.time < overrideUntil)
            {
                rb.gravityScale = overrideNoGravity ? 0f : baseGravityScale;
                rb.linearVelocity = overrideVelocity;
                selfVx = overrideVelocity.x;
                return;
            }

            bool locked = Stunned;
            float moveX = locked ? 0f : input.moveX;

            // Horizontal
            float target = moveX * stats.runSpeed * SpeedMultiplier * MoveMultiplier;
            float accel = Grounded ? (Mathf.Abs(target) > 0.01f ? m.groundAcceleration : m.groundDeceleration) : m.airAcceleration;
            if (!locked) selfVx = Mathf.MoveTowards(selfVx, target, accel * dt);
            if (!FacingLocked && !locked && Mathf.Abs(moveX) > 0.01f) Facing = moveX > 0 ? 1 : -1;

            // Jumps
            if (!locked)
            {
                bool onOneWay = Grounded && GroundCollider != null && GroundCollider.gameObject.layer == Layers.OneWay;
                if (input.jumpPressed && input.down && onOneWay)
                {
                    DropThrough(GroundCollider);
                    bufferTimer = 0f;
                }
                else if (bufferTimer > 0f && (Grounded || coyoteTimer > 0f))
                {
                    v.y = LaunchSpeed(stats.jumpHeight, gravity, Time.fixedDeltaTime);
                    bufferTimer = 0f;
                    coyoteTimer = 0f;
                    jumpCutAvailable = true;
                    Grounded = false;
                    Jumped?.Invoke("jump");
                }
                else if (bufferTimer > 0f && !Grounded && WallDir != 0 && stats.wallJump)
                {
                    v.y = LaunchSpeed(stats.jumpHeight, gravity, Time.fixedDeltaTime);
                    selfVx = -WallDir * m.wallJumpPushSpeed;
                    Facing = -WallDir;
                    lockUntil = Time.time + m.wallJumpLockSeconds;
                    bufferTimer = 0f;
                    jumpCutAvailable = true;
                    Jumped?.Invoke("wall_jump");
                }
                else if (input.jumpPressed && !Grounded && coyoteTimer <= 0f && stats.doubleJumpHeight > 0f && !doubleJumpUsed)
                {
                    v.y = LaunchSpeed(stats.doubleJumpHeight, gravity, Time.fixedDeltaTime);
                    doubleJumpUsed = true;
                    bufferTimer = 0f;
                    jumpCutAvailable = true;
                    Jumped?.Invoke("double_jump");
                }
            }

            // Variable jump height: letting go of Jump while rising cuts the upward speed.
            if (jumpCutAvailable && v.y > 0f && !input.jumpHeld)
            {
                v.y *= m.jumpCutMultiplier;
                jumpCutAvailable = false;
            }
            if (v.y <= 0f) jumpCutAvailable = false;

            // Gravity, hover, wall slide, fall cap
            rb.gravityScale = baseGravityScale * (v.y < 0f ? m.fallGravityMultiplier : 1f);
            Hovering = false;
            if (!Grounded && stats.hoverSeconds > 0f && v.y <= 0f && input.jumpHeld && hoverUsed < stats.hoverSeconds && !locked)
            {
                Hovering = true;
                hoverUsed += dt;
                rb.gravityScale = 0f;
                v.y = -m.hoverFallSpeed;
            }
            WallSliding = !Grounded && !Hovering && stats.wallSlide && WallDir != 0 && v.y < 0f && Mathf.Abs(moveX) > 0.01f && Mathf.Sign(moveX) == WallDir;
            if (WallSliding) v.y = Mathf.Max(v.y, -m.wallSlideSpeed);
            v.y = Mathf.Max(v.y, -m.maxFallSpeed);

            v.x = selfVx + platformVx;
            rb.linearVelocity = v;

            if (droppedThrough != null && Time.time >= dropUntil)
            {
                Physics2D.IgnoreCollision(body, droppedThrough, false);
                droppedThrough = null;
            }
        }

        void CheckGround()
        {
            var b = body.bounds;
            var origin = new Vector2(b.center.x, b.min.y + 0.05f);
            var size = new Vector2(b.size.x * 0.85f, 0.04f);
            var hits = Physics2D.BoxCastAll(origin, size, 0f, Vector2.down, 0.1f, Layers.Walkable);
            Grounded = false;
            GroundCollider = null;
            float vy = rb.linearVelocity.y;
            foreach (var h in hits)
            {
                if (h.collider == null || h.collider.isTrigger || h.normal.y < 0.6f) continue;
                if (Physics2D.GetIgnoreCollision(body, h.collider)) continue;
                if (vy > 0.5f) continue; // rising from a jump: the feet are leaving the ground
                if (h.collider.gameObject.layer == Layers.OneWay && vy > 0.1f) continue;
                Grounded = true;
                GroundCollider = h.collider;
                break;
            }
        }

        void CheckWall(float moveX)
        {
            var b = body.bounds;
            var size = new Vector2(0.04f, b.size.y * 0.5f);
            int dir = 0;
            foreach (int side in new[] { moveX >= 0 ? 1 : -1, moveX >= 0 ? -1 : 1 })
            {
                var origin = new Vector2(b.center.x, b.center.y);
                var hit = Physics2D.BoxCast(origin, size, 0f, new Vector2(side, 0), b.extents.x + 0.06f, Layers.Solid);
                if (hit.collider != null && Mathf.Abs(hit.normal.x) > 0.7f) { dir = side; break; }
            }
            WallDir = dir;
        }

        void DropThrough(Collider2D platform)
        {
            Physics2D.IgnoreCollision(body, platform, true);
            droppedThrough = platform;
            dropUntil = Time.time + m.dropThroughSeconds;
            Grounded = false;
        }

        public void ApplyKnockback(Vector2 velocity)
        {
            if (velocity.sqrMagnitude < 0.0001f) return;
            selfVx = velocity.x;
            rb.linearVelocity = velocity;
            lockUntil = Mathf.Max(lockUntil, Time.time + m.knockbackLockSeconds);
            overrideUntil = 0f;
        }

        public void Stun(float seconds) => lockUntil = Mathf.Max(lockUntil, Time.time + seconds);
        public void ClearStun() => lockUntil = 0f;

        // Drives the body with a fixed velocity for a time (Sword's dash-slash).
        public void OverrideVelocity(Vector2 velocity, float seconds, bool noGravity)
        {
            overrideVelocity = velocity;
            overrideUntil = Time.time + seconds;
            overrideNoGravity = noGravity;
        }

        public void EndOverride()
        {
            if (Time.time < overrideUntil)
            {
                overrideUntil = 0f;
                rb.gravityScale = baseGravityScale;
                selfVx *= 0.3f;
                rb.linearVelocity = new Vector2(selfVx, 0f);
            }
        }

        public void SetFacing(int dir) => Facing = dir >= 0 ? 1 : -1;

        public void Teleport(Vector2 position)
        {
            rb.position = position;
            transform.position = position;
            rb.linearVelocity = Vector2.zero;
            selfVx = 0f;
            overrideUntil = 0f;
            lockUntil = 0f;
            doubleJumpUsed = false;
            hoverUsed = 0f;
            bufferTimer = 0f;
            coyoteTimer = 0f;
        }
    }
}
