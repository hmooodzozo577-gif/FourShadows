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
    // B5 'k': a key or switch that opens the door named in the meta file.
    public class GateSwitch : MonoBehaviour
    {
        public string opens;
        bool used;

        void OnTriggerEnter2D(Collider2D other)
        {
            if (used || PlayerBody.From(other) == null) return;
            used = true;
            foreach (var g in FindObjectsByType<Gate>(FindObjectsSortMode.None)) if (g.id == opens) g.Open();
            Vfx.Play("vfx_pickup_orb", transform.position);
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.color = Palette.Gold;
        }
    }
}
