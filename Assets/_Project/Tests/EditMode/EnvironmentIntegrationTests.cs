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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Descent.Tests.EditMode
{
    public class EnvironmentIntegrationTests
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
        public void TimePresetsRotateSunAndChangeSurfaceIlluminationWithoutChangingFlight()
        {
            var lighting = Object.FindAnyObjectByType<TimeOfDayController>(); lighting.enabled = false;
            manager.LoadScenario(ScenarioTestAssets.Load("Correcta")); manager.Play(); manager.Advance(10); manager.Pause();
            var before = manager.CurrentState;
            var sun = GameObject.Find("Sun").GetComponent<Light>();
            lighting.SetHour(12);
            Assert.That(Quaternion.Angle(sun.transform.rotation, Quaternion.Euler(65, -28, 0)), Is.LessThan(.01));
            Assert.That(sun.intensity, Is.EqualTo(1.3f).Within(.001));
            Color noon = sun.color;
            lighting.SetHour(17.5f); Assert.That(sun.color.g, Is.LessThan(noon.g));
            lighting.SetHour(21); Assert.That(sun.intensity, Is.Zero);
            Assert.That(GameObject.Find("Moon fill").GetComponent<Light>().intensity, Is.EqualTo(.45f).Within(.001));
            Assert.That(RenderSettings.ambientSkyColor.maxColorComponent, Is.GreaterThan(.2f));
            Assert.That(GameObject.Find("Apron night flood").GetComponent<Light>().intensity, Is.EqualTo(1200));
            Assert.That(manager.CurrentState.Position, Is.EqualTo(before.Position));
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(before.TimeSeconds));
            Assert.That(manager.CurrentState.Papi, Is.EqualTo(before.Papi));
        }

        [Test]
        public void OptionalCycleWrapsMidnightAndRejectsInvalidValuesAtomically()
        {
            var lighting = Object.FindAnyObjectByType<TimeOfDayController>(); lighting.enabled = false;
            lighting.SetHour(23.5f); lighting.SetCycle(true, 5); lighting.AdvanceCycle(12.5);
            Assert.That(lighting.Hour, Is.EqualTo(.5f).Within(.00001));
            lighting.SetCycle(false, 5); lighting.AdvanceCycle(100); Assert.That(lighting.Hour, Is.EqualTo(.5f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => lighting.SetHour(float.NaN));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => lighting.SetCycle(true, 0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => lighting.AdvanceCycle(-1));
            Assert.That(lighting.Hour, Is.EqualTo(.5f)); Assert.That(lighting.CycleEnabled, Is.False);
        }

        [UnityTest]
        public IEnumerator EnvironmentControlsWorkFromMenuAndFlightAndPreservePause()
        {
            var lighting = Object.FindAnyObjectByType<TimeOfDayController>(); lighting.enabled = false;
            Submit("menu-environment-button"); yield return null;
            Assert.That(hud.EnvironmentOpen && hud.BlocksPlayback, Is.True);
            rootCheck();
            hud.Root.Q<Slider>("environment-hour").value = 6.5f; Assert.That(lighting.Hour, Is.EqualTo(6.5f));
            hud.Root.Q<Toggle>("environment-cycle").value = true;
            hud.Root.Q<DropdownField>("environment-speed").value = "1 min";
            Assert.That(lighting.CycleEnabled, Is.True); Assert.That(lighting.CycleMinutes, Is.EqualTo(1));
            lighting.SetCycle(false, 5); Submit("night-button"); Assert.That(lighting.Hour, Is.EqualTo(21));
            Submit("close-environment-button"); Assert.That(hud.MenuOpen, Is.True);
            hud.CloseMenu(); manager.Play(); Submit("environment-button");
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Submit("noon-button"); Submit("close-environment-button");
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            var keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
            try
            {
                void Press(Key key)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(key)); InputSystem.Update();
                    Object.FindAnyObjectByType<SimulationInput>().ProcessInput();
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
                }
                Press(Key.L); Assert.That(hud.EnvironmentOpen, Is.True);
                Press(Key.Space); Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
                Press(Key.Escape); Assert.That(hud.EnvironmentOpen, Is.False); Assert.That(hud.MenuOpen, Is.False);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
            void rootCheck() => Assert.That(hud.Root.Q("environment-overlay").ClassListContains("hidden"), Is.False);
        }

        [Test]
        public void AircraftFinishMapsAndReflectionProbesAreConfiguredForDifferentSurfaces()
        {
            string root = "Assets/_Project/Models/DescentJet/";
            var paint = AssetDatabase.LoadAssetAtPath<Material>(root + "Materials/Airframe_Ivory.mat");
            var tyres = AssetDatabase.LoadAssetAtPath<Material>(root + "Materials/Tyres_And_Intake.mat");
            var canopy = AssetDatabase.LoadAssetAtPath<Material>(root + "Materials/Canopy_Teal.mat");
            Assert.That(paint.GetTexture("_BaseMap"), Is.Not.Null); Assert.That(paint.GetTexture("_BumpMap"), Is.Not.Null);
            Assert.That(paint.GetTexture("_MetallicGlossMap"), Is.Not.Null);
            Assert.That(canopy.GetFloat("_Smoothness"), Is.GreaterThan(paint.GetFloat("_Smoothness")));
            Assert.That(tyres.GetFloat("_Smoothness"), Is.LessThan(paint.GetFloat("_Smoothness")));
            var normal = (TextureImporter)AssetImporter.GetAtPath(root + "Finishes/PanelNormal.png");
            Assert.That(normal.textureType, Is.EqualTo(TextureImporterType.NormalMap)); Assert.That(normal.mipmapEnabled, Is.True);
            var probes = Object.FindObjectsByType<ReflectionProbe>(); Assert.That(probes.Length, Is.EqualTo(2));
            foreach (var probe in probes) { Assert.That(probe.mode, Is.EqualTo(ReflectionProbeMode.Realtime)); Assert.That(probe.refreshMode, Is.EqualTo(ReflectionProbeRefreshMode.ViaScripting)); }
            Assert.That(GameObject.Find("Escenario regional").GetComponentsInChildren<MeshFilter>().Count(m => m.name.Contains("Airframe_Ivory")), Is.GreaterThan(0));
            Assert.That(Object.FindObjectsByType<AircraftView>(FindObjectsInactive.Include).Length, Is.EqualTo(2), "Parked aircraft have no flight views");
        }

        [Test]
        public void DecorativeRunwaysHaveNoSimulationControllersOrColliders()
        {
            Transform scenery = GameObject.Find("Escenario regional").transform;
            Assert.That(scenery.GetComponentsInChildren<SimulationManager>(), Is.Empty);
            Assert.That(scenery.GetComponentsInChildren<Collider>(), Is.Empty);
            foreach (var filter in scenery.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.name.Contains("Foliage") && !filter.name.Contains("Bark") && !filter.name.Contains("LeafSage")) continue;
                Mesh treeMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Scenery/" + filter.name + ".asset");
                foreach (Vector3 p in treeMesh.vertices)
                    Assert.That(p.x > 335 && p.x < 695 && p.z > 375 && p.z < 965, Is.False, "Vegetation must not grow through the terminal or paved apron");
            }
            Mesh jets = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Scenery/Chunk_Airframe_Ivory_0.asset");
            foreach (Vector3 p in jets.vertices)
                Assert.That((p.x > 79 && p.x < 245 && p.z > 460 && p.z < 820) || (p.x > 335 && p.x < 695 && p.z > 375 && p.z < 925), Is.True, "Parked jets must fit on paved stands");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Scenery/Chunk_Asphalt_1.asset");
            Assert.That(mesh.vertices.Any(p => Mathf.Abs(p.x - 935) < .01 && p.z > 1500), Is.True, "The parallel cosmetic runway's edge is present");
            Transform runway = GameObject.Find("Pista 2000 × 24 m").transform;
            Assert.That(runway.position, Is.EqualTo(new Vector3(0, -.05f, 1000)));
            Assert.That(runway.localScale, Is.EqualTo(new Vector3(24, .1f, 2000)));
        }

        [UnityTest]
        public IEnumerator ReflectionCubemapActuallyUpdatesBetweenNoonAndNight()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Reflection readback requires a graphics device");
            var lighting = Object.FindAnyObjectByType<TimeOfDayController>();
            Assert.That(QualitySettings.realtimeReflectionProbes, Is.True);
            ReflectionProbe probe = GameObject.Find("Approach environment reflection").GetComponent<ReflectionProbe>();
            lighting.SetHour(12); yield return WaitForRuntime(2.5);
            float noon = ReadSky(probe);
            lighting.SetHour(21); yield return WaitForRuntime(2.5);
            float night = ReadSky(probe);
            Assert.That(noon, Is.GreaterThan(.05f), "The probe must render illuminated sky");
            Assert.That(noon, Is.GreaterThan(night + .03f), "The captured reflection must respond to the selected hour");
        }

        private static float ReadSky(ReflectionProbe probe)
        {
            Assert.That(probe.texture, Is.InstanceOf<RenderTexture>());
            var cube = (RenderTexture)probe.texture; Assert.That(cube.IsCreated(), Is.True);
            var previous = RenderTexture.active;
            var pixel = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            try
            {
                Graphics.SetRenderTarget(cube, 0, CubemapFace.PositiveY);
                pixel.ReadPixels(new Rect(cube.width / 2, cube.height / 2, 1, 1), 0, 0); pixel.Apply();
                return pixel.GetPixel(0, 0).maxColorComponent;
            }
            finally { RenderTexture.active = previous; Object.Destroy(pixel); }
        }

        [UnityTest]
        public IEnumerator ReviewLightingAndMaterialsAcrossCamerasAndUiScales()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Visible Game View required");
            string directory = Path.Combine(Path.GetTempPath(), "descent-environment-review"); Directory.CreateDirectory(directory);
            hud.CloseMenu(); var lighting = Object.FindAnyObjectByType<TimeOfDayController>();
            var cameras = Object.FindAnyObjectByType<CameraRig>();
            manager.LoadScenario(ScenarioTestAssets.Load("Correcta")); manager.Play(); manager.Advance(114); manager.Pause();
            foreach (float hour in new[] { 8f, 12f, 17.5f, 21f })
            {
                lighting.SetHour(hour); yield return WaitForRuntime(2.5);
                foreach (CameraView view in System.Enum.GetValues(typeof(CameraView)))
                {
                    cameras.Select(view); yield return WaitForRuntime(.4);
                    yield return CaptureRenderedFrame(Path.Combine(directory, hour + "-" + view + ".png"));
                }
                CaptureDetail(directory, hour + "-Aircraft", true);
                CaptureDetail(directory, hour + "-Airport", false);
            }
            pair.StartComparison(ScenarioTestAssets.Load("Correcta"), ScenarioTestAssets.Load("Alta")); pair.Play(); pair.Advance(100); pair.Pause();
            foreach (float hour in new[] { 12f, 21f })
            {
                lighting.SetHour(hour); yield return WaitForRuntime(2.5);
                foreach (CameraView view in System.Enum.GetValues(typeof(CameraView)))
                {
                    cameras.Select(view); yield return WaitForRuntime(.4);
                    yield return CaptureRenderedFrame(Path.Combine(directory, "AB-" + hour + "-" + view + ".png"));
                }
            }
            hud.ToggleEnvironment();
            foreach (int scale in new[] { 100, 125, 150 })
            {
                hud.SetInterfaceScale(scale); yield return WaitForRuntime(.4);
                Rect pane = hud.Root.Q("environment-overlay").Q<ScrollView>().worldBound;
                Assert.That(pane.xMin, Is.GreaterThanOrEqualTo(0));
                Assert.That(pane.xMax, Is.LessThanOrEqualTo(hud.Root.resolvedStyle.width));
                Assert.That(pane.yMax, Is.LessThanOrEqualTo(hud.Root.resolvedStyle.height));
                yield return CaptureRenderedFrame(Path.Combine(directory, "Environment-" + scale + ".png"));
            }
            hud.ToggleEnvironment();
        }

        private void CaptureDetail(string directory, string name, bool aircraft)
        {
            var camera = new GameObject("Finish review camera").AddComponent<Camera>(); camera.CopyFrom(Camera.main);
            camera.enabled = false; camera.rect = new Rect(0, 0, 1, 1); camera.aspect = 16f / 9;
            camera.orthographic = false; camera.fieldOfView = aircraft ? 42 : 55;
            Vector3 jet = Object.FindObjectsByType<AircraftView>().First(a => Vector3.Distance(a.transform.position, new Vector3(manager.CurrentState.Position.X, manager.CurrentState.Position.Y, manager.CurrentState.Position.Z)) < .01f).transform.position;
            camera.transform.position = aircraft ? jet + new Vector3(17, 9, 17) : new Vector3(1450, 1000, -350);
            camera.transform.LookAt(aircraft ? jet + Vector3.up * 2 : new Vector3(500, 0, 850));
            var target = RenderTexture.GetTemporary(1600, 900, 24); var previous = RenderTexture.active;
            var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); pixels.Apply();
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.Destroy(pixels); Object.Destroy(camera.gameObject); }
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
