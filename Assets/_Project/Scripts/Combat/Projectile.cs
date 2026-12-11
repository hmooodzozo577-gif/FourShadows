using FourShadows.Core;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Combat
{
    // A straight projectile: Smoke Bolt, gun shot, arrow, kunai, shuriken. It moves by a circle cast each
    // physics step, hits the first opposing hurtbox or solid ground, and expires after its range.
    public class Projectile : MonoBehaviour
    {
        Team team;
        DamageInfo info;
        Vector2 velocity;
        float range, travelled, radius, knockback;
        string hitVfx, hitSfx;
        int mask;

        public static Projectile Spawn(string spriteId, Vector2 position, Vector2 velocity, float range, float radius,
            Team team, DamageInfo info, float knockback, string hitVfx = null, string hitSfx = null, string sortingLayer = "Projectiles")
        {
            var go = new GameObject("Projectile_" + spriteId);
            go.transform.position = position;
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            go.transform.rotation = Quaternion.Euler(0, 0, angle);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Sprite(spriteId);
            sr.sortingLayerName = sortingLayer;
            var p = go.AddComponent<Projectile>();
            p.team = team;
            p.info = info;
            p.velocity = velocity;
            p.range = range;
            p.radius = radius;
            p.knockback = knockback;
            p.hitVfx = hitVfx;
            p.hitSfx = hitSfx;
            p.mask = Hurtbox.MaskAgainst(team) | Layers.Solid;
            return p;
        }

        void FixedUpdate()
        {
            Vector2 step = velocity * Time.fixedDeltaTime;
            float distance = step.magnitude;
            var hits = Physics2D.CircleCastAll(transform.position, radius, step.normalized, distance, mask);
            foreach (var h in hits)
            {
                if (h.collider.gameObject.layer == Layers.Ground)
                {
                    Finish(h.point);
                    return;
                }
                var hurtbox = h.collider.GetComponent<Hurtbox>();
                if (hurtbox == null || hurtbox.owner == null || hurtbox.owner.IsDead) continue;
                var hit = info;
                hit.knockback = new Vector2(Mathf.Sign(velocity.x) * knockback, knockback * 0.3f);
                hurtbox.owner.TakeDamage(hit);
                Finish(h.point);
                return;
            }
            transform.position += (Vector3)step;
            travelled += distance;
            if (travelled >= range) Finish(transform.position);
        }

        void Finish(Vector2 at)
        {
            if (!string.IsNullOrEmpty(hitVfx)) Vfx.Play(hitVfx, at, velocity.x >= 0 ? 1 : -1);
            if (!string.IsNullOrEmpty(hitSfx)) Audio.Sfx.Play(hitSfx, at);
            Destroy(gameObject);
        }
    }

    // Area damage (grenade, boss slam): every opposing hurtbox within the radius takes the hit once,
    // pushed away from the centre.
    public static class AreaDamage
    {
        static readonly Collider2D[] Results = new Collider2D[32];

        public static int Apply(Vector2 center, float radius, Team attacker, DamageInfo info, float knockback)
        {
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = Hurtbox.MaskAgainst(attacker) };
            int count = Physics2D.OverlapCircle(center, radius, filter, Results);
            var done = new System.Collections.Generic.HashSet<Health>();
            int hits = 0;
            for (int i = 0; i < count; i++)
            {
                var hb = Results[i].GetComponent<Hurtbox>();
                if (hb == null || hb.owner == null || !done.Add(hb.owner)) continue;
                var hit = info;
                Vector2 dir = ((Vector2)hb.owner.transform.position - center);
                dir = dir.sqrMagnitude < 0.0001f ? Vector2.up : dir.normalized;
                hit.knockback = new Vector2(Mathf.Sign(dir.x) * knockback, knockback * 0.6f);
                if (hb.owner.TakeDamage(hit) > 0f) hits++;
            }
            return hits;
        }
    }
}
