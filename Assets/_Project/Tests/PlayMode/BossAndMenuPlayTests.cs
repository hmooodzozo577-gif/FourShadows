using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FourShadows.Bosses;
using FourShadows.Cameras;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Cutscene;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.Player;
using FourShadows.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FourShadows.Tests
{
    // M2, brief section 9: the boss phases (450 / 300 / 150 HP, invulnerable transitions), Boss Arena mode
    // (gates, camera lock, boss bar) and a Life-Swap during the fight (the boss keeps HP and phase, the arena
    // opens again), the pause menu stopping gameplay, and the opening cutscene skip. Level 1 is loaded for
    // real; input comes from a scripted source.
    public class BossAndMenuPlayTests
    {
        ScriptedInput input;
        static int blankScenes;

        [SetUp]
        public void SetUp()
        {
            input = new ScriptedInput();
            InputHub.Source = input;
            TimeController.ResetAll();
            QaArgs.Override = new[] { "-qa-seed", "11" };
            SquadManager.AutoRestart = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            QaArgs.Override = null;
            SquadManager.AutoRestart = true;
            SquadManager.ResetAttempts();
            TimeController.ResetAll();
            input.Held = default;
            var blank = SceneManager.CreateScene("BossBlank" + ++blankScenes);
            SceneManager.SetActiveScene(blank);
            var unload = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != blank && !s.name.StartsWith("InitTestScene")) unload.Add(s);
            }
            foreach (var s in unload) yield return SceneManager.UnloadSceneAsync(s);
        }

        static IEnumerator Fixed(int steps)
        {
            for (int i = 0; i < steps; i++) yield return new WaitForFixedUpdate();
        }

        static IEnumerator LoadForest()
        {
            SceneManager.LoadScene(GameFlow.Forest);
            for (int i = 0; i < 300 && (SquadManager.Active == null || BossArena.Instance == null || BossArena.Instance.Boss == null); i++) yield return null;
            Assert.IsNotNull(SquadManager.Active, "the squad spawned");
            Assert.IsNotNull(BossArena.Instance, "Level 1 has a boss arena");
            Assert.IsNotNull(BossArena.Instance.Boss, "the boss waits at G");
            yield return Fixed(10);
        }

        // The design level meta names the arena gates (bossArena.gates: arena_gate_in / arena_gate_out); older
        // maps used arena_in / arena_out.
        static Gate FindGate(string id) => Object.FindObjectsByType<Gate>(FindObjectsSortMode.None)
            .First(g => g.id == id || g.id == id.Replace("arena_", "arena_gate_"));

        // Just past the X tile of the design map (L1_forest: X at column 277, standing on row 3).
        static Vector2 PastX() => new Vector2(Object.FindFirstObjectByType<BossArenaTrigger>().transform.position.x + 0.5f, 3.1f);

        // Light C3, then step over X into the arena.
        static IEnumerator EnterArena()
        {
            var a = SquadManager.Active;
            a.Health.godMode = true;   // the boss fights back during the test; only the Life-Swap test lets a ninja fall
            var c3 = LevelDirector.Instance.Checkpoints[2];
            a.Controller.Teleport(c3.RespawnPoint + Vector2.up * 0.1f);
            yield return Fixed(5);
            Assert.IsTrue(c3.Lit, "C3 lit");
            a.Controller.Teleport(PastX());
            for (int i = 0; i < 30 && !BossArena.Instance.Active; i++) yield return new WaitForFixedUpdate();
            Assert.IsTrue(BossArena.Instance.Active, "crossing X starts Boss Arena mode");
        }

        static void Hit(BossBrain boss, float amount) => boss.Health.TakeDamage(DamageInfo.Simple(amount, null, DamageTags.Melee));

        [UnityTest]
        public IEnumerator BossArena_LocksAndUnlocks_AroundTheFight()
        {
            yield return LoadForest();
            var arenaIn = FindGate("arena_in");
            var arenaOut = FindGate("arena_out");
            Assert.IsTrue(arenaIn.IsOpen, "the entrance starts open");
            Assert.IsFalse(arenaOut.IsOpen, "the exit starts closed");
            Assert.IsFalse(Hud.Instance.BossBarVisible);

            yield return EnterArena();
            Assert.IsFalse(arenaIn.IsOpen, "the entrance closes behind the ninja");
            Assert.IsTrue(CameraRig.Instance.ArenaLocked, "the camera locks to the arena");
            Assert.IsTrue(Hud.Instance.BossBarVisible, "the boss bar shows");

            var boss = BossArena.Instance.Boss;
            boss.Health.Kill(DamageInfo.Simple(9999f, null, DamageTags.Melee));
            yield return null;
            Assert.IsTrue(BossArena.Instance.BossDefeated);
            Assert.AreEqual(BossState.Dead, boss.State);
            Assert.AreEqual(0.25f, Time.timeScale, 0.01f, "slow motion on the boss defeat");
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.IsTrue(arenaOut.IsOpen, "the exit opens");
            Assert.IsTrue(arenaIn.IsOpen, "the entrance opens again");
            Assert.IsFalse(CameraRig.Instance.ArenaLocked, "the camera is released");
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.IsFalse(Hud.Instance.BossBarVisible, "the boss bar hides");
        }

        [UnityTest]
        public IEnumerator Boss_ChangesPhase_At450_300_150_WithInvulnerableTransitions()
        {
            yield return LoadForest();
            yield return EnterArena();
            var boss = BossArena.Instance.Boss;
            Assert.AreEqual(600f, boss.Health.max, 1e-3);
            Assert.AreEqual(0, boss.Phase);
            var phases = new List<int>();
            boss.PhaseChanged += p => phases.Add(p);

            float[] boundaries = { 450f, 300f, 150f };
            for (int k = 0; k < 3; k++)
            {
                Hit(boss, 200f);   // more than a phase's worth: the hit stops at the boundary
                Assert.AreEqual(k + 1, boss.Phase, "phase " + (k + 2));
                Assert.AreEqual(boundaries[k], boss.Health.current, 1e-3, "HP stops at the phase boundary");
                Assert.AreEqual(BossState.Transition, boss.State);
                Assert.IsTrue(boss.Health.IsInvulnerable, "invulnerable during the transition");
                Hit(boss, 50f);
                Assert.AreEqual(boundaries[k], boss.Health.current, 1e-3, "a hit during the transition does nothing");
                yield return null;
                Assert.AreEqual(boss.Health.Fraction, Hud.Instance.BossBarFill, 1e-3, "the boss bar shows the clamped HP");
                yield return new WaitForSecondsRealtime(1.3f);
                Assert.IsFalse(boss.Health.IsInvulnerable, "the transition ends");
            }
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, phases);
            Hit(boss, 200f);
            Assert.IsTrue(boss.Health.IsDead, "phase 4 ends at 0 HP");
            Assert.IsTrue(BossArena.Instance.BossDefeated);
        }

        [UnityTest]
        public IEnumerator LifeSwapDuringFight_BossKeepsHpAndPhase_ArenaReopens()
        {
            yield return LoadForest();
            yield return EnterArena();
            var boss = BossArena.Instance.Boss;
            Hit(boss, 200f);
            Assert.AreEqual(1, boss.Phase);
            yield return new WaitForSecondsRealtime(1.3f);

            var first = SquadManager.Active;
            first.Health.godMode = false;
            first.Health.Kill(DamageInfo.Simple(999f, null, DamageTags.Melee));
            yield return new WaitForSecondsRealtime(1.1f);

            var next = SquadManager.Active;
            Assert.AreNotSame(first, next, "the next ninja took over");
            Assert.IsFalse(BossArena.Instance.Active, "the fight pauses");
            Assert.IsTrue(FindGate("arena_in").IsOpen, "the entrance opens for the next ninja");
            Assert.IsFalse(CameraRig.Instance.ArenaLocked, "the camera is free again");
            Assert.IsFalse(Hud.Instance.BossBarVisible, "the boss bar hides");
            Assert.AreEqual(BossState.Waiting, boss.State, "the boss waits");
            Assert.AreEqual(450f, boss.Health.current, 1e-3, "D2: the boss keeps his HP");
            Assert.AreEqual(1, boss.Phase, "and his phase");
            Assert.Less(Vector2.Distance(next.transform.position, LevelDirector.Instance.Checkpoints[2].RespawnPoint), 0.6f, "the next ninja starts at C3");

            next.Health.godMode = true;
            next.Controller.Teleport(PastX());
            for (int i = 0; i < 30 && !BossArena.Instance.Active; i++) yield return new WaitForFixedUpdate();
            Assert.IsTrue(BossArena.Instance.Active, "crossing X again resumes the fight");
            Assert.AreEqual(450f, boss.Health.current, 1e-3);
            Assert.AreEqual(0.75f, Hud.Instance.BossBarFill, 1e-3, "the bar shows the kept HP");
        }

        [UnityTest]
        public IEnumerator PauseMenu_StopsGameplay_AndResumes()
        {
            yield return LoadForest();
            var a = SquadManager.Active;
            yield return new WaitForSecondsRealtime(0.2f);
            LevelMenus.Instance.Pause();
            Assert.IsTrue(LevelMenus.Instance.Paused);
            Assert.AreEqual(0f, Time.timeScale, "pause sets time scale 0");
            input.Held = new InputFrame { moveX = 1f };
            float x = a.transform.position.x;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(x, a.transform.position.x, 1e-4, "nothing moves while paused");

            LevelMenus.Instance.Resume();
            Assert.IsFalse(LevelMenus.Instance.Paused);
            Assert.AreEqual(1f, Time.timeScale, 0.01f);
            yield return Fixed(30);
            Assert.Greater(a.transform.position.x, x + 0.3f, "the ninja moves again after Resume");
            input.Held = default;
        }

        [UnityTest]
        public IEnumerator OpeningCutscene_Skip_LoadsLevel1()
        {
            SceneManager.LoadScene(GameFlow.CutsceneOpening);
            CutscenePlayer player = null;
            for (int i = 0; i < 300 && player == null; i++) { yield return null; player = Object.FindFirstObjectByType<CutscenePlayer>(); }
            Assert.IsNotNull(player, "the cutscene scene has a player");
            yield return new WaitForSecondsRealtime(0.5f);
            player.Skip();
            // The skip plays a 0.25 s wipe first; batch-mode frames are short, so wait in real time.
            float end = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < end && SceneManager.GetActiveScene().name != GameFlow.Forest) yield return null;
            Assert.IsTrue(CutscenePlayer.Skipped, "the cutscene reports the skip");
            Assert.AreEqual(GameFlow.Forest, SceneManager.GetActiveScene().name, "skipping goes to Level 1");
        }
    }
}
