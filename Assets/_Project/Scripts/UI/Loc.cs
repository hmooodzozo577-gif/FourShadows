using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FourShadows.UI
{
    // Game languages: English (the source text) and Arabic. The English text is the key: every string the
    // player reads goes through Loc.T, which looks it up in Resources/Localization/ar.txt (one "English<TAB>
    // Arabic" pair per line). Text set through Loc.Apply follows the language when it changes in Settings.
    public static class Loc
    {
        public const string PrefKey = "fs.language";
        public static readonly string[] Codes = { "en", "ar" };
        public static readonly string[] Names = { "English", "العربية" };

        static Dictionary<string, string> arabic;
        static readonly Dictionary<string, string> upperKeys = new Dictionary<string, string>();
        static string code;
        static readonly HashSet<string> missing = new HashSet<string>();

        public static event Action Changed;

        public static string Code
        {
            get
            {
                if (code == null)
                {
                    string forced = Core.QaArgs.Value("-language");
                    code = !string.IsNullOrEmpty(forced) ? forced : PlayerPrefs.GetString(PrefKey, "en");
                    if (Array.IndexOf(Codes, code) < 0) code = "en";
                }
                return code;
            }
        }

        public static bool IsArabic => Code == "ar";
        public static string CurrentName => Names[Array.IndexOf(Codes, Code)];

        public static void SetLanguage(string newCode)
        {
            if (Array.IndexOf(Codes, newCode) < 0 || newCode == Code) return;
            code = newCode;
            PlayerPrefs.SetString(PrefKey, newCode);
            PlayerPrefs.Save();
            Debug.Log("[Loc] language " + newCode);
            Changed?.Invoke();
        }

        public static void CycleLanguage()
        {
            int i = Array.IndexOf(Codes, Code);
            SetLanguage(Codes[(i + 1) % Codes.Length]);
        }

        static void Load()
        {
            if (arabic != null) return;
            arabic = new Dictionary<string, string>();
            var asset = Resources.Load<TextAsset>("Localization/ar");
            if (asset == null) return;
            foreach (var raw in asset.text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                arabic[Unescape(line.Substring(0, tab))] = Unescape(line.Substring(tab + 1));
            }
            foreach (var k in arabic.Keys)
                if (!upperKeys.ContainsKey(k.ToUpperInvariant())) upperKeys[k.ToUpperInvariant()] = k;
        }

        static string Unescape(string s) => s.Replace("\\n", "\n");

        public static IReadOnlyDictionary<string, string> ArabicTable { get { Load(); return arabic; } }

        // The text in the current language (logical order, not yet shaped). Unknown text is returned as it is.
        public static string T(string english)
        {
            if (string.IsNullOrEmpty(english) || !IsArabic || ArabicShaper.HasArabic(english)) return english;
            Load();
            if (arabic.TryGetValue(english, out var ar)) return ar;
            // A title shown in capitals ("THE BAMBOO FOREST") uses the entry of its mixed-case text.
            if (upperKeys.TryGetValue(english, out var key)) return arabic[key];
            // Key caps, numbers and sizes ("A", "R", "1920 x 1080") are not words: they stay as they are.
            if (!System.Text.RegularExpressions.Regex.IsMatch(english, "[A-Za-z]{2,}")) return english;
            if (missing.Add(english)) Debug.LogWarning("[Loc] no Arabic text for: " + english);
            return english;
        }

        // A translated format string, e.g. Loc.F("Lantern {0} of {1}", 2, 3).
        public static string F(string englishFormat, params object[] args) => string.Format(T(englishFormat), args);

        // Sets a text to the translation of `english` and keeps it in step with the language.
        public static void Apply(TMP_Text t, string english, bool upper = false)
        {
            if (t == null) return;
            LocText.For(t).Set(english, true, upper);
        }

        // Sets text that is already in the current language (numbers, or a string built with Loc.F).
        public static void ApplyRaw(TMP_Text t, string text)
        {
            if (t == null) return;
            LocText.For(t).Set(text, false, false);
        }

        // Arabic glyphs come from the design's Arabic font (Noto Kufi Arabic, a fallback of every TextMeshPro
        // font: FontImporter). Only if a build somehow lacks it does the game borrow the Arabic letters of a
        // font installed with Windows at run time, so the text never shows as boxes.
        static bool fontChecked;
        const char ArabicProbe = 'ﺍ';   // alef, isolated presentation form

        public static void EnsureArabicFont()
        {
            if (fontChecked || (Application.isEditor && !Application.isPlaying)) return;
            fontChecked = true;
            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null) return;
            foreach (var f in fallbacks)
                if (f != null && f.HasCharacter(ArabicProbe, false, true)) return;
            foreach (var family in new[] { "Segoe UI", "Tahoma", "Arial" })
            {
                TMP_FontAsset fa = null;
                try { fa = TMP_FontAsset.CreateFontAsset(family, "Regular", 90); }
                catch (Exception e) { Debug.LogWarning("[Loc] system font " + family + ": " + e.Message); }
                if (fa == null || !fa.HasCharacter(ArabicProbe, false, true)) continue;
                fa.name = family + " (system, Arabic)";
                fallbacks.Add(fa);
                Debug.Log("[Loc] Arabic glyphs from the system font " + family);
                return;
            }
            Debug.LogWarning("[Loc] no font with Arabic glyphs: Arabic text shows as boxes");
        }

        public static TextAlignmentOptions Mirror(TextAlignmentOptions a)
        {
            string n = a.ToString();
            if (n.Contains("Left")) n = n.Replace("Left", "Right");
            else if (n.Contains("Right")) n = n.Replace("Right", "Left");
            return Enum.TryParse(n, out TextAlignmentOptions m) ? m : a;
        }
    }
}
