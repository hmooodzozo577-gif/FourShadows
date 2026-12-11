using System;
using System.Collections;
using System.Collections.Generic;
using FourShadows.Cameras;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Enemies;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.Player;
using UnityEngine;

namespace FourShadows.QA
{
    // The scripted QA scenarios, by -qa-scenario name. Each one drives the game through a ScriptedInput
    // (never the keyboard) and uses QaDirector for checks, screenshots and the FPS log.
    public static partial class QaScenarios
    {
        public static readonly Dictionary<string, Func<QaDirector, IEnumerator>> All =
            new Dictionary<string, Func<QaDirector, IEnumerator>>
            {
                { "shots_m1", ShotsM1 },
            };

        static ScriptedInput input;
        static Transform camTarget;

        static ScriptedInput Input()
        {
            if (input == null) input = new ScriptedInput();
            InputHub.Source = input;
            return input;
        }

        static IEnumerator Real(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

        static IEnumerator WaitForSquad()
        {
            for (int i = 0; i < 600 && SquadManager.Active == null; i++) yield return null;
            yield return Real(0.5f);
        }

        static void LookAt(Vector2 at)
        {
            if (camTarget == null) camTarget = new GameObject("QaCameraTarget").transform;
            camTarget.position = at;
            CameraRig.Instance.overrideTarget = camTarget;
            CameraRig.Instance.Snap();
        }

        static void FollowPlayer()
        {
            if (CameraRig.Instance == null) return;
            CameraRig.Instance.overrideTarget = null;
            CameraRig.Instance.Snap();
        }

        static IEnumerator WaitForSwap(NinjaActor fallen)
        {
            for (int i = 0; i < 400 && (SquadManager.Active == fallen || SquadManager.Instance.Swapping); i++) yield return null;
            yield return Real(0.3f);
        }

        static void Kill(NinjaActor a) => a.Health.Kill(DamageInfo.Simple(999f, null, DamageTags.Melee));

        // ---- M1: the "shapes" stage of chapter 4 in the Gym (run with -qa-order sword,smoke,guns,giant) ----
        static IEnumerator ShotsM1(QaDirector qa)
        {
            var inp = Input();
            yield return QaDirector.LoadScene(GameFlow.Gym);
            yield return WaitForSquad();
            var dir = LevelDirector.Instance;
            var sword = SquadManager.Active;
            qa.Check(sword != null && sword.Id == "sword", "the forced order starts with the Sword");
            yield return Real(2.0f);   // the level-name banner fades
            yield return qa.Capture("M1_B_01_gym_start_shapes", "Gym (L0) at the level start in the QA build: placeholder tiles from the 16-mask rule tile, the Sword as an ink capsule with its rim colour, the torii start marker and HUD v0.");

            // A: the four ninja as shapes, side by side
            var extras = new List<NinjaActor>();
            string[] ids = { "smoke", "guns", "giant" };
            sword.Controller.Teleport(new Vector2(6f, 3.05f));
            for (int i = 0; i < ids.Length; i++)
            {
                var a = NinjaActor.Create(ids[i]);
                a.Controllable = false;
                a.Spawn(new Vector2(8.5f + i * 2.4f, 3.05f), 0f);
                extras.Add(a);
            }
            LookAt(new Vector2(10f, 5.5f));
            yield return Real(1.0f);
            yield return qa.Capture("M1_A_01_four_ninja_shapes", "The four ninja as programmer-art shapes (left to right: Sword, Smoke, Guns, Armored Giant). Each is an ink capsule with a rim in the ninja's colour and a weapon shape; the Giant is bigger and carries a shield rectangle.");
            foreach (var a in extras) UnityEngine.Object.Destroy(a.gameObject);
            sword.Controller.Teleport(dir.playerStart + Vector2.up * 0.05f);
            FollowPlayer();
            yield return Real(0.5f);

            // A: HUD v0 after a hit (the lag bar shows the lost HP)
            sword.Health.TakeDamage(DamageInfo.Simple(30f, null, DamageTags.Melee));
            yield return Real(0.25f);
            yield return qa.Capture("M1_A_02_hud_v0_after_hit", "HUD v0 after the Sword takes 30 damage: portrait, HP bar with its lag segment, the dash cooldown indicator and the squad icons in a fixed order.");
            yield return Real(1.0f);

            // B: the world, section by section
            LookAt(new Vector2(30f, 6.5f));
            yield return Real(0.8f);
            yield return qa.Capture("M1_B_02_gym_steps_pit_oneways", "Gym section 2: a two-tile step, the three-tile pit (the Giant's limit, D7) and one-way platforms, all generated from the B5 map by LevelBuilder.");
            LookAt(new Vector2(63f, 5.5f));
            yield return Real(0.8f);
            yield return qa.Capture("M1_B_03_gym_bridge_enemy_pickups", "Gym section 3: a swordsman (E, violet rim), a Spirit Orb pickup and the breakable bridge (B), as placeholder shapes.");
            LookAt(new Vector2(102f, 6.5f));
            yield return Real(0.8f);
            yield return qa.Capture("M1_B_04_gym_raft_log_finish", "Gym section 4: the moving raft over water, the swinging log and the finish marker.");

            var cam = Camera.main;
            float size = cam.orthographicSize;
            CameraRig.Instance.enabled = false;
            cam.transform.position = new Vector3(60f, 12f, cam.transform.position.z);
            cam.orthographicSize = 34f;
            yield return Real(0.6f);
            yield return qa.Capture("M1_B_05_gym_overview", "The whole Gym (120 x 20 tiles) seen with a wider camera for this shot only: start, steps and pit, one-ways, three lantern checkpoints, bridge, gate and switch, raft, swinging log and finish.");
            cam.orthographicSize = size;
            CameraRig.Instance.enabled = true;
            FollowPlayer();

            // C: core mechanics
            var c1 = dir.Checkpoints[0];
            sword.Controller.Teleport(c1.RespawnPoint + Vector2.up * 0.1f);
            FollowPlayer();
            yield return Real(0.45f);
            qa.Check(c1.Lit, "checkpoint 1 lights when the ninja reaches it");
            yield return qa.Capture("M1_C_01_checkpoint_lit", "Core mechanic: the first lantern checkpoint lights and the CHECKPOINT banner shows; it becomes the Life-Swap respawn point.");
            yield return Real(1.6f);

            EnemyBrain swordsman = null;
            foreach (var en in dir.Enemies) if (en.Spec.id == "enemy_swordsman") swordsman = en;
            sword.Controller.Teleport(new Vector2(54.5f, 3.05f));
            inp.Held = new InputFrame { moveX = 1f };
            yield return Real(0.12f);
            inp.Held = default;
            yield return Real(0.5f);
            inp.PressAttack();
            yield return Real(0.18f);
            inp.PressAttack();
            yield return Real(0.08f);
            yield return qa.Capture("M1_C_02_sword_combo_vs_swordsman", "Core mechanic: the Sword's combo against a swordsman (EnemyBrain), hitbox active, with hitstop on the hit.");
            yield return Real(0.8f);

            Kill(sword);
            yield return Real(0.2f);
            qa.Check(Mathf.Abs(Time.timeScale - 0.25f) < 0.01f, "Life-Swap slow motion at time scale 0.25");
            yield return qa.Capture("M1_C_03_lifeswap_fallen_banner", "Core mechanic, Life-Swap (D2): the Sword falls, time slows to 0.25 and the banner names the next ninja from the shuffled order.");
            yield return WaitForSwap(sword);

            var smoke = SquadManager.Active;
            qa.Check(smoke.Id == "smoke", "the Smoke Ninja is next in the forced order");
            yield return Real(0.4f);
            smoke.Controller.Teleport(new Vector2(53.5f, 3.05f));
            inp.Held = new InputFrame { moveX = 1f };
            yield return Real(0.1f);
            inp.Held = default;
            inp.PressAttack();
            yield return Real(0.32f);
            yield return qa.Capture("M1_C_04_smoke_bolt", "Core mechanic: the Smoke Ninja's bolt projectile, with the smoke charges on the HUD.");
            yield return Real(0.6f);

            Kill(smoke);
            yield return WaitForSwap(smoke);
            var guns = SquadManager.Active;
            yield return Real(0.4f);
            guns.Controller.Teleport(new Vector2(51f, 3.05f));
            inp.Held = new InputFrame { moveX = 1f };
            yield return Real(0.1f);
            inp.Held = default;
            inp.PressSpecial();
            yield return Real(0.35f);
            yield return qa.Capture("M1_C_05_guns_grenade_arc", "Core mechanic: the Guns Ninja throws a grenade in an arc; it explodes after its fuse with area damage. Ammo is on the HUD.");
            yield return Real(1.2f);

            Kill(guns);
            yield return WaitForSwap(guns);
            var giant = SquadManager.Active;
            yield return Real(0.4f);
            giant.Controller.Teleport(new Vector2(54.5f, 3.05f));
            inp.Held = new InputFrame { moveX = 1f };
            yield return Real(0.1f);
            inp.Held = new InputFrame { specialHeld = true };
            inp.PressSpecial();
            EnemyBrain e = swordsman;
            for (int i = 0; i < 300 && e != null && e.State != EnemyState.Windup && e.State != EnemyState.Attack; i++) yield return null;
            yield return Real(0.1f);
            yield return qa.Capture("M1_C_06_giant_block_guard_meter", "Core mechanic: the Armored Giant blocks the swordsman's telegraphed slash; the guard meter on the HUD drains instead of HP.");
            inp.Held = default;
            yield return Real(0.5f);
        }
    }
}
