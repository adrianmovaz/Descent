using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Descent.Data;
using Descent.Orchestration;
using Descent.Presentation;
using Descent.UI;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UIElements;

namespace Descent.Diagnostics
{
    /// <summary>Explicitly included only by PerformanceBuild's temporary benchmark scene.</summary>
    public sealed class RenderingBenchmark : MonoBehaviour
    {
        [SerializeField] private ScenarioCatalog catalog;
        private readonly List<double> intervals = new List<double>(32768);
        private readonly FrameTiming[] timings = new FrameTiming[1];
        private SimulationManager primary;
        private ComparisonManager comparison;
        private HUDController hud;
        private CameraRig cameras;
        private string reportPath, captureDirectory;

        [Serializable]
        public sealed class Report
        {
            public string unity, cpu, gpu, graphicsApi, operatingSystem, architecture, quality, utc;
            public int memoryMB, width, height;
            public double firstFrameEngineSeconds;
            public bool developmentBuild, realtimeReflectionsEnabled;
            public int renderedReflectionProbes;
            public List<Result> cases = new List<Result>();
        }

        [Serializable]
        public sealed class Result
        {
            public string scenario, camera, lighting, captureFile;
            public int captureCyanPixels, captureMagentaPixels;
            public int[] captureViewport;
            public int scale, frames, engineFrames, renderedFrames;
            public bool nearAirport, overlayOpen;
            public double simulationTimeAtEnd;
            public double seconds, fps, meanFrameMs, p95FrameMs, p99FrameMs, meanGpuMs;
            public double meanDrawCalls, meanSetPassCalls, meanGcBytesPerFrame;
            public bool gpuTimingAvailable, drawCallsAvailable, gcCounterAvailable;
        }

        private IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            int option = Array.IndexOf(args, "--descent-report");
            if (option < 0 || option + 1 >= args.Length) { enabled = false; yield break; }
            reportPath = args[option + 1];
            int captureOption = Array.IndexOf(args, "--descent-captures");
            if (captureOption >= 0 && captureOption + 1 < args.Length)
            { captureDirectory = args[captureOption + 1]; Directory.CreateDirectory(captureDirectory); }
            bool lightingStress = Array.IndexOf(args, "--descent-lighting") >= 0;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            comparison = FindAnyObjectByType<ComparisonManager>(); primary = comparison.Primary;
            hud = FindAnyObjectByType<HUDController>(); cameras = FindAnyObjectByType<CameraRig>();
            // Automated cases own the controls; keystrokes/clicks from other desktop work must not alter them.
            var input = FindAnyObjectByType<SimulationInput>(); if (input != null) input.enabled = false;
            hud.Root.RegisterCallback<PointerDownEvent>(BlockInput, TrickleDown.TrickleDown);
            hud.Root.RegisterCallback<PointerUpEvent>(BlockInput, TrickleDown.TrickleDown);
            hud.Root.RegisterCallback<ClickEvent>(BlockInput, TrickleDown.TrickleDown);
            hud.Root.RegisterCallback<KeyDownEvent>(BlockInput, TrickleDown.TrickleDown);
            hud.Root.RegisterCallback<KeyUpEvent>(BlockInput, TrickleDown.TrickleDown);
            hud.Root.RegisterCallback<NavigationSubmitEvent>(BlockInput, TrickleDown.TrickleDown);
            hud.Root.RegisterCallback<NavigationCancelEvent>(BlockInput, TrickleDown.TrickleDown);
            yield return new WaitForEndOfFrame();
            var report = new Report {
                unity = Application.unityVersion, cpu = SystemInfo.processorType, gpu = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), operatingSystem = SystemInfo.operatingSystem,
                architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),
                quality = QualitySettings.names[QualitySettings.GetQualityLevel()], utc = DateTime.UtcNow.ToString("O"),
                memoryMB = SystemInfo.systemMemorySize, width = Screen.width, height = Screen.height,
                firstFrameEngineSeconds = Time.realtimeSinceStartupAsDouble, developmentBuild = Debug.isDebugBuild,
                realtimeReflectionsEnabled = QualitySettings.realtimeReflectionProbes
            };
            File.WriteAllText(reportPath + ".ready", JsonUtility.ToJson(report, true));
            yield return new WaitForSecondsRealtime(4);
            using (var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1))
            using (var passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 1))
            using (var allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1))
            {
                for (int scenario = 0; scenario < 7; scenario++)
                    foreach (CameraView view in Enum.GetValues(typeof(CameraView)))
                    {
                        SetupCase(scenario, view, 100);
                        yield return Measure(report, scenario, view, 100, draws, passes, allocated);
                    }
                foreach (int scale in new[] { 125, 150 })
                {
                    SetupCase(5, CameraView.Side, scale);
                    yield return Measure(report, 5, CameraView.Side, scale, draws, passes, allocated);
                }
                if (lightingStress)
                {
                    var light = FindAnyObjectByType<TimeOfDayController>();
                    foreach (float hour in new[] { 8f, 17.5f, 21f })
                        foreach (CameraView view in Enum.GetValues(typeof(CameraView)))
                        {
                            light.SetCycle(false, 5); light.SetHour(hour); SetupCase(5, view, 100); comparison.Advance(95 / comparison.Speed);
                            yield return Measure(report, 5, view, 100, draws, passes, allocated);
                        }
                    foreach (CameraView view in Enum.GetValues(typeof(CameraView)))
                    {
                        light.SetHour(17.4f); light.SetCycle(true, 1); SetupCase(5, view, 100); comparison.Advance(95 / comparison.Speed);
                        yield return Measure(report, 5, view, 100, draws, passes, allocated);
                    }
                }
            }
            foreach (var probe in FindObjectsByType<ReflectionProbe>())
                if (probe.texture is RenderTexture texture && texture.IsCreated()) report.renderedReflectionProbes++;
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Debug.Log("DESCENT_BENCHMARK_COMPLETE " + reportPath);
            Application.Quit(0);
        }

        private static void BlockInput(EventBase evt) => evt.StopImmediatePropagation();

        private void SetupCase(int scenario, CameraView view, int scale)
        {
            comparison.StopComparison();
            hud.SetInterfaceScale(scale); hud.CloseMenu();
            if (scenario < 5)
            {
                primary.LoadScenario(catalog[scenario]); primary.SetSpeed(4); primary.Play();
            }
            else
            {
                comparison.StartComparison(catalog[0], catalog[scenario == 5 ? 1 : 4]);
                comparison.SetSpeed(4); comparison.Play();
            }
            cameras.Select(view);
        }

        private IEnumerator Measure(Report report, int scenario, CameraView view, int scale,
            ProfilerRecorder draws, ProfilerRecorder passes, ProfilerRecorder allocated)
        {
            yield return new WaitForSecondsRealtime(.8f);
            intervals.Clear();
            double drawSum = 0, passSum = 0, allocationSum = 0, gpuSum = 0;
            int gpuFrames = 0;
            double start = Time.realtimeSinceStartupAsDouble;
            double previous = start;
            int engineStart = Time.frameCount, renderedStart = Time.renderedFrameCount;
            while (Time.realtimeSinceStartupAsDouble - start < 3)
            {
                yield return new WaitForEndOfFrame();
                double now = Time.realtimeSinceStartupAsDouble;
                intervals.Add((now - previous) * 1000); previous = now;
                if (draws.Valid) drawSum += draws.LastValue;
                if (passes.Valid) passSum += passes.LastValue;
                if (allocated.Valid) allocationSum += allocated.LastValue;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0)
                { gpuSum += timings[0].gpuFrameTime; gpuFrames++; }
            }
            double elapsed = Time.realtimeSinceStartupAsDouble - start;
            intervals.Sort();
            int count = intervals.Count;
            var result = new Result {
                scenario = scenario < 5 ? catalog[scenario].DisplayName : "Correcta / " + catalog[scenario == 5 ? 1 : 4].DisplayName,
                camera = view.ToString(), scale = scale, frames = count, seconds = elapsed,
                nearAirport = primary.CurrentState.TimeSeconds > 80, simulationTimeAtEnd = primary.CurrentState.TimeSeconds,
                overlayOpen = hud.BlocksPlayback,
                lighting = FindAnyObjectByType<TimeOfDayController>() is TimeOfDayController light ? (light.CycleEnabled ? "Cycle 1 min" : light.Hour.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "h") : "Fixed",
                engineFrames = Time.frameCount - engineStart, renderedFrames = Time.renderedFrameCount - renderedStart,
                fps = (Time.renderedFrameCount - renderedStart) / elapsed, meanFrameMs = elapsed * 1000 / (Time.renderedFrameCount - renderedStart),
                p95FrameMs = intervals[Math.Min(count - 1, (int)Math.Ceiling(count * .95) - 1)],
                p99FrameMs = intervals[Math.Min(count - 1, (int)Math.Ceiling(count * .99) - 1)],
                meanGpuMs = gpuFrames > 0 ? gpuSum / gpuFrames : 0, gpuTimingAvailable = gpuFrames > 0,
                meanDrawCalls = drawSum / count, meanSetPassCalls = passSum / count,
                meanGcBytesPerFrame = allocationSum / count, drawCallsAvailable = draws.Valid && drawSum > 0,
                gcCounterAvailable = allocated.Valid
            };
            if (captureDirectory != null)
            {
                // We are already at end-of-frame. Capture after stopping timing and before the next warmup.
                Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    result.captureFile = (report.cases.Count + 1).ToString("D3") + "-" + view + ".png";
                    Rect viewport = Camera.main.pixelRect;
                    result.captureViewport = new[] { (int)viewport.x, (int)viewport.y, (int)viewport.width, (int)viewport.height };
                    foreach (Color32 pixel in image.GetPixels32())
                    {
                        if (pixel.r < 20 && pixel.g > 240 && pixel.b > 240) result.captureCyanPixels++;
                        if (pixel.r > 240 && pixel.b > 240 && pixel.g < 30) result.captureMagentaPixels++;
                    }
                    File.WriteAllBytes(Path.Combine(captureDirectory, result.captureFile), image.EncodeToPNG());
                }
                finally { Destroy(image); }
            }
            report.cases.Add(result);
            Debug.Log($"BENCHMARK {result.scenario} {view} {scale}%: {result.fps:F1} FPS, p95 {result.p95FrameMs:F2} ms");
        }
    }
}
