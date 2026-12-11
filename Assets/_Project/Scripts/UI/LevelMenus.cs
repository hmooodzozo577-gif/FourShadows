using FourShadows.Audio;
using System.Collections.Generic;
using FourShadows.Core;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.Player;
using FourShadows.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FourShadows.UI
{
    // The overlays of a level scene (B7): Pause (Resume, Restart Level, Settings, Quit to Menu), the
    // Settings overlay, the MISSION FAILED screen and the LEVEL CLEAR screen. Pause stops gameplay through
    // TimeController (time scale 0); every overlay runs on unscaled time.
    public class LevelMenus : MonoBehaviour
    {
        public static LevelMenus Instance { get; private set; }
        public bool Paused { get; private set; }
        public bool Cleared { get; private set; }

        Canvas canvas;
        GameObject pausePanel, clearPanel, failPanel;
        Button resumeButton, settingsButton, continueButton;
        int settingsClosedFrame = -1;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            MenuKit.EnsureEventSystem();
            canvas = UiKit.Canvas("MenusCanvas", 40, transform);
            BuildPause();
            var dir = LevelDirector.Instance;
            if (dir != null) dir.LevelFinished += OnLevelFinished;
            var squad = SquadManager.Instance;
            if (squad != null) squad.MissionFailedStarted += OnMissionFailed;
        }

        void BuildPause()
        {
            pausePanel = UiKit.Stretch("Pause", canvas.transform).gameObject;
            MenuKit.Dim(pausePanel.transform, 0.55f);
            var p = MenuKit.Panel(pausePanel.transform, "PausePanel", new Vector2(620f, 620f)).transform;
            MenuKit.Label(p, "PAUSED", new Vector2(0f, 230f), 60f, 560f, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            resumeButton = MenuKit.Button(p, "Resume", new Vector2(0f, 110f), Resume);
            var restart = MenuKit.Button(p, "Restart Level", new Vector2(0f, 20f), Restart);
            settingsButton = MenuKit.Button(p, "Settings", new Vector2(0f, -70f), OpenSettings);
            var quit = MenuKit.Button(p, "Quit to Menu", new Vector2(0f, -160f), QuitToMenu);
            MenuKit.LinkVertical(new List<Selectable> { resumeButton, restart, settingsButton, quit });
            MenuKit.Label(p, "Restart Level reshuffles the squad.", new Vector2(0f, -250f), 24f, 560f, TextAlignmentOptions.Center).color = Palette.Smoke;
            pausePanel.SetActive(false);
        }

        void Update()
        {
            bool pausePressed = InputHub.TakePause();
            if (Cleared || (SquadManager.Instance != null && SquadManager.Instance.MissionFailed)) return;
            if (!pausePressed || Time.frameCount == settingsClosedFrame) return;
            if (!Paused) Pause();
            else if (!SettingsPanel.IsOpen) Resume();
        }

        public void Pause()
        {
            if (Paused) return;
            Paused = true;
            TimeController.SetPaused(true);
            Sfx.PlayUi("sfx_ui_pause");
            pausePanel.SetActive(true);
            MenuKit.Select(resumeButton);
            Debug.Log("[Pause] paused");
        }

        public void Resume()
        {
            if (!Paused) return;
            Paused = false;
            pausePanel.SetActive(false);
            TimeController.SetPaused(false);
            Debug.Log("[Pause] resumed");
        }

        void Restart()
        {
            Debug.Log("[Pause] restart level");
            Paused = false;
            SquadManager.RestartLevel();
        }

        void OpenSettings()
        {
            pausePanel.SetActive(false);
            SettingsPanel.Open(canvas.transform, () =>
            {
                settingsClosedFrame = Time.frameCount;
                pausePanel.SetActive(true);
                MenuKit.Select(settingsButton);
            });
        }

        void QuitToMenu()
        {
            Debug.Log("[Pause] quit to menu");
            TimeController.ResetAll();
            SceneManager.LoadScene(GameFlow.MainMenu);
        }

        void OnMissionFailed()
        {
            failPanel = UiKit.Stretch("MissionFailed", canvas.transform).gameObject;
            var dim = MenuKit.Dim(failPanel.transform, 0.45f);
            dim.raycastTarget = false;
            var t = UiKit.Text("Sub", failPanel.transform, "The whole squad has fallen. The level restarts with the squad reshuffled.", 32f, Palette.Paper,
                new Vector2(0.5f, 0.25f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 60f));
            t.fontStyle = FontStyles.Italic;
            canvas.sortingOrder = 5;   // under the HUD's MISSION FAILED banner
        }

        void OnLevelFinished()
        {
            if (Cleared) return;
            Cleared = true;
            if (Paused) Resume();
            var squad = SquadManager.Instance;
            var dir = LevelDirector.Instance;
            if (SquadManager.Active != null) SquadManager.Active.Controllable = false;
            LevelStats.Record(dir != null ? Time.time - dir.StartedAt : 0f, squad != null ? squad.Fallen.Count : 0,
                squad != null ? squad.SwapCount : 0, squad != null ? squad.Attempt : 1, dir != null ? dir.levelName : "");

            clearPanel = UiKit.Stretch("LevelClear", canvas.transform).gameObject;
            MenuKit.Dim(clearPanel.transform, 0.5f);
            var p = MenuKit.Panel(clearPanel.transform, "ClearPanel", new Vector2(900f, 640f)).transform;
            MenuKit.Label(p, "LEVEL CLEAR", new Vector2(0f, 230f), 64f, 820f, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            MenuKit.Label(p, LevelStats.LevelName, new Vector2(0f, 160f), 34f, 820f, TextAlignmentOptions.Center).color = Palette.Gold;
            MenuKit.Label(p, "Time", new Vector2(-150f, 70f), 34f, 360f);
            MenuKit.Label(p, LevelStats.TimeText, new Vector2(210f, 70f), 34f, 300f);
            MenuKit.Label(p, "Ninja fallen", new Vector2(-150f, 10f), 34f, 360f);
            MenuKit.Label(p, Loc.F("{0} of 4", LevelStats.Fallen), new Vector2(210f, 10f), 34f, 300f);
            MenuKit.Label(p, "Attempt", new Vector2(-150f, -50f), 34f, 360f);
            MenuKit.Label(p, LevelStats.Attempt.ToString(), new Vector2(210f, -50f), 34f, 300f);
            continueButton = MenuKit.Button(p, "Continue", new Vector2(0f, -200f), Continue);
            MenuKit.Select(continueButton);
            Debug.Log($"[Level] LEVEL CLEAR: time {LevelStats.TimeText}, fallen {LevelStats.Fallen}, attempt {LevelStats.Attempt}");
        }

        public void Continue()
        {
            TimeController.ResetAll();
            SceneManager.LoadScene(GameFlow.EndOfDemo);
        }
    }

    // The last level result, shown on the End of Demo screen.
    public static class LevelStats
    {
        public static float Seconds;
        public static int Fallen, Swaps, Attempt;
        public static string LevelName = "";
        public static bool HasResult;

        public static void Record(float seconds, int fallen, int swaps, int attempt, string level)
        {
            Seconds = seconds; Fallen = fallen; Swaps = swaps; Attempt = attempt; LevelName = level; HasResult = true;
        }

        public static string TimeText => $"{(int)(Seconds / 60f)}:{(int)(Seconds % 60f):00}";
    }
}
