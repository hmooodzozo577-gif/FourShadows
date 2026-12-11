using System.Collections.Generic;
using FourShadows.Audio;
using FourShadows.Core;
using FourShadows.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FourShadows.UI
{
    // The shell screens after Level 1 (B7, brief 7.2): End of Demo (Release 1 only) and Credits.
    // Both are built in code on unscaled time and work with keyboard, gamepad and mouse.
    public class ShellScreen : MonoBehaviour
    {
        public enum Kind { EndOfDemo, Credits }
        public Kind kind;

        RectTransform scroll;
        float scrollSpeed = 60f;

        void Start()
        {
            TimeController.ResetAll();
            MenuKit.EnsureEventSystem();
            var canvas = UiKit.Canvas("Canvas", 0, transform);
            var bg = UiKit.Stretch("Background", canvas.transform).gameObject.AddComponent<Image>();
            bg.sprite = UiKit.Sprite1;
            bg.color = new Color32(0x10, 0x12, 0x1A, 0xFF);
            if (kind == Kind.EndOfDemo) BuildEndOfDemo(canvas.transform);
            else BuildCredits(canvas.transform);
        }

        void BuildEndOfDemo(Transform c)
        {
            AudioManager.PlayMusic("mus_title"); AudioManager.PlayAmbience("amb_title_wind");
            UiKit.Text("Title", c, "END OF THE DEMO", 84f, Palette.Paper, new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 110f)).fontStyle = FontStyles.Bold;
            UiKit.Text("Sub", c, "Thank you for playing Four Shadows: The Bamboo Forest.", 40f, Palette.Gold, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 60f));
            string result = LevelStats.HasResult
                ? Loc.F("Level 1 cleared in {0}, attempt {1}, with {2} of 4 ninja fallen.", LevelStats.TimeText, LevelStats.Attempt, LevelStats.Fallen)
                : "Level 1 cleared.";
            UiKit.Text("Result", c, result, 34f, Palette.Paper, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 50f));
            var next = UiKit.Text("Next", c, "The full game continues through the city streets, the Lord's headquarters and his office tower.",
                30f, Palette.Smoke, new Vector2(0.5f, 0.49f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 90f));
            next.textWrappingMode = TextWrappingModes.Normal;
            var credits = MenuKit.Button(c, "Credits", new Vector2(0f, -200f), () => SceneManager.LoadScene(GameFlow.Credits));
            var menu = MenuKit.Button(c, "Main Menu", new Vector2(0f, -290f), () => SceneManager.LoadScene(GameFlow.MainMenu));
            MenuKit.LinkVertical(new List<Selectable> { credits, menu });
            MenuKit.Select(credits);
            Debug.Log("[EndOfDemo] shown: " + result);
        }

        void BuildCredits(Transform c)
        {
            AudioManager.PlayMusic("mus_title"); AudioManager.PlayAmbience("amb_title_wind");
            scroll = UiKit.Rect("Scroll", c, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1600f, 2000f));
            var lines = new List<(string text, float size, Color color)>
            {
                ("FOUR SHADOWS", 90f, Palette.Paper),
                ("A 2D action-platformer with roguelite elements", 34f, Palette.Gold),
                ("", 30f, Palette.Paper),
                ("PRODUCED AND DEVELOPED BY", 44f, Palette.Gold),
                ("Mohammed Ziyad", 34f, Palette.Paper),
                ("", 30f, Palette.Paper),
                ("MADE WITH", 44f, Palette.Gold),
                ("Unity 6 (Universal Render Pipeline, Input System, TextMeshPro)", 34f, Palette.Paper),
                ("Fonts: Bebas Neue, Inter, Yuji Syuku and Noto Kufi Arabic, SIL Open Font License 1.1", 34f, Palette.Paper),
                ("Music and sound effects rendered from the project's own recipes", 34f, Palette.Paper),
                ("", 30f, Palette.Paper),
                ("Thank you for playing.", 40f, Palette.Gold),
            };
            float y = 0f;
            foreach (var (text, size, color) in lines)
            {
                var t = UiKit.Text("Line", scroll, text, size, color, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(1600f, size * 1.5f));
                if (size >= 44f) t.fontStyle = FontStyles.Bold;
                y += size * 1.6f;
            }
            scroll.sizeDelta = new Vector2(1600f, y);
            var back = MenuKit.Button(c, "Main Menu", new Vector2(760f, -470f), () => SceneManager.LoadScene(GameFlow.MainMenu), 320f, 64f);
            ((RectTransform)back.transform).anchorMin = ((RectTransform)back.transform).anchorMax = new Vector2(0.5f, 0.5f);
            MenuKit.Select(back);
            Debug.Log("[Credits] shown");
        }

        void Update()
        {
            if (kind == Kind.Credits && scroll != null)
            {
                scroll.anchoredPosition += new Vector2(0f, scrollSpeed * Time.unscaledDeltaTime);
                if (scroll.anchoredPosition.y > scroll.sizeDelta.y + 1100f) scroll.anchoredPosition = Vector2.zero;
            }
            if (MenuKit.BackPressed()) { Sfx.PlayUi("sfx_ui_back"); SceneManager.LoadScene(GameFlow.MainMenu); }
        }
    }
}
