using System;
using FourShadows.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;

namespace FourShadows.UI
{
    // Title screen (brief B7): "Press any key" opens the main menu.
    // Listens to InputSystem.onAnyButtonPress, which sees every button on every device (keyboard keys,
    // mouse buttons, gamepad buttons) from the input events themselves, so a tap that is pressed and
    // released inside one frame still counts.
    public class TitleScreen : MonoBehaviour
    {
        IDisposable listener;
        bool leaving;

        void OnEnable()
        {
            leaving = false;
            listener = InputSystem.onAnyButtonPress.CallOnce(OnAnyButton);
            Audio.AudioManager.PlayMusic("mus_title");
            Audio.AudioManager.PlayAmbience("amb_title_wind");
        }

        void OnDisable()
        {
            // The listener is global: drop it with the scene so it cannot fire from another screen.
            listener?.Dispose();
            listener = null;
        }

        void OnAnyButton(InputControl control)
        {
            if (leaving) return;
            leaving = true;
            Debug.Log("[Title] " + control.path + " pressed; loading " + GameFlow.MainMenu);
            SceneManager.LoadScene(GameFlow.MainMenu);
        }
    }
}
