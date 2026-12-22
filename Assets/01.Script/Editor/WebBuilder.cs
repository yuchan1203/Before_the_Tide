using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BeforeTheTide.Editor
{
    /// <summary>One menu for the jam build: applies the settings of Docs/07 and writes Builds/Web.</summary>
    public static class WebBuilder
    {
        public const string OutputPath = "Builds/Web";
        private const string ResultPath = "Builds/web_result.txt";

        [MenuItem("BeforeTheTide/Build Web")]
        public static void Build()
        {
            ApplySettings();
            Directory.CreateDirectory(OutputPath);
            File.Delete(ResultPath);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL
            });

            var s = report.summary;
            string line = $"{s.result} errors {s.totalErrors} warnings {s.totalWarnings} time {s.totalTime.TotalSeconds:0}s size {s.totalSize / 1048576f:0.0}MB";
            File.WriteAllText(ResultPath, line);
            if (s.result == BuildResult.Succeeded) Debug.Log("Web build: " + line);
            else Debug.LogError("Web build: " + line);
        }

        private static void ApplySettings()
        {
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);

            PlayerSettings.WebGL.template = "PROJECT:Beach";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.wasm2023 = true;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.maximumMemorySize = 2048;
            EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.DXT;
        }
    }
}
