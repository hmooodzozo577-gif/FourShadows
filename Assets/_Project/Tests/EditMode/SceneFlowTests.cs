using System.IO;
using System.Linq;
using FourShadows.Core;
using FourShadows.EditorTools;
using FourShadows.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FourShadows.Tests
{
    // The M0 flow Boot -> Title -> MainMenu (brief 7.2) as FSMenu.BuildEverything generates it.
    // Each scene is opened additively, checked and closed again; nothing is rebuilt here.
    public class SceneFlowTests
    {
        [Test]
        public void BuildSettings_StartWithBootTitleMainMenu_InOrder()
        {
            var scenes = EditorBuildSettings.scenes;
            CollectionAssert.AreEqual(
                new[] { GameFlow.Boot, GameFlow.Title, GameFlow.MainMenu }.Select(FSMenu.ScenePath),
                scenes.Take(3).Select(s => s.path));
            Assert.IsTrue(scenes.Any(s => s.path == FSMenu.ScenePath(GameFlow.Gym)), "The Gym (L0) is in the build");
            Assert.IsTrue(scenes.All(s => s.enabled));
            foreach (var s in scenes) Assert.IsTrue(File.Exists(Path.Combine(BalanceImporter.ProjectRoot(), s.path)), s.path);
        }

        [Test]
        public void Boot_HasBootLoaderAndCamera()
        {
            WithScene(GameFlow.Boot, scene =>
            {
                Assert.AreEqual(1, Find<BootLoader>(scene).Length);
                AssertCamera(scene);
            });
        }

        [Test]
        public void Title_HasLogoPromptAndListener()
        {
            WithScene(GameFlow.Title, scene =>
            {
                Assert.AreEqual(1, Find<TitleScreen>(scene).Length);
                var texts = Find<TextMeshProUGUI>(scene).Select(t => t.text).ToArray();
                // The logo is the design package's image (logo_light), or the title in text when it is missing.
                var logoImage = Find<Image>(scene).FirstOrDefault(i => i.name == "Logo");
                Assert.IsTrue(texts.Contains("FOUR SHADOWS") || (logoImage != null && logoImage.sprite != null), "title logo");
                CollectionAssert.Contains(texts, "Press any key");
                AssertCamera(scene);
            });
        }

        [Test]
        public void MainMenu_HasFourButtons_KeyboardReady()
        {
            WithScene(GameFlow.MainMenu, scene =>
            {
                var menu = Find<MainMenuStub>(scene).Single();
                var so = new SerializedObject(menu);
                foreach (var field in new[] { "playButton", "settingsButton", "creditsButton", "quitButton", "banner" })
                {
                    Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, field + " is not assigned");
                }

                var buttons = Find<Button>(scene).Select(b => b.name).ToArray();
                CollectionAssert.AreEquivalent(new[] { "PlayButton", "SettingsButton", "CreditsButton", "QuitButton" }, buttons);

                var events = Find<EventSystem>(scene).Single();
                Assert.IsNotNull(events.GetComponent<InputSystemUIInputModule>(), "UI must use the Input System module");
                Assert.AreEqual("PlayButton", events.firstSelectedGameObject.name);

                var play = Find<Button>(scene).Single(b => b.name == "PlayButton");
                Assert.AreEqual(Navigation.Mode.Explicit, play.navigation.mode);
                Assert.AreEqual("SettingsButton", play.navigation.selectOnDown.name);
                Assert.AreEqual("QuitButton", play.navigation.selectOnUp.name);
            });
        }

        [Test]
        public void Scenes_UseTextMeshPro_NotLegacyText()
        {
            foreach (var name in new[] { GameFlow.Boot, GameFlow.Title, GameFlow.MainMenu })
            {
                WithScene(name, scene =>
                {
                    Assert.AreEqual(0, Find<Text>(scene).Length, name + " uses legacy Text (it ships a system font)");
                    foreach (var t in Find<TextMeshProUGUI>(scene))
                    {
                        // Design fonts (brief B7), all TextMeshPro assets built by FontImporter.
                        Assert.IsNotNull(t.font, name + "/" + t.name);
                        CollectionAssert.Contains(new[] { "BebasNeue SDF", "Inter SDF", "Inter Bold SDF", "LiberationSans SDF" }, t.font.name, name + "/" + t.name);
                    }
                });
            }
        }

        static void AssertCamera(Scene scene)
        {
            var cam = Find<Camera>(scene).Single();
            Assert.IsTrue(cam.orthographic);
            Assert.AreEqual(6f, cam.orthographicSize, 1e-4f, "brief B1: orthographic size 6");
        }

        static T[] Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(true)).ToArray();

        static void WithScene(string name, System.Action<Scene> check)
        {
            var scene = EditorSceneManager.OpenScene(FSMenu.ScenePath(name), OpenSceneMode.Additive);
            try { check(scene); }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
