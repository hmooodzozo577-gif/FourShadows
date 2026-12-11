using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace FourShadows.EditorTools
{
    // TextMeshPro font assets for the design package's fonts (P0 style/fonts.json, brief B7), copied into
    // Assets/_Project/Fonts by Tools/art/copy_fonts.py:
    //   Bebas Neue  display: titles, banners, buttons, HUD numbers
    //   Inter       body: menus, settings, prompts, subtitles (Regular, with Bold as its bold face)
    //   Yuji Syuku  kanji 四つの影 and 一..七, from a subset font
    //   Noto Kufi Arabic  Arabic text: Bold with Bebas Neue and Inter Bold, Regular with Inter (P0 fonts.json 2.2)
    // Inter becomes TextMeshPro's default font; Inter, Yuji and the Arabic font are global fallbacks, so any
    // text finds its glyphs whatever its main font. Assets are dynamic: glyphs are added as text needs them.
    public static class FontImporter
    {
        public const string FontsFolder = "Assets/_Project/Fonts";
        public const string OutFolder = "Assets/_Project/Art/Resources/Fonts";

        public static string AssetPath(string name) => OutFolder + "/" + name + ".asset";

        const string Latin = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~©·–—’“”…×";

        [MenuItem("Four Shadows/Import Fonts")]
        public static void ImportMenu() => Batch.Run("FontImporter.Import", Import);

        public static void Import()
        {
            ProjectSetup.EnsureFolder(OutFolder);
            var display = Make("BebasNeue SDF", FontsFolder + "/bebas_neue/BebasNeue-Regular.ttf", Latin);
            var body = Make("Inter SDF", FontsFolder + "/inter/Inter-Regular.ttf", Latin);
            var bold = Make("Inter Bold SDF", FontsFolder + "/inter/Inter-Bold.ttf", Latin);
            var kanji = Make("YujiSyuku SDF", FontsFolder + "/yuji_syuku/YujiSyuku-Regular-Subset.ttf", "四つの影一二三四五六七");
            var arabicFonts = ArabicFonts().Select(p => Make(Path.GetFileNameWithoutExtension(p) + " SDF", p, null)).Where(f => f != null).ToList();
            var arabic = arabicFonts.FirstOrDefault();                              // Regular: body text
            var arabicBold = arabicFonts.Skip(1).FirstOrDefault() ?? arabic;         // Bold: titles, banners, buttons

            // P0 fonts.json 2.2: the Arabic Bold goes with Bebas Neue and Inter Bold, the Regular with Inter.
            // Each Latin font gets its Arabic weight as its own fallback (searched before the global list), and
            // bold Arabic text in a Regular font finds the Bold through the weight table.
            SetFallback(display, arabicBold);
            SetFallback(bold, arabicBold);
            SetFallback(body, arabic);
            if (arabic != null && arabicBold != null && arabic != arabicBold)
            {
                var table = arabic.fontWeightTable;
                if (table != null && table.Length > 7 && table[7].regularTypeface != arabicBold)
                {
                    table[7].regularTypeface = arabicBold;
                    EditorUtility.SetDirty(arabic);
                }
            }

            if (body != null && bold != null)
            {
                var table = body.fontWeightTable;
                if (table != null && table.Length > 7 && table[7].regularTypeface != bold)
                {
                    table[7].regularTypeface = bold;
                    EditorUtility.SetDirty(body);
                }
            }
            if (display != null && bold != null)
            {
                var table = display.fontWeightTable;
                if (table != null && table.Length > 7 && table[7].regularTypeface != display)
                {
                    table[7].regularTypeface = display;   // Bebas has one weight: "bold" text keeps it, unthickened
                    EditorUtility.SetDirty(display);
                }
            }

            var settings = TMP_Settings.instance;
            if (settings != null && body != null)
            {
                var so = new SerializedObject(settings);
                so.FindProperty("m_defaultFontAsset").objectReferenceValue = body;
                var fb = so.FindProperty("m_fallbackFontAssets");
                var list = new List<TMP_FontAsset> { body, kanji, arabic }.Where(f => f != null).ToList();
                fb.arraySize = list.Count;
                for (int i = 0; i < list.Count; i++) fb.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Fonts] display {Name(display)}, body {Name(body)} (+{Name(bold)}), kanji {Name(kanji)}, arabic {Name(arabic)} (+{Name(arabicBold)})");
        }

        static string Name(Object o) => o != null ? o.name : "none";

        static void SetFallback(TMP_FontAsset font, TMP_FontAsset fallback)
        {
            if (font == null || fallback == null) return;
            var list = new List<TMP_FontAsset> { fallback };
            if (font.fallbackFontAssetTable != null && font.fallbackFontAssetTable.SequenceEqual(list)) return;
            font.fallbackFontAssetTable = list;
            EditorUtility.SetDirty(font);
        }

        // An Arabic family from the design package: any TTF under Fonts/ whose folder name says arabic.
        static IEnumerable<string> ArabicFonts()
        {
            string root = Path.Combine(BalanceImporter.ProjectRoot(), FontsFolder);
            if (!Directory.Exists(root)) yield break;
            foreach (var dir in Directory.GetDirectories(root).Where(d => Path.GetFileName(d).ToLowerInvariant().Contains("arab")).OrderBy(d => d))
                foreach (var f in Directory.GetFiles(dir, "*.ttf").OrderBy(f => f.Contains("Bold") ? 1 : 0))
                    yield return FontsFolder + "/" + Path.GetFileName(dir) + "/" + Path.GetFileName(f);
        }

        static TMP_FontAsset Make(string name, string ttfPath, string warm)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (font == null)
            {
                Debug.LogWarning("[Fonts] not found: " + ttfPath);
                return null;
            }
            string path = AssetPath(name);
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa == null)
            {
                fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                fa.name = name;
                AssetDatabase.CreateAsset(fa, path);
                fa.atlasTextures[0].name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                fa.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            if (!string.IsNullOrEmpty(warm))
            {
                fa.TryAddCharacters(warm, out string missing);
                if (!string.IsNullOrEmpty(missing.Trim())) Debug.Log($"[Fonts] {name}: no glyph for \"{missing}\" (a fallback font draws them)");
            }
            EditorUtility.SetDirty(fa);
            return fa;
        }
    }
}
