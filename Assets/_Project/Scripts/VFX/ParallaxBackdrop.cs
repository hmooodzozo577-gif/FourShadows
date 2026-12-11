using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.VFX
{
    // The level backdrop behind the sky gradient's horizon (B6 parallax). One layer per entry of the level's
    // meta "parallax" list; factor 0 stays with the camera, 1 moves with the level, above 1 passes in front
    // faster than the level. Each layer is the design package's 2400 x 1200 layer art (P3, imported at 100 px
    // per unit, B1) when it has been imported; otherwise a silhouette drawn here from a fixed seed: far
    // mountain ridges, a mid bamboo grove, nearer bamboo, and a few dark stalks in the foreground. Each layer
    // repeats sideways; the copies are moved under the camera every frame, and the layer moves up and down by
    // half its factor. A design layer is exactly as tall as the view, so it is drawn a little larger (1 u of
    // slack above and below the view) and kept covering the view: with the player high on a platform its
    // top edge used to drop into the picture and cut the bamboo off.
    public class ParallaxBackdrop : MonoBehaviour
    {
        [Serializable]
        public struct Layer
        {
            public string id;
            public float factor;
        }

        public Layer[] layers = Array.Empty<Layer>();
        public float groundY = 3f;          // the level's ground height (the player start)
        public float cameraHeight = 1.8f;   // CameraRig keeps the camera this far above the player
        public int seed = 7;

        const float PixelsPerUnit = 24f;
        const int TileCopies = 5;

        sealed class Built
        {
            public string kind;
            public bool design;
            public float factor, factorY, tileWidth, baseline, artWidth, artHeight;
            public Transform root;
            public Transform[] tiles;
            public Transform fill;
        }

        readonly List<Built> built = new List<Built>();
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public int LayerCount => built.Count;
        public float LayerX(int i) => built[i].root.position.x;
        public float LayerFactor(int i) => built[i].factor;

        void Start()
        {
            foreach (var l in layers)
            {
                if (Art.Has(l.id)) { built.Add(BuildDesign(l)); continue; }
                string kind = Kind(l.id);
                if (kind != null) built.Add(Build(l, kind));
            }
            LateUpdate();
        }

        static string Kind(string id)
        {
            if (string.IsNullOrEmpty(id) || id.EndsWith("_sky")) return null;   // the SkyGradient draws the sky
            if (id.EndsWith("_far")) return "far";
            if (id.EndsWith("_mid")) return "mid";
            if (id.EndsWith("_near")) return "near";
            if (id.EndsWith("_fg")) return "fg";
            return null;
        }

        // A design layer: the sprite's centre sits 2 u above the ground line, so its 12 u height covers the
        // view of the 6 u orthographic camera (B1) from below the ground to the sky.
        Built BuildDesign(Layer l)
        {
            var sprite = Art.Sprite(l.id);
            string kind = l.id.EndsWith("_sky") ? "sky" : Kind(l.id) ?? "near";
            var b = new Built { kind = kind, design = true, factor = l.factor, factorY = l.factor * 0.5f, baseline = 2f };
            if (kind == "sky") b.factorY = 0f;
            b.root = new GameObject("Parallax_" + l.id).transform;
            b.root.SetParent(transform, false);
            b.tileWidth = b.artWidth = sprite.bounds.size.x;
            b.artHeight = sprite.bounds.size.y;
            string layerName = kind switch { "sky" => "ParallaxFar", "far" => "ParallaxFar", "mid" => "ParallaxMid", "near" => "ParallaxNear", _ => "Foreground" };
            int order = kind == "sky" ? -20 : kind == "fg" ? -10 : 0;
            int copies = Mathf.Max(2, TileCopies - 2);
            b.tiles = new Transform[copies];
            for (int i = 0; i < copies; i++)
            {
                var go = new GameObject("Tile" + i, typeof(SpriteRenderer));
                go.transform.SetParent(b.root, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingLayerName = layerName;
                sr.sortingOrder = order;
                b.tiles[i] = go.transform;
            }
            return b;
        }

        Built Build(Layer l, string kind)
        {
            var b = new Built { kind = kind, factor = l.factor, factorY = l.factor * 0.5f };
            b.root = new GameObject("Parallax_" + l.id).transform;
            b.root.SetParent(transform, false);
            var (sprite, layerName, order, fillColour, baseline) = Look(kind);
            b.baseline = baseline;
            b.tileWidth = sprite.rect.width / PixelsPerUnit;
            b.tiles = new Transform[TileCopies];
            for (int i = 0; i < TileCopies; i++)
            {
                var go = new GameObject("Tile" + i, typeof(SpriteRenderer));
                go.transform.SetParent(b.root, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingLayerName = layerName;
                sr.sortingOrder = order;
                b.tiles[i] = go.transform;
            }
            if (fillColour.a > 0f)
            {
                // Solid colour under the silhouettes, so a pit or a zoomed-out view never shows the sky below them.
                var go = new GameObject("Fill", typeof(SpriteRenderer));
                go.transform.SetParent(b.root, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = ShapeArt.Box(1f, 1f, 0f);
                sr.color = fillColour;
                sr.sortingLayerName = layerName;
                sr.sortingOrder = order - 1;
                b.fill = go.transform;
            }
            return b;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = cam.transform.position;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            float refY = groundY + cameraHeight;
            foreach (var b in built)
            {
                // Content at layer coordinate u sits at world x = c.x * (1 - factor) + u.
                float originX = c.x * (1f - b.factor);
                float y = groundY + b.baseline + (c.y - refY) * (1f - b.factorY);
                if (b.design && b.artHeight > 0f)
                {
                    float scale = Mathf.Max(1f, (2f * halfH + 2f) / b.artHeight);
                    b.root.localScale = new Vector3(scale, scale, 1f);
                    b.tileWidth = b.artWidth * scale;
                    float half = b.artHeight * scale * 0.5f;
                    y = Mathf.Clamp(y, c.y + halfH - half, c.y - halfH + half);
                }
                b.root.position = new Vector3(originX, y, 0f);
                // design sprites are centred on their pivot, the drawn silhouettes start at their left edge
                float shift = b.design ? b.tileWidth * 0.5f : 0f;
                int first = Mathf.FloorToInt((c.x - halfW - originX - shift) / b.tileWidth) - (shift > 0f ? 0 : 1);
                float toLocal = 1f / b.root.localScale.x;
                for (int i = 0; i < b.tiles.Length; i++)
                    b.tiles[i].localPosition = new Vector3(((first + i) * b.tileWidth + shift) * toLocal, 0f, 0f);
                if (b.fill != null)
                {
                    b.fill.position = new Vector3(c.x, y - 20f, 0f);
                    b.fill.localScale = new Vector3(halfW * 2f + 4f, 40f, 1f);
                }
            }
        }

        // ---- the silhouettes ----

        (Sprite sprite, string sortingLayer, int order, Color fill, float baseline) Look(string kind)
        {
            switch (kind)
            {
                case "far":
                    return (Get(kind, 1024, 256, Mountains), "ParallaxFar", 0, Palette.Hex("#3E3450"), -1.5f);
                case "mid":
                    return (Get(kind, 1024, 768, (px, w, h, rng) => Grove(px, w, h, rng, 22, 6f, 9f, Palette.Hex("#2E3044"), Palette.Hex("#34384C"))),
                        "ParallaxMid", 0, Palette.Hex("#2E3044"), -2.5f);
                case "near":
                    return (Get(kind, 1024, 768, (px, w, h, rng) => Grove(px, w, h, rng, 9, 10f, 14f, Palette.Hex("#1F2230"), Palette.Hex("#232838"))),
                        "ParallaxNear", 0, Palette.Hex("#1F2230"), -3.5f);
                default:
                    return (Get(kind, 1024, 768, (px, w, h, rng) => Grove(px, w, h, rng, 2, 14f, 17f, new Color(0.024f, 0.031f, 0.043f, 0.95f), new Color(0.03f, 0.04f, 0.05f, 0.95f))),
                        "Foreground", -10, new Color(0f, 0f, 0f, 0f), -6f);
            }
        }

        Sprite Get(string kind, int w, int h, Action<Color32[], int, int, System.Random> draw)
        {
            string key = kind + "_" + seed;
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            var px = new Color32[w * h];
            int salt = 0;
            foreach (char ch in kind) salt = salt * 31 + ch;   // stable across runs, unlike string.GetHashCode
            draw(px, w, h, new System.Random(seed * 7919 + salt));
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "parallax_" + key };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = tex.name;
            Cache[key] = s;
            return s;
        }

        // Two mountain ridges: the back one paler (haze against the dusk horizon), the front one darker.
        // Every wave has a whole number of periods across the texture, so the ridge repeats without a seam.
        static void Mountains(Color32[] px, int w, int h, System.Random rng)
        {
            Ridge(px, w, h, rng, 0.40f, 0.18f, Palette.Hex("#6A4C62"), Palette.Hex("#8A5E62"));
            Ridge(px, w, h, rng, 0.26f, 0.14f, Palette.Hex("#3E3450"), Palette.Hex("#57405A"));
        }

        static void Ridge(Color32[] px, int w, int h, System.Random rng, float height, float swing, Color top, Color bottom)
        {
            var waves = new (int k, float a, float p)[5];
            for (int i = 0; i < waves.Length; i++)
                waves[i] = (1 + i * 2 + rng.Next(2), swing / (1 + i * 1.3f), (float)rng.NextDouble() * 6.283f);
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, r = height;
                foreach (var wv in waves) r += wv.a * Mathf.Sin(u * 6.283f * wv.k + wv.p) * 0.5f;
                float ridge = Mathf.Clamp(r, 0.05f, 0.98f) * h;
                for (int y = 0; y < h && y < ridge + 1; y++)
                {
                    float cover = Mathf.Clamp01(ridge - y);
                    Blend(px, w, x, y, Color.Lerp(bottom, top, y / (float)h * 1.4f), cover);
                }
            }
        }

        // Bamboo: straight stalks with darker nodes and a few leaf sprays. Stalks are drawn with wrap-around, so
        // the texture repeats without a seam.
        static void Grove(Color32[] px, int w, int h, System.Random rng, int stalks, float minWidthPx, float maxWidthPx, Color stalk, Color leaf)
        {
            Color node = Color.Lerp(stalk, Color.black, 0.35f);
            node.a = stalk.a;
            for (int i = 0; i < stalks; i++)
            {
                float cx = (i + (float)rng.NextDouble() * 0.8f) * w / stalks;
                float half = Mathf.Lerp(minWidthPx, maxWidthPx, (float)rng.NextDouble()) * 0.5f;
                float lean = ((float)rng.NextDouble() - 0.5f) * 0.04f;
                float nodeGap = half * 9f + rng.Next(20);
                float nodeStart = rng.Next((int)nodeGap);
                for (int y = 0; y < h; y++)
                {
                    float x0 = cx + lean * y;
                    bool atNode = (y + nodeStart) % nodeGap < 2.5f;
                    for (int dx = -(int)half - 2; dx <= (int)half + 2; dx++)
                    {
                        int x = Mathf.FloorToInt(x0) + dx;
                        float d = Mathf.Abs(x + 0.5f - x0);
                        float cover = Mathf.Clamp01((atNode ? half + 1.5f : half) - d + 0.5f);
                        if (cover > 0f) Blend(px, w, Wrap(x, w), y, atNode ? node : stalk, cover);
                    }
                }
                int sprays = 2 + rng.Next(3);
                for (int s = 0; s < sprays; s++)
                {
                    float sy = h * (0.3f + 0.65f * (float)rng.NextDouble());
                    float sx = cx + lean * sy;
                    int leaves = 3 + rng.Next(3);
                    for (int k = 0; k < leaves; k++)
                    {
                        float ang = (rng.Next(2) == 0 ? -1f : 1f) * (0.25f + 0.9f * (float)rng.NextDouble());
                        float len = half * (3.5f + 2.5f * (float)rng.NextDouble());
                        Leaf(px, w, h, sx + Mathf.Sign(ang) * len * 0.45f, sy - Mathf.Abs(ang) * len * 0.25f, len * 0.5f, Mathf.Max(2f, half * 0.45f), ang * 0.6f, leaf);
                    }
                }
            }
        }

        static void Leaf(Color32[] px, int w, int h, float cx, float cy, float a, float b, float angle, Color c)
        {
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            int r = Mathf.CeilToInt(a) + 2;
            for (int y = Mathf.FloorToInt(cy) - r; y <= cy + r; y++)
            {
                if (y < 0 || y >= h) continue;
                for (int x = Mathf.FloorToInt(cx) - r; x <= cx + r; x++)
                {
                    float lx = (x + 0.5f - cx) * cs + (y + 0.5f - cy) * sn;
                    float ly = -(x + 0.5f - cx) * sn + (y + 0.5f - cy) * cs;
                    float taper = b * Mathf.Clamp01(1f - Mathf.Abs(lx) / a);
                    float cover = Mathf.Clamp01(taper - Mathf.Abs(ly) + 0.5f) * (Mathf.Abs(lx) < a ? 1f : 0f);
                    if (cover > 0f) Blend(px, w, Wrap(x, w), y, c, cover);
                }
            }
        }

        static int Wrap(int x, int w) => ((x % w) + w) % w;

        static void Blend(Color32[] px, int w, int x, int y, Color c, float cover)
        {
            int i = y * w + x;
            Color under = px[i];
            float a = c.a * cover;
            float outA = a + under.a * (1f - a);
            if (outA <= 0f) return;
            Color rgb = (c * a + under * under.a * (1f - a)) / outA;
            rgb.a = outA;
            px[i] = rgb;
        }
    }
}
