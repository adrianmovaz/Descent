using System.Linq;
using Descent.Data;
using Descent.Orchestration;
using Descent.Presentation;
using Descent.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Descent.Editor
{
    /// <summary>Explicit upgrade of the generated Division 3 scene; run in a temporary project.</summary>
    public static class SimulationInterfaceBuilder
    {
        private const string Root = "Assets/_Project/";
        public static void Build()
        {
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.OpenScene(Root + "Scenes/Simulation.unity");
            SimulationManager manager = Object.FindAnyObjectByType<SimulationManager>();
            AircraftView aircraft = Object.FindAnyObjectByType<AircraftView>();
            PathRenderer paths = Object.FindAnyObjectByType<PathRenderer>();
            Camera camera = Camera.main;
            FollowCamera follow = camera.GetComponent<FollowCamera>();
            if (follow != null) Object.DestroyImmediate(follow);
            ApproachLabel worldLabel = Object.FindAnyObjectByType<ApproachLabel>();
            if (worldLabel != null) Object.DestroyImmediate(worldLabel.gameObject);
            var previousRig = Object.FindAnyObjectByType<CameraRig>();
            if (previousRig != null) Object.DestroyImmediate(previousRig.gameObject);
            var previousUI = Object.FindAnyObjectByType<HUDController>();
            if (previousUI != null) Object.DestroyImmediate(previousUI.gameObject);

            CinemachineBrain brain = camera.GetComponent<CinemachineBrain>();
            if (brain == null) brain = camera.gameObject.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            brain.IgnoreTimeScale = true;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.3f);
            brain.LensModeOverride = new CinemachineBrain.LensModeOverrideSettings
            {
                Enabled = true,
                DefaultMode = LensSettings.OverrideModes.Perspective
            };
            var rig = new GameObject("Cámaras").AddComponent<CameraRig>();
            Set(rig, "simulation", manager);
            Set(rig, "aircraft", aircraft);
            Set(rig, "cockpitAnchor", aircraft.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "CockpitAnchor"));
            Set(rig, "brain", brain);
            var serialized = new SerializedObject(rig);
            SerializedProperty viewpoints = serialized.FindProperty("viewpoints");
            viewpoints.arraySize = 5;
            string[] names = { "Cabina", "Persecución", "Perfil", "Planta", "Libre" };
            for (int i = 0; i < names.Length; i++)
            {
                var view = new GameObject(names[i]).AddComponent<CinemachineCamera>();
                view.transform.SetParent(rig.transform, false);
                view.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                view.Priority = i == 1 ? 20 : 0;
                view.Lens.FieldOfView = 55;
                view.Lens.NearClipPlane = 0.3f;
                view.Lens.FarClipPlane = 16000;
                view.Lens.ModeOverride = i == 2 || i == 3 ? LensSettings.OverrideModes.Orthographic : LensSettings.OverrideModes.Perspective;
                view.Lens.OrthographicSize = 100;
                viewpoints.GetArrayElementAtIndex(i).objectReferenceValue = view;
            }
            Renderer[] model = aircraft.GetComponentsInChildren<Renderer>();
            SerializedProperty renderers = serialized.FindProperty("aircraftRenderers");
            renderers.arraySize = model.Length;
            for (int i = 0; i < model.Length; i++) renderers.GetArrayElementAtIndex(i).objectReferenceValue = model[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();

            const string panelPath = Root + "UI/SimulationPanel.asset";
            PanelSettings panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, panelPath);
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "UI/RuntimeTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            var document = new GameObject("Interfaz de simulación").AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root + "UI/Simulation.uxml");
            HUDController hud = document.gameObject.AddComponent<HUDController>();
            Set(hud, "simulation", manager);
            Set(hud, "catalog", AssetDatabase.LoadAssetAtPath<ScenarioCatalog>(Root + "ScriptableObjects/ScenarioCatalog.asset"));
            Set(hud, "cameras", rig);
            Set(hud, "paths", paths);
            SimulationInput input = document.gameObject.AddComponent<SimulationInput>();
            Set(input, "hud", hud);
            Set(input, "cameras", rig);
            EditorUtility.SetDirty(panel);
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scene.path, true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != scene.path)).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Division 4 cameras, interface and launch scene generated.");
        }

        private static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
