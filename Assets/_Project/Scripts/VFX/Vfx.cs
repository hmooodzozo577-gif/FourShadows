using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FourShadows.VFX
{
    // Plays the B8 particle effects by id. One-shot effects come from a small pool per effect (kept across
    // scenes); looping effects get their own instance in the current scene, so they unload with it and never
    // tie up a pooled instance. Facing -1 mirrors an effect: it is turned half a turn about the vertical axis
    // (the effects simulate in local space) and its sprites are flipped. A tint colours only the effects
    // whose recipe colours are neutral (VfxLibrary.Entry.tintable); the others keep their own colours.
    public static class Vfx
    {
        const int MaxPerEffect = 12;

        static Dictionary<string, VfxLibrary.Entry> entries;
        static readonly Dictionary<string, List<ParticleSystem>> pools = new Dictionary<string, List<ParticleSystem>>();
        static readonly HashSet<string> missing = new HashSet<string>();
        static Transform root;

        public static event Action<string, Vector2> Played; // tests and QA logs

        public static bool Has(string id) => Lookup(id, out _, quiet: true);

        public static ParticleSystem Play(string id, Vector2 position, int facing = 1, Color? tint = null)
        {
            Played?.Invoke(id, position);
            if (string.IsNullOrEmpty(id) || !Lookup(id, out var e)) return null;
            ParticleSystem ps;
            if (e.loop)
            {
                ps = Object.Instantiate(e.prefab).GetComponent<ParticleSystem>();
                ps.name = id;
            }
            else ps = Pooled(id, e.prefab);
            ps.transform.SetPositionAndRotation(new Vector3(position.x, position.y, 0f), facing < 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
            ps.transform.localScale = Vector3.one;
            Start(ps, e, facing, tint);
            return ps;
        }

        // A looping effect that follows a transform (the ambient effects on the level camera).
        public static ParticleSystem Attach(string id, Transform parent, Vector3 localPosition, Color? tint = null)
        {
            if (parent == null) return null;
            Played?.Invoke(id, parent.TransformPoint(localPosition));
            if (string.IsNullOrEmpty(id) || !Lookup(id, out var e)) return null;
            var ps = Object.Instantiate(e.prefab, parent).GetComponent<ParticleSystem>();
            ps.name = id;
            ps.transform.localPosition = localPosition;
            ps.transform.localRotation = Quaternion.identity;
            Start(ps, e, 1, tint);
            return ps;
        }

        static void Start(ParticleSystem ps, VfxLibrary.Entry e, int facing, Color? tint)
        {
            var main = ps.main;
            main.startColor = tint.HasValue && e.tintable ? tint.Value : Color.white;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null) r.flip = new Vector3(facing < 0 ? 1f : 0f, 0f, 0f);
            ps.gameObject.SetActive(true);
            ps.Clear(true);
            ps.Play(true);
        }

        static bool Lookup(string id, out VfxLibrary.Entry e, bool quiet = false)
        {
            if (entries == null)
            {
                entries = new Dictionary<string, VfxLibrary.Entry>();
                var lib = Resources.Load<VfxLibrary>("VfxLibrary");
                if (lib != null) foreach (var x in lib.effects) if (x.prefab != null) entries[x.id] = x;
            }
            if (id != null && entries.TryGetValue(id, out e)) return true;
            e = default;
            if (!quiet && id != null && missing.Add(id)) Debug.Log("[Vfx] no effect built for " + id);
            return false;
        }

        // A free instance if there is one; otherwise a new one, up to MaxPerEffect, then the oldest is reused.
        static ParticleSystem Pooled(string id, GameObject prefab)
        {
            if (root == null)
            {
                root = new GameObject("VfxPool").transform;
                Object.DontDestroyOnLoad(root.gameObject);
            }
            if (!pools.TryGetValue(id, out var list)) pools[id] = list = new List<ParticleSystem>();
            list.RemoveAll(p => p == null);
            ParticleSystem ps = null;
            for (int i = 0; i < list.Count; i++)
                if (!list[i].IsAlive(true)) { ps = list[i]; list.RemoveAt(i); break; }
            if (ps == null && list.Count >= MaxPerEffect) { ps = list[0]; list.RemoveAt(0); }
            if (ps == null) ps = Object.Instantiate(prefab, root).GetComponent<ParticleSystem>();
            list.Add(ps);   // most recently used last
            return ps;
        }

        // Loads the library and makes `perEffect` idle instances of every one-shot effect, so the first jump or
        // hit of a level does not stall on loading prefabs, materials and textures (M3 performance pass: the
        // first effect of a run used to cost one 0.33 s frame). Called by LevelDirector when a level loads.
        public static void Preload(int perEffect = 2)
        {
            Lookup(null, out _, quiet: true);
            foreach (var e in entries.Values)
            {
                if (e.loop) continue;
                if (!pools.TryGetValue(e.id, out var list)) pools[e.id] = list = new List<ParticleSystem>();
                list.RemoveAll(p => p == null);
                while (list.Count < perEffect)
                {
                    if (root == null)
                    {
                        root = new GameObject("VfxPool").transform;
                        Object.DontDestroyOnLoad(root.gameObject);
                    }
                    list.Add(Object.Instantiate(e.prefab, root).GetComponent<ParticleSystem>());
                }
            }
        }

        public static int PooledCount(string id) => pools.TryGetValue(id, out var l) ? l.Count : 0;

        public static void ResetPools()
        {
            pools.Clear();
            if (root != null) Object.Destroy(root.gameObject);
            root = null;
        }
    }
}
