using System.Linq;
using FourShadows.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

namespace FourShadows.Tests
{
    // Every control from decision D16 is bound in FourShadowsControls.inputactions.
    public class InputActionsTests
    {
        InputActionMap gameplay;

        [OneTimeSetUp]
        public void Load()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ProjectSetup.InputAssetPath);
            Assert.IsNotNull(asset, "input actions asset missing");
            gameplay = asset.FindActionMap("Gameplay", throwIfNotFound: true);
        }

        [TestCase("Move", "<Keyboard>/a", "<Keyboard>/d", "<Keyboard>/leftArrow", "<Keyboard>/rightArrow",
            "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/leftStick")]
        [TestCase("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth")]
        [TestCase("Attack", "<Keyboard>/j", "<Mouse>/leftButton", "<Gamepad>/buttonWest")]
        [TestCase("Special", "<Keyboard>/k", "<Mouse>/rightButton", "<Gamepad>/buttonNorth", "<Gamepad>/rightShoulder")]
        [TestCase("Reload", "<Keyboard>/r", "<Gamepad>/buttonEast")]
        [TestCase("Pause", "<Keyboard>/escape", "<Gamepad>/start")]
        public void Action_HasEveryD16Binding(string actionName, params string[] paths)
        {
            var action = gameplay.FindAction(actionName, throwIfNotFound: true);
            var bound = action.bindings.Select(b => b.path).ToArray();
            foreach (var p in paths) CollectionAssert.Contains(bound, p, actionName + " lacks " + p);
        }
    }
}
