using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.VFX
{
    // Programmer art drawn at runtime (brief 7.4): white anti-aliased shapes at 200 px per unit that
    // renderers tint. Characters, enemies, pickups and props use these until rig art replaces them.
    // Pivots follow B1: characters and props stand on the centre of their ground contact.
    public static class ShapeArt
    {
        public const float PixelsPerUnit = 200f;
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public enum Pivot { Bottom, Center, Left }

        // A vertical capsule (rounded ends), w x h world units.
        public static Sprite Capsule(float w, float h, Pivot pivot = Pivot.Bottom) =>
            Get($"capsule_{w}_{h}_{pivot}", w, h, pivot, (x, y, W, H) =>
            {
                float r = Mathf.Min(W, H) * 0.5f;
                float cy = Mathf.Clamp(y, r, H - r);
                return r - Vector2.Distance(new Vector2(x, y), new Vector2(W * 0.5f, cy));
            });

        // A rectangle with rounded corners (radius in world units).
        public static Sprite Box(float w, float h, float radius = 0f, Pivot pivot = Pivot.Center) =>
            Get($"box_{w}_{h}_{radius}_{pivot}", w, h, pivot, (x, y, W, H) =>
            {
                float r = Mathf.Min(radius * PixelsPerUnit, Mathf.Min(W, H) * 0.5f);
                float qx = Mathf.Abs(x - W * 0.5f) - (W * 0.5f - r);
                float qy = Mathf.Abs(y - H * 0.5f) - (H * 0.5f - r);
                float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f);
                return r - outside;
            });

        public static Sprite Circle(float diameter) =>
            Get($"circle_{diameter}", diameter, diameter, Pivot.Center, (x, y, W, H) =>
                W * 0.5f - Vector2.Distance(new Vector2(x, y), new Vector2(W * 0.5f, H * 0.5f)));

        public static Sprite Ring(float diameter, float thickness) =>
            Get($"ring_{diameter}_{thickness}", diameter, diameter, Pivot.Center, (x, y, W, H) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(W * 0.5f, H * 0.5f));
                float t = thickness * PixelsPerUnit * 0.5f;
                return t - Mathf.Abs(d - (W * 0.5f - t));
            });

        // A soft round glow: alpha falls off from the centre.
        public static Sprite Glow(float diameter) =>
            Get($"glow_{diameter}", diameter, diameter, Pivot.Center, null, (x, y, W, H) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(W * 0.5f, H * 0.5f)) / (W * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                return a * a;
            });

        // Spikes: a row of triangles along the bottom edge.
        public static Sprite Spikes(float w, float h, int count) =>
            Get($"spikes_{w}_{h}_{count}", w, h, Pivot.Bottom, (x, y, W, H) =>
            {
                float cell = W / count;
                float local = Mathf.Repeat(x, cell) - cell * 0.5f;
                float edge = (1f - Mathf.Abs(local) / (cell * 0.5f)) * H;
                return Mathf.Min(edge - y, Mathf.Min(y, 2f) + 1f);
            });

        // A right-pointing triangle (arrows, telegraph wedges).
        public static Sprite Triangle(float w, float h) =>
            Get($"tri_{w}_{h}", w, h, Pivot.Center, (x, y, W, H) =>
            {
                float half = H * 0.5f * (1f - x / W);
                return Mathf.Min(half - Mathf.Abs(y - H * 0.5f), Mathf.Min(x, W - x));
            });

        // A four-point star (Spirit Orb sparkle, shuriken).
        public static Sprite Star(float diameter) =>
            Get($"star_{diameter}", diameter, diameter, Pivot.Center, (x, y, W, H) =>
            {
                Vector2 p = new Vector2(x - W * 0.5f, y - H * 0.5f);
                float r = W * 0.5f;
                float ax = Mathf.Abs(p.x), ay = Mathf.Abs(p.y);
                return (r - (ax + ay) * 1.0f) * 0.5f + Mathf.Max(0f, r * 0.18f - Mathf.Min(ax, ay)) - r * 0.1f;
            });

        delegate float Sdf(float x, float y, float w, float h);
        delegate float Alpha(float x, float y, float w, float h);

        static Sprite Get(string key, float w, float h, Pivot pivot, Sdf sdf, Alpha alpha = null)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            int pw = Mathf.Max(2, Mathf.RoundToInt(w * PixelsPerUnit));
            int ph = Mathf.Max(2, Mathf.RoundToInt(h * PixelsPerUnit));
            var tex = new Texture2D(pw, ph, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = key,
            };
            var px = new Color32[pw * ph];
            for (int y = 0; y < ph; y++)
                for (int x = 0; x < pw; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float a = alpha != null ? alpha(fx, fy, pw, ph) : Mathf.Clamp01(sdf(fx, fy, pw, ph) + 0.5f);
                    px[y * pw + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            Vector2 pv = pivot switch
            {
                Pivot.Bottom => new Vector2(0.5f, 0f),
                Pivot.Left => new Vector2(0f, 0.5f),
                _ => new Vector2(0.5f, 0.5f),
            };
            s = Sprite.Create(tex, new Rect(0, 0, pw, ph), pv, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = key;
            Cache[key] = s;
            return s;
        }

        // A child sprite renderer, for building placeholder figures.
        public static SpriteRenderer Add(Transform parent, string name, Sprite sprite, Color color, Vector2 localPos,
            string sortingLayer, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = order;
            return sr;
        }
    }
}
