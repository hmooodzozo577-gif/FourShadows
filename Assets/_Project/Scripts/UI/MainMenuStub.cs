using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FourShadows.UI
{
    // Main menu (brief B7): Play (opening cutscene, then Level 1), Settings (overlay), Credits and Quit.
    // Play is selected on open, so the menu works with keyboard and gamepad as well as the mouse.
    // (The class keeps its M0 name so the generated MainMenu scene keeps its script reference.)
    public class MainMenuStub : MonoBehaviour
    {
        [SerializeField] Button playButton;
        [SerializeField] Button settingsButton;
        [SerializeField] Button creditsButton;
        [SerializeField] Button quitButton;
        [SerializeField] TMP_Text banner;

        void Start()
        {
            Core.TimeController.ResetAll();
            Audio.AudioManager.PlayMusic("mus_title"); Audio.AudioManager.PlayAmbience("amb_title_wind");
            Bind(playButton, () => { Debug.Log("[MainMenu] Play"); UnityEngine.SceneManagement.SceneManager.LoadScene(Core.GameFlow.CutsceneOpening); });
            Bind(settingsButton, OpenSettings);
            Bind(creditsButton, () => { Debug.Log("[MainMenu] Credits"); UnityEngine.SceneManagement.SceneManager.LoadScene(Core.GameFlow.Credits); });
            Bind(quitButton, Quit);
            if (banner != null) Loc.ApplyRaw(banner, "");

            if (EventSystem.current != null && playButton != null)
            {
                EventSystem.current.SetSelectedGameObject(playButton.gameObject);
            }
        }

        void Bind(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null && button.GetComponent<SelectSound>() == null) button.gameObject.AddComponent<SelectSound>();
            if (button == null)
            {
                Debug.LogError("[MainMenu] A menu button is not assigned.");
                return;
            }

            button.onClick.AddListener(action);
        }

        void OpenSettings()
        {
            Debug.Log("[MainMenu] Settings");
            var canvas = playButton != null ? playButton.GetComponentInParent<Canvas>() : FindFirstObjectByType<Canvas>();
            SettingsPanel.Open(canvas.transform, () =>
            {
                if (EventSystem.current != null && settingsButton != null) EventSystem.current.SetSelectedGameObject(settingsButton.gameObject);
            });
        }

        void Show(string message)
        {
            if (banner != null) Loc.Apply(banner, message);
            Debug.Log("[MainMenu] " + message);
        }

        static void Quit()
        {
            Debug.Log("[MainMenu] Quit");
            Application.Quit();
        }
    }
}
