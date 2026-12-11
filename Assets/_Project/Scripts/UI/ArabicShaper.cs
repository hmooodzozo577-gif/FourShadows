using System.Text;

namespace FourShadows.UI
{
    // Arabic letter shaping for TextMeshPro, which draws one glyph per character and does not join Arabic
    // letters itself. Each letter is replaced by its contextual form from the Arabic Presentation Forms-B
    // block (isolated, final, initial, medial), and lam + alef become one ligature. Harakat (short-vowel
    // marks) are dropped: TextMeshPro cannot place combining marks, and the game's text does not use them.
    //
    // The result stays in logical order. The caller draws it with TMP_Text.isRightToLeftText on, which lays
    // the characters out from the right; runs of left-to-right characters (digits, Latin, "3 / 3") are
    // reversed here first so that the second reversal puts them back in reading order.
    public static class ArabicShaper
    {
        // isolated, final, initial, medial; 0 = the letter has no such form (it does not join to the next letter)
        static readonly ushort[,] Forms =
        {
            { 0xFE80, 0, 0, 0 },              // 0621 hamza
            { 0xFE81, 0xFE82, 0, 0 },         // 0622 alef madda
            { 0xFE83, 0xFE84, 0, 0 },         // 0623 alef hamza above
            { 0xFE85, 0xFE86, 0, 0 },         // 0624 waw hamza
            { 0xFE87, 0xFE88, 0, 0 },         // 0625 alef hamza below
            { 0xFE89, 0xFE8A, 0xFE8B, 0xFE8C }, // 0626 yeh hamza
            { 0xFE8D, 0xFE8E, 0, 0 },         // 0627 alef
            { 0xFE8F, 0xFE90, 0xFE91, 0xFE92 }, // 0628 beh
            { 0xFE93, 0xFE94, 0, 0 },         // 0629 teh marbuta
            { 0xFE95, 0xFE96, 0xFE97, 0xFE98 }, // 062A teh
            { 0xFE99, 0xFE9A, 0xFE9B, 0xFE9C }, // 062B theh
            { 0xFE9D, 0xFE9E, 0xFE9F, 0xFEA0 }, // 062C jeem
            { 0xFEA1, 0xFEA2, 0xFEA3, 0xFEA4 }, // 062D hah
            { 0xFEA5, 0xFEA6, 0xFEA7, 0xFEA8 }, // 062E khah
            { 0xFEA9, 0xFEAA, 0, 0 },         // 062F dal
            { 0xFEAB, 0xFEAC, 0, 0 },         // 0630 thal
            { 0xFEAD, 0xFEAE, 0, 0 },         // 0631 reh
            { 0xFEAF, 0xFEB0, 0, 0 },         // 0632 zain
            { 0xFEB1, 0xFEB2, 0xFEB3, 0xFEB4 }, // 0633 seen
            { 0xFEB5, 0xFEB6, 0xFEB7, 0xFEB8 }, // 0634 sheen
            { 0xFEB9, 0xFEBA, 0xFEBB, 0xFEBC }, // 0635 sad
            { 0xFEBD, 0xFEBE, 0xFEBF, 0xFEC0 }, // 0636 dad
            { 0xFEC1, 0xFEC2, 0xFEC3, 0xFEC4 }, // 0637 tah
            { 0xFEC5, 0xFEC6, 0xFEC7, 0xFEC8 }, // 0638 zah
            { 0xFEC9, 0xFECA, 0xFECB, 0xFECC }, // 0639 ain
            { 0xFECD, 0xFECE, 0xFECF, 0xFED0 }, // 063A ghain
        };

        static readonly ushort[,] Forms2 =
        {
            { 0xFED1, 0xFED2, 0xFED3, 0xFED4 }, // 0641 feh
            { 0xFED5, 0xFED6, 0xFED7, 0xFED8 }, // 0642 qaf
            { 0xFED9, 0xFEDA, 0xFEDB, 0xFEDC }, // 0643 kaf
            { 0xFEDD, 0xFEDE, 0xFEDF, 0xFEE0 }, // 0644 lam
            { 0xFEE1, 0xFEE2, 0xFEE3, 0xFEE4 }, // 0645 meem
            { 0xFEE5, 0xFEE6, 0xFEE7, 0xFEE8 }, // 0646 noon
            { 0xFEE9, 0xFEEA, 0xFEEB, 0xFEEC }, // 0647 heh
            { 0xFEED, 0xFEEE, 0, 0 },         // 0648 waw
            { 0xFEEF, 0xFEF0, 0, 0 },         // 0649 alef maksura
            { 0xFEF1, 0xFEF2, 0xFEF3, 0xFEF4 }, // 064A yeh
        };

        const char Lam = 'ل';
        const char Tatweel = 'ـ';

        static bool TryForms(char c, out ushort iso, out ushort fin, out ushort ini, out ushort med)
        {
            iso = fin = ini = med = 0;
            if (c >= 'ء' && c <= 'غ') { int i = c - 0x0621; iso = Forms[i, 0]; fin = Forms[i, 1]; ini = Forms[i, 2]; med = Forms[i, 3]; return true; }
            if (c >= 'ف' && c <= 'ي') { int i = c - 0x0641; iso = Forms2[i, 0]; fin = Forms2[i, 1]; ini = Forms2[i, 2]; med = Forms2[i, 3]; return true; }
            return false;
        }

        public static bool IsArabicLetter(char c) => (c >= 'ء' && c <= 'غ') || (c >= 'ـ' && c <= 'ي');
        static bool IsMark(char c) => (c >= 'ً' && c <= 'ٟ') || c == 'ٰ';
        static bool JoinsToNext(char c) => c == Tatweel || (TryForms(c, out _, out _, out var ini, out _) && ini != 0);
        static bool JoinsToPrev(char c) => c == Tatweel || (TryForms(c, out _, out var fin, out _, out _) && fin != 0);

        public static bool HasArabic(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (c >= '؀' && c <= 'ۿ') return true;
            return false;
        }

        static char LamAlef(char alef, bool final)
        {
            switch (alef)
            {
                case 'آ': return (char)(final ? 0xFEF6 : 0xFEF5);
                case 'أ': return (char)(final ? 0xFEF8 : 0xFEF7);
                case 'إ': return (char)(final ? 0xFEFA : 0xFEF9);
                case 'ا': return (char)(final ? 0xFEFC : 0xFEFB);
                default: return '\0';
            }
        }

        // Contextual forms only (logical order kept).
        public static string Shape(string s)
        {
            if (!HasArabic(s)) return s;
            var src = new StringBuilder(s.Length);
            foreach (char c in s) if (!IsMark(c)) src.Append(c);
            string t = src.ToString();
            var sb = new StringBuilder(t.Length);
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (!IsArabicLetter(c) || c == Tatweel) { sb.Append(c); continue; }
                bool prevJoins = i > 0 && IsArabicLetter(t[i - 1]) && JoinsToNext(t[i - 1]);
                if (c == Lam && i + 1 < t.Length)
                {
                    char lig = LamAlef(t[i + 1], prevJoins);
                    if (lig != '\0') { sb.Append(lig); i++; continue; }
                }
                bool nextJoins = i + 1 < t.Length && IsArabicLetter(t[i + 1]) && JoinsToPrev(t[i + 1]);
                TryForms(c, out var iso, out var fin, out var ini, out var med);
                ushort f;
                if (prevJoins && nextJoins && med != 0) f = med;
                else if (prevJoins && fin != 0) f = fin;
                else if (nextJoins && ini != 0) f = ini;
                else f = iso;
                sb.Append((char)f);
            }
            return sb.ToString();
        }

        static bool IsStrongLtr(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || (c >= 'À' && c <= 'ɏ');
        static bool IsRtl(char c) => (c >= '؀' && c <= 'ۿ') || (c >= 'ﭐ' && c <= '﷿') || (c >= 'ﹰ' && c <= '﻿');

        // Shapes the text and reverses each left-to-right run (with the neutral characters inside it, such as
        // the spaces and slash in "3 / 3") for drawing with isRightToLeftText. Rich-text tags are kept whole.
        public static string ForRtlDisplay(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string shaped = Shape(s);
            var outp = new StringBuilder(shaped.Length);
            int i = 0;
            while (i < shaped.Length)
            {
                char c = shaped[i];
                if (c == '<')
                {
                    int end = shaped.IndexOf('>', i);
                    if (end > i) { outp.Append(shaped, i, end - i + 1); i = end + 1; continue; }
                }
                if (!IsStrongLtr(c)) { outp.Append(Mirror(c)); i++; continue; }
                // an LTR run: strong LTR characters and the neutrals between them, up to the next RTL letter
                int j = i, lastStrong = i;
                while (j < shaped.Length && !IsRtl(shaped[j]) && shaped[j] != '\n' && shaped[j] != '<')
                {
                    if (IsStrongLtr(shaped[j])) lastStrong = j;
                    j++;
                }
                for (int k = lastStrong; k >= i; k--) outp.Append(shaped[k]);
                i = lastStrong + 1;
            }
            return outp.ToString();
        }

        // Paired punctuation in the right-to-left text is mirrored, so it still opens and closes the right way.
        static char Mirror(char c) => c switch { '(' => ')', ')' => '(', '[' => ']', ']' => '[', _ => c };
    }
}
