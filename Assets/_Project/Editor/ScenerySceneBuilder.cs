using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Descent.Editor
{
    /// <summary>Explicit, deterministic scenery upgrade. Run in an isolated project; preserves simulation objects.</summary>
    public static partial class ScenerySceneBuilder
    {
        private const string Root = "Assets/_Project/Scenery/";
        private static Transform scenery;
        private static Material grass, asphalt, concrete, cream, navy, metal, yellow, foliage, bark;

        public static void Build()
        {
            Directory.CreateDirectory(Root); AssetDatabase.Refresh();
            AircraftFinishBuilder.Build();
            RenderingSceneBuilder.UpgradePathMaterials();
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Simulation.unity");
            var environment = GameObject.Find("Aeropuerto genérico (1 unidad = 1 metro)").transform;
            Transform old = environment.Find("Escenario regional");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            scenery = new GameObject("Escenario regional").transform; scenery.SetParent(environment, false);
            grass = Surface("Meadow", new Color(.32f, .40f, .22f), 64, .25f);
            asphalt = Surface("Asphalt", new Color(.20f, .22f, .23f), 8, .17f);
            concrete = Surface("Concrete", new Color(.56f, .56f, .49f), 12, .09f);
            cream = Surface("Ivory", new Color(.79f, .77f, .65f));
            navy = Surface("Navy", new Color(.10f, .18f, .22f));
            metal = Surface("Roof", new Color(.38f, .45f, .45f));
            yellow = Surface("SafetyOchre", new Color(.94f, .63f, .18f));
            foliage = Surface("Foliage", new Color(.20f, .31f, .15f));
            bark = Surface("Bark", new Color(.30f, .25f, .18f));

            Transform ground = environment.Find("Terreno");
            // Replace only the provisional ground mesh. Runway, marks and PAPI retain their transforms.
            ground.GetComponent<MeshFilter>().sharedMesh = GroundMesh();
            ground.localPosition = Vector3.zero; ground.localScale = Vector3.one;
            Material subsoil = Surface("Subsoil", new Color(.24f, .22f, .17f));
            // Orthographic profile rays may originate below the surface. Render the interior shell too.
            subsoil.SetFloat("_Cull", 0); grass.SetFloat("_Cull", 0);
            EditorUtility.SetDirty(subsoil); EditorUtility.SetDirty(grass);
            ground.GetComponent<Renderer>().sharedMaterials = new[] { grass, subsoil };
            var runway = environment.Find("Pista 2000 × 24 m").GetComponent<Renderer>();
            runway.sharedMaterial = asphalt;
            // Existing cube UVs span 0..1; use a separate material to tile at physical runway dimensions.
            Material runwayMaterial = Surface("Runway", new Color(.18f, .20f, .21f), 8, .17f);
            runwayMaterial.mainTextureScale = new Vector2(3, 250); runway.sharedMaterial = runwayMaterial;
            EditorUtility.SetDirty(runwayMaterial);

            Box("Runway shoulder", new Vector3(0, -.08f, 1000), new Vector3(34, .04f, 2040), concrete);
            Box("East taxiway", new Vector3(72, -.06f, 600), new Vector3(14, .04f, 1100), asphalt);
            foreach (float z in new[] { 100f, 600f, 1100f })
            {
                Box("Taxiway link", new Vector3(43, -.06f, z), new Vector3(58, .04f, 14), asphalt);
                Box("Taxiway guide", new Vector3(43, -.025f, z), new Vector3(58, .01f, .22f), yellow);
                for (int i = 0; i < 2; i++)
                    Box("Hold short", new Vector3(29 + i * 1.2f, -.02f, z), new Vector3(.3f, .01f, 12), yellow);
            }
            Box("Taxiway center", new Vector3(72, -.025f, 600), new Vector3(.22f, .01f, 1100), yellow);
            Box("Apron", new Vector3(162, -.06f, 640), new Vector3(166, .04f, 360), concrete);
            for (int i = 0; i < 5; i++)
            {
                float z = 505 + i * 58;
                Box("Stand lead-in", new Vector3(130, -.025f, z), new Vector3(75, .01f, .22f), yellow);
                Box("Stand stop", new Vector3(166, -.025f, z), new Vector3(.22f, .01f, 18), yellow);
            }
            for (int i = 0; i < 3; i++) Hangar(new Vector3(235, 0, 520 + i * 100));
            Tower(new Vector3(205, 0, 880));
            Box("Operations", new Vector3(250, 5, 925), new Vector3(65, 10, 24), cream);
            Box("Operations roof", new Vector3(250, 10.4f, 925), new Vector3(68, .8f, 27), metal);
            Box("Service road", new Vector3(310, -.055f, 650), new Vector3(8, .03f, 780), asphalt);
            for (int i = 0; i < 8; i++)
            {
                Box("Road dash", new Vector3(310, -.025f, 300 + i * 90), new Vector3(.2f, .01f, 25), cream);
                Box("Parking bay", new Vector3(286, -.025f, 880 + i * 6), new Vector3(10, .01f, .15f), cream);
            }
            Fence(); Signs(); Vegetation(); ExpandAirport();
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(Root + "Sky.mat");
            if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, Root + "Sky.mat"); }
            sky.SetFloat("_SunSize", .025f); sky.SetFloat("_AtmosphereThickness", .85f);
            sky.SetColor("_SkyTint", new Color(.48f, .58f, .68f));
            sky.SetColor("_GroundColor", new Color(.40f, .44f, .34f)); sky.SetFloat("_Exposure", 1.1f);
            EditorUtility.SetDirty(sky); RenderSettings.skybox = sky; Camera.main.clearFlags = CameraClearFlags.Skybox;
            // Keep the validated phase-7 exposure, light direction, fog and shadow distance.
            CombineStaticGeometry();
            foreach (float z in new[] { 100f, 600f, 1100f })
            {
                var label = new GameObject("Taxiway A sign").AddComponent<TextMesh>();
                label.transform.SetParent(scenery, false); label.transform.localPosition = new Vector3(43, .8f, z - 12.17f);
                label.text = "A"; label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.fontSize = 64; label.characterSize = .16f; label.anchor = TextAnchor.MiddleCenter;
                label.color = new Color(.97f, .76f, .3f); label.GetComponent<Renderer>().sharedMaterial = label.font.material;
            }
            InstallLighting();
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            File.WriteAllText(Root + "provenance.json", "{\n  \"creator\": \"Descent project, procedurally authored with Codex assistance\",\n  \"source\": \"Assets/_Project/Editor/ScenerySceneBuilder.cs\",\n  \"externalAssets\": [],\n  \"description\": \"Original deterministic terrain, surface textures, expanded airport and closed decorative runways. SceneryExpansion.cs adds parked original DescentJet models, low-complexity groves and lighting. AircraftFinishBuilder.cs authors finish maps. Unity built-in primitives and procedural sky; no downloaded assets.\"\n}\n");
            AssetDatabase.Refresh(); Debug.Log("DESCENT_SCENERY_READY: regional airport, terrain, textures and vegetation; simulation geometry preserved.");
        }

        private static Material Surface(string name, Color color, float metres = 1, float variation = 0)
        {
            string path = Root + name + ".mat";
            var result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (result == null) { result = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(result, path); }
            result.SetColor("_BaseColor", color); result.SetFloat("_Smoothness", name == "Roof" ? .65f : name == "Navy" ? .38f : name == "Asphalt" || name == "Runway" ? .22f : .10f);
            result.SetFloat("_Metallic", name == "Roof" ? .72f : 0);
            if (variation > 0)
            {
                const int size = 256;
                var image = new Texture2D(size, size, TextureFormat.RGB24, true, false);
                // Blend opposite edges of a noise domain for seamless, irregular tiles.
                var random = new System.Random(817 + name.Length);
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float a = Mathf.Lerp(Mathf.PerlinNoise(10 + u * 4, 10 + v * 4), Mathf.PerlinNoise(6 + u * 4, 10 + v * 4), u);
                    float b = Mathf.Lerp(Mathf.PerlinNoise(10 + u * 4, 6 + v * 4), Mathf.PerlinNoise(6 + u * 4, 6 + v * 4), u);
                    float value = 1 - variation * (.2f + .6f * Mathf.Lerp(a, b, v) + .2f * (float)random.NextDouble());
                    image.SetPixel(x, y, new Color(value, value, value));
                }
                image.Apply(); string texturePath = Root + name + ".png";
                File.WriteAllBytes(texturePath, image.EncodeToPNG()); Object.DestroyImmediate(image);
                AssetDatabase.ImportAsset(texturePath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                importer.wrapMode = TextureWrapMode.Repeat; importer.anisoLevel = 8; importer.mipmapEnabled = true;
                importer.SaveAndReimport(); result.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                result.mainTextureScale = Vector2.one / metres;
            }
            EditorUtility.SetDirty(result); return result;
        }

        private static Mesh GroundMesh()
        {
            const int nx = 80, nz = 96;
            var vertices = new Vector3[(nx + 1) * (nz + 1)]; var uv = new Vector2[vertices.Length];
            var triangles = new int[nx * nz * 6]; int t = 0;
            for (int z = 0; z <= nz; z++) for (int x = 0; x <= nx; x++)
            {
                float px = -6000 + 12000f * x / nx, pz = -10000 + 14000f * z / nz;
                float blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(600, 2300, Mathf.Abs(px)));
                float height = blend * (100 + 160 * Mathf.PerlinNoise(px * .0006f + 10, pz * .0005f + 10));
                // A second flat airport plateau accommodates the cosmetic east-side runways.
                float eastPlateau = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2200, 1750, px))
                    * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-900, -200, pz))
                    * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3300, 2600, pz));
                if (px > 0) height *= 1 - eastPlateau;
                int index = z * (nx + 1) + x;
                vertices[index] = new Vector3(px, -.1f + height, pz); uv[index] = new Vector2(px, pz);
                if (x < nx && z < nz)
                {
                    triangles[t++] = index; triangles[t++] = index + nx + 1; triangles[t++] = index + 1;
                    triangles[t++] = index + 1; triangles[t++] = index + nx + 1; triangles[t++] = index + nx + 2;
                }
            }
            // Close the heightfield with perimeter walls and a bottom; a surface alone exposes
            // the black lower sky hemisphere in profile and low orbital views.
            var points = new List<Vector3>(vertices); var coords = new List<Vector2>(uv);
            var perimeter = new List<int>();
            for (int x = 0; x <= nx; x++) perimeter.Add(x);
            for (int z = 1; z <= nz; z++) perimeter.Add(z * (nx + 1) + nx);
            for (int x = nx - 1; x >= 0; x--) perimeter.Add(nz * (nx + 1) + x);
            for (int z = nz - 1; z > 0; z--) perimeter.Add(z * (nx + 1));
            int bottomStart = points.Count;
            foreach (int index in perimeter)
            { Vector3 p = vertices[index]; points.Add(new Vector3(p.x, -2000, p.z)); coords.Add(new Vector2(p.x, p.z)); }
            int center = points.Count; points.Add(new Vector3(0, -2000, -3000)); coords.Add(Vector2.zero);
            var shell = new List<int>();
            for (int i = 0; i < perimeter.Count; i++)
            {
                int next = (i + 1) % perimeter.Count;
                shell.AddRange(new[] { perimeter[i], perimeter[next], bottomStart + i,
                    perimeter[next], bottomStart + next, bottomStart + i,
                    center, bottomStart + i, bottomStart + next });
            }
            var all = new List<int>(triangles); all.AddRange(shell);
            Mesh result = SaveMesh("RegionalTerrain", points.ToArray(), coords.ToArray(), all.ToArray());
            result.subMeshCount = 2; result.SetTriangles(triangles, 0); result.SetTriangles(shell, 1);
            result.RecalculateNormals(); result.RecalculateBounds(); EditorUtility.SetDirty(result);
            return result;
        }

        private static Mesh SaveMesh(string name, Vector3[] vertices, Vector2[] uv, int[] triangles)
        {
            string path = Root + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh { name = name }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear(); mesh.indexFormat = IndexFormat.UInt32; mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); return mesh;
        }

        private static GameObject Box(string name, Vector3 position, Vector3 scale, Material material, PrimitiveType shape = PrimitiveType.Cube)
        {
            var obj = GameObject.CreatePrimitive(shape); obj.name = name; obj.transform.SetParent(scenery, false);
            obj.transform.localPosition = position; obj.transform.localScale = scale;
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().sharedMaterial = material; return obj;
        }

        private static void Hangar(Vector3 p)
        {
            Box("Hangar", p + Vector3.up * 8, new Vector3(55, 16, 65), cream);
            Box("Hangar roof", p + Vector3.up * 16.5f, new Vector3(59, 1, 69), navy);
            Box("Hangar door", p + new Vector3(-27.6f, 6.5f, 0), new Vector3(.2f, 13, 52), metal);
            for (int i = -2; i <= 2; i++) Box("Door seam", p + new Vector3(-27.75f, 6.5f, i * 9), new Vector3(.1f, 13, .18f), navy);
            Box("Hangar ochre band", p + new Vector3(-27.8f, 14, 0), new Vector3(.1f, 1, 55), yellow);
        }

        private static void Tower(Vector3 p)
        {
            Box("Control tower shaft", p + Vector3.up * 13, new Vector3(9, 26, 9), cream);
            Box("Tower balcony", p + Vector3.up * 25, new Vector3(18, 1, 18), navy);
            Box("Tower glazing", p + Vector3.up * 28, new Vector3(15, 5, 15), metal);
            Box("Tower roof", p + Vector3.up * 31, new Vector3(19, 1, 19), navy);
            for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2)
                Box("Tower mullion", p + new Vector3(x * 7.5f, 28, z * 7.5f), new Vector3(.4f, 5, .4f), navy);
            Box("Antenna", p + Vector3.up * 34, new Vector3(.18f, 6, .18f), yellow);
        }

        private static void Fence()
        {
            foreach (float x in new[] { -350f, 350f })
            {
                for (int z = -100; z <= 2200; z += 50) Box("Fence post", new Vector3(x, 1.1f, z), new Vector3(.18f, 2.2f, .18f), metal);
                foreach (float y in new[] { .7f, 1.7f }) Box("Fence rail", new Vector3(x, y, 1050), new Vector3(.09f, .09f, 2300), metal);
            }
        }

        private static void Signs()
        {
            foreach (float z in new[] { 100f, 600f, 1100f })
            {
                Box("Taxiway sign", new Vector3(43, .8f, z - 12), new Vector3(3, 1.3f, .25f), yellow);
                Box("Sign inset", new Vector3(43, .8f, z - 12.14f), new Vector3(2.5f, .85f, .02f), navy);
            }
            // Low edge markers remain outside the physical runway and PAPI.
            for (int z = 40; z < 2000; z += 100) foreach (float x in new[] { -14f, 14f })
            {
                Box("Edge marker", new Vector3(x, .18f, z), new Vector3(.25f, .36f, .25f), cream);
            }
            Box("Windsock mast", new Vector3(105, 4, 300), new Vector3(.15f, 8, .15f), metal);
            var sock = Box("Windsock", new Vector3(107, 7.6f, 300), new Vector3(.65f, 2.1f, .65f), yellow, PrimitiveType.Cylinder);
            sock.transform.rotation = Quaternion.Euler(0, 0, 80);
        }

        private static void Vegetation()
        {
            var random = new System.Random(8608);
            // Open flat approach corridor +/-600m; trees stay outside fences, with a clear airport apron.
            for (int i = 0; i < 280; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * (410 + (float)random.NextDouble() * 160);
                float z = -8800 + (float)random.NextDouble() * 11800;
                float h = 5 + (float)random.NextDouble() * 7;
                // Keep the expanded paved apron and hangar district clear of legacy trees.
                if (x > 0 && z > 300 && z < 1300) z += 2400;
                Box("Tree trunk", new Vector3(x, h * .3f, z), new Vector3(.7f, h * .6f, .7f), bark);
                Box("Tree canopy", new Vector3(x, h * .72f, z), new Vector3(h * .65f, h * .65f, h * .65f), foliage, PrimitiveType.Sphere);
            }
        }

        private static void CombineStaticGeometry()
        {
            // Spatial chunks retain frustum culling, with one mesh per material instead of hundreds of renderers.
            var groups = new Dictionary<string, List<CombineInstance>>(); var materials = new Dictionary<string, Material>();
            var temporaryMeshes = new List<Mesh>();
            foreach (var filter in scenery.GetComponentsInChildren<MeshFilter>())
            {
                Material mat = filter.GetComponent<Renderer>().sharedMaterial;
                Mesh source = filter.sharedMesh;
                if (mat.mainTexture != null && AssetDatabase.GetAssetPath(mat).StartsWith(Root))
                {
                    source = Object.Instantiate(source); temporaryMeshes.Add(source);
                    Vector3[] positions = source.vertices, normals = source.normals;
                    var uv = new Vector2[positions.Length];
                    for (int i = 0; i < positions.Length; i++)
                    {
                        Vector3 p = filter.transform.TransformPoint(positions[i]);
                        Vector3 n = filter.transform.TransformDirection(normals[i]);
                        uv[i] = Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) :
                            Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    }
                    source.uv = uv;
                }
                string key = mat.name + "_" + Mathf.FloorToInt(filter.transform.position.z / 1000);
                if (!groups.ContainsKey(key)) { groups[key] = new List<CombineInstance>(); materials[key] = mat; }
                groups[key].Add(new CombineInstance { mesh = source, transform = filter.transform.localToWorldMatrix });
            }
            var originals = new List<GameObject>(); foreach (Transform child in scenery) originals.Add(child.gameObject);
            foreach (GameObject obj in originals) Object.DestroyImmediate(obj);
            foreach (var group in groups)
            {
                string path = Root + "Chunk_" + group.Key + ".asset";
                Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
                mesh.Clear(); mesh.indexFormat = IndexFormat.UInt32; mesh.CombineMeshes(group.Value.ToArray());
                mesh.name = "Chunk_" + group.Key; EditorUtility.SetDirty(mesh);
                var chunk = new GameObject(mesh.name); chunk.transform.SetParent(scenery, false);
                chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = chunk.AddComponent<MeshRenderer>(); renderer.sharedMaterial = materials[group.Key];
                renderer.shadowCastingMode = ShadowCastingMode.On;
                GameObjectUtility.SetStaticEditorFlags(chunk, StaticEditorFlags.BatchingStatic);
            }
            foreach (Mesh mesh in temporaryMeshes) Object.DestroyImmediate(mesh);
        }
    }
}
