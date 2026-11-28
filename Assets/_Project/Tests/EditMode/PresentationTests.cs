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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Descent.Tests.EditMode
{
    public class PresentationTests
    {
        private SimulationManager manager;
        private AircraftView aircraft;
        private PathRenderer paths;
        private PAPIController papi;
        private bool previousAsyncCompilation;

        [UnitySetUp]
        public IEnumerator OpenRuntimeScene()
        {
            yield return new EnterPlayMode();
            previousAsyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/Simulation.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            manager = Object.FindAnyObjectByType<SimulationManager>();
            aircraft = Object.FindAnyObjectByType<AircraftView>();
            paths = Object.FindAnyObjectByType<PathRenderer>();
            papi = Object.FindAnyObjectByType<PAPIController>();
            Assert.That(manager, Is.Not.Null);
            manager.AutomaticUpdate = false;
        }

        [UnityTearDown]
        public IEnumerator CloseRuntimeScene()
        {
            ShaderUtil.allowAsyncCompilation = previousAsyncCompilation;
            yield return new ExitPlayMode();
        }

        [Test]
        public void SceneInitializesAircraftPathsPapiAndTextWithoutStartingPlayback()
        {
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.That(aircraft.transform.position.y, Is.EqualTo(434.98).Within(0.01));
            Assert.That(aircraft.transform.position.z, Is.EqualTo(-8000));
            Assert.That(paths.ActualPath.positionCount, Is.EqualTo(2));
            Assert.That(paths.ReferencePath.childCount, Is.EqualTo(1), "The repeated dash material uses one reference ribbon.");
            Assert.That(papi.Reading.Value.WhiteLightCount, Is.EqualTo(2));
            Assert.That(Object.FindAnyObjectByType<HUDController>().Root.Q<Label>("vertical-status").text, Does.Contain("En senda"));
            Assert.That(Camera.main.farClipPlane, Is.GreaterThan(10000));
            Assert.That(Object.FindObjectsByType<Collider>(), Is.Empty);
        }

        [Test]
        public void IntegratedJetPreservesMetreScaleAxesAndUrpMaterials()
        {
            Assert.That(aircraft.transform.childCount, Is.EqualTo(1), "Only the replacement visual branch should remain.");
            Assert.That(aircraft.transform.GetChild(0).name, Is.EqualTo("DescentJet"));
            Transform Find(string name) => aircraft.GetComponentsInChildren<Transform>().Single(t => t.name == name);
            Vector3 nose = aircraft.transform.InverseTransformPoint(Find("NoseReference").position);
            Vector3 tail = aircraft.transform.InverseTransformPoint(Find("TailReference").position);
            Vector3 right = aircraft.transform.InverseTransformPoint(Find("RightWingReference").position);
            Vector3 ground = aircraft.transform.InverseTransformPoint(Find("GroundReference").position);
            Assert.That(nose.z - tail.z, Is.EqualTo(14.95).Within(0.002));
            Assert.That(right.x, Is.EqualTo(5.5).Within(0.002));
            Assert.That(ground.y, Is.EqualTo(0.4).Within(0.002));
            long triangles = 0;
            foreach (MeshFilter filter in aircraft.GetComponentsInChildren<MeshFilter>())
                for (int i = 0; i < filter.sharedMesh.subMeshCount; i++) triangles += filter.sharedMesh.GetIndexCount(i) / 3;
            Assert.That(triangles, Is.InRange(4000, 15000));
            foreach (Renderer renderer in aircraft.GetComponentsInChildren<Renderer>())
                foreach (Material material in renderer.sharedMaterials)
                {
                    Assert.That(material, Is.Not.Null);
                    Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
                }
        }

        [TestCase("Correcta")]
        [TestCase("Alta")]
        [TestCase("Baja")]
        [TestCase("Izquierda")]
        [TestCase("Derecha")]
        public void JetClearsRunwayAtTouchdownWithoutMovingSimulationTrackingPoint(string name)
        {
            manager.LoadScenario(ScenarioTestAssets.Load(name));
            manager.Play();
            manager.Advance(manager.Parameters.DurationSeconds + 1);
            Assert.That(aircraft.transform.position, Is.EqualTo(new Vector3(0, 0, 300)));
            Assert.That(manager.CurrentState.IsFinished, Is.True);
            foreach (Renderer renderer in aircraft.GetComponentsInChildren<Renderer>())
                Assert.That(renderer.bounds.min.y, Is.GreaterThanOrEqualTo(-0.001f), name + ": " + renderer.name + " intersects the runway.");
        }

        [UnityTest]
        public IEnumerator CockpitTracksJetAnchorAndRestoresExteriorForEveryScenario()
        {
            Object.FindAnyObjectByType<HUDController>().CloseMenu();
            CameraRig rig = Object.FindAnyObjectByType<CameraRig>();
            Transform cockpit = aircraft.GetComponentsInChildren<Transform>().Single(t => t.name == "CockpitAnchor");
            foreach (string name in new[] { "Correcta", "Alta", "Baja", "Izquierda", "Derecha" })
            {
                manager.LoadScenario(ScenarioTestAssets.Load(name));
                manager.Play();
                manager.Advance(100);
                manager.Pause();
                rig.Select(CameraView.Cockpit);
                yield return WaitForCameraTransition();
                Assert.That(Vector3.Distance(Camera.main.transform.position, cockpit.position), Is.LessThan(0.01), name);
                Assert.That(Vector3.Dot(Camera.main.transform.forward, aircraft.transform.forward), Is.GreaterThan(0.999), name);
                foreach (Renderer renderer in aircraft.GetComponentsInChildren<Renderer>()) Assert.That(renderer.enabled, Is.False);
                rig.Select(CameraView.Chase);
                yield return WaitForCameraTransition();
                foreach (Renderer renderer in aircraft.GetComponentsInChildren<Renderer>()) Assert.That(renderer.enabled, Is.True);
            }
        }

        private static IEnumerator WaitForCameraTransition()
        {
            double target = Time.unscaledTimeAsDouble + 0.4;
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            while (Time.unscaledTimeAsDouble < target && timeout.Elapsed.TotalSeconds < 5) yield return null;
            Assert.That(Time.unscaledTimeAsDouble, Is.GreaterThanOrEqualTo(target));
        }

        [TestCase("Correcta", 434.98, 0, 2, "EN SENDA / CENTRADA")]
        [TestCase("Alta", 580.39, 0, 4, "ALTA / CENTRADA")]
        [TestCase("Baja", 289.84, 0, 0, "BAJA / CENTRADA")]
        [TestCase("Izquierda", 434.98, -289.84, 2, "EN SENDA / IZQUIERDA")]
        [TestCase("Derecha", 434.98, 289.84, 2, "EN SENDA / DERECHA")]
        public void SceneViewsFollowEachScenarioUsingIndependentExpectedValues(string name, double height, double x, int white, string label)
        {
            manager.LoadScenario(ScenarioTestAssets.Load(name));
            Assert.That(aircraft.transform.position.x, Is.EqualTo(x).Within(0.01));
            Assert.That(aircraft.transform.position.y, Is.EqualTo(height).Within(0.01));
            Vector3 lineStart = paths.ActualPath.GetPosition(0);
            Assert.That(lineStart.x, Is.EqualTo(x).Within(0.01));
            Assert.That(lineStart.y, Is.EqualTo(height + 0.05).Within(0.01));
            Assert.That(paths.ActualPath.GetPosition(1), Is.EqualTo(new Vector3(0, 0.05f, 300)));
            LineRenderer firstDash = paths.ReferencePath.GetChild(0).GetComponent<LineRenderer>();
            Assert.That(firstDash.GetPosition(0).x, Is.Zero);
            Assert.That(firstDash.GetPosition(0).y, Is.EqualTo(435.03).Within(0.01));
            Assert.That(papi.Reading.Value.WhiteLightCount, Is.EqualTo(white));
            var hud = Object.FindAnyObjectByType<HUDController>().Root;
            string labels = (hud.Q<Label>("vertical-status").text + " / " + hud.Q<Label>("lateral-status").text).ToUpperInvariant();
            foreach (string part in label.Split('/')) Assert.That(labels, Does.Contain(part.Trim()));
            Renderer[] lenses = papi.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Luz ")).OrderBy(r => r.name).ToArray();
            Assert.That(lenses.Length, Is.EqualTo(4));
            for (int i = 0; i < 4; i++)
            {
                var properties = new MaterialPropertyBlock();
                lenses[i].GetPropertyBlock(properties);
                Color color = properties.GetColor("_BaseColor");
                Assert.That(color.r, Is.GreaterThan(2.9));
                Assert.That(color.g, Is.EqualTo(i < white ? 3f : 0.015f).Within(0.001));
            }
        }

        [Test]
        public void InterpolatedPositionMatchesAnalyticalPositionAtRenderedTimeAndPauseSnaps()
        {
            manager.SetSpeed(4);
            manager.Play();
            manager.Advance(0.02);
            aircraft.RenderInterpolated(0.25f);
            Assert.That(aircraft.RenderedTimeSeconds, Is.EqualTo(0.02).Within(1e-12));
            Assert.That(aircraft.transform.position.z, Is.EqualTo(-7998.6).Within(0.001));
            Assert.That(aircraft.transform.position.y, Is.EqualTo(434.91119716).Within(0.001));
            Assert.That(Vector3.Distance(aircraft.transform.forward, new Vector3(0, -0.052335956f, 0.998629535f)), Is.LessThan(1e-6));
            manager.Pause();
            Assert.That(aircraft.RenderedTimeSeconds, Is.EqualTo(0.08).Within(1e-12));
            Assert.That(aircraft.transform.position.z, Is.EqualTo(-7994.4).Within(0.001));
        }

        [Test]
        public void RestartAndReenableDiscardStaleInterpolationHistory()
        {
            manager.Play();
            manager.Advance(50);
            aircraft.RenderInterpolated(1);
            manager.Restart();
            Assert.That(aircraft.transform.position.z, Is.EqualTo(-8000));
            Assert.That(aircraft.RenderedTimeSeconds, Is.Zero);
            aircraft.enabled = false;
            manager.Play();
            manager.Advance(100);
            Assert.That(aircraft.transform.position.z, Is.EqualTo(-8000));
            aircraft.enabled = true;
            Assert.That(aircraft.transform.position.z, Is.EqualTo(-1000));
        }

        [Test]
        public void FinishedSceneSnapsToAimingPointAndShowsUnavailablePapi()
        {
            manager.Play();
            manager.Advance(1000);
            Assert.That(aircraft.transform.position, Is.EqualTo(new Vector3(0, 0, 300)));
            Assert.That(papi.Reading.HasValue, Is.False);
            Assert.That(Object.FindAnyObjectByType<HUDController>().Root.Q<Label>("papi-reading").text, Does.Contain("no disponible"));
        }

        [Test]
        public void PathVisibilityDoesNotChangeSimulationAndSurvivesScenarioReload()
        {
            paths.SetVisible(false);
            Assert.That(paths.ActualPath.enabled, Is.False);
            Assert.That(paths.ReferencePath.gameObject.activeSelf, Is.False);
            manager.LoadScenario(ScenarioTestAssets.Load("Alta"));
            Assert.That(paths.ActualPath.enabled, Is.False);
            paths.SetVisible(true);
            Assert.That(paths.ActualPath.enabled, Is.True);
            Assert.That(paths.ReferencePath.gameObject.activeSelf, Is.True);
            Assert.That(manager.CurrentState.TimeSeconds, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RenderRepresentativeApproachesAndPapiForVisualReview()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Run Unity without -nographics to validate rendering and capture review images.");
            Assert.That(GraphicsSettings.currentRenderPipeline, Is.Not.Null);
            string directory = Path.Combine(Path.GetTempPath(), "descent-phase3-review");
            Directory.CreateDirectory(directory);
            Object.FindAnyObjectByType<HUDController>().CloseMenu();
            foreach (string name in new[] { "Correcta", "Alta", "Baja", "Izquierda", "Derecha" })
            {
                manager.LoadScenario(ScenarioTestAssets.Load(name));
                manager.Play();
                manager.Advance(105);
                manager.Pause();
                double target = Time.fixedTimeAsDouble + 3 * Time.fixedDeltaTime;
                var timeout = System.Diagnostics.Stopwatch.StartNew();
                while (Time.fixedTimeAsDouble < target && timeout.Elapsed.TotalSeconds < 5) yield return null;
                Assert.That(Time.fixedTimeAsDouble, Is.GreaterThanOrEqualTo(target));
                Camera camera = Camera.main;
                Assert.That(Vector3.Distance(camera.transform.position, aircraft.transform.position), Is.InRange(70f, 95f), "Follow camera must catch up before capture.");
                Capture(camera, Path.Combine(directory, name + ".png"));
                if (name == "Correcta" || name == "Alta" || name == "Baja")
                {
                    Object.FindAnyObjectByType<CameraRig>().enabled = false;
                    camera.transform.position = new Vector3(-19.5f, 2, 280);
                    camera.transform.LookAt(new Vector3(-19.5f, 0.5f, 300));
                    Capture(camera, Path.Combine(directory, "PAPI-" + name + ".png"));
                    Object.FindAnyObjectByType<CameraRig>().enabled = true;
                }
            }
        }

        private static void Capture(Camera camera, string path)
        {
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                pixels.Apply();
                Color32[] colors = pixels.GetPixels32();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
                Assert.That(colors.Count(c => c.r > 240 && c.b > 240 && c.g < 30), Is.LessThan(100), "Missing-shader magenta must not dominate the image.");
                Assert.That(colors.Count(c => c.r < 20 && c.g > 240 && c.b > 240), Is.LessThan(100), "Shader-compilation placeholders must not appear in review captures.");
                Assert.That(colors.Distinct().Count(), Is.GreaterThan(3), "The camera must render scene geometry even without world-space font antialiasing.");
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }
    }
}
