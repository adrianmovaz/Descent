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
    public class RenderingArtifactTests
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
        public void TerrainIsAClosedOutwardFacingVolume()
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Scenery/RegionalTerrain.asset");
            Assert.That(mesh.subMeshCount, Is.EqualTo(2));
            var edges = new System.Collections.Generic.Dictionary<(int, int), int>();
            double volume = 0;
            Vector3[] vertices = mesh.vertices; int[] triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                volume += Vector3.Dot(vertices[a], Vector3.Cross(vertices[b], vertices[c])) / 6d;
                Edge(a, b); Edge(b, c); Edge(c, a);
            }
            Assert.That(edges.Values.All(count => count == 2), Is.True, "Every boundary must have a second face; no open terrain edges");
            Assert.That(volume, Is.GreaterThan(12000d * 14000 * 1900), "Normals must enclose a positive solid volume");
            foreach (int index in mesh.GetTriangles(0).Distinct()) Assert.That(vertices[index].y, Is.GreaterThanOrEqualTo(-.101f));
            var materials = GameObject.Find("Terreno").GetComponent<Renderer>().sharedMaterials;
            Assert.That(materials.Length, Is.EqualTo(2)); Assert.That(materials[1].GetFloat("_Cull"), Is.Zero);
            void Edge(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                edges.TryGetValue(key, out int count); edges[key] = count + 1;
            }
        }

        [UnityTest]
        public IEnumerator CockpitPathsDoNotExpandIntoLargeTriangles()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Visible Game View required");
            hud.CloseMenu(); manager.LoadScenario(ScenarioTestAssets.Load("Baja")); manager.Play(); manager.Advance(114); manager.Pause();
            Object.FindAnyObjectByType<TimeOfDayController>().SetHour(12);
            Object.FindAnyObjectByType<CameraRig>().Select(CameraView.Cockpit); yield return WaitForRuntime(2.5);
            string folder = Path.Combine(Path.GetTempPath(), "descent-artifact-after"); Directory.CreateDirectory(folder);
            string on = Path.Combine(folder, "cockpit-paths-on.png"), off = Path.Combine(folder, "cockpit-paths-off.png");
            yield return CaptureRenderedFrame(on);
            foreach (var path in Object.FindObjectsByType<PathRenderer>()) path.SetVisible(false);
            yield return CaptureRenderedFrame(off);
            var a = new Texture2D(1, 1); var b = new Texture2D(1, 1);
            try
            {
                a.LoadImage(File.ReadAllBytes(on)); b.LoadImage(File.ReadAllBytes(off));
                Color32[] pa = a.GetPixels32(), pb = b.GetPixels32(); Rect view = Camera.main.pixelRect;
                int maxRun = 0;
                for (int y = (int)view.yMin + 8; y < (int)view.yMax - 8; y++)
                {
                    int run = 0;
                    for (int x = (int)view.xMin + 8; x < (int)view.xMax - 8; x++)
                    {
                        int index = y * a.width + x;
                        int change = Mathf.Abs(pa[index].r - pb[index].r) + Mathf.Abs(pa[index].g - pb[index].g) + Mathf.Abs(pa[index].b - pb[index].b);
                        run = change > 35 ? run + 1 : 0; maxRun = Mathf.Max(maxRun, run);
                    }
                }
                Debug.Log("ARTIFACT_PATH_MAX_SPAN_PIXELS " + maxRun);
                Assert.That(maxRun, Is.InRange(1, 64), "Teaching ribbons must remain visible without screen-sized near-camera wedges");
            }
            finally { Object.Destroy(a); Object.Destroy(b); }
        }

        [UnityTest]
        public IEnumerator NightProfileDoesNotExposeABlackUndergroundVoid()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Visible Game View required");
            hud.CloseMenu(); manager.LoadScenario(ScenarioTestAssets.Load("Correcta")); manager.Play(); manager.Advance(114); manager.Pause();
            Object.FindAnyObjectByType<TimeOfDayController>().SetHour(21);
            Object.FindAnyObjectByType<CameraRig>().Select(CameraView.Side); yield return WaitForRuntime(2.5);
            foreach (var path in Object.FindObjectsByType<PathRenderer>()) path.SetVisible(false);
            string folder = Path.Combine(Path.GetTempPath(), "descent-artifact-after"); Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "night-profile-solid-ground.png"); yield return CaptureRenderedFrame(file);
            var image = new Texture2D(1, 1);
            try
            {
                image.LoadImage(File.ReadAllBytes(file)); var pixels = image.GetPixels32(); Rect view = Camera.main.pixelRect;
                int black = 0, samples = 0;
                for (int y = (int)(view.yMin + view.height * .08f); y < view.yMin + view.height * .25f; y++)
                for (int x = (int)view.xMin + 20; x < view.xMax - 20; x++)
                {
                    Color32 pixel = pixels[y * image.width + x]; samples++;
                    if (pixel.r < 3 && pixel.g < 3 && pixel.b < 3) black++;
                }
                float ratio = (float)black / samples; Debug.Log("ARTIFACT_UNDERGROUND_BLACK_FRACTION " + ratio);
                Assert.That(ratio, Is.LessThan(.01f), "Profile must render a terrain cross-section instead of the empty black sky hemisphere");
            }
            finally { Object.Destroy(image); }
        }

        [UnityTest]
        public IEnumerator InspectAllViewsForDarkPolygonsAndNearCameraGeometry()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Visible Game View required");
            string folder = Path.Combine(Path.GetTempPath(), "descent-artifact-after"); Directory.CreateDirectory(folder);
            hud.CloseMenu();
            var cameras = Object.FindAnyObjectByType<CameraRig>(); var light = Object.FindAnyObjectByType<TimeOfDayController>();
            foreach (float hour in new[] { 12f, 21f })
            {
                light.SetHour(hour); yield return WaitForRuntime(2.5);
                foreach (string name in new[] { "Correcta", "Baja", "Derecha" })
                foreach (double time in new[] { 0d, 100d, 114d })
                {
                    manager.LoadScenario(ScenarioTestAssets.Load(name));
                    if (time > 0) { manager.Play(); manager.Advance(time); manager.Pause(); }
                    foreach (CameraView view in System.Enum.GetValues(typeof(CameraView)))
                    {
                        cameras.Select(view); yield return WaitForRuntime(.4);
                        yield return CaptureRenderedFrame(Path.Combine(folder, hour + "-" + name + "-" + time + "-" + view + ".png"));
                    }
                }
            }
            light.SetHour(12); manager.LoadScenario(ScenarioTestAssets.Load("Baja")); manager.Play(); manager.Advance(114); manager.Pause();
            cameras.Select(CameraView.Cockpit); yield return WaitForRuntime(.4);
            foreach (var path in Object.FindObjectsByType<PathRenderer>()) path.SetVisible(false);
            yield return null;
            yield return CaptureRenderedFrame(Path.Combine(folder, "isolate-no-paths.png"));
            cameras.Select(CameraView.Top); yield return WaitForRuntime(.4);
            yield return CaptureRenderedFrame(Path.Combine(folder, "isolate-no-paths-top.png"));
            // Compare lit and unlit views of the vegetation to distinguish missing faces from dark shading.
            cameras.Select(CameraView.Free); yield return WaitForRuntime(.4);
            yield return CaptureRenderedFrame(Path.Combine(folder, "isolate-no-paths-free.png"));
            cameras.Zoom(-1800); cameras.Orbit(new Vector2(250, 50)); yield return WaitForRuntime(.4);
            yield return CaptureRenderedFrame(Path.Combine(folder, "orbit-low.png"));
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
