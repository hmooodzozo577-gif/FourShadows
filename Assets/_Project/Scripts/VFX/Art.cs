using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.VFX
{
    public static class Art
    {
        static Dictionary<string, Sprite> map;
        static Sprite fallback;

        public static Sprite Sprite(string id)
        {
            if (map == null)
            {
                map = new Dictionary<string, Sprite>();
                var lib = Resources.Load<ArtLibrary>("ArtLibrary");
                if (lib != null) foreach (var e in lib.sprites) if (e.sprite != null) map[e.id] = e.sprite;
            }
            if (id != null && map.TryGetValue(id, out var s)) return s;
            return Fallback;
        }

        // Forgets the loaded library, so sprites added by the editor's importer are found.
        public static void Reload() => map = null;

        public static bool Has(string id)
        {
            Sprite(null);
            return id != null && map.ContainsKey(id);
        }

        public static Sprite Fallback
        {
            get
            {
                if (fallback == null)
                {
                    var tex = new Texture2D(8, 8) { filterMode = FilterMode.Point };
                    var px = new Color[64];
                    for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                    tex.SetPixels(px);
                    tex.Apply();
                    fallback = UnityEngine.Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 32f);
                }
                return fallback;
            }
        }
    }

    // Colours from brief B2.
    public static class Palette
    {
        public static readonly Color Ink = Hex("#0B0D13");
        public static readonly Color InkBack = Hex("#1C2230");
        public static readonly Color Sword = Hex("#3DAEFF");
        public static readonly Color Smoke = Hex("#C9CED8");
        public static readonly Color Guns = Hex("#FF4B3E");
        public static readonly Color Giant = Hex("#5FCF7A");
        public static readonly Color GiantArmor = Hex("#9AA3AB");
        public static readonly Color EnemyRim = Hex("#B05CFF");
        public static readonly Color EnemyEye = Hex("#FF3B4F");
        public static readonly Color Gold = Hex("#E6C15A");
        public static readonly Color Paper = Hex("#EFE6D2");
        public static readonly Color Sumi = Hex("#16141A");
        public static readonly Color Vermilion = Hex("#C8352B");

        public static Color ForNinja(string id) => id switch
        {
            "sword" => Sword,
            "smoke" => Smoke,
            "guns" => Guns,
            "giant" => Giant,
            _ => Gold,
        };

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
