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
    // B5 'B': a bridge plank. It collapses 0.6 s after a ninja stands on it and returns after 4 s.
    public class BreakableBridge : MonoBehaviour
    {
        Collider2D col;
        float collapseAt = -1f, returnAt = -1f;
        public bool Collapsed { get; private set; }
        public bool Shaking => collapseAt > 0f && !Collapsed;

        void Awake() => col = GetComponent<Collider2D>();

        void OnCollisionStay2D(Collision2D c)
        {
            if (Collapsed || collapseAt > 0f) return;
            if (c.gameObject.layer != Layers.Player || c.transform.position.y < transform.position.y + 0.1f) return;
            collapseAt = Time.time + Balance.Values.hazards.bridgeCollapseDelaySeconds;
            Sfx.Play("sfx_world_bridge_creak", transform.position);
        }

        void Update()
        {
            if (collapseAt > 0f && !Collapsed && Time.time >= collapseAt) Collapse();
            if (Collapsed && Time.time >= returnAt) Restore();
        }

        void Collapse()
        {
            Collapsed = true;
            collapseAt = -1f;
            returnAt = Time.time + Balance.Values.hazards.bridgeReturnSeconds;
            col.enabled = false;
            Vfx.Play("vfx_bridge_debris", (Vector2)transform.position + new Vector2(0.5f, 0.85f));
            Sfx.Play("sfx_world_bridge_collapse", transform.position);
        }

        public void Restore()
        {
            Collapsed = false;
            collapseAt = -1f;
            if (col == null) col = GetComponent<Collider2D>();
            col.enabled = true;
        }
    }
}
