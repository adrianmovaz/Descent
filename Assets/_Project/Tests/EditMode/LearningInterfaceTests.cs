using System.Collections;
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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Descent.Tests.EditMode
{
    public class LearningInterfaceTests
    {
        private SimulationManager manager;
        private ComparisonManager pair;
        private HUDController hud;
        private bool previousAsyncCompilation;
        private Keyboard keyboard;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            var view = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
            view.position = new Rect(0, 0, 1280, 760); view.Show(); view.Focus();
            yield return new EnterPlayMode();
            previousAsyncCompilation = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/Simulation.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            pair = Object.FindAnyObjectByType<ComparisonManager>(); manager = pair.Primary;
            hud = Object.FindAnyObjectByType<HUDController>();
            manager.AutomaticUpdate = false; pair.AutomaticUpdate = false;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            pair.StopComparison();
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            ShaderUtil.allowAsyncCompilation = previousAsyncCompilation;
            yield return new ExitPlayMode();
        }

        private void Submit(string name)
        {
            var button = hud.Root.Q<Button>(name); Assert.That(button, Is.Not.Null); button.Focus();
            using (var evt = NavigationSubmitEvent.GetPooled()) button.SendEvent(evt);
        }
        private void Field(string slot, string field, string value) => hud.Root.Q<TextField>("param-" + slot + "-" + field).value = value;
        private string Text(string name) => hud.Root.Q<Label>(name).text;
        private void StartPair()
        {
            hud.Root.Q<Toggle>("comparison-toggle").value = true;
            hud.Root.Q<DropdownField>("comparison-scenario").index = 1;
            Submit("start-button");
        }

        [Test]
        public void MenuDraftIsAppliedOnlyWhenStartingAndNeverChangesAuthoredAssets()
        {
            string original = JsonUtility.ToJson(ScenarioTestAssets.Load("Correcta"));
            Submit("menu-parameters-button");
            Field("a", "vertical", "0,5"); Field("a", "lateral", "-2"); Field("a", "distance", "4000"); Field("a", "speed", "50");
            Submit("apply-parameters-button");
            Assert.That(hud.ParametersOpen, Is.False); Assert.That(hud.MenuOpen, Is.True);
            Assert.That(manager.Parameters.InitialDistanceMetres, Is.EqualTo(8000));
            Submit("start-button"); manager.Advance(20);
            Assert.That(manager.DurationSeconds, Is.EqualTo(86));
            Assert.That(manager.CurrentState.DistanceMetres, Is.EqualTo(3000));
            Assert.That(Angles.ToDegrees(manager.CurrentState.Measurements.Value.VerticalDeviationRadians), Is.EqualTo(.5).Within(1e-10));
            Assert.That(manager.CurrentState.Status.Lateral, Is.EqualTo(LateralStatus.Left));
            Assert.That(Text("scenario-name"), Does.Contain("ajustado"));
            Assert.That(JsonUtility.ToJson(ScenarioTestAssets.Load("Correcta")), Is.EqualTo(original));
        }

        [Test]
        public void LiveEditsCancelSafelyApplyAtIdleAndPersistThroughRestart()
        {
            Submit("start-button"); manager.SetSpeed(2); manager.Advance(5);
            Submit("parameters-button"); Field("a", "vertical", "1"); Submit("cancel-parameters-button");
            Assert.That(manager.TimeSeconds, Is.EqualTo(10)); Assert.That(manager.Parameters.VerticalOffsetRadians, Is.Zero);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Submit("parameters-button"); Field("a", "vertical", "0.5"); Submit("apply-parameters-button");
            Assert.That(manager.TimeSeconds, Is.Zero); Assert.That(manager.Speed, Is.EqualTo(2));
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Submit("play-button"); manager.Advance(1); Submit("restart-button");
            Assert.That(Angles.ToDegrees(manager.Parameters.VerticalOffsetRadians), Is.EqualTo(.5).Within(1e-10));
            Submit("parameters-button"); Submit("defaults-parameters-button"); Submit("apply-parameters-button");
            Assert.That(manager.CurrentScenario, Is.SameAs(ScenarioTestAssets.Load("Correcta")));
            Assert.That(manager.Parameters.VerticalOffsetRadians, Is.Zero);
        }

        [Test]
        public void InvalidSecondEditorCannotPartiallyApplyComparisonAndValidPairUsesDifferentDurations()
        {
            StartPair(); pair.Advance(25);
            Object.FindAnyObjectByType<CameraRig>().Select(CameraView.Free);
            var beforeA = manager.Parameters; var beforeB = pair.Secondary.Parameters;
            Submit("parameters-button"); Field("a", "vertical", "0.5"); Field("b", "speed", "0"); Submit("apply-parameters-button");
            Assert.That(hud.ParametersOpen, Is.True); Assert.That(Text("parameters-error"), Does.StartWith("B ·"));
            Assert.That(manager.Parameters, Is.SameAs(beforeA)); Assert.That(pair.Secondary.Parameters, Is.SameAs(beforeB));
            Assert.That(pair.TimeSeconds, Is.EqualTo(25)); Assert.That(pair.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Field("b", "speed", "35"); Submit("apply-parameters-button");
            Assert.That(pair.TimeSeconds, Is.Zero); Assert.That(pair.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.That(Object.FindAnyObjectByType<CameraRig>().SelectedView, Is.EqualTo(CameraView.Free));
            Assert.That(Angles.ToDegrees(manager.Parameters.VerticalOffsetRadians), Is.EqualTo(.5).Within(1e-10));
            Assert.That(pair.Secondary.Parameters.GroundSpeedMetresPerSecond, Is.EqualTo(35));
            Submit("play-button"); pair.Advance(120);
            Assert.That(manager.CurrentState.IsFinished, Is.True); Assert.That(pair.Secondary.CurrentState.IsFinished, Is.False);
            Submit("info-button");
            Assert.That(Text("info-b-current"), Does.Contain("237.1 s"));
            Assert.That(Text("info-a-current"), Does.Contain("3.5°"));
            Assert.That(Text("info-a-example"), Does.Contain("Ejemplo original"));
        }

        [Test]
        public void ChangingMenuSelectionClearsOnlyThatSlotsDraft()
        {
            hud.Root.Q<Toggle>("comparison-toggle").value = true;
            Submit("menu-parameters-button"); Field("a", "speed", "50"); Field("b", "speed", "35"); Submit("apply-parameters-button");
            Submit("scenario-2"); Submit("start-button");
            Assert.That(manager.CurrentScenario, Is.SameAs(ScenarioTestAssets.Load("Baja")));
            Assert.That(manager.Parameters.GroundSpeedMetresPerSecond, Is.EqualTo(70));
            Assert.That(pair.Secondary.Parameters.GroundSpeedMetresPerSecond, Is.EqualTo(35));
        }

        [Test]
        public void LiveEditsRemainInTheSameMenuSelectionAndSwitchingScenarioClearsThem()
        {
            Submit("start-button"); Submit("parameters-button"); Field("a", "vertical", "0.5"); Submit("apply-parameters-button");
            Submit("menu-button");
            Assert.That(Text("selection-parameters-summary"), Does.Contain("0.5°"));
            Submit("start-button");
            Assert.That(Angles.ToDegrees(manager.Parameters.VerticalOffsetRadians), Is.EqualTo(.5).Within(1e-10));
            Submit("menu-button"); Submit("scenario-2");
            Assert.That(Text("selection-parameters-summary"), Is.Empty);
            Submit("start-button");
            Assert.That(manager.CurrentScenario, Is.SameAs(ScenarioTestAssets.Load("Baja")));
        }

        [Test]
        public void EducationalPanelDescribesEveryScenarioAndNeverResumesOnClose()
        {
            foreach (string name in new[] { "Correcta", "Alta", "Baja", "Izquierda", "Derecha" })
            {
                manager.LoadScenario(ScenarioTestAssets.Load(name)); hud.CloseMenu(); manager.Play(); manager.Advance(1);
                Submit("info-button");
                Assert.That(hud.InfoOpen, Is.True); Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
                Assert.That(Text("info-a-title"), Does.Contain(name));
                Assert.That(Text("info-a-example"), Does.Contain(ScenarioTestAssets.Load(name).EducationalText));
                Assert.That(Text("info-a-current"), Does.Contain("PAPI inicial:"));
                Submit("close-info-button");
                Assert.That(hud.InfoOpen, Is.False); Assert.That(manager.TimeSeconds, Is.EqualTo(1));
                Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            }
        }

        [Test]
        public void TypingNumbersKeepsShortcutsLocalAndEscapeClosesEditor()
        {
            var input = Object.FindAnyObjectByType<SimulationInput>(); input.enabled = false;
            keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
            void Press(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key)); InputSystem.Update(); input.ProcessInput();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
            }
            Submit("start-button"); Press(Key.I); Assert.That(hud.InfoOpen, Is.True);
            Press(Key.Escape); Assert.That(hud.InfoOpen, Is.False);
            Press(Key.P); Assert.That(hud.ParametersOpen, Is.True);
            var field = hud.Root.Q<TextField>("param-a-vertical"); field.Focus();
            Assert.That(hud.TextEntryFocused, Is.True);
            Press(Key.Digit3); Press(Key.Minus); Press(Key.R); Press(Key.Space); Press(Key.H);
            Assert.That(hud.HelpOpen, Is.False); Assert.That(hud.ParametersOpen, Is.True);
            Assert.That(manager.Speed, Is.EqualTo(1)); Assert.That(manager.TimeSeconds, Is.Zero);
            using (var evt = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Minus, character = '-' })) field.SendEvent(evt);
            Assert.That(field.value, Does.Contain("-"), "Numeric entry must receive the minus key instead of global shortcut suppression.");
            Press(Key.Escape); Assert.That(hud.ParametersOpen, Is.False); Assert.That(hud.MenuOpen, Is.False);
            Press(Key.F2); Assert.That(hud.InterfaceScalePercent, Is.EqualTo(125));
        }

        [UnityTest]
        public IEnumerator InterfaceScaleKeepsControlsAndAircraftInTheSceneArea()
        {
            StartPair(); pair.Advance(100); pair.Pause();
            var authored = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/_Project/UI/SimulationPanel.asset"); float original = authored.scale;
            foreach (int percent in new[] { 100, 125, 150 })
            {
                hud.SetInterfaceScale(percent); yield return WaitForRuntime(.4);
                Assert.That(hud.Root.Q<Button>("scale-" + percent).ClassListContains("selected"), Is.True);
                Rect bounds = hud.Root.worldBound;
                foreach (string name in new[] { "play-button", "parameters-button", "info-button", "ui-scale", "speed-3", "menu-button" })
                {
                    Rect control = hud.Root.Q(name).worldBound;
                    Assert.That(bounds.Contains(control.min) && bounds.Contains(control.max - Vector2.one), Is.True, name + " must fit at " + percent);
                }
                Assert.That(hud.Root.Q("viewport").worldBound.height, Is.GreaterThan(100));
                Assert.That(authored.scale, Is.EqualTo(original), "Runtime scaling must not modify the authored PanelSettings asset.");
            }
        }

        [UnityTest]
        public IEnumerator CaptureLearningPanelsAndThreeScales()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Learning panel captures require a visible Game View.");
            string directory = Path.Combine(Path.GetTempPath(), "descent-phase6-review"); Directory.CreateDirectory(directory);
            StartPair(); pair.Advance(100); pair.Pause();
            foreach (int percent in new[] { 100, 125, 150 })
            {
                hud.SetInterfaceScale(percent); yield return WaitForRuntime(.4);
                yield return CaptureRenderedFrame(Path.Combine(directory, "Comparison-" + percent + ".png"));
                Submit("parameters-button"); yield return WaitForRuntime(.1);
                yield return CaptureRenderedFrame(Path.Combine(directory, "Parameters-" + percent + ".png"));
                Submit("cancel-parameters-button"); Submit("info-button"); yield return WaitForRuntime(.1);
                yield return CaptureRenderedFrame(Path.Combine(directory, "Learning-" + percent + ".png"));
                Submit("close-info-button");
            }
            Submit("menu-button"); yield return WaitForRuntime(.1);
            yield return CaptureRenderedFrame(Path.Combine(directory, "Menu-150.png"));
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
                if (!hud.BlocksPlayback && cameras.SelectedView != CameraView.Cockpit)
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
