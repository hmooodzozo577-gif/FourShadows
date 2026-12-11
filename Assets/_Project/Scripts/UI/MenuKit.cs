using System;
using System.Collections.Generic;
using FourShadows.Audio;
using FourShadows.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace FourShadows.UI
{
    // Builds menu screens in code (uGUI + TextMeshPro, B7): panels, buttons in four states (normal,
    // selected/hover, pressed, disabled), sliders and toggles, with explicit up/down navigation so every
    // menu works with keyboard, gamepad and mouse. All menus run on unscaled time.
    public static class MenuKit
    {
        // Opaque: the project blends in linear colour space, where even 6% of the cream menu text behind a
        // panel shows through clearly (BUG-017).
        public static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.11f, 1f);
        public static readonly Color ButtonNormal = new Color(0.11f, 0.13f, 0.19f, 0.95f);
        public static readonly Color ButtonSelected = new Color(0.50f, 0.38f, 0.10f, 1f);
        public static readonly Color ButtonPressed = new Color(0.70f, 0.20f, 0.16f, 1f);
        public static readonly Color ButtonDisabled = new Color(0.11f, 0.13f, 0.19f, 0.45f);

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        // The design package's UI skin (B7), when it has been imported; the programmer-art look otherwise.
        public static bool Skinned => Art.Has("ui_button_normal") && Art.Has("ui_frame_panel");

        static void Sliced(Image img, string id)
        {
            img.sprite = Art.Sprite(id);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }

        public static Image Panel(Transform parent, string name, Vector2 size, Vector2 pos = default)
        {
            if (Skinned)
            {
                // The design frame is drawn with a translucent fill, so an opaque backing sits under it (BUG-017:
                // the menu behind must not show through the panel).
                var backing = UiKit.Image(name, parent, ShapeArt.Box(1f, 1f, 0.06f), PanelColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size - new Vector2(12f, 12f));
                backing.raycastTarget = true;
                var framed = UiKit.Image("Frame", backing.transform, null, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
                Sliced(framed, "ui_frame_panel");
                framed.raycastTarget = false;
                return backing;
            }
            var img = UiKit.Image(name, parent, ShapeArt.Box(1f, 1f, 0.06f), PanelColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            img.raycastTarget = true;
            var edge = UiKit.Image("Edge", img.transform, UiKit.Sprite1, Palette.Gold, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, 4f));
            edge.raycastTarget = false;
            return img;
        }

        public static Image Dim(Transform parent, float alpha = 0.6f)
        {
            var rt = UiKit.Stretch("Dim", parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UiKit.Sprite1;
            img.color = new Color(0f, 0f, 0f, alpha);
            img.raycastTarget = true;
            return img;
        }

        public static Button Button(Transform parent, string label, Vector2 pos, UnityAction onClick, float width = 460f, float height = 72f)
        {
            var img = UiKit.Image(label + "Button", parent, ShapeArt.Box(1f, 0.16f, 0.04f), Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(width, height));
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.colors = Colors();
            if (Skinned)
            {
                Sliced(img, "ui_button_normal");
                b.transition = Selectable.Transition.SpriteSwap;
                b.spriteState = new SpriteState
                {
                    highlightedSprite = Art.Sprite("ui_button_selected"),
                    selectedSprite = Art.Sprite("ui_button_selected"),
                    pressedSprite = Art.Sprite("ui_button_pressed"),
                    disabledSprite = Art.Sprite("ui_button_disabled"),
                };
            }
            var t = UiKit.Text("Label", img.transform, label, 36f, Palette.Paper, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width - 20f, height));
            t.font = UiKit.Display;
            t.fontSize = 40f;
            b.onClick.AddListener(() => Sfx.PlayUi("sfx_ui_confirm"));
            if (onClick != null) b.onClick.AddListener(onClick);
            return b;
        }

        public static ColorBlock Colors()
        {
            var cb = ColorBlock.defaultColorBlock;
            cb.normalColor = ButtonNormal;
            cb.highlightedColor = ButtonSelected;
            cb.selectedColor = ButtonSelected;
            cb.pressedColor = ButtonPressed;
            cb.disabledColor = ButtonDisabled;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            return cb;
        }

        // Tints for skinned sliders and toggles: the art keeps its colours; focus warms it to gold.
        public static ColorBlock SkinColors()
        {
            var cb = ColorBlock.defaultColorBlock;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.86f, 0.5f, 1f);
            cb.selectedColor = new Color(1f, 0.86f, 0.5f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            return cb;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, Vector2 pos, float size = 34f, float width = 600f, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            return UiKit.Text("Text", parent, text, size, Palette.Paper, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(width, size * 1.6f), align);
        }

        public static Slider Slider(Transform parent, Vector2 pos, float value, UnityAction<float> onChange, float width = 460f)
        {
            var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, 28f);
            var s = go.GetComponent<Slider>();
            s.minValue = 0f;
            s.maxValue = 1f;
            s.value = value;
            s.colors = Colors();
            foreach (var img in go.GetComponentsInChildren<Image>(true))
            {
                img.sprite = UiKit.Sprite1;
                img.color = img.name == "Fill" ? Palette.Gold : img.name == "Handle" ? Color.white : new Color(1f, 1f, 1f, 0.15f);
            }
            s.targetGraphic.color = Color.white;
            if (Art.Has("ui_ui_slider") && Art.Has("ui_ui_slider_knob"))
            {
                foreach (var img in go.GetComponentsInChildren<Image>(true))
                {
                    if (img.name == "Background") { Sliced(img, "ui_ui_slider"); }
                    else if (img.name == "Handle")
                    {
                        img.sprite = Art.Sprite("ui_ui_slider_knob");
                        img.type = Image.Type.Simple;
                        img.preserveAspect = true;
                        img.color = Color.white;
                        img.rectTransform.sizeDelta = new Vector2(44f, 44f);
                    }
                }
                s.colors = SkinColors();
            }
            s.onValueChanged.AddListener(onChange);
            return s;
        }

        public static Toggle Toggle(Transform parent, Vector2 pos, bool value, UnityAction<bool> onChange)
        {
            // Built by hand: DefaultControls.CreateToggle adds a legacy Text label with Unity's built-in font.
            var back = UiKit.Image("Toggle", parent, UiKit.Sprite1, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(48f, 48f));
            back.raycastTarget = true;
            var check = UiKit.Image("Checkmark", back.transform, UiKit.Sprite1, Palette.Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));
            if (Art.Has("ui_ui_toggle_off") && Art.Has("ui_ui_toggle_on"))
            {
                back.sprite = Art.Sprite("ui_ui_toggle_off");
                back.preserveAspect = true;
                back.rectTransform.sizeDelta = new Vector2(96f, 48f);
                check.sprite = Art.Sprite("ui_ui_toggle_on");
                check.color = Color.white;
                check.preserveAspect = true;
                check.rectTransform.sizeDelta = new Vector2(96f, 48f);
            }
            var t = back.gameObject.AddComponent<Toggle>();
            t.targetGraphic = back;
            t.graphic = check;
            t.colors = back.sprite != UiKit.Sprite1 && Art.Has("ui_ui_toggle_off") ? SkinColors() : Colors();
            t.isOn = value;
            t.onValueChanged.AddListener(onChange);
            return t;
        }

        // Explicit vertical navigation with wrap-around.
        public static void LinkVertical(IList<Selectable> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var nav = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = items[(i - 1 + items.Count) % items.Count],
                    selectOnDown = items[(i + 1) % items.Count],
                };
                items[i].navigation = nav;
                if (items[i].GetComponent<SelectSound>() == null) items[i].gameObject.AddComponent<SelectSound>();
            }
        }

        // Set when code selects an item (a menu opening), so that selection makes no move sound.
        public static float LastCodeSelect { get; private set; } = -1f;

        public static void Select(Selectable s)
        {
            EnsureEventSystem();
            if (s == null) return;
            LastCodeSelect = Time.unscaledTime;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(s.gameObject);
        }

        // Back / cancel on keyboard (Esc) or gamepad (B / East), read on rendered frames.
        public static bool BackPressed()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);
        }
    }

    // B9 "UI move": a short tick when the player moves the selection (keyboard, gamepad), not when a menu
    // selects its first item by itself.
    public class SelectSound : MonoBehaviour, ISelectHandler
    {
        public void OnSelect(BaseEventData eventData)
        {
            if (Time.unscaledTime - MenuKit.LastCodeSelect < 0.05f) return;
            Sfx.PlayUi("sfx_ui_move");
        }
    }
}
