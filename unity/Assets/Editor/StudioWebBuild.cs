using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace NeighbourhoodStudio
{
    internal static class StudioWebBuild
    {
        [MenuItem("Neighbourhood Studio/Build Web Release")]
        private static void BuildFromMenu()
        {
            string project = Directory.GetParent(UnityEngine.Application.dataPath).FullName;
            BuildTo(Path.Combine(project, "Builds", "web-unity"));
        }

        public static void Build()
        {
            string output = Environment.GetEnvironmentVariable("NEIGHBOURHOOD_WEB_OUTPUT");
            if (string.IsNullOrWhiteSpace(output) || !Path.IsPathRooted(output))
                throw new InvalidOperationException("Set NEIGHBOURHOOD_WEB_OUTPUT to an absolute output directory.");

            BuildTo(output);
        }

        private static void BuildTo(string output)
        {
            Directory.CreateDirectory(output);
            PlayerSettings.WebGL.template = "PROJECT:NeighbourhoodStudio";
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            AssetDatabase.SaveAssets();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Studio.unity" },
                locationPathName = output,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Unity Web build {report.summary.result}: {report.summary.totalErrors} errors.");
            UnityEngine.Debug.Log($"Unity Web build is ready at {output}.");
        }
    }
}
