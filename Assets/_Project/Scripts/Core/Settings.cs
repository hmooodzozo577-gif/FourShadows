using UnityEngine;

namespace FourShadows.Core
{
    // Player settings (B7 Settings screen), saved with PlayerPrefs.
    public static class Settings
    {
        const string KMaster = "fs.master", KMusic = "fs.music", KSfx = "fs.sfx", KShake = "fs.shake";
        const string KFull = "fs.fullscreen", KResW = "fs.resw", KResH = "fs.resh";

        public static float MasterVolume { get => PlayerPrefs.GetFloat(KMaster, 0.8f); set => PlayerPrefs.SetFloat(KMaster, Mathf.Clamp01(value)); }
        public static float MusicVolume { get => PlayerPrefs.GetFloat(KMusic, 0.7f); set => PlayerPrefs.SetFloat(KMusic, Mathf.Clamp01(value)); }
        public static float SfxVolume { get => PlayerPrefs.GetFloat(KSfx, 0.9f); set => PlayerPrefs.SetFloat(KSfx, Mathf.Clamp01(value)); }
        public static bool ScreenShake { get => PlayerPrefs.GetInt(KShake, 1) == 1; set => PlayerPrefs.SetInt(KShake, value ? 1 : 0); }
        public static bool Fullscreen { get => PlayerPrefs.GetInt(KFull, 1) == 1; set => PlayerPrefs.SetInt(KFull, value ? 1 : 0); }

        public static Vector2Int Resolution
        {
            get => new Vector2Int(PlayerPrefs.GetInt(KResW, 1920), PlayerPrefs.GetInt(KResH, 1080));
            set { PlayerPrefs.SetInt(KResW, value.x); PlayerPrefs.SetInt(KResH, value.y); }
        }

        public static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440),
        };

        public static void Save() => PlayerPrefs.Save();

        // Applies display settings; called by the settings screen and once at boot. At boot it never overrides
        // -screen-width/-screen-height/-screen-fullscreen given on the command line (QA and video runs). With no
        // saved setting the game starts full screen at the display's resolution: Unity itself would reopen in
        // the mode of the last launch, which after a windowed QA run is a 1280 x 720 window.
        public static void ApplyDisplay(bool atBoot = false)
        {
            if (Application.isEditor || Application.isBatchMode) return;
            if (atBoot && (QaArgs.Has("-screen-width") || QaArgs.Has("-screen-fullscreen"))) return;
            if (atBoot && !PlayerPrefs.HasKey(KResW))
            {
                var native = Screen.currentResolution;
                Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
                Debug.Log($"[Boot] display: full screen {native.width}x{native.height} (no saved setting)");
                return;
            }
            var r = Resolution;
            Screen.SetResolution(r.x, r.y, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
    }
}
