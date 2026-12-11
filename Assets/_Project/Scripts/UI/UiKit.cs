using FourShadows.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FourShadows.UI
{
    // Small helpers to build uGUI from code at the 1920x1080 reference layout (B7). Used by the HUD,
    // banners and the overlay screens, and by the editor's scene builders.
    public static class UiKit
    {
        static TMP_FontAsset body, display;

        // Inter for body text, Bebas Neue for titles and buttons (P0 fonts.json); the editor's font importer
        // makes both, and TextMeshPro's default font when they are missing.
        public static TMP_FontAsset Font => body != null ? body : body = Resources.Load<TMP_FontAsset>("Fonts/Inter SDF") ?? TMP_Settings.defaultFontAsset;
        public static TMP_FontAsset Display => display != null ? display : display = Resources.Load<TMP_FontAsset>("Fonts/BebasNeue SDF") ?? Font;

        public static Canvas Canvas(string name, int sortingOrder, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = Rect(name, parent, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = Rect(name, parent, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = size >= 44f ? Display : Font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            Loc.Apply(t, text);   // after the alignment: LocText keeps the alignment it finds as the left-to-right one
            return t;
        }

        // A horizontal bar: background and a fill image that is scaled from the left.
        public static Image Bar(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color back, Color fill)
        {
            var bg = Image(name, parent, ShapeArt.Box(1f, 0.12f, 0.03f), back, anchor, pivot, pos, size);
            bg.type = UnityEngine.UI.Image.Type.Simple;
            var f = Image("Fill", bg.transform, Sprite1, fill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), size - new Vector2(6f, 6f));
            f.type = UnityEngine.UI.Image.Type.Filled;
            f.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            f.fillOrigin = 0;
            return f;
        }

        // A plain white sprite for fills.
        public static Sprite Sprite1 => ShapeArt.Box(0.1f, 0.1f, 0f);
    }
}
