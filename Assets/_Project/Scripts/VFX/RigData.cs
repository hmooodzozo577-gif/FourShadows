using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.VFX
{
    // A cutout character rig (brief B3) baked by the editor's design-art importer from the design package:
    // one sprite per part, each with its parent, its bind-pose pivot (in units, y up, ground contact at 0,0)
    // and its draw order; locators; and the animation clips of its .anim.json files (B4), inherited clips
    // included. Clips are sampled by RigPose the same way the design side's animation preview samples them.
    public class RigData : ScriptableObject
    {
        [Serializable]
        public class Part
        {
            public string name;
            public int parent = -1;          // index into parts, -1 for the root (hip)
            public Vector2 pivot;            // bind pose, rig space, units
            public int z;
            public Sprite sprite;
        }

        [Serializable]
        public class Locator
        {
            public string name;
            public int part;
            public Vector2 position;         // bind pose, rig space, units
        }

        public enum Field { Rot, PosX, PosY, ScaleX, ScaleY }
        public enum Ease { InOut, Linear, Step, In, Out }

        [Serializable]
        public class Track
        {
            public int part;
            public Field field;
            public float[] times;
            public float[] values;
            public Ease[] eases;
        }

        [Serializable]
        public class ClipEvent
        {
            public float t;
            public string type;              // sfx, vfx, hitbox, footstep, telegraph, spawn, cancel_window, invulnerable
            public string id;
            public string json;              // the whole event, for data the game may read later
        }

        [Serializable]
        public class Clip
        {
            public string name;
            public float length;
            public bool loop;
            public Track[] tracks;
            public ClipEvent[] events;
        }

        public string rigId;
        public float height;
        public Part[] parts;
        public Locator[] locators;
        public Clip[] clips;
        public Sprite bindSprite;            // the whole rig in its bind pose (menus, portraits)

        Dictionary<string, Clip> byName;

        public Clip Find(string name)
        {
            if (string.IsNullOrEmpty(name) || clips == null) return null;
            if (byName == null)
            {
                byName = new Dictionary<string, Clip>();
                foreach (var c in clips) byName[c.name] = c;
            }
            return byName.TryGetValue(name, out var clip) ? clip : null;
        }

        public bool Has(string clip) => Find(clip) != null;

        public static float Shape(Ease e, float u)
        {
            switch (e)
            {
                case Ease.Step: return 0f;
                case Ease.Linear: return u;
                case Ease.In: return u * u;
                case Ease.Out: return 1f - (1f - u) * (1f - u);
                default: return u * u * (3f - 2f * u);
            }
        }

        // B4 sampling: a part left out of a key keeps its value; the key's ease shapes the motion to the next
        // key that sets the part; a loop blends back to its first key.
        public static float Sample(Clip clip, Track tr, float t)
        {
            int n = tr.times.Length;
            if (n == 0) return 0f;
            float L = clip.length;
            int prev = -1;
            for (int i = 0; i < n; i++) if (tr.times[i] <= t + 1e-6f) prev = i;
            if (prev < 0) prev = 0;
            float pt = tr.times[prev], pv = tr.values[prev];
            float nt, nv;
            if (prev + 1 < n) { nt = tr.times[prev + 1]; nv = tr.values[prev + 1]; }
            else if (clip.loop && n > 1) { nt = L + tr.times[0]; nv = tr.values[0]; }
            else return pv;
            if (t < pt) return pv;
            float span = nt - pt;
            float u = span <= 0f ? 0f : Mathf.Clamp01((t - pt) / span);
            return pv + (nv - pv) * Shape(tr.eases[prev], u);
        }
    }
}
