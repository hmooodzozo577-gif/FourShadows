using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FourShadows.Core;
using FourShadows.Ninja;
using FourShadows.Player;
using FourShadows.VFX;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FourShadows.Tests
{
    // M3: the effect pool (one-shots reuse instances and stay bounded; loops get their own scene instance),
    // tints, and the parallax layers moving by their meta factors under a moving camera.
    public class VfxAndBackdropPlayTests
    {
        static int blankScenes;

        [SetUp]
        public void SetUp()
        {
            InputHub.Source = new ScriptedInput();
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
            Vfx.ResetPools();
            var blank = SceneManager.CreateScene("VfxBlank" + ++blankScenes);
            SceneManager.SetActiveScene(blank);
            var unload = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != blank && !s.name.StartsWith("InitTestScene")) unload.Add(s);
            }
            foreach (var s in unload) yield return SceneManager.UnloadSceneAsync(s);
        }

        [UnityTest]
        public IEnumerator OneShots_ArePooledAndBounded_LoopsAreSceneInstances()
        {
            Vfx.ResetPools();
            for (int i = 0; i < 30; i++) Assert.IsNotNull(Vfx.Play("vfx_hit_spark", new Vector2(i, 0f)));
            Assert.LessOrEqual(Vfx.PooledCount("vfx_hit_spark"), 12, "the pool stops growing at 12 instances");
            yield return new WaitForSeconds(0.5f);
            var again = Vfx.Play("vfx_hit_spark", Vector2.zero);
            Assert.LessOrEqual(Vfx.PooledCount("vfx_hit_spark"), 12, "a finished instance is reused");
            Assert.IsTrue(again.isPlaying);

            var flame = Vfx.Play("vfx_lantern_flame", new Vector2(3f, 1f));
            Assert.IsNotNull(flame);
            Assert.IsNull(flame.transform.parent, "a loop is not parented to the pool");
            Assert.AreEqual(SceneManager.GetActiveScene(), flame.gameObject.scene, "a loop unloads with its scene");
            Assert.AreEqual(0, Vfx.PooledCount("vfx_lantern_flame"));
            Object.Destroy(flame.gameObject);
        }

        [UnityTest]
        public IEnumerator Tint_ColoursNeutralEffects_Only_AndIsClearedOnReuse()
        {
            Vfx.ResetPools();
            // vfx_dash_trail is flagged ownerTint in the design VFX package (P4); the slash keeps its own blue.
            var spark = Vfx.Play("vfx_dash_trail", Vector2.zero, 1, Color.red);
            Assert.AreEqual(Color.red, spark.main.startColor.color, "the owner-tinted trail takes the tint");
            var slash = Vfx.Play("vfx_slash_sword", Vector2.zero, 1, Color.red);
            Assert.AreEqual(Color.white, slash.main.startColor.color, "the coloured slash ignores the tint");
            yield return new WaitForSeconds(0.5f);
            var plain = Vfx.Play("vfx_dash_trail", Vector2.zero);
            Assert.AreSame(spark, plain, "the finished instance is reused");
            Assert.AreEqual(Color.white, plain.main.startColor.color, "no tint left over from the last use");

            var left = Vfx.Play("vfx_slash_sword", Vector2.zero, -1);
            Assert.AreEqual(180f, left.transform.eulerAngles.y, 0.01f, "facing left mirrors the effect");
            Assert.AreEqual(1f, left.GetComponent<ParticleSystemRenderer>().flip.x, "and flips its sprites");
        }

        [UnityTest]
        public IEnumerator ParallaxLayers_MoveByTheirFactors()
        {
            SceneManager.LoadScene(GameFlow.Forest);
            for (int i = 0; i < 300 && SquadManager.Active == null; i++) yield return null;
            var backdrop = Object.FindFirstObjectByType<ParallaxBackdrop>();
            Assert.IsNotNull(backdrop, "Level 1 has a parallax backdrop");
            // The layers of the design level meta (P1 L1_forest parallax: sky, far, mid, near and foreground).
            Assert.AreEqual(5, backdrop.LayerCount, "the five parallax layers of the design level meta");

            var rig = Camera.main.GetComponent<FourShadows.Cameras.CameraRig>();
            rig.enabled = false;   // hold the camera still, then move it by hand
            var cam = Camera.main.transform;
            yield return null;
            var before = Enumerable.Range(0, backdrop.LayerCount).Select(backdrop.LayerX).ToArray();
            cam.position += new Vector3(10f, 0f, 0f);
            yield return null;
            for (int i = 0; i < backdrop.LayerCount; i++)
            {
                float moved = backdrop.LayerX(i) - before[i];
                Assert.AreEqual(10f * (1f - backdrop.LayerFactor(i)), moved, 0.01f, $"layer {i} (factor {backdrop.LayerFactor(i)})");
            }
            Assert.Greater(Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Count(p => p.name == "vfx_amb_leaves"), 0,
                "the ambient leaves run on the level camera");
        }
    }
}
