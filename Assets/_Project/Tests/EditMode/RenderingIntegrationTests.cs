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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Descent.Tests.EditMode
{
    public class RenderingIntegrationTests
    {
        private SimulationManager manager;
        private ComparisonManager pair;
        private HUDController hud;
        private bool previousAsyncCompilation;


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
            ShaderUtil.allowAsyncCompilation = previousAsyncCompilation;
            yield return new ExitPlayMode();
        }

        private void Submit(string name)
        {
            var button = hud.Root.Q<Button>(name); Assert.That(button, Is.Not.Null); button.Focus();
            using (var evt = NavigationSubmitEvent.GetPooled()) button.SendEvent(evt);
        }
        [Test]
        public void RenderingProfileEnablesHdrMsaaBloomAndBoundedShadows()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Assert.That(pipeline, Is.SameAs(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/_Project/Rendering/DescentPipeline.asset")));
            Assert.That(pipeline.supportsHDR, Is.True); Assert.That(pipeline.msaaSampleCount, Is.EqualTo(4));
            Assert.That(pipeline.shadowDistance, Is.EqualTo(500)); Assert.That(pipeline.shadowCascadeCount, Is.EqualTo(2));
            Assert.That(pipeline.supportsCameraDepthTexture || pipeline.supportsCameraOpaqueTexture, Is.False);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/_Project/Rendering/DescentRenderer.asset");
            Assert.That(renderer.renderingMode, Is.EqualTo(RenderingMode.Forward)); Assert.That(renderer.rendererFeatures, Is.Empty);
            var volume = Object.FindAnyObjectByType<Volume>();
            Assert.That(volume.isGlobal, Is.True);
            Assert.That(volume.sharedProfile.TryGet(out Bloom bloom), Is.True); Assert.That(bloom.intensity.value, Is.EqualTo(.3f));
            Assert.That(volume.sharedProfile.TryGet(out Tonemapping tone), Is.True); Assert.That(tone.mode.value, Is.EqualTo(TonemappingMode.Neutral));
            Assert.That(Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing, Is.True);
            Assert.That(RenderSettings.fogDensity, Is.EqualTo(.000035f));
        }

        [Test]
        public void SharedReferenceRibbonPreservesNinetyMetreDashesAndSixtyMetreGaps()
        {
            pair.StartComparison(ScenarioTestAssets.Load("Correcta"), ScenarioTestAssets.Load("Alta"));
            var paths = Object.FindObjectsByType<PathRenderer>(); Assert.That(paths.Length, Is.EqualTo(2));
            Material shared = null;
            foreach (var path in paths)
            {
                Assert.That(path.ReferencePath.childCount, Is.EqualTo(1));
                var line = path.ReferencePath.GetChild(0).GetComponent<LineRenderer>();
                Assert.That(line.positionCount, Is.EqualTo(2));
                Assert.That(line.GetPosition(0).x, Is.Zero);
                Assert.That(line.GetPosition(0).y, Is.EqualTo(435.034f).Within(.002));
                Assert.That(line.GetPosition(0).z, Is.EqualTo(-8000));
                Assert.That(line.GetPosition(1), Is.EqualTo(new Vector3(0, .05f, 300)));
                Assert.That(line.textureMode, Is.EqualTo(LineTextureMode.Tile)); Assert.That(line.textureScale.x, Is.EqualTo(1f / 150).Within(1e-9));
                if (shared != null) Assert.That(line.sharedMaterial, Is.SameAs(shared));
                shared = line.sharedMaterial;
            }
            var mask = shared.GetTexture("_BaseMap") as Texture2D;
            Assert.That(mask.width, Is.EqualTo(150)); Assert.That(mask.height, Is.EqualTo(1));
            for (int i = 0; i < 150; i++) Assert.That(mask.GetPixel(i, 0).a, Is.EqualTo(i < 90 ? 1 : 0));
            Assert.That(shared.IsKeywordEnabled("_ALPHATEST_ON"), Is.True);
        }

        [UnityTest]
        public IEnumerator CockpitMagnifierShowsAllFivePatternsAtEightKilometresWithoutMovingUnits()
        {
            string directory = Path.Combine(Path.GetTempPath(), "descent-phase7-review"); Directory.CreateDirectory(directory);
            hud.CloseMenu();
            var cameras = Object.FindAnyObjectByType<CameraRig>(); var aid = Object.FindAnyObjectByType<PapiVisibilityAid>();
            var papi = Object.FindAnyObjectByType<PAPIController>();
            string[] names = { "Correcta", "Alta", "Baja", "Izquierda", "Derecha" }; int[] whites = { 2, 4, 0, 2, 2 };
            for (int scenario = 0; scenario < names.Length; scenario++)
            {
                manager.LoadScenario(ScenarioTestAssets.Load(names[scenario])); cameras.Select(CameraView.Cockpit);
                yield return WaitForRuntime(.4);
                Assert.That(aid.IsVisible, Is.True); Assert.That(aid.PhysicalSpanPixels, Is.LessThan(1));
                Assert.That(hud.Root.Q<Label>("magnifier-distance").text, Does.Contain("8000 m"));
                for (int light = 0; light < 4; light++)
                {
                    Assert.That(papi.GetLensWorldPosition(light), Is.EqualTo(new Vector3(-24 + 3 * light, .5f, 299.6f)));
                    Assert.That(hud.Root.Q<Label>("magnifier-light-" + light).ClassListContains("white-light"), Is.EqualTo(light < whites[scenario]));
                }
                Rect pane = hud.Root.Q("papi-magnifier").worldBound, viewport = hud.Root.Q("viewport").worldBound;
                Assert.That(viewport.Contains(pane.min) && viewport.Contains(pane.max - Vector2.one), Is.True);
                if (!Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                    yield return CaptureRenderedFrame(Path.Combine(directory, "PAPI-8000-" + names[scenario] + ".png"));
            }
        }

        [UnityTest]
        public IEnumerator MagnifierFollowsPrimaryInComparisonAndHidesOutsideCockpitOrAfterCompletion()
        {
            hud.CloseMenu(); var cameras = Object.FindAnyObjectByType<CameraRig>(); var aid = Object.FindAnyObjectByType<PapiVisibilityAid>();
            pair.StartComparison(ScenarioTestAssets.Load("Correcta"), ScenarioTestAssets.Load("Alta")); cameras.Select(CameraView.Cockpit);
            yield return WaitForRuntime(.4);
            Assert.That(aid.IsVisible, Is.True);
            Assert.That(hud.Root.Q<Label>("magnifier-light-2").ClassListContains("red-light"), Is.True);
            Assert.That(hud.Root.Q<Label>("comparison-papi-2").ClassListContains("white-light"), Is.True);
            pair.StartComparison(ScenarioTestAssets.Load("Alta"), ScenarioTestAssets.Load("Correcta"));
            yield return WaitForRuntime(.1);
            Assert.That(hud.Root.Q<Label>("magnifier-light-2").ClassListContains("white-light"), Is.True);
            cameras.Select(CameraView.Chase); yield return WaitForRuntime(.4); Assert.That(aid.IsVisible, Is.False);
            cameras.Select(CameraView.Cockpit); pair.Play(); pair.Advance(1000); yield return WaitForRuntime(.4);
            Assert.That(aid.IsVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator ReferenceRibbonsDoNotAccumulateAfterRepeatedRestarts()
        {
            pair.StartComparison(ScenarioTestAssets.Load("Correcta"), ScenarioTestAssets.Load("Alta"));
            for (int i = 0; i < 12; i++) { pair.Play(); pair.Advance(1); pair.Restart(); }
            yield return null;
            Assert.That(Object.FindObjectsByType<LineRenderer>().Length, Is.EqualTo(4));
            foreach (var path in Object.FindObjectsByType<PathRenderer>()) Assert.That(path.ReferencePath.childCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CaptureLightingPathsAndNearPapiAtAllCameras()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Rendering review requires a visible Game View.");
            string directory = Path.Combine(Path.GetTempPath(), "descent-phase7-review"); Directory.CreateDirectory(directory);
            hud.CloseMenu(); var cameras = Object.FindAnyObjectByType<CameraRig>();
            manager.LoadScenario(ScenarioTestAssets.Load("Alta")); manager.Play(); manager.Advance(100); manager.Pause();
            foreach (CameraView view in System.Enum.GetValues(typeof(CameraView)))
            {
                cameras.Select(view); yield return WaitForRuntime(.4);
                yield return CaptureRenderedFrame(Path.Combine(directory, view + ".png"));
            }
            cameras.Select(CameraView.Cockpit);
            foreach (string name in new[] { "Correcta", "Alta", "Baja" })
            {
                manager.LoadScenario(ScenarioTestAssets.Load(name)); manager.Play(); manager.Advance(7900d / 70); manager.Pause();
                yield return WaitForRuntime(.4);
                yield return CaptureRenderedFrame(Path.Combine(directory, "PAPI-100-" + name + ".png"));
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
