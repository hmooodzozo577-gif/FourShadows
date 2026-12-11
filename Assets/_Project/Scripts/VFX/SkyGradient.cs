using UnityEngine;

namespace FourShadows.VFX
{
    // The sky layer (B6: a static gradient): a vertical gradient that fills the camera view, parented to
    // the camera. Colours default to Level 1 at dusk (B2): #1E2A44 at the top to #E08A4E at the horizon.
    [ExecuteAlways]
    public class SkyGradient : MonoBehaviour
    {
        public Color top = Palette.Hex("#1E2A44");
        public Color horizon = Palette.Hex("#E08A4E");
        SpriteRenderer sr;
        Texture2D tex;

        void OnEnable()
        {
            sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
            sr.hideFlags = HideFlags.DontSave;
            Rebuild();
        }

        void OnDisable()
        {
            if (sr != null) { if (Application.isPlaying) Destroy(sr); else DestroyImmediate(sr); }
            if (tex != null) { if (Application.isPlaying) Destroy(tex); else DestroyImmediate(tex); }
        }

        public void Rebuild()
        {
            const int h = 256;
            tex = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);              // 0 bottom .. 1 top
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.12f) / 0.75f));
                tex.SetPixel(0, y, Color.Lerp(horizon, top, k));
            }
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f), 1f);
            sprite.hideFlags = HideFlags.DontSave;
            sr.sprite = sprite;
            sr.sortingLayerName = "Sky";
            sr.sortingOrder = -100;
        }

        void LateUpdate()
        {
            var cam = GetComponentInParent<Camera>();
            if (cam == null || sr.sprite == null) return;
            float hgt = cam.orthographicSize * 2f + 0.5f;
            float wid = hgt * Mathf.Max(1f, cam.aspect) + 0.5f;
            transform.localScale = new Vector3(wid, hgt / 256f, 1f);
        }
    }
}
