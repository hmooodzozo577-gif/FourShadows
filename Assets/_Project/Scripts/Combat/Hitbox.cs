using System;
using System.Collections.Generic;
using FourShadows.Core;
using UnityEngine;

namespace FourShadows.Combat
{
    // The area that can be hit: a trigger collider on the PlayerHurtbox or EnemyHurtbox layer.
    // Turning the collider off (Smoke's phase) lets attacks and projectiles pass through.
    [RequireComponent(typeof(Collider2D))]
    public class Hurtbox : MonoBehaviour
    {
        public Health owner;

        public Collider2D Collider { get; private set; }

        void Awake()
        {
            Collider = GetComponent<Collider2D>();
            if (owner == null) owner = GetComponentInParent<Health>();
        }

        public void SetVulnerable(bool value)
        {
            if (Collider == null) Collider = GetComponent<Collider2D>();
            Collider.enabled = value;
        }

        public static int MaskAgainst(Team attacker) =>
            attacker == Team.Player ? Layers.Mask(Layers.EnemyHurtbox) : Layers.Mask(Layers.PlayerHurtbox);
    }

    // A melee hit area, switched on and off by the attack's timing (or by a rig animation event).
    // The box is [x, y, w, h] from the owner's origin, facing right (B4); it mirrors with the owner's facing.
    // Each target is hit at most once per activation.
    public class Hitbox : MonoBehaviour
    {
        public Team team;
        Transform origin;
        IFacing facing;
        Rect box;
        DamageInfo template;
        float knockbackSpeed;
        bool active;
        readonly HashSet<Health> hit = new HashSet<Health>();
        static readonly Collider2D[] Results = new Collider2D[16];
        ContactFilter2D filter;

        public bool Active => active;
        public event Action<Health, float> Landed; // target, damage dealt

        public void Init(Team owner, Transform originTransform, IFacing facingSource)
        {
            team = owner;
            origin = originTransform;
            facing = facingSource;
            filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = Hurtbox.MaskAgainst(owner) };
        }

        public void On(float[] boxXYWH, DamageInfo info, float knockback)
        {
            box = new Rect(boxXYWH[0], boxXYWH[1], boxXYWH[2], boxXYWH[3]);
            template = info;
            knockbackSpeed = knockback;
            hit.Clear();
            active = true;
            Sweep();
        }

        public void Off() => active = false;

        void FixedUpdate()
        {
            if (active) Sweep();
        }

        public Vector2 WorldCenter(out Vector2 size)
        {
            int f = facing != null ? facing.Facing : 1;
            Vector2 o = origin != null ? (Vector2)origin.position : (Vector2)transform.position;
            size = new Vector2(box.width, box.height);
            return o + new Vector2(f * (box.x + box.width * 0.5f), box.y + box.height * 0.5f);
        }

        void Sweep()
        {
            var center = WorldCenter(out var size);
            int count = Physics2D.OverlapBox(center, size, 0f, filter, Results);
            for (int i = 0; i < count; i++)
            {
                var hurtbox = Results[i].GetComponent<Hurtbox>();
                if (hurtbox == null || hurtbox.owner == null || !hit.Add(hurtbox.owner)) continue;
                var info = template;
                float dir = Mathf.Sign(hurtbox.owner.transform.position.x - center.x + (facing != null ? facing.Facing * 0.01f : 0f));
                info.knockback = new Vector2(dir * knockbackSpeed, knockbackSpeed * 0.35f);
                float dealt = hurtbox.owner.TakeDamage(info);
                Landed?.Invoke(hurtbox.owner, dealt);
            }
        }

        void OnDrawGizmosSelected()
        {
            if (!active) return;
            var c = WorldCenter(out var size);
            Gizmos.color = team == Team.Player ? Color.cyan : Color.red;
            Gizmos.DrawWireCube(c, size);
        }
    }
}
