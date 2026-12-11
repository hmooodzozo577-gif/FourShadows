using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FourShadows.EditorTools
{
    // Windows player build into Builds/Windows (ignored by git, kept on this PC):
    //   Unity.exe -batchmode -nographics -projectPath <project> -executeMethod FourShadows.EditorTools.WindowsBuild.Build
    // Tools/build.ps1 wraps this call and checks the result.
    public static class WindowsBuild
    {
        public const string OutputRelativePath = "Builds/Windows/FourShadows.exe";

        [MenuItem("Four Shadows/Build Windows")]
        public static void Build()
        {
            Batch.Run("WindowsBuild", BuildPlayer);
        }

        static void BuildPlayer()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("No enabled scenes in Build Settings.");

            string output = Path.Combine(BalanceImporter.ProjectRoot(), OutputRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Windows build {summary.result} with {summary.totalErrors} error(s).");
            }

            Debug.Log($"[WindowsBuild] Built {output} ({summary.totalSize} bytes, {summary.totalTime.TotalSeconds:0.0} s).");
        }
    }
}
