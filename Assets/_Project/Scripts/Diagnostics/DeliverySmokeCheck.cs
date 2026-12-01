using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Descent.Orchestration;
using Descent.Presentation;
using Descent.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Descent.Diagnostics
{
    /// <summary>Opt-in acceptance check against the actual delivery scene; absent during normal use.</summary>
    public sealed class DeliverySmokeCheck : MonoBehaviour
    {
        private string reportPath;
        private readonly Report report = new Report();
        private HUDController hud;
        private ComparisonManager pair;

        [Serializable] private sealed class Report
        {
            public string utc, unity, error, cpu, gpu, graphicsApi, architecture;
            public int width, height;
            public bool passed, developmentBuild;
            public double firstRenderedFrameEngineSeconds;
            public List<string> checks = new List<string>();
            public List<string> captures = new List<string>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (Application.isEditor) return;
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "--descent-smoke-report");
            if (index < 0 || index + 1 >= args.Length) return;
            var runner = new GameObject("Delivery acceptance check").AddComponent<DeliverySmokeCheck>();
            runner.reportPath = Path.GetFullPath(args[index + 1]);
        }

        private IEnumerator Start()
        {
            // Drive the enumerator explicitly so assertion failures create a report and a nonzero exit.
            var steps = Run();
            while (true)
            {
                object next;
                try { if (!steps.MoveNext()) break; next = steps.Current; }
                catch (Exception error) { report.error = error.ToString(); Finish(false); yield break; }
                yield return next;
            }
            Finish(true);
        }

        private IEnumerator Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            Application.runInBackground = true;
            yield return new WaitForEndOfFrame();
            report.firstRenderedFrameEngineSeconds = Time.realtimeSinceStartupAsDouble;
            File.WriteAllText(reportPath + ".ready", report.firstRenderedFrameEngineSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            hud = FindAnyObjectByType<HUDController>(); pair = FindAnyObjectByType<ComparisonManager>();
            Require(hud != null && pair != null && hud.MenuOpen, "Authored scene opens at the scenario menu");
            Require(FindAnyObjectByType<RenderingBenchmark>() == null, "Delivery scene contains no benchmark controller");
            Require(!Debug.isDebugBuild, "Release player");
            pair.AutomaticUpdate = false; pair.Primary.AutomaticUpdate = false;
            pair.Secondary.AutomaticUpdate = false;
            Submit("start-button");
            Require(!hud.MenuOpen && pair.Primary.PlaybackState == SimulationPlaybackState.Playing,
                "Default scenario starts with one menu action");
            pair.Primary.Advance(100); Submit("play-button");
            Require(pair.Primary.TimeSeconds > 0 && pair.Primary.PlaybackState == SimulationPlaybackState.Paused,
                "Playback advances and pauses");
            yield return new WaitForEndOfFrame();
            Capture("individual");
            Submit("menu-button");
            hud.Root.Q<Toggle>("comparison-toggle").value = true;
            hud.Root.Q<DropdownField>("comparison-scenario").index = 1;
            Submit("start-button"); pair.Advance(100); pair.Pause();
            Require(pair.IsActive && pair.Primary.TimeSeconds == pair.Secondary.TimeSeconds,
                "A/B playback shares one time");
            var cameras = FindAnyObjectByType<CameraRig>();
            foreach (int scale in new[] { 100, 125, 150 })
            {
                hud.SetInterfaceScale(scale);
                foreach (CameraView view in Enum.GetValues(typeof(CameraView)))
                {
                    cameras.Select(view); yield return new WaitForSecondsRealtime(.5f);
                    yield return new WaitForEndOfFrame(); Capture("comparison-" + scale + "-" + view);
                }
            }
            var environment = FindAnyObjectByType<TimeOfDayController>();
            environment.SetHour(21); yield return new WaitForSecondsRealtime(2.5f);
            yield return new WaitForEndOfFrame(); Capture("night");
            environment.SetHour(12);
            foreach (string button in new[] { "info-button", "parameters-button", "environment-button", "help-button" })
            {
                Submit(button); yield return new WaitForSecondsRealtime(.4f); yield return new WaitForEndOfFrame();
                Require(hud.BlocksPlayback && pair.PlaybackState == SimulationPlaybackState.Paused,
                    button + " opens while preserving paused playback");
                Capture(button); hud.ToggleMenu();
                Require(!hud.BlocksPlayback, button + " closes back to the flight view");
                yield return new WaitForSecondsRealtime(.2f);
            }
            pair.Restart(); pair.Play(); pair.Advance(1000);
            Require(pair.PlaybackState == SimulationPlaybackState.Finished && pair.Primary.CurrentState.Papi == null,
                "Comparison finishes with unavailable angular PAPI at the aiming point");
        }

        private void Submit(string name)
        {
            var button = hud.Root.Q<Button>(name);
            if (button == null || !button.enabledInHierarchy) throw new InvalidOperationException("Unavailable control: " + name);
            button.Focus();
            using (var evt = NavigationSubmitEvent.GetPooled()) button.SendEvent(evt);
        }

        private void Require(bool condition, string check)
        {
            if (!condition) throw new InvalidOperationException(check);
            report.checks.Add(check);
        }

        private void Capture(string name)
        {
            Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture();
            if (texture == null) throw new InvalidOperationException("No rendered frame for " + name);
            try
            {
                int missing = 0;
                foreach (Color32 pixel in texture.GetPixels32())
                    if ((pixel.r < 20 && pixel.g > 240 && pixel.b > 240) ||
                        (pixel.r > 240 && pixel.g < 30 && pixel.b > 240)) missing++;
                if (missing >= 100) throw new InvalidOperationException("Missing or uncompiled shader in " + name);
                string file = Path.GetFileNameWithoutExtension(reportPath) + "-" + name + ".png";
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(reportPath), file), texture.EncodeToPNG());
                report.captures.Add(file);
            }
            finally { Destroy(texture); }
        }

        private void Finish(bool passed)
        {
            report.passed = passed; report.utc = DateTime.UtcNow.ToString("O");
            report.unity = Application.unityVersion; report.developmentBuild = Debug.isDebugBuild;
            report.cpu = SystemInfo.processorType; report.gpu = SystemInfo.graphicsDeviceName;
            report.graphicsApi = SystemInfo.graphicsDeviceType.ToString();
            report.architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString();
            report.width = Screen.width; report.height = Screen.height;
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Debug.Log("DESCENT_DELIVERY_CHECK " + passed);
            Application.Quit(passed ? 0 : 1);
        }
    }
}
