using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FourShadows.Combat;
using FourShadows.Core;
using FourShadows.Data;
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
    // Brief section 9, PlayMode: each ninja's jump height, the Giant clearing a 3-tile gap and a 2-tile step,
    // the Life-Swap flow end to end (slow motion, the next ninja at the checkpoint with invulnerability,
    // enemies reset), MISSION FAILED, pit recovery and checkpoint activation. Input comes from a scripted
    // source, never from devices.
    public class MechanicsPlayTests
    {
        readonly List<GameObject> spawned = new List<GameObject>();
        ScriptedInput input;
        static int blankScenes;

        [SetUp]
        public void SetUp()
        {
            input = new ScriptedInput();
            InputHub.Source = input;
            TimeController.ResetAll();
            QaArgs.Override = new[] { "-qa-seed", "7" };
            SquadManager.AutoRestart = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            QaArgs.Override = null;
            SquadManager.AutoRestart = true;
            SquadManager.ResetAttempts();
            TimeController.ResetAll();
            input.Held = default;
            // Leave the loaded level behind: switch to a blank scene and unload the others.
            var blank = SceneManager.CreateScene("MechBlank" + ++blankScenes);
            SceneManager.SetActiveScene(blank);
            var unload = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != blank && !s.name.StartsWith("InitTestScene")) unload.Add(s);
            }
            foreach (var s in unload) yield return SceneManager.UnloadSceneAsync(s);
        }

        GameObject Block(float xMin, float xMax, float yTop, float depth = 2f)
        {
            var go = new GameObject("Block") { layer = Layers.Ground };
            go.transform.position = new Vector2((xMin + xMax) * 0.5f, yTop - depth * 0.5f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(xMax - xMin, depth);
            spawned.Add(go);
            return go;
        }

        NinjaActor Ninja(string id, Vector2 at)
        {
            var a = NinjaActor.Create(id);
            spawned.Add(a.gameObject);
            a.Spawn(at, 0f);
            return a;
        }

        static IEnumerator Fixed(int steps)
        {
            for (int i = 0; i < steps; i++) yield return new WaitForFixedUpdate();
        }

        // ---- Jump heights (Balance v1) ----

        [UnityTest]
        public IEnumerator JumpHeight_MatchesBalance_ForEachNinja()
        {
            Block(-20f, 20f, 0f);
            foreach (var n in Balance.Values.ninjas)
            {
                var a = Ninja(n.id, new Vector2(0f, 0.02f));
                yield return Fixed(20);
                Assert.IsTrue(a.Controller.Grounded, n.id + " should stand on the block");
                float y0 = a.transform.position.y, peak = y0;
                input.Held = new InputFrame { jumpHeld = true };
                input.PressJump();
                for (int i = 0; i < 90; i++)
                {
                    yield return new WaitForFixedUpdate();
                    peak = Mathf.Max(peak, a.transform.position.y);
                }
                input.Held = default;
                Assert.AreEqual(n.jumpHeight, peak - y0, 0.12f, n.id + " jump height");
                Object.Destroy(a.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Sword_DoubleJump_AddsTwoAndAHalfUnits()
        {
            Block(-20f, 20f, 0f);
            var a = Ninja("sword", new Vector2(0f, 0.02f));
            yield return Fixed(20);
            input.Held = new InputFrame { jumpHeld = true };
            input.PressJump();
            float apex = 0f;
            for (int i = 0; i < 60; i++)
            {
                yield return new WaitForFixedUpdate();
                if (i > 5 && a.Controller.Velocity.y <= 0f) { apex = a.transform.position.y; break; }
            }
            input.PressJump();
            float peak = apex;
            bool used = false;
            for (int i = 0; i < 60; i++)
            {
                yield return new WaitForFixedUpdate();
                peak = Mathf.Max(peak, a.transform.position.y);
                used |= a.Controller.DoubleJumpUsed;   // resets on landing, so watch it in the air
            }
            Assert.IsTrue(used, "the second press was a double jump");
            Assert.AreEqual(2.5f, peak - apex, 0.15f, "double jump height");
        }

        // ---- D7: the Giant with no ability ----

        [UnityTest]
        public IEnumerator Giant_ClearsAThreeTileGap()
        {
            Block(-12f, 0f, 0f);
            Block(3f, 15f, 0f);
            var a = Ninja("giant", new Vector2(-8f, 0.02f));
            yield return Fixed(10);
            input.Held = new InputFrame { moveX = 1f, jumpHeld = true };
            bool jumped = false;
            for (int i = 0; i < 240; i++)
            {
                yield return new WaitForFixedUpdate();
                if (!jumped && a.transform.position.x >= -0.25f) { input.PressJump(); jumped = true; }
                if (a.transform.position.y < -1f) break;
            }
            input.Held = default;
            Assert.Greater(a.transform.position.x, 5f, "the Giant crossed the gap");
            Assert.Greater(a.transform.position.y, -0.1f, "the Giant did not fall");
        }

        [UnityTest]
        public IEnumerator Giant_ClimbsATwoTileStep()
        {
            Block(-12f, 3f, 0f);
            Block(3f, 15f, 2f, 4f);
            var a = Ninja("giant", new Vector2(-6f, 0.02f));
            yield return Fixed(10);
            input.Held = new InputFrame { moveX = 1f, jumpHeld = true };
            bool jumped = false;
            for (int i = 0; i < 240; i++)
            {
                yield return new WaitForFixedUpdate();
                if (!jumped && a.transform.position.x >= 1.2f) { input.PressJump(); jumped = true; }
            }
            input.Held = default;
            Assert.Greater(a.transform.position.x, 5f, "the Giant is past the step");
            Assert.AreEqual(2f, a.transform.position.y, 0.1f, "standing on top of the step");
        }

        // ---- Life-Swap (D2) in the Gym ----

        IEnumerator LoadGym()
        {
            SceneManager.LoadScene(GameFlow.Gym);
            for (int i = 0; i < 300 && (SquadManager.Active == null || LevelDirector.Instance == null); i++) yield return null;
            Assert.IsNotNull(SquadManager.Active, "the squad spawned");
            yield return Fixed(10);
        }

        [UnityTest]
        public IEnumerator LifeSwap_SlowMotion_NextNinjaAtStart_Invulnerable_EnemiesReset()
        {
            yield return LoadGym();
            var squad = SquadManager.Instance;
            Assert.AreEqual(7, squad.Seed, "-qa-seed fixes the seed");
            CollectionAssert.AreEqual(SquadOrder.Shuffle(7), squad.Order);
            var first = SquadManager.Active;
            Assert.AreEqual(squad.Order[0], first.Id);

            var enemy = LevelDirector.Instance.Enemies.First(e => e.Spec.id == "enemy_swordsman");
            enemy.Health.TakeDamage(DamageInfo.Simple(15f, null, DamageTags.Melee));
            Assert.AreEqual(25f, enemy.Health.current, 1e-3);
            // That hit started a hitstop (time scale 0); let it end so the slow motion is what we measure.
            // Batch-mode frames are far shorter than a frame at 60 fps, so wait in real time, not in frames.
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.IsFalse(TimeController.InHitstop);

            first.Health.Kill(DamageInfo.Simple(999f, null, DamageTags.Melee));
            yield return null;
            Assert.AreEqual(0.25f, Time.timeScale, 0.01f, "slow motion 0.25");
            Assert.AreEqual("FALLEN: " + SquadManager.DisplayName(first.Id), Hud.Instance.Banner.Current);

            yield return new WaitForSecondsRealtime(0.95f);
            var next = SquadManager.Active;
            Assert.AreEqual(squad.Order[1], next.Id, "the next ninja in the shuffled order");
            Assert.IsFalse(first.gameObject.activeSelf, "a fallen ninja is gone");
            Assert.AreEqual(next.Stats.hp, next.Health.current, "full HP");
            Assert.IsTrue(next.Health.IsInvulnerable, "1.5 s of invulnerability");
            Assert.Less(Vector2.Distance(next.transform.position, LevelDirector.Instance.playerStart), 0.6f, "at the level start: no checkpoint is lit");
            Assert.AreEqual(40f, enemy.Health.current, 1e-3, "enemies reset to their spawn state");
            Assert.AreEqual(1f, Time.timeScale, 0.01f);
            yield return new WaitForSecondsRealtime(1.6f);
            Assert.IsFalse(next.Health.IsInvulnerable, "the invulnerability ends after 1.5 s");
        }

        [UnityTest]
        public IEnumerator AllFourFallen_MissionFailed()
        {
            yield return LoadGym();
            var squad = SquadManager.Instance;
            for (int i = 0; i < 4; i++)
            {
                SquadManager.Active.Health.Kill(DamageInfo.Simple(999f, null, DamageTags.Melee));
                yield return new WaitForSecondsRealtime(1.0f);
            }
            Assert.IsTrue(squad.MissionFailed);
            Assert.AreEqual(4, squad.Fallen.Count);
            Assert.AreEqual("MISSION FAILED", Hud.Instance.Banner.Current);
        }

        [UnityTest]
        public IEnumerator Pit_CostsFifteenPercent_ReturnsToSafeGround()
        {
            yield return LoadGym();
            var a = SquadManager.Active;
            Vector2 safe = a.Pit.LastSafe;
            float hp = a.Health.current;
            a.Controller.Teleport(new Vector2(13.5f, 6f)); // above the three-tile pit of the design Gym (L0_gym columns 12 to 14)
            for (int i = 0; i < 240 && a.Pit.Falls == 0; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(1, a.Pit.Falls);
            Assert.AreEqual(hp - a.Health.max * 0.15f, a.Health.current, 0.01f, "D8: 15 % of max HP");
            Assert.Less(Vector2.Distance(a.transform.position, safe), 0.5f, "back on the last safe ground");
            Assert.IsTrue(a.Health.IsInvulnerable, "0.5 s of invulnerability");
        }

        [UnityTest]
        public IEnumerator Checkpoint_Lights_AndBecomesTheRespawnPoint()
        {
            yield return LoadGym();
            var director = LevelDirector.Instance;
            Assert.AreEqual(3, director.Checkpoints.Length);
            var c1 = director.Checkpoints[0];
            Assert.IsFalse(c1.Lit);
            SquadManager.Active.Controller.Teleport(c1.RespawnPoint + Vector2.up * 0.1f);
            yield return Fixed(5);
            Assert.IsTrue(c1.Lit);
            Assert.AreSame(c1, director.LastLit);
            Assert.AreEqual("CHECKPOINT", Hud.Instance.Banner.Current);
            float hpBefore = SquadManager.Active.Health.current;
            Assert.AreEqual(SquadManager.Active.Health.max, hpBefore, "checkpoints do not heal (nothing to heal here)");

            SquadManager.Active.Health.Kill(DamageInfo.Simple(999f, null, DamageTags.Melee));
            yield return new WaitForSecondsRealtime(1.0f);
            Assert.Less(Vector2.Distance(SquadManager.Active.transform.position, c1.RespawnPoint), 0.6f, "respawn at the lit checkpoint");
        }

        // ---- D16: Down + Jump drops through a one-way platform ----

        // Uses the one-way tilemap the LevelBuilder made for the Gym (composite collider with a
        // PlatformEffector2D), so it checks the platforms the player meets, not a test copy of them.
        [UnityTest]
        public IEnumerator DownAndJump_DropsThroughAOneWayPlatform()
        {
            yield return LoadGym();
            var oneWay = Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsSortMode.None)
                .FirstOrDefault(t => t.gameObject.layer == Layers.OneWay);
            Assert.IsNotNull(oneWay, "the Gym has a one-way tilemap");
            var solid = Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsSortMode.None)
                .Where(t => t.gameObject.layer == Layers.Ground).ToArray();

            // A one-way tile with three free cells above it, so the ninja can stand on it.
            Vector3Int cell = default;
            bool found = false;
            foreach (var c in oneWay.cellBounds.allPositionsWithin)
            {
                if (!oneWay.HasTile(c)) continue;
                bool free = true;
                for (int dy = 1; dy <= 3 && free; dy++)
                {
                    var up = c + new Vector3Int(0, dy, 0);
                    free = !oneWay.HasTile(up) && solid.All(s => !s.HasTile(up));
                }
                if (free) { cell = c; found = true; break; }
            }
            Assert.IsTrue(found, "a one-way tile with room above it");

            var a = SquadManager.Active;
            float top = oneWay.CellToWorld(cell).y + oneWay.cellSize.y;
            a.Controller.Teleport(new Vector2(oneWay.CellToWorld(cell).x + 0.5f, top + 0.5f));
            yield return Fixed(40);
            Assert.IsTrue(a.Controller.Grounded, "standing on the one-way platform");
            Assert.AreEqual(Layers.OneWay, a.Controller.GroundCollider.gameObject.layer);

            // Down alone does nothing.
            input.Held = new InputFrame { down = true };
            yield return Fixed(20);
            Assert.AreEqual(top, a.transform.position.y, 0.15f, "Down alone keeps the ninja on the platform");

            // Down + Jump: through the platform, not up.
            input.Held = new InputFrame { down = true, jumpHeld = true };
            input.PressJump();
            float highest = a.transform.position.y;
            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForFixedUpdate();
                highest = Mathf.Max(highest, a.transform.position.y);
            }
            input.Held = default;
            Assert.Less(highest, top + 0.3f, "no jump");
            Assert.Less(a.transform.position.y, top - 0.6f, "the ninja dropped through the platform");
        }
    }
}
