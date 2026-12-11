using UnityEngine;

namespace FourShadows.Core
{
    // The one place that sets Time.timeScale. It combines three requests in priority order:
    // pause (0), hitstop (0 for a few real-time hundredths of a second, brief "Feel") and the Life-Swap
    // slow motion (D2: time scale 0.25 for 0.8 s of real time). All timers run on unscaled time.
    public class TimeController : MonoBehaviour
    {
        static TimeController instance;
        static bool paused;
        static float hitstopUntil;
        static float slowUntil;
        static float slowScale = 1f;

        public static bool Paused => paused;
        public static bool InHitstop => Time.unscaledTime < hitstopUntil;
        public static bool InSlowMotion => Time.unscaledTime < slowUntil;

        public static void SetPaused(bool value)
        {
            paused = value;
            Apply();
        }

        // Freezes gameplay for the given real-time seconds. Overlapping requests keep the longer end.
        public static void Hitstop(float seconds)
        {
            if (seconds <= 0f) return;
            Ensure();
            hitstopUntil = Mathf.Max(hitstopUntil, Time.unscaledTime + seconds);
            Apply();
        }

        public static void SlowMotion(float scale, float realSeconds)
        {
            Ensure();
            slowScale = scale;
            slowUntil = Time.unscaledTime + realSeconds;
            Apply();
        }

        // Clears every request, e.g. when a scene loads.
        public static void ResetAll()
        {
            paused = false;
            hitstopUntil = 0f;
            slowUntil = 0f;
            slowScale = 1f;
            Time.timeScale = 1f;
        }

        public static float CurrentScale()
        {
            if (paused) return 0f;
            if (Time.unscaledTime < hitstopUntil) return 0f;
            if (Time.unscaledTime < slowUntil) return slowScale;
            return 1f;
        }

        // Only in play: in the Editor outside play mode (EditMode tests) time is left alone.
        static void Apply()
        {
            if (Application.isPlaying) Time.timeScale = CurrentScale();
        }

        static void Ensure()
        {
            if (instance != null || !Application.isPlaying) return;
            var go = new GameObject("TimeController");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<TimeController>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            ResetAll();
            Ensure();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => ResetAll();
        }

        void Update() => Apply();
    }
}
