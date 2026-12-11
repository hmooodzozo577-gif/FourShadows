using FourShadows.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FourShadows.Player
{
    // One frame of player intent. The human input reader, PlayMode tests and the QA autopilot all
    // produce these, so the controller and the kits never read devices directly.
    public struct InputFrame
    {
        public float moveX;
        public bool down;
        public bool jumpPressed, jumpHeld;
        public bool attackPressed, attackHeld;
        public bool specialPressed, specialHeld;
        public bool reloadPressed;
        public bool pausePressed;
    }

    public interface IInputSource
    {
        InputFrame Read();
    }

    // Reads the D16 actions from the project's input asset (Resources/FourShadowsControls).
    public class HumanInput : IInputSource
    {
        readonly InputAction move, jump, attack, special, reload, pause;

        public HumanInput(InputActionAsset asset)
        {
            var map = asset.FindActionMap("Gameplay", true);
            move = map.FindAction("Move", true);
            jump = map.FindAction("Jump", true);
            attack = map.FindAction("Attack", true);
            special = map.FindAction("Special", true);
            reload = map.FindAction("Reload", true);
            pause = map.FindAction("Pause", true);
            map.Enable();
        }

        public InputFrame Read()
        {
            var m = move.ReadValue<Vector2>();
            return new InputFrame
            {
                moveX = Mathf.Abs(m.x) > 0.25f ? Mathf.Sign(m.x) * Mathf.Min(1f, Mathf.Abs(m.x) * 1.3f) : 0f,
                down = m.y < -0.5f,
                jumpPressed = jump.WasPressedThisFrame(),
                jumpHeld = jump.IsPressed(),
                attackPressed = attack.WasPressedThisFrame(),
                attackHeld = attack.IsPressed(),
                specialPressed = special.WasPressedThisFrame(),
                specialHeld = special.IsPressed(),
                reloadPressed = reload.WasPressedThisFrame(),
                pausePressed = pause.WasPressedThisFrame(),
            };
        }

        // Whether the last device used was a gamepad, for prompts and glyphs.
        public static bool UsingGamepad
        {
            get
            {
                var pad = Gamepad.current;
                var kb = Keyboard.current;
                if (pad == null) return false;
                if (kb == null) return true;
                return pad.lastUpdateTime > kb.lastUpdateTime;
            }
        }
    }

    // A scripted source for tests and the QA autopilot. Pressed flags last one read (one Update).
    public class ScriptedInput : IInputSource
    {
        public InputFrame Held;
        bool jumpQueued, attackQueued, specialQueued, reloadQueued;

        public void PressJump() => jumpQueued = true;
        public void PressAttack() => attackQueued = true;
        public void PressSpecial() => specialQueued = true;
        public void PressReload() => reloadQueued = true;

        public InputFrame Read()
        {
            var f = Held;
            f.jumpPressed = jumpQueued;
            f.attackPressed = attackQueued;
            f.specialPressed = specialQueued;
            f.reloadPressed = reloadQueued;
            jumpQueued = attackQueued = specialQueued = reloadQueued = false;
            return f;
        }
    }

    // Holds the current input source and samples it once per rendered frame. Presses are latched until
    // the next physics step reads them, so a press is never lost between FixedUpdates.
    // It updates before every other script, so a press is seen in the frame it happens. Without a fixed
    // order, the Esc that closed Settings could reach LevelMenus one frame late and also resume the game
    // (BUG-021, found by the manual test run).
    [DefaultExecutionOrder(-1000)]
    public class InputHub : MonoBehaviour
    {
        static InputHub instance;
        IInputSource source;
        InputFrame latched;
        bool fixedConsumed = true;

        public static IInputSource Source
        {
            get => Get().source;
            set => Get().source = value;
        }

        public static InputFrame Current => Get().latched;

        static InputHub Get()
        {
            if (instance != null) return instance;
            var go = new GameObject("InputHub");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<InputHub>();
            var asset = Resources.Load<InputActionAsset>("FourShadowsControls");
            if (asset != null) instance.source = new HumanInput(asset);
            return instance;
        }

        public static void EnsureExists() => Get();

        void Update()
        {
            if (source == null) return;
            var f = source.Read();
            if (!fixedConsumed)
            {
                // Keep presses that the physics step has not seen yet.
                f.jumpPressed |= latched.jumpPressed;
                f.attackPressed |= latched.attackPressed;
                f.specialPressed |= latched.specialPressed;
                f.reloadPressed |= latched.reloadPressed;
                f.pausePressed |= latched.pausePressed;
            }
            latched = f;
            fixedConsumed = false;
        }

        // Called by the active ninja at the end of its physics step: presses have been handled.
        public static void ConsumePresses()
        {
            var hub = Get();
            hub.latched.jumpPressed = hub.latched.attackPressed = hub.latched.specialPressed = false;
            hub.latched.reloadPressed = false;
            hub.fixedConsumed = true;
        }

        // Pause is read on rendered frames (it must work while time is stopped).
        public static bool TakePause()
        {
            var hub = Get();
            bool p = hub.latched.pausePressed;
            hub.latched.pausePressed = false;
            return p;
        }
    }
}
