using FourShadows.Audio;
using System;
using System.Collections.Generic;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FourShadows.UI
{
    // The Settings overlay (B7): master, music and SFX volume; fullscreen; resolution; screen shake on/off;
    // and a controls page (D16). Values are saved with PlayerPrefs as they change. Esc or B goes back.
    public class SettingsPanel : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        Action onClose;
        GameObject settingsPage, controlsPage;
        Selectable firstSetting;
        Button controlsBack;
        TextMeshProUGUI resolutionLabel, languageLabel;

        public static SettingsPanel Open(Transform canvas, Action onClose)
        {
            var root = UiKit.Stretch("Settings", canvas);
            var p = root.gameObject.AddComponent<SettingsPanel>();
            p.onClose = onClose;
            p.Build();
            IsOpen = true;
            Debug.Log("[Settings] open");
            return p;
        }

        void Build()
        {
            MenuKit.Dim(transform, 0.55f);
            settingsPage = MenuKit.Panel(transform, "SettingsPage", new Vector2(1000f, 940f)).gameObject;
            var t = settingsPage.transform;
            MenuKit.Label(t, "SETTINGS", new Vector2(0f, 400f), 56f, 900f, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;

            var items = new List<Selectable>();
            float y = 290f;
            Row(t, "Master volume", y); items.Add(MenuKit.Slider(t, new Vector2(200f, y), Settings.MasterVolume, v => { Settings.MasterVolume = v; Settings.Save(); }));
            y -= 85f;
            Row(t, "Music volume", y); items.Add(MenuKit.Slider(t, new Vector2(200f, y), Settings.MusicVolume, v => { Settings.MusicVolume = v; Settings.Save(); }));
            y -= 85f;
            Row(t, "SFX volume", y); items.Add(MenuKit.Slider(t, new Vector2(200f, y), Settings.SfxVolume, v => { Settings.SfxVolume = v; Settings.Save(); }));
            y -= 85f;
            Row(t, "Fullscreen", y); items.Add(MenuKit.Toggle(t, new Vector2(0f, y), Settings.Fullscreen, v => { Settings.Fullscreen = v; Settings.Save(); Settings.ApplyDisplay(); }));
            y -= 85f;
            Row(t, "Resolution", y);
            var res = MenuKit.Button(t, ResText(), new Vector2(200f, y), CycleResolution, 300f, 60f);
            resolutionLabel = res.GetComponentInChildren<TextMeshProUGUI>();
            items.Add(res);
            y -= 85f;
            Row(t, "Screen shake", y); items.Add(MenuKit.Toggle(t, new Vector2(0f, y), Settings.ScreenShake, v => { Settings.ScreenShake = v; CombatFeel.ScreenShakeEnabled = v; Settings.Save(); }));
            y -= 85f;
            Row(t, "Language", y);
            var lang = MenuKit.Button(t, Loc.CurrentName, new Vector2(200f, y), CycleLanguage, 300f, 60f);
            languageLabel = lang.GetComponentInChildren<TextMeshProUGUI>();
            Loc.ApplyRaw(languageLabel, Loc.CurrentName);
            items.Add(lang);
            y -= 100f;
            items.Add(MenuKit.Button(t, "Controls", new Vector2(-190f, y), ShowControls, 340f));
            items.Add(MenuKit.Button(t, "Back", new Vector2(190f, y), Close, 340f));
            MenuKit.LinkVertical(items);
            firstSetting = items[0];

            controlsPage = MenuKit.Panel(transform, "ControlsPage", new Vector2(1240f, 860f)).gameObject;
            var c = controlsPage.transform;
            MenuKit.Label(c, "CONTROLS", new Vector2(0f, 370f), 56f, 900f, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            MenuKit.Label(c, "Action", new Vector2(-380f, 290f), 30f, 380f).color = Palette.Gold;
            MenuKit.Label(c, "Keyboard", new Vector2(40f, 290f), 30f, 420f).color = Palette.Gold;
            MenuKit.Label(c, "Gamepad", new Vector2(420f, 290f), 30f, 320f).color = Palette.Gold;
            string[,] rows =
            {
                { "Move", "A / D or arrow keys", "Left stick" },
                { "Jump", "Space", "A" },
                { "Hover (Smoke)", "Hold Space while falling", "Hold A while falling" },
                { "Drop through", "Down + Space", "Down + A" },
                { "Attack", "J or left mouse", "X" },
                { "Special", "K or right mouse", "Y or RB" },
                { "Reload (Guns)", "R", "B" },
                { "Pause", "Esc", "Start" },
            };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                float ry = 220f - i * 62f;
                MenuKit.Label(c, rows[i, 0], new Vector2(-380f, ry), 30f, 380f);
                MenuKit.Label(c, rows[i, 1], new Vector2(40f, ry), 30f, 420f);
                MenuKit.Label(c, rows[i, 2], new Vector2(420f, ry), 30f, 320f);
            }
            MenuKit.Label(c, "Specials: Sword dash-slash, Smoke phase, Guns grenade, Giant block (press just before a hit to parry).",
                new Vector2(0f, -300f), 26f, 1100f, TextAlignmentOptions.Center).textWrappingMode = TextWrappingModes.Normal;
            controlsBack = MenuKit.Button(c, "Back", new Vector2(0f, -370f), ShowSettings, 340f);
            controlsPage.SetActive(false);
            MenuKit.Select(firstSetting);
        }

        static void Row(Transform t, string label, float y) => MenuKit.Label(t, label, new Vector2(-250f, y), 34f, 360f);   // ends 70 px left of the controls (right-aligned in Arabic)

        static string ResText() { var r = Settings.Resolution; return r.x + " x " + r.y; }

        void CycleResolution()
        {
            var list = Settings.Resolutions;
            int i = Array.IndexOf(list, Settings.Resolution);
            Settings.Resolution = list[(i + 1) % list.Length];
            Settings.Save();
            Settings.ApplyDisplay();
            Loc.ApplyRaw(resolutionLabel, ResText());
        }

        // English / Arabic; every open text follows at once (LocText listens to Loc.Changed).
        void CycleLanguage()
        {
            Loc.CycleLanguage();
            Loc.ApplyRaw(languageLabel, Loc.CurrentName);
        }

        void ShowControls() { settingsPage.SetActive(false); controlsPage.SetActive(true); MenuKit.Select(controlsBack); }
        void ShowSettings() { controlsPage.SetActive(false); settingsPage.SetActive(true); MenuKit.Select(firstSetting); }

        void Update()
        {
            if (!MenuKit.BackPressed()) return;
            if (controlsPage.activeSelf) ShowSettings();
            else Close();
        }

        public void Close()
        {
            Sfx.PlayUi("sfx_ui_back");
            IsOpen = false;
            Debug.Log("[Settings] closed");
            Destroy(gameObject);
            onClose?.Invoke();
        }
    }
}
