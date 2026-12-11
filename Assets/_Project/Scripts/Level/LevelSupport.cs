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
    // Level-wide numbers the LevelDirector sets from the map: below KillY a body has fallen into a pit.
    public static class LevelBounds
    {
        public static float KillY = -8f;
        public static bool HasCamera;
        public static Vector2 CameraMin, CameraMax;
    }

    // Helpers for level objects that react to the active ninja's body.
    public static class PlayerBody
    {
        public static NinjaActor From(Collider2D other)
        {
            if (other == null || other.gameObject.layer != Layers.Player) return null;
            var actor = other.GetComponentInParent<NinjaActor>();
            return actor != null && !actor.IsDead ? actor : null;
        }
    }

    // Where the active ninja is, for objects that do not need the squad itself.
    public static class SquadState
    {
        public static Func<Vector2?> Provider;
        public static Vector2? ActivePosition => Provider?.Invoke();
    }
}
