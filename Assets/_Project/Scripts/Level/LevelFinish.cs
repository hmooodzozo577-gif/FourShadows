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
    // B5 'F': the level finish, reachable after the boss.
    public class LevelFinish : MonoBehaviour
    {
        bool used;
        public event Action Reached;

        void OnTriggerEnter2D(Collider2D other)
        {
            if (used || PlayerBody.From(other) == null) return;
            used = true;
            Reached?.Invoke();
        }
    }
}
