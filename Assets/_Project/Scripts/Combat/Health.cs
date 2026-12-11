using System;
using FourShadows.Core;
using FourShadows.Data;
using UnityEngine;

namespace FourShadows.Combat
{
    // Hit points of a ninja, an enemy or the boss. After a hit that deals damage, the owner is
    // invulnerable for hitInvulnerableSeconds (0.6 s for the ninja, brief "Feel"). Invulnerability
    // timers run on gameplay time, so hitstop and slow motion stretch them as they stretch everything else.
    public class Health : MonoBehaviour
    {
        public Team team;
        public float max = 100f;
        public float current = 100f;
        public float hitInvulnerableSeconds;
        public bool godMode; // QA traversal runs (-qa-god)

        float invulnerableUntil = -1f;
        IDamageFilter[] filters;

        public bool IsDead { get; private set; }
        public bool IsInvulnerable => Time.time < invulnerableUntil;
        public float Fraction => max > 0 ? current / max : 0f;

        public event Action<DamageInfo, float> Damaged;   // info, damage actually dealt
        public event Action<DamageInfo> Died;
        public event Action<float> Healed;
        public event Action<DamageInfo> Blocked;           // a filter cancelled the hit

        void Awake() => filters = GetComponents<IDamageFilter>();

        // Call after adding a filter component (the Giant's kit) at runtime.
        public void RefreshFilters() => filters = GetComponents<IDamageFilter>();

        public void ResetFull(float maxHp)
        {
            max = maxHp;
            current = maxHp;
            IsDead = false;
            invulnerableUntil = -1f;
        }

        public void SetInvulnerable(float seconds) => invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);
        public void ClearInvulnerability() => invulnerableUntil = -1f;

        // Applies the hit. Returns the damage dealt (0 when the hit was ignored, blocked or parried).
        public float TakeDamage(DamageInfo info)
        {
            if (IsDead || !isActiveAndEnabled) return 0f;
            if (!info.ignoreInvulnerability && IsInvulnerable) return 0f;
            if (filters == null) filters = GetComponents<IDamageFilter>();
            foreach (var f in filters)
            {
                if (f is Behaviour b && !b.isActiveAndEnabled) continue;
                if (!f.Filter(ref info)) { Blocked?.Invoke(info); return 0f; }
            }
            if (godMode) info.amount = 0f;

            float dealt = Mathf.Min(current, Mathf.Max(0f, info.amount));
            current -= dealt;
            if (hitInvulnerableSeconds > 0f && !info.Has(DamageTags.Pit)) SetInvulnerable(hitInvulnerableSeconds);
            Damaged?.Invoke(info, dealt);
            CombatFeel.OnHit(info, this);
            if (current <= 0f && !godMode)
            {
                current = 0f;
                IsDead = true;
                Died?.Invoke(info);
            }
            return dealt;
        }

        // Heals up to max, never above (D6). Returns the HP actually restored.
        public float Heal(float amount)
        {
            if (IsDead) return 0f;
            float before = current;
            current = Mathf.Min(max, current + Mathf.Max(0f, amount));
            float restored = current - before;
            if (restored > 0f) Healed?.Invoke(restored);
            return restored;
        }

        public void Kill(DamageInfo info)
        {
            if (IsDead) return;
            current = 0f;
            IsDead = true;
            Died?.Invoke(info);
        }
    }

    // Hitstop and screen shake for every hit that lands (brief "Feel"): 0.06 s on light hits and 0.10 s
    // on heavy hits, timed in real time; screen shake on heavy hits only.
    public static class CombatFeel
    {
        public static event Action<float, float> Shake; // amplitude, seconds
        public static bool ScreenShakeEnabled = true;

        public static void ShakeScreen(float amplitude, float seconds)
        {
            if (ScreenShakeEnabled) Shake?.Invoke(amplitude, seconds);
        }

        public static void OnHit(DamageInfo info, Health target)
        {
            if (info.Has(DamageTags.Pit) || info.amount <= 0f) return;
            var feel = Balance.Values.feel;
            TimeController.Hitstop(info.heavy ? feel.hitstopHeavySeconds : feel.hitstopLightSeconds);
            if (info.heavy && ScreenShakeEnabled) Shake?.Invoke(feel.shakeHeavyAmplitude, feel.shakeHeavySeconds);
        }
    }
}
