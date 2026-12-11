using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using FourShadows.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FourShadows.QA
{
    // QA hooks (brief 7.3): runs a scripted scenario chosen with -qa-scenario <name>, takes screenshots with
    // F12 (development builds, or any build started with -qa-f12 or a scenario), and logs FPS and frame
    // times to CSV for the length of a scenario. Output goes to -qa-out <folder>, or QA/ next to the game.
    // Every step is logged with a "[QA]" prefix in Player.log. A scenario ends the game with exit code 0
    // when it passes and 1 when a check fails.
    public class QaDirector : MonoBehaviour
    {
        public static QaDirector Instance { get; private set; }
        public static string OutDir { get; private set; }

        readonly List<(string file, string caption)> shots = new List<(string, string)>();
        readonly List<string> failures = new List<string>();
        FpsLogger fps;
        bool f12;

        public FpsLogger Fps => fps;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (Application.isEditor) return;   // tests drive the Editor; QA drives builds
            bool scenario = !string.IsNullOrEmpty(QaArgs.Scenario);
            bool wantF12 = Debug.isDebugBuild || QaArgs.Has("-qa-f12") || scenario;
            if (!scenario && !wantF12) return;
            var go = new GameObject("QaDirector");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<QaDirector>();
            Instance.f12 = wantF12;
            OutDir = QaArgs.Value("-qa-out");
            if (string.IsNullOrEmpty(OutDir))
                OutDir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "QA");
            Directory.CreateDirectory(OutDir);
            Debug.Log($"[QA] output folder {OutDir}; scenario {(scenario ? QaArgs.Scenario : "none")}");
        }

        void Start()
        {
            string name = QaArgs.Scenario;
            if (string.IsNullOrEmpty(name)) return;
            if (!QaScenarios.All.TryGetValue(name, out var scenario))
            {
                Debug.LogWarning($"[QA] unknown scenario '{name}'. Known: {string.Join(", ", QaScenarios.All.Keys)}");
                Application.Quit(2);
                return;
            }
            StartCoroutine(Run(name, scenario));
        }

        IEnumerator Run(string name, Func<QaDirector, IEnumerator> scenario)
        {
            Debug.Log($"[QA] scenario {name} starts");
            float t0 = Time.realtimeSinceStartup;
            yield return Safe(scenario(this));
            StopFps(name);
            WriteShotList();
            float secs = Time.realtimeSinceStartup - t0;
            if (failures.Count == 0) Debug.Log($"[QA] scenario {name} PASSED in {secs:0.0} s, {shots.Count} screenshots");
            else Debug.Log($"[QA] scenario {name} FAILED in {secs:0.0} s: {string.Join(" | ", failures)}");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit(failures.Count == 0 ? 0 : 1);
        }

        // Steps the scenario and every nested IEnumerator by hand, so an exception anywhere ends the
        // scenario as a failure (and the game quits) instead of silently stopping the coroutine.
        IEnumerator Safe(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                bool more;
                object current = null;
                try
                {
                    more = top.MoveNext();
                    if (more) current = top.Current;
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    Check(false, "exception: " + ex.GetType().Name + ": " + ex.Message);
                    yield break;
                }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }

        void Update()
        {
            if (f12 && Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame)
                StartCoroutine(Capture("F12_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), "F12 screenshot"));
        }

        // ---- services for scenarios ----

        public void Check(bool ok, string what)
        {
            if (ok) Debug.Log($"[QA] check passed: {what}");
            else { failures.Add(what); Debug.Log($"[QA] check FAILED: {what}"); }
        }

        public bool Failed => failures.Count > 0;

        // Waits for the end of the frame, then saves the screen as a PNG in the output folder.
        public IEnumerator Capture(string file, string caption)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            string path = Path.Combine(OutDir, file + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log($"[QA] screenshot {file}.png {tex.width}x{tex.height}: {caption}");
            Destroy(tex);
            shots.Add((file + ".png", caption));
        }

        public void StartFps(string label)
        {
            if (fps == null) fps = gameObject.AddComponent<FpsLogger>();
            fps.Begin(label);
        }

        public void StopFps(string label)
        {
            if (fps == null || !fps.Running) return;
            fps.End(Path.Combine(OutDir, "perf_" + label));
        }

        public static IEnumerator LoadScene(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            for (int i = 0; i < 600 && SceneManager.GetActiveScene().name != scene; i++) yield return null;
            if (SceneManager.GetActiveScene().name != scene) throw new InvalidOperationException("scene " + scene + " did not load");
            yield return null;
        }

        void WriteShotList()
        {
            if (shots.Count == 0) return;
            var lines = new List<string> { "file,caption" };
            foreach (var (file, caption) in shots) lines.Add(file + ",\"" + caption.Replace("\"", "'") + "\"");
            File.WriteAllLines(Path.Combine(OutDir, "shots.csv"), lines);
        }
    }
}
