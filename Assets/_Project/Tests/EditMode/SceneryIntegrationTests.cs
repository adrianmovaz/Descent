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
using UnityEngine.UIElements;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Descent.Tests.EditMode
{
    public class SceneryIntegrationTests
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
        public void TerrainKeepsApproachCorridorFlatAndAddsReliefOutsideIt()
        {
            var ground = GameObject.Find("Terreno");
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Scenery/RegionalTerrain.asset");
            Assert.That(mesh.vertexCount, Is.GreaterThan(7000));
            bool hill = false;
            Vector3[] surfaceVertices = mesh.vertices;
            foreach (int index in mesh.GetTriangles(0).Distinct())
            {
                Vector3 local = surfaceVertices[index];
                Vector3 p = ground.transform.TransformPoint(local);
                if (Mathf.Abs(p.x) <= 600) Assert.That(p.y, Is.EqualTo(-.1f).Within(.001));
                if (p.y > 100) hill = true;
            }
            Assert.That(hill, Is.True);
            Transform runway = GameObject.Find("Pista 2000 × 24 m").transform;
            Assert.That(runway.position, Is.EqualTo(new Vector3(0, -.05f, 1000)));
            Assert.That(runway.localScale, Is.EqualTo(new Vector3(24, .1f, 2000)));
            Assert.That(RenderSettings.skybox, Is.Not.Null);
            Assert.That(Camera.main.clearFlags, Is.EqualTo(CameraClearFlags.Skybox));
        }

        [Test]
        public void TallDecorationStaysOutsideRunwayAndPapiCorridor()
        {
            Transform scenery = GameObject.Find("Escenario regional").transform;
            var filters = scenery.GetComponentsInChildren<MeshFilter>();
            Assert.That(filters.Length, Is.InRange(10, 100));
            foreach (var filter in filters)
            {
                Assert.That(filter.GetComponent<Collider>(), Is.Null);
                Assert.That(filter.GetComponent<Renderer>().sharedMaterial.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
                // Static batching can merge unrelated renderer vertices at runtime; inspect the authored chunk.
                Mesh authored = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Scenery/" + filter.name + ".asset");
                Assert.That(authored, Is.Not.Null);
                foreach (Vector3 vertex in authored.vertices)
                {
                    Vector3 p = filter.transform.TransformPoint(vertex);
                    if (p.y > .05f) Assert.That(Mathf.Abs(p.x), Is.GreaterThan(13), "Decoration must not enter the runway");
                    if (p.y > 2.5f) Assert.That(Mathf.Abs(p.x), Is.GreaterThan(100), filter.name + " intrudes into the teaching corridor");
                }
            }
            var papi = Object.FindAnyObjectByType<PAPIController>();
            for (int i = 0; i < 4; i++) Assert.That(papi.GetLensWorldPosition(i), Is.EqualTo(new Vector3(-24 + 3 * i, .5f, 299.6f)));
            foreach (string name in new[] { "Meadow", "Asphalt", "Concrete", "Runway" })
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Scenery/" + name + ".png");
                Assert.That(texture, Is.Not.Null); Assert.That(texture.mipmapCount, Is.GreaterThan(1));
                Assert.That(texture.wrapMode, Is.EqualTo(TextureWrapMode.Repeat));
            }
        }

        [UnityTest]
        public IEnumerator ReviewSceneryAcrossScenariosCamerasComparisonAndScales()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Scenery review requires visible Game View.");
            string directory = Path.Combine(Path.GetTempPath(), "descent-phase8-review"); Directory.CreateDirectory(directory);
            hud.CloseMenu(); var cameras = Object.FindAnyObjectByType<CameraRig>();
            string[] names = { "Correcta", "Alta", "Baja", "Izquierda", "Derecha" };
            foreach (string name in names)
            {
                manager.LoadScenario(ScenarioTestAssets.Load(name)); manager.Play(); manager.Advance(114); manager.Pause();
                foreach (CameraView view in System.Enum.GetValues(typeof(CameraView)))
                {
                    cameras.Select(view); yield return WaitForRuntime(.4);
                    yield return CaptureRenderedFrame(Path.Combine(directory, name + "-" + view + ".png"));
                }
            }
            foreach (string name in names.Skip(1))
            {
                pair.StartComparison(ScenarioTestAssets.Load("Correcta"), ScenarioTestAssets.Load(name));
                pair.Play(); pair.Advance(100); pair.Pause();
                foreach (CameraView view in System.Enum.GetValues(typeof(CameraView)))
                {
                    cameras.Select(view); yield return WaitForRuntime(.4);
                    yield return CaptureRenderedFrame(Path.Combine(directory, "AB-" + name + "-" + view + ".png"));
                }
            }
            // One overview records the airport composition beyond the approach-centered camera framing.
            var overview = new GameObject("Scenery review camera").AddComponent<Camera>();
            overview.CopyFrom(Camera.main); overview.enabled = false;
            overview.rect = new Rect(0, 0, 1, 1); overview.aspect = 1600f / 900;
            overview.orthographic = false; overview.fieldOfView = 50;
            overview.transform.position = new Vector3(620, 450, 100);
            overview.transform.LookAt(new Vector3(140, 0, 650));
            var target = RenderTexture.GetTemporary(1600, 900, 24);
            var previous = RenderTexture.active;
            var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(overview, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); pixels.Apply();
                File.WriteAllBytes(Path.Combine(directory, "Airport-overview.png"), pixels.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.Destroy(pixels); Object.Destroy(overview.gameObject); }
            foreach (int scale in new[] { 100, 125, 150 })
            {
                hud.SetInterfaceScale(scale);
                cameras.Select(CameraView.Side); yield return WaitForRuntime(.4);
                yield return CaptureRenderedFrame(Path.Combine(directory, "Scale-" + scale + ".png"));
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
