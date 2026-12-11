using System.Collections;
using System.Collections.Generic;
using FourShadows.Bosses;
using FourShadows.Cameras;
using FourShadows.Core;
using FourShadows.Cutscene;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourShadows.QA
{
    // shots_design: the game after the design packages were installed: title and menus with the UI skin, the
    // opening cutscene from the story layers, the four ninja rigs, Level 1 from the design map with its decor,
    // and the boss rig in the arena. Run it once per language (-language en / -language ar) with -qa-god and
    // -qa-order sword,smoke,guns,giant; the file names carry the language.
    public static partial class QaScenarios
    {
        static IEnumerator ShotsDesign(QaDirector qa)
        {
            var inp = Input();
            string L = Loc.Code;
            string Name(string n) => "D_" + L + "_" + n;

            // Title and menus
            yield return QaDirector.LoadScene(GameFlow.Title);
            yield return Real(1.5f);
            yield return qa.Capture(Name("01_title"), "Title screen with the design logo over the key art.");
            SceneManager.LoadScene(GameFlow.MainMenu);
            yield return WaitForScene(GameFlow.MainMenu);
            yield return Real(1.0f);
            yield return qa.Capture(Name("02_main_menu"), "Main menu with the design buttons (9-slice, selected state on Play).");
            var canvas = Object.FindFirstObjectByType<Canvas>();
            SettingsPanel.Open(canvas.transform, null);
            yield return Real(0.6f);
            yield return qa.Capture(Name("03_settings"), "Settings over the main menu: design panel, sliders, toggles and the Language row.");

            // Cutscene: panels 1, 3 and 7
            SceneManager.LoadScene(GameFlow.CutsceneOpening);
            yield return WaitForScene(GameFlow.CutsceneOpening);
            var player = Object.FindFirstObjectByType<CutscenePlayer>();
            float start = Time.realtimeSinceStartup;
            foreach (var (panel, file) in new[] { (0, "04_cutscene_p01"), (2, "05_cutscene_p03"), (6, "06_cutscene_p07") })
            {
                while (player != null && player.PanelIndex < panel && Time.realtimeSinceStartup - start < 60f) yield return null;
                yield return Real(3.2f);
                yield return qa.Capture(Name(file), "Opening cutscene panel " + (panel + 1) + " from the design story layers (bg, chars, fg) with the caption.");
            }
            if (player != null) player.Skip();
            yield return WaitForScene(GameFlow.Forest);
            yield return WaitForSquad();
            var dir = LevelDirector.Instance;
            var arena = BossArena.Instance;
            var a = SquadManager.Active;
            yield return Real(0.8f);
            yield return qa.Capture(Name("07_level1_start"), "Level 1 at the start: design tileset, edge caps, decor, parallax, the level title banner and the HUD skin.");
            yield return Real(2.2f);

            // The four rigs side by side at the start
            var extras = new List<NinjaActor>();
            string[] ids = { "smoke", "guns", "giant" };
            a.Controller.Teleport(new Vector2(14f, 4.05f));
            for (int i = 0; i < ids.Length; i++)
            {
                var e = NinjaActor.Create(ids[i]);
                e.Controllable = false;
                e.Spawn(new Vector2(16.5f + i * 2.4f, 4.05f), 0f);
                extras.Add(e);
            }
            LookAt(new Vector2(18f, 6.5f));
            yield return Real(1.2f);
            yield return qa.Capture(Name("08_four_rigs"), "The four ninja rigs from the design package in their idle clips (Sword, Smoke, Guns, Armored Giant).");
            foreach (var e in extras) Object.Destroy(e.gameObject);

            // Moving: run right for a moment, then a few places of the level
            FollowPlayer();
            inp.Held = new Player.InputFrame { moveX = 1f };
            yield return Real(0.7f);
            yield return qa.Capture(Name("09_run_clip"), "The Sword running (run clip) with the HUD portrait and squad icons.");
            inp.Held = default;
            foreach (var (x, y, file) in new[] { (88f, 10f, "10_watch_platform"), (147f, 9f, "11_logs"), (222f, 6f, "12_rafts") })
            {
                LookAt(new Vector2(x, y));
                yield return Real(0.8f);
                yield return qa.Capture(Name(file), "Level 1 from the design map at x " + x + ".");
            }

            // Wide views of the whole level (these shots only)
            var cam = Camera.main;
            float size = cam.orthographicSize;
            CameraRig.Instance.enabled = false;
            cam.orthographicSize = 21.75f;
            for (int p = 0; p < 4; p++)
            {
                cam.transform.position = new Vector3(40f + p * 80f, 11f, cam.transform.position.z);
                yield return Real(0.6f);
                yield return qa.Capture(Name("13_overview_part" + (p + 1)), "Level 1 (design map, 320 x 22), x " + (p * 80) + " to " + (p * 80 + 80) + ", wide camera.");
            }
            cam.orthographicSize = size;
            CameraRig.Instance.enabled = true;

            // Boss arena
            a.Controller.Teleport(dir.Checkpoints[2].RespawnPoint + Vector2.up * 0.1f);
            FollowPlayer();
            yield return Real(0.6f);
            a.Controller.Teleport(new Vector2(277.5f, 3.1f));
            yield return Real(1.2f);
            qa.Check(arena != null && arena.Active, "crossing X starts the boss fight");
            yield return qa.Capture(Name("14_boss_intro"), "Boss Arena: the boss rig plays its intro clip; boss bar and intro banner.");
            yield return Real(3.0f);
            yield return qa.Capture(Name("15_boss_fight"), "Boss rig in the fight (windup, attack or recover clip).");
        }
    }
}
