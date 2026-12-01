using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using Descent.Core;
using Descent.Orchestration;
using Descent.Presentation;
using Descent.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Descent.Tests.EditMode
{
    public class InterfaceTests
    {
        private SimulationManager manager;
        private HUDController hud;
        private CameraRig cameras;
        private Keyboard keyboard;
        private bool previousAsyncCompilation;

        [UnitySetUp]
        public IEnumerator OpenScene()
        {
            // UI Toolkit and the Input System route runtime input through the active Game View.
            var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            EditorWindow gameView = EditorWindow.GetWindow(gameViewType);
            gameView.position = new Rect(0, 0, 1280, 760);
            gameView.Show();
            gameView.Focus();
            yield return new EnterPlayMode();
            previousAsyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/Simulation.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            manager = Object.FindAnyObjectByType<SimulationManager>();
            hud = Object.FindAnyObjectByType<HUDController>();
            cameras = Object.FindAnyObjectByType<CameraRig>();
            Assert.That(hud, Is.Not.Null);
            manager.AutomaticUpdate = false;
        }

        [UnityTearDown]
        public IEnumerator CloseScene()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            ShaderUtil.allowAsyncCompilation = previousAsyncCompilation;
            yield return new ExitPlayMode();
        }

        private void Submit(string name)
        {
            Button button = hud.Root.Q<Button>(name);
            Assert.That(button, Is.Not.Null);
            button.Focus();
            using (NavigationSubmitEvent evt = NavigationSubmitEvent.GetPooled()) button.SendEvent(evt);
        }

        private string Text(string name) => hud.Root.Q<Label>(name).text;

        [UnityTest]
        public IEnumerator EveryScenarioHasReadableStatusAndPapiWithoutRelyingOnColor()
        {
            hud.CloseMenu();
            foreach (string scenario in new[] { "Correcta", "Alta", "Baja", "Izquierda", "Derecha" })
            {
                manager.LoadScenario(ScenarioTestAssets.Load(scenario));
                yield return null;
                foreach (string name in new[] { "vertical-status", "lateral-status", "papi-0", "papi-1", "papi-2", "papi-3" })
                {
                    var label = hud.Root.Q<Label>(name);
                    Assert.That(label.text, Is.Not.Empty, scenario + " / " + name + " requires a text cue");
                    if (name.StartsWith("papi-")) Assert.That(label.text, Is.EqualTo("B").Or.EqualTo("R"));
                    double foreground = RelativeLuminance(label.resolvedStyle.color);
                    double background = RelativeLuminance(label.resolvedStyle.backgroundColor);
                    double contrast = (System.Math.Max(foreground, background) + .05) /
                        (System.Math.Min(foreground, background) + .05);
                    Assert.That(label.resolvedStyle.backgroundColor.a, Is.EqualTo(1).Within(.001), "Opaque status surface");
                    Assert.That(contrast, Is.GreaterThanOrEqualTo(4.5), scenario + " / " + name + " text contrast");
                }
            }
        }

        private static double RelativeLuminance(Color color)
        {
            double Linear(double value) => value <= .04045 ? value / 12.92 : System.Math.Pow((value + .055) / 1.055, 2.4);
            return .2126 * Linear(color.r) + .7152 * Linear(color.g) + .0722 * Linear(color.b);
        }

        [Test]
        public void ScenarioSelectionAndStartButtonsLoadSelectedApproachInTwoActions()
        {
            Assert.That(hud.MenuOpen, Is.True);
            Assert.That(hud.Root.Q<Button>("scenario-4"), Is.Not.Null);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Submit("scenario-1");
            Submit("start-button");
            Assert.That(hud.MenuOpen, Is.False);
            Assert.That(manager.CurrentScenario.DisplayName, Is.EqualTo("Alta"));
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Playing));
            manager.Advance(100);
            Assert.That(Text("vertical-status"), Does.Contain("Alta"));
            Assert.That(Text("lateral-status"), Does.Contain("Centrada"));
            Assert.That(Text("altitude"), Is.EqualTo("Altitud 90.9 m"));
            Assert.That(Text("distance"), Is.EqualTo("Al umbral 1000 m"));
            Assert.That(Text("vertical-deviation"), Does.Contain("1.0°"));
            Assert.That(Text("lateral-deviation"), Does.Contain("0.0°"));
            Assert.That(Text("attitude"), Does.Contain("-4.0°"));
            Assert.That(Text("papi-reading"), Is.EqualTo("4 blancas / 0 rojas"));
            Assert.That(Text("simulation-time"), Is.EqualTo("100.0 / 118.6 s"));
        }

        [Test]
        public void PlaybackSpeedRestartAndPathButtonsControlTheExistingManager()
        {
            Submit("start-button");
            manager.Advance(1);
            Submit("play-button");
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Submit("speed-3");
            Assert.That(manager.Speed, Is.EqualTo(4));
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(1));
            Submit("play-button");
            manager.Advance(0.02);
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(1.08).Within(1e-12));
            Submit("restart-button");
            Assert.That(manager.CurrentState.TimeSeconds, Is.Zero);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.That(manager.Speed, Is.EqualTo(4));
            Submit("paths-button");
            Assert.That(Object.FindAnyObjectByType<PathRenderer>().ActualPath.enabled, Is.False);
            Submit("paths-button");
            Assert.That(Object.FindAnyObjectByType<PathRenderer>().ActualPath.enabled, Is.True);
        }

        [Test]
        public void MenuAndHelpPauseWithoutSilentlyResuming()
        {
            Submit("start-button");
            manager.Advance(1);
            Submit("menu-button");
            Assert.That(hud.MenuOpen, Is.True);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Submit("resume-button");
            Assert.That(hud.MenuOpen, Is.False);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Submit("play-button");
            Submit("help-button");
            Assert.That(hud.HelpOpen, Is.True);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Submit("close-help-button");
            Assert.That(hud.HelpOpen, Is.False);
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(1));
        }

        [Test]
        public void FinishedHudUsesUnavailableSymbolsAndRepeatIsAnExplicitRestart()
        {
            Submit("start-button");
            manager.Advance(1000);
            Assert.That(Text("papi-reading"), Is.EqualTo("PAPI no disponible"));
            Assert.That(Text("vertical-deviation"), Does.EndWith("—"));
            Assert.That(Text("papi-0"), Is.EqualTo("—"));
            Assert.That(hud.Root.Q<Button>("play-button").text, Does.Contain("Repetir"));
            Submit("play-button");
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Playing));
            Assert.That(manager.CurrentState.TimeSeconds, Is.Zero);
        }

        [Test]
        public void ReenablingHudDoesNotDuplicateButtonSubscriptions()
        {
            hud.CloseMenu();
            hud.enabled = false;
            hud.enabled = true;
            Submit("play-button");
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Playing));
        }

        [Test]
        public void FocusedButtonDoesNotAlsoActivateFromGlobalSpaceShortcut()
        {
            hud.CloseMenu();
            Button button = hud.Root.Q<Button>("play-button");
            button.Focus();
            using (KeyDownEvent evt = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Space, character = ' ' }))
                button.SendEvent(evt);
            using (KeyUpEvent evt = KeyUpEvent.GetPooled(new Event { type = EventType.KeyUp, keyCode = KeyCode.Space, character = ' ' }))
                button.SendEvent(evt);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle), "Space belongs to the global input handler, not the focused button.");
        }

        [Test]
        public void KeyboardShortcutsUseTheInputSystemAndRespectOpenPanels()
        {
            SimulationInput input = Object.FindAnyObjectByType<SimulationInput>();
            input.enabled = false;
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            void Press(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                InputSystem.Update();
                Assert.That(Keyboard.current, Is.SameAs(keyboard));
                Assert.That(keyboard[key].isPressed, Is.True, "Injected keyboard state must reach the runtime device.");
                input.ProcessInput();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
            }
            Press(Key.Space);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            hud.CloseMenu();
            Press(Key.Space);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Playing));
            Press(Key.Equals);
            Assert.That(manager.Speed, Is.EqualTo(2));
            Press(Key.Minus);
            Assert.That(manager.Speed, Is.EqualTo(1));
            Press(Key.Digit3);
            Assert.That(cameras.SelectedView, Is.EqualTo(CameraView.Side));
            Press(Key.T);
            Assert.That(hud.PathsVisible, Is.False);
            Press(Key.H);
            Assert.That(hud.HelpOpen, Is.True);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Press(Key.Escape);
            Assert.That(hud.HelpOpen, Is.False);
            Press(Key.R);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Press(Key.Escape);
            Assert.That(hud.MenuOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator AllFiveCamerasCompleteTransitionsWithinHalfASecondAndKeepCorrectProjection()
        {
            hud.CloseMenu();
            manager.LoadScenario(ScenarioTestAssets.Load("Alta"));
            foreach (CameraView view in System.Enum.GetValues(typeof(CameraView)))
            {
                Submit("camera-" + (int)view);
                yield return WaitForRuntime(0.4);
                Assert.That(cameras.SelectedView, Is.EqualTo(view));
                Assert.That(cameras.IsBlending, Is.False, "A 0.3s transition must have completed by 0.4s.");
                Assert.That(Camera.main.orthographic, Is.EqualTo(view == CameraView.Side || view == CameraView.Top));
                Assert.That(hud.Root.Q<Button>("camera-" + (int)view).ClassListContains("selected"), Is.True);
                if (view == CameraView.Cockpit)
                {
                    Assert.That(Vector3.Dot(Camera.main.transform.forward, Object.FindAnyObjectByType<AircraftView>().transform.forward), Is.GreaterThan(0.999));
                    foreach (Renderer renderer in Object.FindAnyObjectByType<AircraftView>().GetComponentsInChildren<Renderer>())
                        Assert.That(renderer.enabled, Is.False);
                }
                if (view == CameraView.Side) Assert.That(Vector3.Dot(Camera.main.transform.forward, Vector3.left), Is.GreaterThan(0.999));
                if (view == CameraView.Top) Assert.That(Vector3.Dot(Camera.main.transform.forward, Vector3.down), Is.GreaterThan(0.999));
            }
        }

        [UnityTest]
        public IEnumerator FreeCameraOrbitsAndZoomsWhileSimulationIsPaused()
        {
            hud.CloseMenu();
            cameras.Select(CameraView.Free);
            yield return WaitForRuntime(0.4);
            Vector3 aircraft = Object.FindAnyObjectByType<AircraftView>().transform.position;
            Vector3 before = Camera.main.transform.position;
            cameras.Orbit(new Vector2(100, -30));
            cameras.Zoom(120);
            yield return WaitForRuntime(0.1);
            Assert.That(Vector3.Distance(Camera.main.transform.position, before), Is.GreaterThan(10));
            Assert.That(Vector3.Distance(Camera.main.transform.position, aircraft), Is.LessThan(Vector3.Distance(before, aircraft)));
            Assert.That(manager.CurrentState.TimeSeconds, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FreeCameraInputIsAllowedOverSceneAndBlockedOverControls()
        {
            hud.CloseMenu();
            yield return WaitForRuntime(0.1);
            var result = new CaptureResult();
            manager.StartCoroutine(ProbePointerInPlayerFrame(result));
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            while (!result.Done && timeout.Elapsed.TotalSeconds < 5) yield return null;
            Assert.That(result.Done, Is.True);
            if (result.Error != null) throw result.Error;
        }

        private IEnumerator ProbePointerInPlayerFrame(CaptureResult result)
        {
            // Screen size is scoped to the active Editor view. Probe inside the player loop, like SimulationInput.Update.
            yield return null;
            try
            {
                Vector2 ToScreen(Vector2 panelPosition) => new Vector2(
                    panelPosition.x * Screen.width / hud.Root.resolvedStyle.width,
                    Screen.height - panelPosition.y * Screen.height / hud.Root.resolvedStyle.height);
                Assert.That(hud.PointerOverControls(ToScreen(hud.Root.Q("viewport").worldBound.center)), Is.False);
                Assert.That(hud.PointerOverControls(ToScreen(hud.Root.Q<Button>("play-button").worldBound.center)), Is.True);
            }
            catch (System.Exception error) { result.Error = error; }
            result.Done = true;
        }

        [UnityTest]
        public IEnumerator CaptureMenuAndFiveCameraViewsWithHud()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
                Assert.Ignore("UI captures require a visible Game View and end-of-frame rendering; run outside batch mode.");
            string directory = Path.Combine(Path.GetTempPath(), "descent-phase4-review");
            Directory.CreateDirectory(directory);
            yield return WaitForRuntime(0.1);
            yield return CaptureRenderedFrame(Path.Combine(directory, "Menu.png"));
            Submit("scenario-1");
            Submit("start-button");
            manager.Advance(100);
            manager.Pause();
            foreach (CameraView view in System.Enum.GetValues(typeof(CameraView)))
            {
                cameras.Select(view);
                yield return WaitForRuntime(0.4);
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
            try { CaptureScreen(path); }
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
                Color32[] colors = texture.GetPixels32();
                Assert.That(colors.Count(c => c.r < 20 && c.g > 240 && c.b > 240), Is.LessThan(100), "Review captures must contain compiled materials, not cyan placeholders.");
                Assert.That(colors.Count(c => c.r > 240 && c.b > 240 && c.g < 30), Is.LessThan(100), "Review captures must not contain missing-material magenta.");
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally { Object.Destroy(texture); }
        }
    }

    public class TelemetryFormatterTests
    {
        [Test]
        public void TelemetryUsesExplicitUnitsAndStableFormattingAcrossCultures()
        {
            CultureInfo previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("es-MX");
                Assert.That(TelemetryFormatter.Number(68.129), Is.EqualTo("68.1"));
                Assert.That(TelemetryFormatter.Angle(Angles.ToRadians(-2)), Is.EqualTo("-2.0°"));
                Assert.That(TelemetryFormatter.Angle(null), Is.EqualTo("—"));
                Assert.That(TelemetryFormatter.Vertical(VerticalStatus.High), Does.Contain("Alta"));
                Assert.That(TelemetryFormatter.Lateral(LateralStatus.Left), Does.Contain("Izquierda"));
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }
    }
}
