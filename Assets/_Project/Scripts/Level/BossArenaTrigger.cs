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
    // B5 'X': entering it starts the boss fight (Boss Arena mode, D12).
    public class BossArenaTrigger : MonoBehaviour
    {
        bool used;
        public event Action Entered;

        void OnTriggerEnter2D(Collider2D other)
        {
            if (used || PlayerBody.From(other) == null) return;
            used = true;
            Entered?.Invoke();
        }

        public void ResetTrigger() => used = false;
    }
}
