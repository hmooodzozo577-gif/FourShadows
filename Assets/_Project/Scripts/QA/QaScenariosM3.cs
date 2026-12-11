using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FourShadows.Bosses;
using FourShadows.Cameras;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Cutscene;
using FourShadows.Enemies;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.Player;
using FourShadows.UI;
using FourShadows.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourShadows.QA
{
    // M3 scenario:
    //   shots_m3  chapter 4 at milestone M3: the effect sheet, every ninja's effects in real play against
    //             Level 1's enemies, the parallax backdrop, the boss effects, menus over the new backdrop and the
    //             cutscene with its full caption. Run with -qa-god and -qa-order sword,smoke,guns,giant.
    // Captures wait for the effect itself: Vfx.Played tells the scenario when an effect starts, and the shot is
    // taken a fixed game time later, so slow motion and hitstop do not change what the shot shows.
    public static partial class QaScenarios
    {
        // level_run: the autopilot plays Level 1 from the start through the boss to LEVEL CLEAR with the first
        // ninja of -qa-order (run with -qa-god, so that ninja stays active the whole way). Used to check that
        // every ninja can finish Level 1 and Boss 1 (brief 11). Gives up after 300 s of real time.
        static IEnumerator LevelRun(QaDirector qa)
        {
            var inp = Input();
            yield return QaDirector.LoadScene(GameFlow.Forest);
            yield return WaitForSquad();
            string first = SquadManager.Active != null ? SquadManager.Active.Id : "none";
            Debug.Log("[QA] level_run with " + first);
            var pilot = qa.gameObject.AddComponent<Autopilot>();
            pilot.Input = inp;
            float t0 = Time.realtimeSinceStartup;
            yield return PlayLevel(qa, pilot, false, 300f);
            qa.Check(SquadManager.Instance.SwapCount == 0, first + " stayed active the whole way");
            Debug.Log($"[QA] level_run {first}: {Time.realtimeSinceStartup - t0:0.0} s, assists {pilot.Assists}");
            yield return Real(1.5f);
            yield return qa.Capture("level_run_" + first + "_end", "Level 1 finished with " + first + " as the only ninja used.");
        }

        static string vfxWanted;
        static bool vfxSeen;
        static Vector2 vfxAt;

        static void OnVfxPlayed(string id, Vector2 at)
        {
            if (id == vfxWanted && !vfxSeen) { vfxSeen = true; vfxAt = at; }
        }

        static void WantVfx(string id)
        {
            Vfx.Played -= OnVfxPlayed;
            Vfx.Played += OnVfxPlayed;
            vfxWanted = id;
            vfxSeen = false;
        }

        static IEnumerator AwaitVfx(QaDirector qa, float realTimeout, float gameSecondsAfter)
        {
            float end = Time.realtimeSinceStartup + realTimeout;
            while (!vfxSeen && Time.realtimeSinceStartup < end) yield return null;
            qa.Check(vfxSeen, vfxWanted + " played");
            if (gameSecondsAfter > 0f) yield return new WaitForSeconds(gameSecondsAfter);
        }

        static EnemyBrain FirstAlive(string specId) =>
            LevelDirector.Instance.Enemies.Where(e => e != null && e.isActiveAndEnabled && e.Spec.id == specId && !e.Health.IsDead)
                .OrderBy(e => e.transform.position.x).FirstOrDefault();

        // Stand dx units to the left of the enemy, facing it.
        static IEnumerator Approach(ScriptedInput inp, EnemyBrain e, float dx)
        {
            var a = SquadManager.Active;
            Vector2 at = (Vector2)e.transform.position + new Vector2(-dx, 0.05f);
            a.Controller.Teleport(at);
            FollowPlayer();
            inp.Held = new InputFrame { moveX = 1f };
            yield return Real(0.1f);
            inp.Held = default;
            yield return Real(0.45f);
        }

        // ---- the effect sheet: every one-shot effect frozen near the same point of its life ----
        static IEnumerator VfxSheet(QaDirector qa)
        {
            var sheet = SceneManager.CreateScene("QA_VfxSheet");
            var old = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i) != sheet) old.Add(SceneManager.GetSceneAt(i));
            SceneManager.SetActiveScene(sheet);
            foreach (var s in old) yield return SceneManager.UnloadSceneAsync(s);

            var camGo = new GameObject("SheetCamera", typeof(Camera));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9.6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Hex("#161A24");
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var lib = Resources.Load<VfxLibrary>("VfxLibrary");
            var effects = lib.effects.Where(e => !e.id.StartsWith("vfx_amb_")).OrderBy(e => e.id).ToList();
            var tints = new Dictionary<string, Color>
            {
                { "vfx_hit_spark", Palette.Sword }, { "vfx_swap_burst", Palette.Guns }, { "vfx_defeat_smoke", Palette.Smoke },
                { "vfx_telegraph_glint", Palette.EnemyEye }, { "vfx_dust_land", Palette.Paper },
            };
            const int cols = 7;
            float cellW = 4.75f, cellH = 3.7f;
            int rows = Mathf.CeilToInt(effects.Count / (float)cols);
            var cells = new List<(VfxLibrary.Entry e, Vector2 at, float peak)>();
            for (int i = 0; i < effects.Count; i++)
            {
                var e = effects[i];
                int c = i % cols, r = i / cols;
                var at = new Vector2((c - (cols - 1) * 0.5f) * cellW, ((rows - 1) * 0.5f - r) * cellH + 0.35f);
                var main = e.prefab.GetComponent<ParticleSystem>().main;
                float peak = Mathf.Min(0.4f, main.startLifetime.constantMax * 0.4f);
                cells.Add((e, at, peak));
                var label = new GameObject("Label_" + e.id).AddComponent<TextMeshPro>();
                label.text = e.id.Substring(4) + (e.loop ? " (loop)" : "");
                label.fontSize = 3.2f;
                label.alignment = TextAlignmentOptions.Center;
                label.color = Palette.Paper;
                label.rectTransform.sizeDelta = new Vector2(cellW, 0.6f);
                label.transform.position = new Vector3(at.x, at.y - 1.45f, 0f);
                label.sortingLayerID = SortingLayer.NameToID("UI");
            }
            // Pause the game, then step each effect to 40 % of its life (at most 0.4 s; loops to 1 s) with
            // Simulate, so the sheet does not depend on frame timing.
            Vfx.Preload();
            yield return Real(0.5f);
            TimeController.SetPaused(true);
            var played = new List<(string id, ParticleSystem ps)>();
            foreach (var (e, at, peak) in cells)
            {
                var ps = Vfx.Play(e.id, at, 1, tints.TryGetValue(e.id, out var tint) ? tint : (Color?)null);
                if (ps == null) continue;
                ps.Simulate(e.loop ? 1f : peak, true, true, true);
                played.Add((e.id, ps));
            }
            yield return Real(0.3f);
            foreach (var (id, ps) in played)
                Debug.Log($"[QA] sheet {id}: particles {ps.particleCount}, visible {ps.GetComponent<ParticleSystemRenderer>().isVisible}");
            qa.Check(played.All(x => x.ps.particleCount > 0), "every effect on the sheet shows particles");
            yield return qa.Capture("M1_A_13_vfx_sheet", $"The {cells.Count} B8 particle effects built from their recipes by VfxBuilder, each frozen about 40 % into its life (ambient loops are shown in the level shots). Tinted ones use a ninja or enemy colour as in play.");
            // Simulate leaves the systems paused; clear them so the pooled instances are free again.
            foreach (var (_, ps) in played) { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ps.Clear(true); }
            TimeController.SetPaused(false);
        }

        static IEnumerator ShotsM3(QaDirector qa)
        {
            var inp = Input();
            yield return VfxSheet(qa);

            yield return QaDirector.LoadScene(GameFlow.Forest);
            yield return WaitForSquad();
            var dir = LevelDirector.Instance;
            var arena = BossArena.Instance;
            yield return Real(2.6f);
            yield return qa.Capture("M1_B_18_level1_start_backdrop", "Level 1 start with the parallax backdrop (far ridges 0.15, mid bamboo 0.35, near bamboo 0.6, foreground stalks 1.2 from the meta file) and the ambient leaves, fireflies and dust motes.");

            // The Sword: combo slash and hit sparks
            var sw = FirstAlive("enemy_swordsman");
            yield return Approach(inp, sw, 2.3f);
            WantVfx("vfx_slash_sword");
            inp.PressAttack();
            yield return AwaitVfx(qa, 1.5f, 0.05f);
            yield return qa.Capture("M1_C_10_sword_slash_hit_sparks", "The Sword's combo on a swordsman: the additive slash arc in the Sword's blue, with hit sparks in the same blue where the blade connects.");
            yield return Real(0.6f);

            // Life-Swap: defeat smoke, then the next ninja's arrival
            var fallen = SquadManager.Active;
            WantVfx("vfx_defeat_smoke");
            Kill(fallen);
            yield return AwaitVfx(qa, 1f, 0.2f);
            yield return qa.Capture("M1_C_11_lifeswap_defeat_smoke", "Life-Swap: the fallen Sword dissolves into smoke in its own blue while time runs at 0.25.");
            WantVfx("vfx_swap_burst");
            yield return AwaitVfx(qa, 8f, 0f);
            LookAt(vfxAt + Vector2.up * 1.2f);   // the camera is still on its way to the new ninja
            yield return new WaitForSeconds(0.12f);
            yield return qa.Capture("M1_C_12_swap_burst", "The next ninja (the Smoke) arrives at the respawn point with a ring burst in its colour.");
            yield return WaitForSwap(fallen);
            FollowPlayer();
            yield return Real(0.6f);

            // The Smoke: bolt and its hit
            sw = FirstAlive("enemy_swordsman");
            yield return Approach(inp, sw, 4.0f);
            WantVfx("vfx_smoke_bolt_hit");
            inp.PressAttack();
            yield return AwaitVfx(qa, 2f, 0.08f);
            yield return qa.Capture("M1_C_13_smoke_bolt_hit", "The Smoke Ninja's bolt bursting on a swordsman: grey smoke puffs that spread and slow down (drag).");
            yield return Real(0.6f);

            fallen = SquadManager.Active;
            Kill(fallen);
            yield return WaitForSwap(fallen);
            yield return Real(1.0f);

            // The Guns: muzzle flash and tracer, then a grenade
            sw = FirstAlive("enemy_swordsman");
            yield return Approach(inp, sw, 5.5f);
            WantVfx("vfx_tracer");
            inp.PressAttack();
            yield return AwaitVfx(qa, 1.5f, 0.025f);
            yield return qa.Capture("M1_C_14_guns_muzzle_tracer", "The Guns Ninja fires: a muzzle flash and a stretched tracer streak.");
            yield return Real(0.5f);
            WantVfx("vfx_grenade_explosion");
            inp.PressSpecial();
            yield return AwaitVfx(qa, 4f, 0.12f);
            yield return qa.Capture("M1_C_15_grenade_explosion", "The Guns Ninja's grenade explodes: a hot flash cooling to smoke.");
            yield return Real(0.8f);

            fallen = SquadManager.Active;
            Kill(fallen);
            yield return WaitForSwap(fallen);
            yield return Real(1.0f);

            // The Giant: the kanabo's ground impact
            sw = FirstAlive("enemy_swordsman");
            yield return Approach(inp, sw, 2.6f);
            WantVfx("vfx_kanabo_impact");
            inp.PressAttack();
            yield return AwaitVfx(qa, 2.5f, 0.06f);
            yield return qa.Capture("M1_C_16_kanabo_impact", "The Armored Giant's kanabo strike: a green shock ring where it hits.");
            yield return Real(0.6f);

            // The backdrop along the level
            var a = SquadManager.Active;
            (float x, float y, string file, string caption)[] views =
            {
                (100f, 7f, "M1_B_19_level1_bridge_backdrop", "Level 1 section 2 under the dusk backdrop: the breakable bridge; mid and near bamboo pass at different speeds."),
                (150f, 7f, "M1_B_20_level1_raft_backdrop", "Level 1 section 3: the swinging log and the raft, with the far ridges barely moving behind."),
            };
            foreach (var v in views)
            {
                a.Controller.Teleport(new Vector2(v.x, v.y));
                FollowPlayer();
                yield return Real(1.2f);
                yield return qa.Capture(v.file, v.caption);
            }

            // C3 lit: the lantern flame is a looping effect in the level scene
            a.Controller.Teleport(dir.Checkpoints[2].RespawnPoint + Vector2.up * 0.1f);
            FollowPlayer();
            yield return Real(1.2f);
            qa.Check(dir.Checkpoints[2].Lit, "C3 is lit");
            // step clear of the lantern so the ninja does not hide its flame
            a.Controller.Teleport(dir.Checkpoints[2].RespawnPoint + new Vector2(4f, 0.1f));
            FollowPlayer();
            yield return Real(1.0f);
            yield return qa.Capture("M1_B_21_level1_c3_lantern_flame", "Level 1 before the arena: C3 lit, its lantern flame a looping effect; foreground stalks pass in front.");

            // The boss
            a.Controller.Teleport(new Vector2(264.6f, 4.1f));
            yield return Real(1.4f);
            qa.Check(arena.Active, "the boss fight starts");
            yield return qa.Capture("M2_B_04_arena_backdrop", "Boss Arena mode over the parallax backdrop: the locked camera keeps the layers still.");
            var boss = arena.Boss;
            SquadManager.Active.Controller.Teleport((Vector2)boss.transform.position + new Vector2(-4f, 0.1f));
            yield return Real(0.5f);
            WantVfx("vfx_boss_phase_change");
            boss.Health.TakeDamage(DamageInfo.Simple(160f, null, DamageTags.Melee));
            yield return AwaitVfx(qa, 1.5f, 0.25f);
            yield return qa.Capture("M2_C_09_boss_phase_change_ring", "Phase change at 450 HP: gold rings spread from the boss during the invulnerable transition.");
            WantVfx("vfx_boss_teleport");
            yield return AwaitVfx(qa, 15f, 0.12f);
            yield return qa.Capture("M2_C_10_boss_teleport_smoke", "Phase 2: the boss teleports in a burst of violet smoke.");
            WantVfx("vfx_telegraph_glint");
            yield return AwaitVfx(qa, 15f, 0.12f);
            yield return qa.Capture("M2_C_11_boss_telegraph_glint", "A telegraph glint before the boss attacks: the cue to dodge, block or parry.");
            yield return Real(1.0f);
            WantVfx("vfx_defeat_smoke");
            boss.Health.Kill(DamageInfo.Simple(999f, null, DamageTags.Melee));
            yield return AwaitVfx(qa, 2f, 0.35f);
            yield return qa.Capture("M2_A_04_boss_defeat_smoke", "The defeated boss fades into smoke (D13) in slow motion.");
            yield return Real(3.5f);

            // Menus over the backdrop, and the cutscene caption in full
            LevelMenus.Instance.Pause();
            yield return Real(0.4f);
            yield return qa.Capture("M1_A_14_pause_menu", "Pause overlay over Level 1 and its backdrop; gameplay stopped.");
            SettingsPanel.Open(Object.FindFirstObjectByType<LevelMenus>().GetComponentInChildren<Canvas>().transform, null);
            yield return Real(0.4f);
            yield return qa.Capture("M1_A_15_settings_panel", "Settings over the pause menu with an opaque panel (BUG-017 fixed): volumes, fullscreen, resolution, screen shake, controls.");
            SceneManager.LoadScene(GameFlow.CutsceneOpening);
            yield return WaitForScene(GameFlow.CutsceneOpening);
            yield return Real(13.8f);
            yield return qa.Capture("M1_A_16_cutscene_panel3", "Opening cutscene, third panel with its full caption: the four ninja as rim-lit silhouettes.");
            Vfx.Played -= OnVfxPlayed;
        }
    }
}
