using Descent.Orchestration;
using Descent.Presentation;
using Descent.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Descent.Editor
{
    /// <summary>Explicitly adds comparison to the current simulation scene in a temporary project.</summary>
    public static class ComparisonSceneBuilder
    {
        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Simulation.unity");
            ComparisonManager old = Object.FindAnyObjectByType<ComparisonManager>();
            if (old != null) Object.DestroyImmediate(old.gameObject);
            SimulationManager primary = Object.FindAnyObjectByType<SimulationManager>();
            AircraftView primaryAircraft = Object.FindAnyObjectByType<AircraftView>();
            PathRenderer primaryPaths = Object.FindAnyObjectByType<PathRenderer>();
            CameraRig cameras = Object.FindAnyObjectByType<CameraRig>();
            HUDController hud = Object.FindAnyObjectByType<HUDController>();
            var comparison = new GameObject("Comparación A-B").AddComponent<ComparisonManager>();
            var secondaryRoot = new GameObject("Simulación B");
            secondaryRoot.transform.SetParent(comparison.transform, false);
            secondaryRoot.SetActive(false);
            SimulationManager secondary = secondaryRoot.AddComponent<SimulationManager>();
            secondary.AutomaticUpdate = false;
            Set(comparison, "primary", primary);
            Set(comparison, "secondary", secondary);

            var jet = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/DescentJet.prefab"), scene);
            jet.transform.SetParent(secondaryRoot.transform, false);
            jet.name = "Aircraft B — Descent J-01";
            AircraftView secondaryAircraft = jet.AddComponent<AircraftView>();
            Set(secondaryAircraft, "simulation", secondary);
            PathRenderer secondaryPaths = new GameObject("Trayectoria B").AddComponent<PathRenderer>();
            secondaryPaths.transform.SetParent(secondaryRoot.transform, false);
            Set(secondaryPaths, "simulation", secondary);
            var pathData = new SerializedObject(primaryPaths);
            Set(secondaryPaths, "lineMaterial", pathData.FindProperty("lineMaterial").objectReferenceValue);

            var presentation = comparison.gameObject.AddComponent<ComparisonPresentation>();
            Set(presentation, "comparison", comparison);
            Set(presentation, "primaryAircraft", primaryAircraft);
            Set(presentation, "secondaryAircraft", secondaryAircraft);
            Set(presentation, "secondaryPaths", secondaryPaths);
            Set(presentation, "cameras", cameras);
            Set(presentation, "document", hud.GetComponent<UIDocument>());
            var data = new SerializedObject(presentation);
            Renderer[] renderers = jet.GetComponentsInChildren<Renderer>();
            SerializedProperty array = data.FindProperty("secondaryRenderers");
            array.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            Set(hud, "comparison", comparison);
            Set(hud, "comparisonPresentation", presentation);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("DESCENT_COMPARISON_READY: secondary controller, jet, paths, labels and shared controls.");
        }

        private static void Set(Object target, string name, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
