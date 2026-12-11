using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourShadows.Core
{
    // First scene of the game (brief 7.2). It does no gameplay work and hands over to the title screen.
    public class BootLoader : MonoBehaviour
    {
        void Start()
        {
            if (!string.IsNullOrEmpty(QaArgs.Scenario))
            {
                Debug.Log("[Boot] Four Shadows " + Application.version + "; QA scenario " + QaArgs.Scenario + " loads its own scenes");
                return;
            }
            Settings.ApplyDisplay(atBoot: true);
            Debug.Log("[Boot] Four Shadows " + Application.version + "; loading " + GameFlow.Title);
            SceneManager.LoadScene(GameFlow.Title);
        }
    }
}
