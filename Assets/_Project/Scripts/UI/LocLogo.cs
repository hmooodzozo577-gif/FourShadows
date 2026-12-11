using UnityEngine;
using UnityEngine.UI;

namespace FourShadows.UI
{
    // Shows the logo in the current language: the design's Arabic logo (P0 logo_ar_*) when the game is in
    // Arabic, the English one otherwise. Added by the menu builder to the title logo image.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public class LocLogo : MonoBehaviour
    {
        [SerializeField] string english = "logo_light", arabic = "logo_ar_light";

        public void Init(string englishId, string arabicId)
        {
            english = englishId;
            arabic = arabicId;
            Refresh();
        }

        void OnEnable()
        {
            Loc.Changed += Refresh;
            Refresh();
        }
        void OnDisable() => Loc.Changed -= Refresh;

        void Refresh()
        {
            if (!Application.isPlaying) return;
            string id = Loc.IsArabic && VFX.Art.Has(arabic) ? arabic : english;
            if (!VFX.Art.Has(id)) return;
            var img = GetComponent<Image>();
            var s = VFX.Art.Sprite(id);
            if (img.sprite != s) img.sprite = s;
        }
    }
}
