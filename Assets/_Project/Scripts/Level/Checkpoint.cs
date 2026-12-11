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
    // D9: a stone-lantern checkpoint. Lighting one makes it the respawn point; it does not heal.
    public class Checkpoint : MonoBehaviour
    {
        public int index;          // 1..3, left to right
        public bool Lit { get; private set; }
        public Vector2 RespawnPoint => (Vector2)transform.position + Vector2.up * 0.05f;
        public event Action<Checkpoint> Activated;

        void OnTriggerEnter2D(Collider2D other)
        {
            if (Lit || PlayerBody.From(other) == null) return;
            Light();
        }

        public void Light()
        {
            if (Lit) return;
            Lit = true;
            Vfx.Play("vfx_checkpoint_ignite", (Vector2)transform.position + Vector2.up * 1.3f);
            Vfx.Play("vfx_lantern_flame", (Vector2)transform.position + Vector2.up * 1.3f);
            Sfx.Play("sfx_world_checkpoint_ignite", transform.position);
            Activated?.Invoke(this);
        }
    }
}
