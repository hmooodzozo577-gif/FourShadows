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
    // B5 '^': 20 damage and knockback, never an instant kill.
    public class Spikes : MonoBehaviour
    {
        void OnTriggerStay2D(Collider2D other)
        {
            var actor = PlayerBody.From(other);
            if (actor == null || actor.Health.IsInvulnerable) return;
            var h = Balance.Values.hazards;
            float dir = Mathf.Sign(actor.transform.position.x - transform.position.x + 0.001f);
            var info = new DamageInfo
            {
                amount = h.spikeDamage, tags = DamageTags.Hazard, source = gameObject, attackId = "spikes",
                knockback = new Vector2(dir * h.spikeKnockback * 0.5f, h.spikeKnockback * 1.25f),
            };
            if (actor.Health.TakeDamage(info) > 0f) Sfx.Play("sfx_world_spikes_hit", actor.transform.position);
        }
    }
}
