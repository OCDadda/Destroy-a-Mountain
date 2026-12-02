using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DestroyAMountain.EditorTools
{
    /// <summary>
    /// Command-line friendly builds:
    /// Unity -batchmode -quit -projectPath . -executeMethod DestroyAMountain.EditorTools.BuildTools.BuildWindowsDevelopment
    /// </summary>
    public static class BuildTools
    {
        [MenuItem("Destroy a Mountain/Build/Windows (Development)", priority = 40)]
        public static void BuildWindowsDevelopment() => Build(BuildOptions.Development, "Builds/Windows-Dev/DestroyAMountain.exe");

        [MenuItem("Destroy a Mountain/Build/Windows (Release)", priority = 41)]
        public static void BuildWindowsRelease() => Build(BuildOptions.None, "Builds/Windows/DestroyAMountain.exe");

        private static void Build(BuildOptions options, string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = options,
            });
            Debug.Log("[Build] " + report.summary.result + " -> " + output + " (" + report.summary.totalSize / (1024 * 1024) + " MB, " + report.summary.totalTime + ")");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
