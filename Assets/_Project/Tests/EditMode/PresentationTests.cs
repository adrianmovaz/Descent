using System.Collections;
using System.IO;
using System.Linq;
using Descent.Core;
using Descent.Orchestration;
using Descent.Presentation;
using Descent.UI;
using NUnit.Framework;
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

        [UnitySetUp]
        public IEnumerator OpenRuntimeScene()
        {
            yield return new EnterPlayMode();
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
        public IEnumerator CloseRuntimeScene() { yield return new ExitPlayMode(); }

        [Test]
        public void SceneInitializesAircraftPathsPapiAndTextWithoutStartingPlayback()
        {
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.That(aircraft.transform.position.y, Is.EqualTo(434.98).Within(0.01));
            Assert.That(aircraft.transform.position.z, Is.EqualTo(-8000));
            Assert.That(paths.ActualPath.positionCount, Is.EqualTo(2));
            Assert.That(paths.ReferencePath.childCount, Is.GreaterThan(50));
            Assert.That(papi.Reading.Value.WhiteLightCount, Is.EqualTo(2));
            Assert.That(Object.FindAnyObjectByType<HUDController>().Root.Q<Label>("vertical-status").text, Does.Contain("En senda"));
            Assert.That(Camera.main.farClipPlane, Is.GreaterThan(10000));
            Assert.That(Object.FindObjectsByType<Collider>(), Is.Empty);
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
                Assert.That(Vector3.Distance(camera.transform.position, aircraft.transform.position), Is.InRange(90f, 120f), "Follow camera must catch up before capture.");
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
