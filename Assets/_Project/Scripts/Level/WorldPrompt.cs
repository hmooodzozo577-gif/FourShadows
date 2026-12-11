using System;
using FourShadows.Audio;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Ninja;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Level
{
    // A tutorial prompt from the meta file, shown as world text near its tile. showFor hides it from the
    // other ninjas; a variant adds a second line for the ninja in play (B5 prompts).
    public class WorldPrompt : MonoBehaviour
    {
        public string keyboardText, gamepadText, showFor;
        public string[] variantIds, variantTexts;
        TMPro.TextMeshPro text;
        string shown;

        void Awake() => text = GetComponent<TMPro.TextMeshPro>();

        void Update()
        {
            if (text == null) return;
            string wanted = Player.HumanInput.UsingGamepad ? gamepadText : keyboardText;
            var ninja = SquadManager.Active;
            string id = ninja != null ? ninja.Id : null;
            string variant = null;
            if (variantIds != null && id != null)
                for (int i = 0; i < variantIds.Length && i < variantTexts.Length; i++)
                    if (variantIds[i] == id) variant = variantTexts[i];
            string key = wanted + "|" + variant + "|" + UI.Loc.Code;
            if (shown != key)
            {
                shown = key;
                if (variant == null) UI.Loc.Apply(text, wanted);
                else UI.Loc.ApplyRaw(text, UI.Loc.T(wanted) + "\n" + UI.Loc.T(variant));
            }
            var active = SquadState.ActivePosition;
            float d = active.HasValue ? Mathf.Abs(active.Value.x - transform.position.x) : 0f;
            var c = text.color;
            c.a = Mathf.Clamp01(1.6f - d / 6f);
            if (!string.IsNullOrEmpty(showFor) && id != showFor) c.a = 0f;
            text.color = c;
        }
    }
}
