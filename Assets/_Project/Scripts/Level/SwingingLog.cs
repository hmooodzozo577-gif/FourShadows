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
    // B5 'L': a log on a rope that swings from its anchor. "arc" is the largest angle from vertical in
    // degrees, "period" the time of one full swing, "length" the rope length in tiles.
    public class SwingingLog : MonoBehaviour
    {
        public float length = 3f, arc = 60f, period = 2.4f, phase;
        public Transform log;
        public Transform rope;
        float lastSign;

        void FixedUpdate()
        {
            float t = Time.time + phase;
            float angle = arc * Mathf.Sin(2f * Mathf.PI * t / Mathf.Max(0.1f, period));
            transform.localRotation = Quaternion.Euler(0, 0, angle);
            float sign = Mathf.Sign(Mathf.Cos(2f * Mathf.PI * t / Mathf.Max(0.1f, period)));
            if (sign != lastSign && sign > 0f) Sfx.Play("sfx_world_log_swing", log != null ? (Vector2)log.position : (Vector2)transform.position, 0.6f);
            lastSign = sign;
        }

        // Direction the log is moving, for knockback.
        public float SwingDirection()
        {
            float t = Time.time + phase;
            return Mathf.Sign(Mathf.Cos(2f * Mathf.PI * t / Mathf.Max(0.1f, period)));
        }
    }
}
