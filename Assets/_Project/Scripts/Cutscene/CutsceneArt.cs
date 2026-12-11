using System.Collections.Generic;
using FourShadows.Ninja;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Cutscene
{
    // Programmer-art compositions for the opening cutscene panels, in the B10 layer groups bg, chars and
    // fg, until the panel SVGs arrive: gradient skies, silhouettes and the same ink-and-rim figures as the
    // game (D11 dark silhouettes with colour-coded rim light).
    public static class CutsceneArt
    {
        public static Dictionary<string, Transform> Build(string panelId, Transform stage)
        {
            var g = new Dictionary<string, Transform>
            {
                ["bg"] = Group(stage, "bg"), ["chars"] = Group(stage, "chars"), ["fg"] = Group(stage, "fg"),
            };
            if (BuildDesign(panelId, g)) return g;
            switch (panelId)
            {
                case "p01": City(g); break;
                case "p02": Lord(g); break;
                case "p03": Four(g); break;
                case "p04": OneAtATime(g); break;
                default: Forest(g); break;
            }
            return g;
        }

        // The design panels (P4 story art): one image per layer group, rendered with a 100 px margin so the
        // parallax and camera moves never show an edge. The 1080 px panel fills the 12-unit camera height.
        public const float ViewHeight = 12f;

        static bool BuildDesign(string panelId, Dictionary<string, Transform> g)
        {
            string n = panelId != null && panelId.StartsWith("p") ? panelId.Substring(1).PadLeft(2, '0') : panelId;
            string prefix = "cutscene_opening_" + n + "_";
            if (!Art.Has(prefix + "bg")) return false;
            (string group, string layer)[] layers = { ("bg", "ParallaxFar"), ("chars", "Level"), ("fg", "Foreground") };
            foreach (var (group, layer) in layers)
            {
                if (!Art.Has(prefix + group)) continue;
                var sprite = Art.Sprite(prefix + group);
                var go = new GameObject(prefix + group);
                go.transform.SetParent(g[group], false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingLayerName = layer;
                float content = (sprite.rect.height - 200f) / sprite.pixelsPerUnit;   // without the margin
                float k = content > 0.1f ? ViewHeight / content : 1f;
                go.transform.localScale = new Vector3(k, k, 1f);
            }
            return true;
        }

        static Transform Group(Transform stage, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(stage, false);
            return t;
        }

        // ---- panels ----

        static void City(Dictionary<string, Transform> g)
        {
            Sky(g["bg"], "#0E1424", "#2A3A5E");
            Moon(g["bg"], new Vector2(6f, 3.6f), 2.2f, "#EFE6D2");
            var rng = new System.Random(11);
            for (int i = 0; i < 26; i++)
            {
                float w = 0.8f + (float)rng.NextDouble() * 1.4f, h = 2f + (float)rng.NextDouble() * 5f;
                float x = -14f + i * 1.15f;
                Block(g["bg"], new Vector2(x, -6f + h * 0.5f), new Vector2(w, h), Palette.Hex("#141A2A"), "ParallaxMid", 0);
                if (i % 3 == 0) Block(g["bg"], new Vector2(x, -6f + h * 0.7f), new Vector2(0.18f, 0.25f), Palette.Hex("#E6C15A"), "ParallaxMid", 1);
            }
            Block(g["chars"], new Vector2(-5f, -5.4f), new Vector2(9f, 1.6f), Palette.Hex("#0B0D13"), "Level", 0);
            string[] ids = { "sword", "smoke", "guns", "giant" };
            for (int i = 0; i < 4; i++) Ninja(g["chars"], ids[i], new Vector2(-8f + i * 1.6f, -4.6f), 0.8f, 1);
            Bamboo(g["fg"], -10.5f, 4, 0.8f);
            Bamboo(g["fg"], 9.8f, 3, 0.8f);
        }

        static void Lord(Dictionary<string, Transform> g)
        {
            Sky(g["bg"], "#12060A", "#5A1414");
            Block(g["bg"], new Vector2(0f, -1f), new Vector2(4.5f, 10f), Palette.Hex("#0B0D13"), "ParallaxMid", 0);
            for (int r = 0; r < 6; r++)
                for (int c = 0; c < 3; c++)
                    Block(g["bg"], new Vector2(-1.2f + c * 1.2f, 2.6f - r * 1.3f), new Vector2(0.35f, 0.5f), Palette.Hex("#C8352B"), "ParallaxMid", 1);
            var lord = Figure.Build(g["chars"], new FigureStyle
            {
                width = 1.6f, height = 4.4f, rim = Palette.Vermilion, eye = Palette.Gold, armor = Palette.Hex("#3A1418"),
                weapon = WeaponShape.BossBlade, sortingLayer = "Enemies",
            });
            lord.transform.localPosition = new Vector3(0f, -5.2f, 0f);
            for (int i = 0; i < 8; i++)
            {
                var e = Figure.Build(g["chars"], new FigureStyle
                {
                    width = 0.6f, height = 1.6f, rim = Palette.EnemyRim, eye = Palette.EnemyEye, armor = Palette.GiantArmor,
                    weapon = WeaponShape.EnemyBlade, sortingLayer = "Enemies",
                });
                float side = i < 4 ? -1f : 1f;
                e.transform.localPosition = new Vector3(side * (3.4f + (i % 4) * 1.5f), -5.6f, 0f);
                e.SetFacing(side < 0 ? 1 : -1);
            }
            Block(g["fg"], new Vector2(0f, -6.2f), new Vector2(26f, 1.4f), Palette.Hex("#07080C"), "Foreground", 0);
        }

        static void Four(Dictionary<string, Transform> g)
        {
            Sky(g["bg"], "#1E2A44", "#E08A4E");
            Hills(g["bg"], "#2B2238", -3.5f);
            Block(g["chars"], new Vector2(0f, -5.4f), new Vector2(26f, 1.6f), Palette.Hex("#0B0D13"), "Level", 0);
            string[] ids = { "sword", "smoke", "guns", "giant" };
            float[] xs = { -5.4f, -2.2f, 1.0f, 4.8f };
            for (int i = 0; i < 4; i++) Ninja(g["chars"], ids[i], new Vector2(xs[i], -4.6f), ids[i] == "giant" ? 1.6f : 1.8f, i < 2 ? 1 : -1);
            Grass(g["fg"], -5.6f);
        }

        static void OneAtATime(Dictionary<string, Transform> g)
        {
            Sky(g["bg"], "#07080C", "#1C2230");
            Block(g["chars"], new Vector2(0f, -5.4f), new Vector2(26f, 1.6f), Palette.Hex("#0B0D13"), "Level", 0);
            string[] back = { "smoke", "guns", "giant" };
            for (int i = 0; i < 3; i++)
            {
                var f = Ninja(g["chars"], back[i], new Vector2(-2.5f + i * 2.5f, -4.4f), 1.2f, 1);
                f.SetAlpha(0.25f);
            }
            var glow = ShapeArt.Add(g["chars"], "Light", ShapeArt.Glow(2f), new Color(0.24f, 0.68f, 1f, 0.35f), new Vector2(0f, -2.2f), "VFX", 0);
            glow.transform.localScale = new Vector3(3.5f, 3.5f, 1f);
            Ninja(g["chars"], "sword", new Vector2(0f, -4.6f), 2.2f, 1);
            var rng = new System.Random(4);
            for (int i = 0; i < 14; i++)
            {
                var s = ShapeArt.Add(g["fg"], "Smoke", ShapeArt.Glow(2f), new Color(0.8f, 0.82f, 0.86f, 0.12f),
                    new Vector2(-11f + i * 1.7f, -5f + (float)rng.NextDouble() * 1.2f), "Foreground", i);
                s.transform.localScale = Vector3.one * (1.5f + (float)rng.NextDouble());
            }
        }

        static void Forest(Dictionary<string, Transform> g)
        {
            Sky(g["bg"], "#1E2A44", "#E08A4E");
            Hills(g["bg"], "#22283A", -3f);
            for (int i = 0; i < 18; i++) Bamboo(g["bg"], -12f + i * 1.45f, 1, 0.45f, "ParallaxMid", "#1A2A22");
            Block(g["chars"], new Vector2(0f, -5.4f), new Vector2(30f, 1.6f), Palette.Hex("#0B0D13"), "Level", 0);
            Ninja(g["chars"], "sword", new Vector2(-6f, -4.6f), 1.5f, 1);
            var boss = Figure.Build(g["chars"], new FigureStyle
            {
                width = 0.72f, height = 1.9f, rim = Palette.EnemyRim, eye = Palette.Gold, armor = Palette.Vermilion,
                weapon = WeaponShape.BossBlade, sortingLayer = "Enemies",
            });
            boss.transform.localPosition = new Vector3(7.5f, -4.6f, 0f);
            boss.SetFacing(-1);
            Bamboo(g["fg"], -10.8f, 3, 1f);
            Bamboo(g["fg"], 10.2f, 4, 1f);
        }

        // ---- pieces ----

        static Figure Ninja(Transform parent, string id, Vector2 at, float scale, int facing)
        {
            var stats = FourShadows.Data.Balance.Values.Ninja(id);
            var f = Figure.Build(parent, NinjaActor.StyleFor(id, stats));
            f.transform.localPosition = at;
            f.transform.localScale = Vector3.one * scale;
            f.SetFacing(facing);
            return f;
        }

        static void Sky(Transform parent, string top, string bottom)
        {
            var tex = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color a = Palette.Hex(top), b = Palette.Hex(bottom);
            for (int y = 0; y < 64; y++) tex.SetPixel(0, y, Color.Lerp(b, a, y / 63f));
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f), 4f);
            var sr = ShapeArt.Add(parent, "Sky", sprite, Color.white, Vector2.zero, "Sky", 0);
            sr.transform.localScale = new Vector3(140f, 1.6f, 1f);   // 35 x 25.6 units: covers pans and zoom-outs
        }

        static void Moon(Transform parent, Vector2 at, float d, string colour)
        {
            ShapeArt.Add(parent, "MoonGlow", ShapeArt.Glow(2f), new Color(1f, 0.95f, 0.8f, 0.25f), at, "ParallaxFar", 0).transform.localScale = Vector3.one * d * 1.6f;
            ShapeArt.Add(parent, "Moon", ShapeArt.Circle(1f), Palette.Hex(colour), at, "ParallaxFar", 1).transform.localScale = Vector3.one * d;
        }

        static void Hills(Transform parent, string colour, float y)
        {
            for (int i = 0; i < 7; i++)
            {
                var h = ShapeArt.Add(parent, "Hill", ShapeArt.Circle(1f), Palette.Hex(colour), new Vector2(-15f + i * 5f, y - 3f), "ParallaxFar", 0);
                h.transform.localScale = new Vector3(9f, 6f, 1f);
            }
        }

        static void Block(Transform parent, Vector2 at, Vector2 size, Color c, string layer, int order)
        {
            var sr = ShapeArt.Add(parent, "Block", ShapeArt.Box(1f, 1f, 0f), c, at, layer, order);
            sr.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        static void Bamboo(Transform parent, float x, int count, float width, string layer = "Foreground", string colour = "#07090A")
        {
            for (int i = 0; i < count; i++)
            {
                float bx = x + i * (width * 0.9f);
                Block(parent, new Vector2(bx, 0f), new Vector2(width * 0.35f, 14f), Palette.Hex(colour), layer, i);
                for (int k = 0; k < 6; k++) Block(parent, new Vector2(bx, -5f + k * 2.1f), new Vector2(width * 0.45f, 0.08f), Palette.Hex("#000000"), layer, i + 1);
            }
        }

        static void Grass(Transform parent, float y)
        {
            for (int i = 0; i < 40; i++)
            {
                var t = ShapeArt.Add(parent, "Grass", ShapeArt.Triangle(0.4f, 0.9f), Palette.Hex("#07080C"), new Vector2(-13f + i * 0.65f, y), "Foreground", 0);
                t.transform.localScale = new Vector3(1f, 0.7f + (i * 37 % 10) / 12f, 1f);
            }
        }
    }
}
