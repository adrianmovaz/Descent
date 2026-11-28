using System.Collections;
using System.IO;
using System.Linq;
using Descent.Core;
using Descent.Data;
using Descent.Orchestration;
using Descent.Presentation;
using Descent.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Descent.Tests.EditMode
{
    public class ComparisonRuntimeTests
    {
        private ComparisonManager pair;
        private SimulationManager manager;
        private HUDController hud;
        private CameraRig cameras;
        private bool previousAsyncCompilation;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            var view = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
            view.position = new Rect(0, 0, 1280, 760); view.Show(); view.Focus();
            yield return new EnterPlayMode();
            previousAsyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/Simulation.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            pair = Object.FindAnyObjectByType<ComparisonManager>(); manager = pair.Primary;
            hud = Object.FindAnyObjectByType<HUDController>(); cameras = Object.FindAnyObjectByType<CameraRig>();
            pair.AutomaticUpdate = false; manager.AutomaticUpdate = false;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            pair.StopComparison();
            ShaderUtil.allowAsyncCompilation = previousAsyncCompilation;
            yield return new ExitPlayMode();
        }

        private void Submit(string name)
        {
            var button = hud.Root.Q<Button>(name); Assert.That(button, Is.Not.Null);
            button.Focus();
            using (var evt = NavigationSubmitEvent.GetPooled()) button.SendEvent(evt);
        }
        private string Text(string name) => hud.Root.Q<Label>(name).text;
        private void StartFromMenu(int secondary = 1)
        {
            Submit("scenario-0");
            hud.Root.Q<Toggle>("comparison-toggle").value = true;
            hud.Root.Q<DropdownField>("comparison-scenario").index = secondary;
            Submit("start-button");
        }

        [Test]
        public void MenuStartsPairAndSharedControlsUpdateBothReadings()
        {
            StartFromMenu();
            Assert.That(pair.IsActive, Is.True); Assert.That(cameras.SelectedView, Is.EqualTo(CameraView.Side));
            pair.Advance(100);
            Assert.That(Text("scenario-name"), Is.EqualTo("A · Correcta"));
            Assert.That(Text("comparison-name"), Is.EqualTo("B · Alta"));
            Assert.That(Text("altitude"), Is.EqualTo("Altitud 68.1 m"));
            Assert.That(Text("comparison-telemetry"), Does.Contain("90.9 m"));
            Assert.That(Text("papi-reading"), Is.EqualTo("2 blancas / 2 rojas"));
            Assert.That(Text("comparison-papi-reading"), Is.EqualTo("4 blancas / 0 rojas"));
            Submit("play-button"); Assert.That(pair.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Submit("speed-3"); Submit("play-button"); pair.Advance(.02);
            Assert.That(manager.TimeSeconds, Is.EqualTo(100.08).Within(1e-10));
            Assert.That(pair.Secondary.TimeSeconds, Is.EqualTo(manager.TimeSeconds));
            Submit("paths-button");
            foreach (var path in Object.FindObjectsByType<PathRenderer>())
                Assert.That(path.ActualPath.enabled, Is.False);
            Submit("restart-button");
            Assert.That(pair.TimeSeconds, Is.Zero); Assert.That(pair.Speed, Is.EqualTo(4));
            Assert.That(pair.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Submit("menu-button"); hud.Root.Q<Toggle>("comparison-toggle").value = false;
            Submit("scenario-2"); Submit("start-button");
            Assert.That(pair.IsActive, Is.False); Assert.That(pair.Secondary.gameObject.activeSelf, Is.False);
            Assert.That(manager.CurrentScenario.DisplayName, Is.EqualTo("Baja"));
            Assert.That(hud.Root.Q("comparison-card").ClassListContains("hidden"), Is.True);
            manager.Advance(1); Assert.That(manager.TimeSeconds, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator AutomaticPlaybackUsesSameFixedStepAndDisablePausesBoth()
        {
            StartFromMenu(); pair.AutomaticUpdate = true;
            yield return WaitForRuntime(.15);
            Assert.That(pair.TimeSeconds, Is.GreaterThan(0));
            Assert.That(manager.TimeSeconds, Is.EqualTo(pair.Secondary.TimeSeconds));
            var b = pair.Secondary.GetComponentInChildren<AircraftView>();
            var a = Object.FindObjectsByType<AircraftView>().Single(view => view != b);
            Assert.That(a.RenderedTimeSeconds, Is.EqualTo(b.RenderedTimeSeconds).Within(1e-6));
            pair.enabled = false;
            double time = pair.TimeSeconds; yield return WaitForRuntime(.1);
            Assert.That(pair.TimeSeconds, Is.EqualTo(time));
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Assert.That(pair.Secondary.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            pair.enabled = true;
        }

        [Test]
        public void HudSharedTimeContinuesAfterPrimaryFinishes()
        {
            var fast = Object.Instantiate(ScenarioTestAssets.Load("Correcta"));
            try
            {
                ScenarioTestAssets.SetDouble(fast, "groundSpeedMetresPerSecond", 140);
                pair.StartComparison(fast, ScenarioTestAssets.Load("Alta")); pair.Play(); pair.Advance(60);
                hud.CloseMenu();
                Assert.That(manager.CurrentState.IsFinished, Is.True);
                Assert.That(Text("simulation-time"), Is.EqualTo("60.0 / 118.6 s"));
                Assert.That(Text("scenario-name"), Does.Contain("Finalizado"));
                Assert.That(hud.Root.Q<Button>("play-button").text, Does.Contain("Pausar"));
                Submit("play-button"); Assert.That(pair.Secondary.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            }
            finally { pair.StopComparison(); Object.DestroyImmediate(fast); }
        }

        [UnityTest]
        public IEnumerator IdenticalApproachesMergeLabelsAndHideDuplicateExterior()
        {
            StartFromMenu(0); pair.Advance(100); pair.Pause();
            yield return WaitForRuntime(.4);
            Assert.That(pair.Secondary.GetComponentsInChildren<MeshRenderer>().All(r => !r.enabled), Is.True);
            Assert.That(Object.FindObjectsByType<AircraftView>().Single(view => !view.transform.IsChildOf(pair.Secondary.transform)).GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled), Is.True);
            Assert.That(hud.Root.Q<Label>("aircraft-label-a").text, Does.Contain("A/B"));
            Assert.That(hud.Root.Q<Label>("aircraft-label-b").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        [UnityTest]
        public IEnumerator ReviewFourContrastsAndAllFiveCameraViews()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Comparison captures require a visible Game View and end-of-frame rendering.");
            string directory = Path.Combine(Path.GetTempPath(), "descent-phase5-review"); Directory.CreateDirectory(directory);
            hud.Root.Q<Toggle>("comparison-toggle").value = true;
            yield return WaitForRuntime(.1);
            yield return CaptureRenderedFrame(Path.Combine(directory, "Menu.png"));
            for (int i = 1; i <= 4; i++)
            {
                pair.StartComparison(ScenarioTestAssets.Load("Correcta"), ScenarioTestAssets.Load(new[] { "", "Alta", "Baja", "Izquierda", "Derecha" }[i]));
                pair.Play(); pair.Advance(100); pair.Pause();
                hud.CloseMenu();
                cameras.Select(i < 3 ? CameraView.Side : CameraView.Top);
                yield return WaitForRuntime(.4);
                Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(pair.Secondary.CurrentState.TimeSeconds));
                Assert.That(pair.Secondary.CurrentState.Status.IsCorrect, Is.False);
                yield return CaptureRenderedFrame(Path.Combine(directory, "Pair" + i + ".png"));
            }
            pair.StartComparison(ScenarioTestAssets.Load("Correcta"), ScenarioTestAssets.Load("Alta"));
            pair.Play(); pair.Advance(100); pair.Pause();
            foreach (CameraView view in System.Enum.GetValues(typeof(CameraView)))
            {
                cameras.Select(view); yield return WaitForRuntime(.4);
                yield return CaptureRenderedFrame(Path.Combine(directory, view + ".png"));
            }
        }

        private sealed class CaptureResult
        {
            public bool Done;
            public System.Exception Error;
        }

        private IEnumerator CaptureRenderedFrame(string path)
        {
            var result = new CaptureResult();
            // EditMode test enumerators run on Editor updates, so use a player coroutine for end-of-frame capture.
            manager.StartCoroutine(CaptureAtEndOfFrame(path, result));
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            while (!result.Done && timeout.Elapsed.TotalSeconds < 5) yield return null;
            Assert.That(result.Done, Is.True, "The Game View must render an end-of-frame image.");
            if (result.Error != null) throw result.Error;
        }

        private static IEnumerator CaptureAtEndOfFrame(string path, CaptureResult result)
        {
            yield return new WaitForEndOfFrame();
            try
            {
                var hud = Object.FindAnyObjectByType<HUDController>();
                var cameras = Object.FindAnyObjectByType<CameraRig>();
                if (!hud.MenuOpen && cameras.SelectedView != CameraView.Cockpit)
                    foreach (var aircraft in Object.FindObjectsByType<AircraftView>())
                    {
                        Vector3 point = Camera.main.WorldToViewportPoint(aircraft.transform.position);
                        Assert.That(point.z, Is.GreaterThan(0), "Both jets must be in front of the comparison camera.");
                        Assert.That(point.x, Is.InRange(.05f, .95f), "Both jets must fit horizontally.");
                        Vector3 screen = Camera.main.WorldToScreenPoint(aircraft.transform.position);
                        Vector2 panel = RuntimePanelUtils.ScreenToPanel(hud.Root.panel, new Vector2(screen.x, Screen.height - screen.y));
                        Assert.That(hud.Root.Q("viewport").worldBound.Contains(panel), Is.True, "Both jets must fit in the unobstructed scene area.");
                    }
                CaptureScreen(path);
            }
            catch (System.Exception error) { result.Error = error; }
            result.Done = true;
        }

        private static IEnumerator WaitForRuntime(double seconds)
        {
            double target = Time.unscaledTimeAsDouble + seconds;
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            while (Time.unscaledTimeAsDouble < target && timeout.Elapsed.TotalSeconds < 5) yield return null;
            Assert.That(Time.unscaledTimeAsDouble, Is.GreaterThanOrEqualTo(target));
        }

        private static void CaptureScreen(string path)
        {
            Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture();
            Assert.That(texture, Is.Not.Null);
            try
            {
                Assert.That(texture.width, Is.GreaterThan(0));
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Color32[] colors = texture.GetPixels32();
                Assert.That(colors.Count(c => c.r < 20 && c.g > 240 && c.b > 240), Is.LessThan(100), "Review captures must contain compiled materials, not cyan placeholders.");
                Assert.That(colors.Count(c => c.r > 240 && c.b > 240 && c.g < 30), Is.LessThan(100), "Review captures must not contain missing-material magenta.");
            }
            finally { Object.Destroy(texture); }
        }
    }
}
