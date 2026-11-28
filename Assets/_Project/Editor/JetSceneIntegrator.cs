using System;
using System.Collections.Generic;
using System.Linq;
using Descent.Presentation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Descent.Editor
{
    /// <summary>Explicitly replaces the aircraft visuals, preserving the scene's simulation root and references.</summary>
    public static class JetSceneIntegrator
    {
        public static void Integrate()
        {
            const string prefabPath = "Assets/_Project/Prefabs/DescentJet.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new InvalidOperationException("Build the URP jet prefab before integrating it.");
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Simulation.unity");
            AircraftView aircraft = Object.FindAnyObjectByType<AircraftView>();
            CameraRig cameras = Object.FindAnyObjectByType<CameraRig>();
            if (aircraft == null || cameras == null) throw new InvalidOperationException("The simulation scene is missing its aircraft or camera rig.");

            // Collect the visual branches before unpacking the old prefab. Do not replace the AircraftView root:
            // all simulation and camera references, and its analytical world-space pose, remain on that object.
            var visuals = new HashSet<GameObject>();
            var cameraData = new SerializedObject(cameras);
            SerializedProperty oldRenderers = cameraData.FindProperty("aircraftRenderers");
            for (int i = 0; i < oldRenderers.arraySize; i++)
            {
                var renderer = oldRenderers.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                if (renderer == null || !renderer.transform.IsChildOf(aircraft.transform)) continue;
                Transform branch = renderer.transform;
                while (branch.parent != null && branch.parent != aircraft.transform) branch = branch.parent;
                if (branch != aircraft.transform) visuals.Add(branch.gameObject);
            }
            if (PrefabUtility.IsPartOfPrefabInstance(aircraft.gameObject))
                PrefabUtility.UnpackPrefabInstance(aircraft.gameObject, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            foreach (GameObject visual in visuals) Object.DestroyImmediate(visual);
            aircraft.name = "Aircraft — Descent J-01";

            var jet = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            jet.transform.SetParent(aircraft.transform, false);
            jet.transform.localPosition = Vector3.zero;
            jet.transform.localRotation = Quaternion.identity;
            jet.transform.localScale = Vector3.one;
            Transform cockpit = jet.GetComponentsInChildren<Transform>().Single(t => t.name == "CockpitAnchor");
            Renderer[] renderers = jet.GetComponentsInChildren<Renderer>();
            cameraData.Update();
            cameraData.FindProperty("cockpitAnchor").objectReferenceValue = cockpit;
            SerializedProperty newRenderers = cameraData.FindProperty("aircraftRenderers");
            newRenderers.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++) newRenderers.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            cameraData.ApplyModifiedPropertiesWithoutUndo();

            Vector3 position = aircraft.transform.position + new Vector3(26, 18, -75);
            Quaternion rotation = Quaternion.LookRotation(aircraft.transform.position + new Vector3(0, 4, 110) - position, Vector3.up);
            Camera.main.transform.SetPositionAndRotation(position, rotation);
            CinemachineCamera chase = cameras.GetComponentsInChildren<CinemachineCamera>().Single(c => c.name == "Persecución");
            chase.transform.SetPositionAndRotation(position, rotation);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"DESCENT_JET_INTEGRATED renderers={renderers.Length}; cockpit={aircraft.transform.InverseTransformPoint(cockpit.position)}; original simulation root retained.");
        }
    }
}
