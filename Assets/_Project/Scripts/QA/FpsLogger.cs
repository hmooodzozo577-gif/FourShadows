using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace FourShadows.QA
{
    // Records every rendered frame's real duration while running and writes two files (brief 9 Performance):
    //   <path>.csv          frame, time_s, frame_ms, fps, scene, mono_mb
    //   <path>_summary.txt  average FPS, 1 % low, worst frame time, memory and this PC's specs
    // "1 % low" is the average FPS of the slowest 1 % of frames. The first second after Begin is skipped
    // (scene load spikes), and the count of skipped frames is written in the summary.
    public class FpsLogger : MonoBehaviour
    {
        readonly List<(float t, float ms, string scene, float monoMb)> frames = new List<(float, float, string, float)>();
        float started;
        string label;
        int skipped;

        public bool Running { get; private set; }

        public void Begin(string what)
        {
            frames.Clear();
            label = what;
            started = Time.realtimeSinceStartup;
            skipped = 0;
            Running = true;
            Debug.Log($"[QA] FPS logging starts: {what}");
        }

        void Update()
        {
            if (!Running) return;
            float t = Time.realtimeSinceStartup - started;
            if (t < 1f) { skipped++; return; }
            frames.Add((t, Time.unscaledDeltaTime * 1000f, SceneManager.GetActiveScene().name,
                Profiler.GetMonoUsedSizeLong() / 1048576f));
        }

        public string End(string pathWithoutExtension)
        {
            Running = false;
            var ci = CultureInfo.InvariantCulture;
            var csv = new StringBuilder("frame,time_s,frame_ms,fps,scene,mono_mb\n");
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                csv.Append(i).Append(',').Append(f.t.ToString("0.000", ci)).Append(',')
                   .Append(f.ms.ToString("0.000", ci)).Append(',').Append((1000f / Mathf.Max(f.ms, 0.001f)).ToString("0.0", ci))
                   .Append(',').Append(f.scene).Append(',').Append(f.monoMb.ToString("0.0", ci)).Append('\n');
            }
            File.WriteAllText(pathWithoutExtension + ".csv", csv.ToString());

            string summary = Summary(ci);
            File.WriteAllText(pathWithoutExtension + "_summary.txt", summary);
            Debug.Log("[QA] FPS summary\n" + summary);
            return summary;
        }

        string Summary(CultureInfo ci)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Four Shadows performance log: {label}");
            sb.AppendLine($"date: {DateTime.Now:yyyy-MM-dd HH:mm:ss zzz}");
            sb.AppendLine($"build: {Application.version}, Unity {Application.unityVersion}, development build: {Debug.isDebugBuild}");
            sb.AppendLine($"resolution: {Screen.width}x{Screen.height}, fullscreen: {Screen.fullScreenMode}, vSync count: {QualitySettings.vSyncCount}, target frame rate: {Application.targetFrameRate}");
            sb.AppendLine($"CPU: {SystemInfo.processorType} ({SystemInfo.processorCount} threads)");
            sb.AppendLine($"GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB, {SystemInfo.graphicsDeviceType})");
            sb.AppendLine($"RAM: {SystemInfo.systemMemorySize} MB, OS: {SystemInfo.operatingSystem}");
            if (frames.Count == 0) { sb.AppendLine("no frames recorded"); return sb.ToString(); }
            var ms = frames.Select(f => f.ms).ToList();
            float total = ms.Sum();
            float avgFps = frames.Count / (total / 1000f);
            var worst = ms.OrderByDescending(m => m).ToList();
            int n1 = Mathf.Max(1, frames.Count / 100);
            float low1 = n1 / (worst.Take(n1).Sum() / 1000f);
            sb.AppendLine($"frames: {frames.Count} over {total / 1000f:0.0} s (first {skipped} frames in the first second skipped)");
            sb.AppendLine(string.Format(ci, "average FPS: {0:0.0}", avgFps));
            sb.AppendLine(string.Format(ci, "1% low FPS: {0:0.0}", low1));
            sb.AppendLine(string.Format(ci, "worst frame: {0:0.0} ms", worst[0]));
            sb.AppendLine(string.Format(ci, "frames over 33.3 ms: {0}", ms.Count(m => m > 33.3f)));
            sb.AppendLine(string.Format(ci, "memory: allocated {0:0.0} MB, reserved {1:0.0} MB, mono used {2:0.0} MB, graphics driver {3:0.0} MB",
                Profiler.GetTotalAllocatedMemoryLong() / 1048576f, Profiler.GetTotalReservedMemoryLong() / 1048576f,
                Profiler.GetMonoUsedSizeLong() / 1048576f, Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576f));
            foreach (var g in frames.GroupBy(f => f.scene))
            {
                float sceneMs = g.Sum(f => f.ms);
                sb.AppendLine(string.Format(ci, "  {0}: {1} frames, average FPS {2:0.0}", g.Key, g.Count(), g.Count() / (sceneMs / 1000f)));
            }
            return sb.ToString();
        }
    }
}
