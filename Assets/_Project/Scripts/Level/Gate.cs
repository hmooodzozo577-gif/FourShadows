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
    // B5 'D': a gate or locked door. Closed it blocks the way; open it slides up out of the way.
    public class Gate : MonoBehaviour
    {
        public string id;
        public bool startsOpen;
        public float height = 4f;
        Collider2D col;
        float target;

        public bool IsOpen => target > 0.5f;
        public float OpenAmount { get; private set; }   // 0 closed .. 1 open, for the visual

        void Awake()
        {
            col = GetComponent<Collider2D>();
            OpenAmount = target = startsOpen ? 1f : 0f;
            col.enabled = target < 0.5f;
        }

        public void Open() { target = 1f; col.enabled = false; Sfx.Play("sfx_world_gate", transform.position); }
        public void Close() { target = 0f; col.enabled = true; Sfx.Play("sfx_world_gate", transform.position); }
        public void ResetGate() { OpenAmount = target = startsOpen ? 1f : 0f; col.enabled = target < 0.5f; }

        void Update() => OpenAmount = Mathf.MoveTowards(OpenAmount, target, Time.deltaTime * 2.5f);
    }
}
