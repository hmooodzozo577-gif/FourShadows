using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace FourShadows.UI
{
    // Keeps one TextMeshPro text in the current language: translates, shapes Arabic, lays it out right to
    // left and mirrors left/right alignment. Added by Loc.Apply, or by the scene builders to texts saved in
    // a scene: those start from the text they hold.
    [DisallowMultipleComponent]
    public class LocText : MonoBehaviour
    {
        [SerializeField] string source;
        [SerializeField] bool translate = true, upper;
        // HUD labels sit in a fixed left-to-right layout (portrait, bar, label): their alignment is not mirrored.
        public bool keepAlignment;
        // Noto Kufi Arabic draws taller and wider than Inter or Bebas Neue at the same point size (taller
        // letters, deep descenders), so Arabic text overflowed boxes laid out for English. It is set smaller.
        public const float ArabicScale = 0.84f;
        bool captured, applied;
        TextAlignmentOptions baseAlign, lastSet;
        float baseSize, lastSize;
        TMP_Text text;
        List<OTL_FeatureTag> ltrFeatures;
        static readonly List<OTL_FeatureTag> NoFeatures = new List<OTL_FeatureTag>();

        public static LocText For(TMP_Text t)
        {
            var l = t.GetComponent<LocText>();
            if (l == null) l = t.gameObject.AddComponent<LocText>();
            l.text = t;
            return l;
        }

        public string Source => source;

        public void Set(string s, bool translateIt, bool toUpper)
        {
            if (text == null) text = GetComponent<TMP_Text>();
            if (!captured) Capture();
            source = s;
            translate = translateIt;
            upper = toUpper;
            Refresh();
        }

        void OnEnable()
        {
            if (text == null) text = GetComponent<TMP_Text>();
            if (!captured && text != null) Capture();
            if (string.IsNullOrEmpty(source) && text != null) source = text.text;
            Loc.Changed += Refresh;
            Refresh();
        }
        void OnDisable() => Loc.Changed -= Refresh;

        void Capture()
        {
            baseAlign = text.alignment;
            baseSize = text.fontSize;
            captured = true;
        }

        void Refresh()
        {
            if (text == null || source == null) return;
            string shown = translate ? Loc.T(source) : source;
            if (upper) shown = shown.ToUpperInvariant();
            bool rtl = Loc.IsArabic && ArabicShaper.HasArabic(shown);
            if (rtl) Loc.EnsureArabicFont();
            // Alignment changed by other code since the last refresh is taken as the new left-to-right one.
            if (applied && text.alignment != lastSet) baseAlign = text.alignment;
            if (applied && !Mathf.Approximately(text.fontSize, lastSize)) baseSize = text.fontSize;
            // OpenType pair kerning and mark placement are written for glyphs laid out right to left by a
            // shaping engine; TextMeshPro applies them in its own order and pulls Arabic letters out of place.
            // Arabic text is drawn without them (the presentation forms already join).
            if (ltrFeatures == null) ltrFeatures = text.fontFeatures;
            text.fontFeatures = rtl ? NoFeatures : ltrFeatures;
            text.isRightToLeftText = rtl;
            text.alignment = lastSet = rtl && !keepAlignment ? Loc.Mirror(baseAlign) : baseAlign;
            text.fontSize = lastSize = rtl ? baseSize * ArabicScale : baseSize;
            applied = true;
            string value = rtl ? ArabicShaper.ForRtlDisplay(shown) : shown;
            if (text.text != value) text.text = value;
        }
    }
}
