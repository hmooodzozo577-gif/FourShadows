using System;
using FourShadows.Audio;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Ninja;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Level
{
    // The log's hit area (Hazard layer trigger on the log itself).
    public class LogHazard : MonoBehaviour
    {
        public SwingingLog swing;

        void OnTriggerStay2D(Collider2D other)
        {
            var actor = PlayerBody.From(other);
            if (actor == null || actor.Health.IsInvulnerable) return;
            var h = Balance.Values.hazards;
            float dir = swing != null ? swing.SwingDirection() : Mathf.Sign(actor.transform.position.x - transform.position.x);
            var info = new DamageInfo
            {
                amount = h.logDamage, heavy = true, tags = DamageTags.Hazard, source = gameObject, attackId = "log",
                knockback = new Vector2(dir * h.logKnockback, h.logKnockback * 0.6f),
            };
            actor.Health.TakeDamage(info);
        }
    }
}
