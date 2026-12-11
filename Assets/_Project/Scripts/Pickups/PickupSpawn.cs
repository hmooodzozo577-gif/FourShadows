using FourShadows.Ninja;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Pickups
{
    // A map '+' or '*' (B5). Creates the pickup in play; shows a marker in the Editor.
    [ExecuteAlways]
    public class PickupSpawn : MonoBehaviour
    {
        public Drop kind = Drop.HealthScroll;

        void Awake()
        {
            if (!Application.isPlaying) return;
            Pickup.Create(kind, transform.position, transform.parent);
        }

        void OnEnable()
        {
            if (Application.isPlaying) return;
            ClearPreview();
            var sr = ShapeArt.Add(transform, "Preview", kind == Drop.HealthScroll ? ShapeArt.Box(0.5f, 0.3f, 0.06f) : ShapeArt.Circle(0.42f),
                kind == Drop.HealthScroll ? Palette.Paper : Palette.Gold, new Vector2(0f, 0.45f), "Pickups", 1);
            sr.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
        }

        void OnDisable()
        {
            if (!Application.isPlaying) ClearPreview();
        }

        void ClearPreview()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                if (transform.GetChild(i).name == "Preview") DestroyImmediate(transform.GetChild(i).gameObject);
        }
    }
}
