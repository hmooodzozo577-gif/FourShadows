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
    // B5 'M': a 3-tile raft that follows its path (offsets in tiles from its start), waits at each end and
    // carries the player (the controller adds the platform's velocity). One-way: jump up through it.
    [RequireComponent(typeof(Rigidbody2D))]
    public class MovingPlatform : MonoBehaviour
    {
        public Vector2 origin;
        public Vector2[] points = { Vector2.zero };
        public float speed = 2f, wait = 0.5f;
        Rigidbody2D rb;
        int target = 1, dir = 1;
        float waitLeft;

        public Vector2 Velocity { get; private set; }

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        public void ResetToStart()
        {
            target = 1;
            dir = 1;
            waitLeft = 0f;
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            rb.position = origin + (points.Length > 0 ? points[0] : Vector2.zero);
            transform.position = rb.position;
            Velocity = Vector2.zero;
        }

        void Start() => ResetToStart();

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (points.Length < 2 || dt <= 0f) { Velocity = Vector2.zero; return; }
            if (waitLeft > 0f) { waitLeft -= dt; Velocity = Vector2.zero; return; }
            Vector2 goal = origin + points[target];
            Vector2 pos = rb.position;
            Vector2 next = Vector2.MoveTowards(pos, goal, speed * dt);
            Velocity = (next - pos) / dt;
            rb.MovePosition(next);
            if ((next - goal).sqrMagnitude < 0.0001f)
            {
                waitLeft = wait;
                if (target + dir >= points.Length || target + dir < 0) dir = -dir;
                target += dir;
            }
        }
    }
}
