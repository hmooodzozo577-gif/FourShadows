using System.Collections;
using System.Linq;
using FourShadows.Bosses;
using FourShadows.Cameras;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Cutscene;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourShadows.QA
{
    // M2 scenarios:
    //   autopilot  menu -> cutscene -> Level 1 played by the Autopilot -> boss -> level clear -> end of demo ->
    //              credits, with the FPS log and screenshots (run with -qa-god and a fixed seed)
    //   video      Level 1 and the boss played by the Autopilot, for Tools/record_gameplay_video.py
    //   shots_m2   chapter 4 screenshots of Level 1 and the Boss Arena mode
    public static partial class QaScenarios
    {
        static QaScenarios()
        {
            All["autopilot"] = AutopilotRun;
            All["video"] = VideoRun;
            All["shots_m2"] = ShotsM2;
            All["shots_design"] = ShotsDesign;   // QaScenariosDesign.cs
            All["shots_m3"] = ShotsM3;   // QaScenariosM3.cs
            All["vfx_sheet"] = VfxSheet;
            All["level_run"] = LevelRun;   // QaScenariosM3.cs
        }

        static IEnumerator WaitForScene(string name, float seconds = 15f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < end) yield return null;
            if (SceneManager.GetActiveScene().name != name) throw new System.InvalidOperationException("scene " + name + " did not load");
            yield return null;
        }

        static IEnumerator PlayLevel(QaDirector qa, Autopilot pilot, bool capture, float timeoutSeconds)
        {
            var dir = LevelDirector.Instance;
            var arena = BossArena.Instance;
            int lit = 0, phase = 0;
            bool arenaShot = false;
            float end = Time.realtimeSinceStartup + timeoutSeconds;
            while (!dir.Finished && Time.realtimeSinceStartup < end)
            {
                int nowLit = dir.Checkpoints.Count(c => c.Lit);
                if (nowLit > lit)
                {
                    lit = nowLit;
                    Debug.Log($"[QA] checkpoint C{lit} lit at {Time.realtimeSinceStartup:0.0} s");
                    if (capture) yield return qa.Capture($"QA_L1_C{lit}_lit", $"Autopilot run: lantern checkpoint C{lit} lit.");
                }
                if (arena != null && arena.Active && !arenaShot)
                {
                    arenaShot = true;
                    yield return Real(0.6f);
                    if (capture) yield return qa.Capture("QA_L1_arena_start", "Autopilot run: the boss fight starts; gates closed, camera locked, boss bar shown.");
                }
                if (arena != null && arena.Boss != null && arena.Boss.Phase > phase)
                {
                    phase = arena.Boss.Phase;
                    yield return Real(0.4f);
                    if (capture) yield return qa.Capture($"QA_L1_boss_phase{phase + 1}", $"Autopilot run: boss phase {phase + 1} begins.");
                }
                yield return null;
            }
            qa.Check(dir.Checkpoints.Length == 3 && dir.Checkpoints.All(c => c.Lit), "all three checkpoints lit");
            qa.Check(arena != null && arena.BossDefeated, "the boss is defeated");
            qa.Check(dir.Finished, "the level finish is reached");
            Debug.Log($"[QA] autopilot: furthest x {pilot.MaxX:0.0}, assists {pilot.Assists}, Life-Swaps {SquadManager.Instance.SwapCount}");
        }

        static IEnumerator AutopilotRun(QaDirector qa)
        {
            var inp = Input();
            yield return QaDirector.LoadScene(GameFlow.MainMenu);
            yield return Real(1.5f);
            yield return qa.Capture("QA_01_main_menu", "Main menu: Play, Settings, Credits, Quit.");
            SceneManager.LoadScene(GameFlow.CutsceneOpening);
            yield return WaitForScene(GameFlow.CutsceneOpening);
            yield return Real(3.0f);
            yield return qa.Capture("QA_02_cutscene_p01", "Opening cutscene, first panel, programmer-art composition.");
            Object.FindFirstObjectByType<CutscenePlayer>().Skip();
            yield return WaitForScene(GameFlow.Forest);
            yield return WaitForSquad();
            qa.StartFps("L1_forest_autopilot");
            var pilot = qa.gameObject.AddComponent<Autopilot>();
            pilot.Input = inp;
            yield return Real(1.0f);
            yield return qa.Capture("QA_03_level1_start", "Level 1 start: The Bamboo Forest.");
            yield return PlayLevel(qa, pilot, true, 600f);
            pilot.Enabled = false;
            yield return Real(1.5f);
            yield return qa.Capture("QA_04_level_clear", "LEVEL CLEAR screen with time, fallen ninja and attempt.");
            qa.StopFps("L1_forest_autopilot");
            LevelMenus.Instance.Continue();
            yield return WaitForScene(GameFlow.EndOfDemo);
            yield return Real(1.0f);
            yield return qa.Capture("QA_05_end_of_demo", "End of demo screen.");
            SceneManager.LoadScene(GameFlow.Credits);
            yield return WaitForScene(GameFlow.Credits);
            yield return Real(2.0f);
            yield return qa.Capture("QA_06_credits", "Credits.");
        }

        static IEnumerator VideoRun(QaDirector qa)
        {
            var inp = Input();
            yield return QaDirector.LoadScene(GameFlow.Forest);
            yield return WaitForSquad();
            qa.StartFps("L1_forest_video");
            var pilot = qa.gameObject.AddComponent<Autopilot>();
            pilot.Input = inp;
            yield return PlayLevel(qa, pilot, false, 600f);
            yield return Real(2.5f);
        }

        // ---- chapter 4 at milestone M2: Level 1 (mode 1, Platform & Combat: M1_*) and the Boss Arena (mode 2: M2_*) ----
        static IEnumerator ShotsM2(QaDirector qa)
        {
            var inp = Input();
            yield return QaDirector.LoadScene(GameFlow.Forest);
            yield return WaitForSquad();
            var dir = LevelDirector.Instance;
            var arena = BossArena.Instance;
            var a = SquadManager.Active;
            yield return Real(0.6f);
            yield return qa.Capture("M1_B_08_level1_start_title", "Level 1 (own B5 map, 306 x 24) at the start, with the level title banner: greybox tiles, torii start, move and jump prompts.");
            yield return Real(2.0f);

            a.Controller.Teleport(new Vector2(72f, 6.1f));
            FollowPlayer();
            yield return Real(0.9f);
            yield return qa.Capture("M1_B_09_level1_archer_step", "Level 1 section 2: the first Trainee Archer alone on a raised step (teach, then test), spikes behind.");
            LookAt(new Vector2(150f, 7f));
            yield return Real(0.8f);
            yield return qa.Capture("M1_B_10_level1_log_and_raft", "Level 1 section 3: the swinging log over the path and the raft across the water.");
            LookAt(new Vector2(207f, 6f));
            yield return Real(0.8f);
            yield return qa.Capture("M1_B_11_level1_switch_gate", "Level 1 section 3: the switch (k) that opens gate_1 (D), and a one-way ledge with a Health Scroll.");

            var cam = Camera.main;
            float size = cam.orthographicSize;
            CameraRig.Instance.enabled = false;
            // Level 1 in four wide views (these shots only): 77 x 43 units each.
            cam.orthographicSize = 21.75f;
            (float x, string file, string caption)[] parts =
            {
                (39f, "M1_B_12_level1_overview_part1", "Level 1, x 0 to 78 (wide camera): torii start, steps, a pit, a one-way ledge with a scroll, the first swordsman, C1, spikes and the archer step."),
                (116f, "M1_B_13_level1_overview_part2", "Level 1, x 78 to 155 (wide camera): a swordsman, the breakable bridge, a pickup, C2 and the swinging log."),
                (193f, "M1_B_14_level1_overview_part3", "Level 1, x 155 to 232 (wide camera): the raft over the water, two swordsmen, an archer step, the switch and gate_1, a one-way ledge, spikes and a pit."),
                (268f, "M1_B_15_level1_overview_part4", "Level 1, x 230 to 306 (wide camera): the last swordsman and archer, C3, then the boss arena with gates and ledges, and the finish F."),
            };
            foreach (var part in parts)
            {
                cam.transform.position = new Vector3(part.x, 12f, cam.transform.position.z);
                yield return Real(0.6f);
                yield return qa.Capture(part.file, part.caption);
            }
            cam.transform.position = new Vector3(278.5f, 10f, cam.transform.position.z);
            cam.orthographicSize = 10.5f;
            yield return Real(0.6f);
            yield return qa.Capture("M2_B_01_arena_greybox", "The boss arena greybox (34 x 14 tiles): entrance and exit gates, the three ledges from the boss spec, the boss waiting at G.");
            cam.orthographicSize = size;
            CameraRig.Instance.enabled = true;

            // Boss Arena mode
            LookAt(arena.spawnPoint + new Vector2(-2f, 1.5f));
            yield return Real(0.8f);
            yield return qa.Capture("M2_A_01_boss_shape", "The Lord's Finest Ninja as a programmer-art shape (1.9 u, violet rim, gold eyes, vermilion armour, boss blade) waiting in the arena.");

            a.Controller.Teleport(dir.Checkpoints[2].RespawnPoint + Vector2.up * 0.1f);
            FollowPlayer();
            yield return Real(0.6f);
            a.Controller.Teleport(new Vector2(264.6f, 4.1f));
            yield return Real(1.0f);
            qa.Check(arena.Active && CameraRig.Instance.ArenaLocked, "crossing X starts Boss Arena mode and locks the camera");
            yield return qa.Capture("M2_C_01_arena_locked_boss_intro", "Boss Arena mode: X crossed, the entrance gate closes, the camera locks to the arena, the boss bar (four phase segments) and the intro banner show.");

            var boss = arena.Boss;
            string wanted = null;
            bool seen = false;
            boss.AttackStarted += id => { if (id == wanted) seen = true; };

            IEnumerator WaitAttack(string id, float realSeconds, float delayAfter)
            {
                wanted = id; seen = false;
                float end = Time.realtimeSinceStartup + realSeconds;
                while (!seen && Time.realtimeSinceStartup < end) yield return null;
                yield return Real(delayAfter);
            }

            yield return WaitAttack("dash_cut", 12f, 0.3f);
            yield return qa.Capture("M2_C_02_boss_p1_dash_cut_telegraph", "Boss phase 1 (favours the Sword): the dash cut with its telegraph glint and a punishable recovery.");

            boss.Health.TakeDamage(DamageInfo.Simple(160f, null, DamageTags.Melee));
            yield return Real(0.3f);
            qa.Check(boss.Phase == 1 && Mathf.Abs(boss.Health.current - 450f) < 0.01f, "phase 2 starts at 450 HP");
            yield return qa.Capture("M2_C_03_boss_phase2_transition", "Phase change at 450 HP: 1 s invulnerable transition, phase banner, one boss-bar segment gone.");
            yield return WaitAttack("kunai_fan", 15f, 0.75f);
            yield return qa.Capture("M2_C_04_boss_p2_kunai_fan", "Boss phase 2 (favours the Smoke): a kunai storm fan to phase through or slip between.");

            yield return Real(1.2f);
            boss.Health.TakeDamage(DamageInfo.Simple(160f, null, DamageTags.Melee));
            yield return WaitAttack("shuriken_barrage", 15f, 0.85f);
            yield return qa.Capture("M2_C_05_boss_p3_ledge_barrage", "Boss phase 3 (favours the Guns): he hops to a ledge and throws a shuriken barrage, then comes back down.");

            yield return Real(2.5f);
            boss.Health.TakeDamage(DamageInfo.Simple(160f, null, DamageTags.Melee));
            yield return WaitAttack("charge_slash", 15f, 0.45f);
            yield return qa.Capture("M2_C_06_boss_p4_parry_glint", "Boss phase 4 (favours the Giant): the heavy charge with its gold parry glint.");

            yield return Real(2.0f);
            boss.Health.Kill(DamageInfo.Simple(999f, null, DamageTags.Melee));
            yield return Real(0.25f);
            yield return qa.Capture("M2_C_07_boss_defeated_slow_motion", "Boss defeated: slow motion, he fades into smoke (D13), BOSS DEFEATED banner.");
            yield return Real(3.5f);
            qa.Check(!CameraRig.Instance.ArenaLocked, "the camera is released after the boss");
            a = SquadManager.Active;
            a.Controller.Teleport(new Vector2(301.5f, 4.1f));
            yield return Real(1.6f);
            qa.Check(dir.Finished, "F is reachable after the boss");
            yield return qa.Capture("M1_C_09_level_clear", "LEVEL CLEAR after F: time, fallen ninja and attempt; Continue leads to the end of the demo.");

            LevelMenus.Instance.Continue();
            yield return WaitForScene(GameFlow.EndOfDemo);
            yield return Real(1.0f);
            yield return qa.Capture("M1_A_12_end_of_demo", "End of demo screen (Release 1 only) with the level result.");
            SceneManager.LoadScene(GameFlow.MainMenu);
            yield return WaitForScene(GameFlow.MainMenu);
            yield return Real(1.2f);
            yield return qa.Capture("M1_A_08_main_menu", "Main menu: Play, Settings, Credits, Quit.");
            SceneManager.LoadScene(GameFlow.CutsceneOpening);
            yield return WaitForScene(GameFlow.CutsceneOpening);
            yield return Real(11.5f);
            yield return qa.Capture("M1_A_09_cutscene_panel3", "Opening cutscene, third panel: the four ninja as rim-lit silhouettes; story text, skip hint.");
            Object.FindFirstObjectByType<CutscenePlayer>().Skip();
            yield return WaitForScene(GameFlow.Forest);
            yield return WaitForSquad();
            yield return Real(2.5f);
            LevelMenus.Instance.Pause();
            yield return Real(0.4f);
            qa.Check(Time.timeScale == 0f, "pause sets time scale 0");
            yield return qa.Capture("M1_A_10_pause_menu", "Pause overlay: Resume, Restart Level, Settings, Quit to Menu; gameplay stopped (time scale 0).");
            SettingsPanel.Open(Object.FindFirstObjectByType<LevelMenus>().GetComponentInChildren<Canvas>().transform, null);
            yield return Real(0.4f);
            yield return qa.Capture("M1_A_11_settings", "Settings overlay: master, music and SFX volume, fullscreen, resolution, screen shake and a controls page.");
        }
    }
}
