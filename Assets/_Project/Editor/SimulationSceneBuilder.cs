using System.IO;
using Descent.Orchestration;
using Descent.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Descent.Editor
{
    /// <summary>Reproducible construction of the Division 3 scene using code-native placeholder geometry.</summary>
    public static class SimulationSceneBuilder
    {
        private const string Root = "Assets/_Project/";

        // Intentionally not exposed as a menu: generation overwrites generated scene/prefab assets.
        public static void Build()
        {
            Directory.CreateDirectory(Root + "Materials");
            Directory.CreateDirectory(Root + "Scenes");
            AssetDatabase.Refresh();
            Material grass = Material("Ground", "Universal Render Pipeline/Lit", new Color(0.32f, 0.40f, 0.26f));
            Material asphalt = Material("Runway", "Universal Render Pipeline/Lit", new Color(0.13f, 0.15f, 0.17f));
            Material white = Material("Aircraft", "Universal Render Pipeline/Lit", new Color(0.91f, 0.89f, 0.82f));
            Material markings = Material("Markings", "Universal Render Pipeline/Unlit", new Color(0.93f, 0.92f, 0.85f));
            Material dark = Material("Details", "Universal Render Pipeline/Lit", new Color(0.12f, 0.21f, 0.28f));
            Material lines = Material("Paths", "Universal Render Pipeline/Particles/Unlit", Color.white);
            Material lightWhite = Material("PapiWhite", "Universal Render Pipeline/Unlit", Color.white * 3);
            Material lightRed = Material("PapiRed", "Universal Render Pipeline/Unlit", new Color(3, 0.015f, 0.015f));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.62f, 0.70f);
            RenderSettings.fog = false;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45, 135, 0);

            var environment = new GameObject("Aeropuerto genérico (1 unidad = 1 metro)").transform;
            Primitive("Terreno", environment, PrimitiveType.Cube, new Vector3(0, -1.1f, -3000), new Vector3(12000, 2, 14000), grass);
            Primitive("Pista 2000 × 24 m", environment, PrimitiveType.Cube, new Vector3(0, -0.05f, 1000), new Vector3(24, 0.1f, 2000), asphalt);
            for (int z = 25; z < 1950; z += 60)
                Primitive("Eje de pista", environment, PrimitiveType.Cube, new Vector3(0, 0.02f, z), new Vector3(0.6f, 0.03f, 25), markings);
            for (int i = 0; i < 8; i++)
                Primitive("Umbral", environment, PrimitiveType.Cube, new Vector3(-9.1f + i * 2.6f, 0.02f, 10), new Vector3(1.2f, 0.03f, 15), markings);
            foreach (float side in new[] { -1f, 1f })
            {
                Primitive("Punto de visada", environment, PrimitiveType.Cube, new Vector3(side * 7, 0.02f, 300), new Vector3(3, 0.03f, 30), markings);
                Primitive("Borde de pista", environment, PrimitiveType.Cube, new Vector3(side * 11.5f, 0.02f, 1000), new Vector3(0.3f, 0.03f, 2000), markings);
            }

            GameObject model = CreateAircraft(white, dark);
            GameObject modelPrefab = PrefabUtility.SaveAsPrefabAsset(model, Root + "Prefabs/AircraftPlaceholder.prefab");
            Object.DestroyImmediate(model);
            var controllerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/SimulationController.prefab");
            var controller = (GameObject)PrefabUtility.InstantiatePrefab(controllerPrefab);
            SimulationManager manager = controller.GetComponent<SimulationManager>();
            GameObject aircraft = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            aircraft.transform.position = new Vector3(0, 434.984f, -8000);
            aircraft.transform.rotation = Quaternion.Euler(3, 0, 0);
            AircraftView view = aircraft.AddComponent<AircraftView>();
            SetReference(view, "simulation", manager);

            var paths = new GameObject("Senda y trayectoria").AddComponent<PathRenderer>();
            SetReference(paths, "simulation", manager);
            SetReference(paths, "lineMaterial", lines);
            var papi = new GameObject("PAPI (exterior → interior)").AddComponent<PAPIController>();
            var papiSerialized = new SerializedObject(papi);
            SerializedProperty lenses = papiSerialized.FindProperty("lenses");
            lenses.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                Vector3 position = new Vector3(-24 + 3 * i, 0.5f, 300);
                Primitive("Caja PAPI " + (i + 1), papi.transform, PrimitiveType.Cube, position, new Vector3(0.9f, 0.7f, 0.7f), dark);
                GameObject lens = Primitive("Luz " + (i + 1), papi.transform, PrimitiveType.Sphere,
                    position + new Vector3(0, 0, -0.4f), new Vector3(0.5f, 0.5f, 0.1f), i < 2 ? lightWhite : lightRed);
                lenses.GetArrayElementAtIndex(i).objectReferenceValue = lens.GetComponent<Renderer>();
            }
            papiSerialized.ApplyModifiedPropertiesWithoutUndo();
            SetReference(papi, "simulation", manager);

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.70f, 0.81f, 0.87f);
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 16000;
            camera.fieldOfView = 55;
            camera.transform.position = aircraft.transform.position + new Vector3(35, 24, -95);
            camera.transform.LookAt(aircraft.transform.position + new Vector3(0, 5, 130));
            camera.gameObject.AddComponent<AudioListener>();
            FollowCamera follow = camera.gameObject.AddComponent<FollowCamera>();
            SetReference(follow, "aircraft", aircraft.transform);

            var text = new GameObject("Estado educativo").AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.GetComponent<Renderer>().sharedMaterial = text.font.material;
            text.fontSize = 64;
            text.characterSize = 0.5f;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(0.08f, 0.12f, 0.16f);
            text.text = "Correcta · EN SENDA / CENTRADA\nPAPI: 2 blancas / 2 rojas";
            text.transform.position = aircraft.transform.position + Vector3.up * 20;
            text.transform.rotation = camera.transform.rotation;
            ApproachLabel label = text.gameObject.AddComponent<ApproachLabel>();
            SetReference(label, "simulation", manager);
            SetReference(label, "label", text);
            SetReference(label, "aircraft", aircraft.transform);
            SetReference(label, "observerCamera", camera);

            EditorSceneManager.SaveScene(scene, Root + "Scenes/Simulation.unity");
            AssetDatabase.SaveAssets();
            Debug.Log("Division 3 scene generated: " + Root + "Scenes/Simulation.unity");
        }

        private static GameObject CreateAircraft(Material body, Material details)
        {
            var root = new GameObject("AircraftPlaceholder");
            var model = new GameObject("Modelo (tren sobre el suelo en el punto de visada)").transform;
            model.SetParent(root.transform, false);
            model.localPosition = Vector3.up * 2;
            GameObject fuselage = Primitive("Fuselaje", model, PrimitiveType.Capsule, Vector3.zero, new Vector3(1.8f, 7, 1.8f), body);
            fuselage.transform.localRotation = Quaternion.Euler(90, 0, 0);
            Primitive("Alas", model, PrimitiveType.Cube, Vector3.zero, new Vector3(17, 0.2f, 2), body);
            Primitive("Estabilizador", model, PrimitiveType.Cube, new Vector3(0, 0.3f, -5), new Vector3(6, 0.2f, 1.5f), body);
            Primitive("Timón", model, PrimitiveType.Cube, new Vector3(0, 1.3f, -5), new Vector3(0.2f, 2, 1.5f), details);
            Primitive("Cabina", model, PrimitiveType.Sphere, new Vector3(0, 0.75f, 3), new Vector3(1.5f, 0.8f, 2), details);
            foreach (float x in new[] { -1.2f, 1.2f })
                Primitive("Tren", model, PrimitiveType.Sphere, new Vector3(x, -1.6f, 0), new Vector3(0.5f, 0.8f, 0.8f), details);
            return root;
        }

        private static Material Material(string name, string shader, Color color)
        {
            string path = Root + "Materials/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject Primitive(string name, Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            GameObject result = GameObject.CreatePrimitive(type);
            result.name = name;
            result.transform.SetParent(parent, false);
            result.transform.localPosition = position;
            result.transform.localScale = scale;
            result.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(result.GetComponent<Collider>());
            return result;
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
