using System.Collections;
using FourShadows.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FourShadows.Tests
{
    // Plays the M0 flow with simulated devices from the Input System test fixture, so the checks do not
    // depend on the desktop: Boot opens Title, any button on the Title opens the main menu, and the
    // menu opens with Play selected for keyboard and gamepad players.
    public class SceneFlowPlayTests : InputTestFixture
    {
        const float TimeoutSeconds = 3f;
        static int blankScenes;

        // Unloads the test's scenes while this test's input state is still in place. The fixture resets
        // the Input System after each test (UnityTearDown runs before that TearDown); a TitleScreen left
        // loaded into the next test would otherwise dispose its listener against the reset state.
        [UnityTearDown]
        public IEnumerator UnloadTestScenes()
        {
            var blank = SceneManager.CreateScene("TestBlank" + ++blankScenes);
            SceneManager.SetActiveScene(blank);
            var loaded = new System.Collections.Generic.List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene != blank && scene.isLoaded && !scene.name.StartsWith("InitTestScene")) loaded.Add(scene);
            }
            foreach (var scene in loaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator Boot_OpensTitle()
        {
            SceneManager.LoadScene(GameFlow.Boot);
            yield return WaitForScene(GameFlow.Title);
            Assert.AreEqual(GameFlow.Title, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Title_KeyboardKey_OpensMainMenu()
        {
            yield return OpenTitle();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            PressAndRelease(keyboard.spaceKey);
            yield return WaitForScene(GameFlow.MainMenu);
            Assert.AreEqual(GameFlow.MainMenu, SceneManager.GetActiveScene().name);
        }

        // A tap pressed and released inside one input update must still count.
        [UnityTest]
        public IEnumerator Title_TapWithinOneUpdate_OpensMainMenu()
        {
            yield return OpenTitle();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Press(keyboard.enterKey, queueEventOnly: true);
            Release(keyboard.enterKey, queueEventOnly: true);
            InputSystem.Update();
            yield return WaitForScene(GameFlow.MainMenu);
            Assert.AreEqual(GameFlow.MainMenu, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Title_GamepadButton_OpensMainMenu()
        {
            yield return OpenTitle();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            PressAndRelease(gamepad.buttonSouth);
            yield return WaitForScene(GameFlow.MainMenu);
            Assert.AreEqual(GameFlow.MainMenu, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Title_MouseClick_OpensMainMenu()
        {
            yield return OpenTitle();
            var mouse = InputSystem.AddDevice<Mouse>();
            PressAndRelease(mouse.leftButton);
            yield return WaitForScene(GameFlow.MainMenu);
            Assert.AreEqual(GameFlow.MainMenu, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Title_WithoutInput_Stays()
        {
            yield return OpenTitle();
            InputSystem.AddDevice<Keyboard>();
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(GameFlow.Title, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator MainMenu_OpensWithPlaySelected()
        {
            SceneManager.LoadScene(GameFlow.MainMenu);
            yield return WaitForScene(GameFlow.MainMenu);
            yield return null;
            yield return null;
            Assert.IsNotNull(EventSystem.current, "no EventSystem in the menu");
            Assert.IsNotNull(EventSystem.current.currentSelectedGameObject, "nothing selected");
            Assert.AreEqual("PlayButton", EventSystem.current.currentSelectedGameObject.name);
        }

        IEnumerator OpenTitle()
        {
            SceneManager.LoadScene(GameFlow.Title);
            yield return WaitForScene(GameFlow.Title);
            yield return null; // let TitleScreen.OnEnable install its listener
        }

        static IEnumerator WaitForScene(string name)
        {
            float end = Time.realtimeSinceStartup + TimeoutSeconds;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < end) yield return null;
        }
    }
}
