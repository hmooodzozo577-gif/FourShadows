using System;
using UnityEngine;

namespace FourShadows.Combat
{
    public enum Team { Player, Enemy }

    [Flags]
    public enum DamageTags
    {
        None = 0, Melee = 1, Projectile = 2, Area = 4, Hazard = 8, Pit = 16, Boss = 32, Parryable = 64,
    }

    // One hit (brief 7.3): amount, knockback, stun, hitstop, source and tags.
    public struct DamageInfo
    {
        public float amount;
        public Vector2 knockback;       // world-space velocity given to the target
        public float stunSeconds;
        public bool heavy;              // heavy hits get the longer hitstop and screen shake
        public GameObject source;
        public DamageTags tags;
        public string attackId;
        public bool ignoreInvulnerability; // pits: the fall always costs HP (D8)

        public bool Has(DamageTags tag) => (tags & tag) != 0;

        public static DamageInfo Simple(float amount, GameObject source, DamageTags tags, string attackId = null) =>
            new DamageInfo { amount = amount, source = source, tags = tags, attackId = attackId };
    }

    // Lets a component change or cancel an incoming hit before Health applies it: the Giant's block and
    // parry, the Smoke's phase. Return false to cancel the hit completely.
    public interface IDamageFilter
    {
        bool Filter(ref DamageInfo info);
    }

    // Anything that faces left or right: +1 right, -1 left.
    public interface IFacing
    {
        int Facing { get; }
    }

    // Enemies and bosses react to a successful parry (D4).
    public interface IParryable
    {
        void OnParried(float enemyStunSeconds, float bossStaggerSeconds);
    }
}
