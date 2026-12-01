#if UNITY_EDITOR_OSX
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Descent.Editor
{
    /// <summary>Build the authored scene without adding benchmark objects or changing saved settings.</summary>
    public static class DeliveryBuild
    {
        public static void Build()
        {
            string output = Environment.GetEnvironmentVariable("DESCENT_DELIVERY_DIRECTORY");
            if (string.IsNullOrWhiteSpace(output))
                throw new InvalidOperationException("Set DESCENT_DELIVERY_DIRECTORY to a new output directory.");
            output = Path.GetFullPath(output);
            if (Directory.Exists(output)) throw new IOException("Delivery output already exists: " + output);
            var architecture = UnityEditor.OSXStandalone.UserBuildSettings.architecture;
            bool retina = PlayerSettings.macRetinaSupport;
            string identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone);
            string company = PlayerSettings.companyName;
            try
            {
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.ARM64;
                PlayerSettings.macRetinaSupport = false;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.adrianmovaz.descent");
                PlayerSettings.companyName = "Carlos Adrian Vazquez Montero";
                Directory.CreateDirectory(output);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { "Assets/_Project/Scenes/Simulation.unity" },
                    target = BuildTarget.StandaloneOSX,
                    locationPathName = Path.Combine(output, "Descent.app"), options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Delivery build failed: " + report.summary.result);
                File.WriteAllText(Path.Combine(output, "build-summary.json"), JsonUtility.ToJson(new Summary {
                    unity = Application.unityVersion, utc = DateTime.UtcNow.ToString("O"),
                    bytes = report.summary.totalSize, errors = report.summary.totalErrors,
                    warnings = report.summary.totalWarnings, seconds = report.summary.totalTime.TotalSeconds
                }, true));
                Debug.Log("DESCENT_DELIVERY_READY " + output);
            }
            finally
            {
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = architecture;
                PlayerSettings.macRetinaSupport = retina;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, identifier);
                PlayerSettings.companyName = company;
            }
        }

        [Serializable] private sealed class Summary
        {
            public string unity, utc;
            public string platform = "macOS Apple Silicon ARM64", scene = "Assets/_Project/Scenes/Simulation.unity";
            public bool developmentBuild = false;
            public ulong bytes;
            public int errors, warnings;
            public double seconds;
        }
    }
}
#endif
