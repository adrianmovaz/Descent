#if UNITY_EDITOR_OSX
using System.IO;
using Descent.Data;
using Descent.Diagnostics;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Descent.Editor
{
    public static class PerformanceBuild
    {
        public static void BuildBaseline() => Build("baseline");
        public static void BuildOptimized() => Build("optimized");
        public static void BuildScenery() => Build("scenery", 8);
        public static void BuildEnvironment() => Build("environment", 8);

        private static void Build(string variant, int phase = 7)
        {
            const string temporaryScene = "Assets/_Project/Scenes/Benchmark.unity";
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Simulation.unity");
            EditorSceneManager.SaveScene(scene, temporaryScene, true);
            scene = EditorSceneManager.OpenScene(temporaryScene);
            var runner = new GameObject("Rendering benchmark (temporary scene only)").AddComponent<RenderingBenchmark>();
            var data = new SerializedObject(runner);
            data.FindProperty("catalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ScenarioCatalog>("Assets/_Project/ScriptableObjects/ScenarioCatalog.asset");
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
            // These settings apply only to this explicit benchmark build in an isolated project.
            var previousArchitecture = UnityEditor.OSXStandalone.UserBuildSettings.architecture;
            bool previousRetina = PlayerSettings.macRetinaSupport;
            bool previousTiming = PlayerSettings.enableFrameTimingStats;
            try
            {
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.ARM64;
                PlayerSettings.macRetinaSupport = false;
                PlayerSettings.enableFrameTimingStats = true;
                string folder = Path.Combine(Path.GetTempPath(), "descent-phase" + phase + "-" + variant);
                Directory.CreateDirectory(folder);
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { temporaryScene }, target = BuildTarget.StandaloneOSX,
                    locationPathName = Path.Combine(folder, "Descent.app"), options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded) throw new System.InvalidOperationException("Benchmark build failed: " + report.summary.result);
                Debug.Log("DESCENT_BENCHMARK_BUILD_READY " + folder);
            }
            finally
            {
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = previousArchitecture;
                PlayerSettings.macRetinaSupport = previousRetina;
                PlayerSettings.enableFrameTimingStats = previousTiming;
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/Simulation.unity");
                AssetDatabase.DeleteAsset(temporaryScene);
            }
        }
    }
}
#endif
