using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Descent.Editor
{
    /// <summary>Imports the original Blender jet as a review prefab, without modifying the simulation scene.</summary>
    public static class JetPrototypeBuilder
    {
        private const string DirectoryPath = "Assets/_Project/Models/DescentJet/";

        [Serializable]
        private sealed class MaterialDefinition
        {
            public string name;
            public float red, green, blue, metallic, roughness;
        }

        [Serializable]
        private sealed class Provenance
        {
            public MaterialDefinition[] material_definitions;
        }

        public static void Build()
        {
            AssetDatabase.Refresh();
            const string modelPath = DirectoryPath + "DescentJet.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            importer.importAnimation = false;
            importer.addCollider = false;
            importer.globalScale = 1;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) throw new InvalidOperationException("Blender FBX could not be imported.");
            var provenance = JsonUtility.FromJson<Provenance>(File.ReadAllText(DirectoryPath + "DescentJet.provenance.json"));
            var materials = new Dictionary<string, Material>();
            System.IO.Directory.CreateDirectory(DirectoryPath + "Materials");
            AssetDatabase.Refresh();
            foreach (MaterialDefinition definition in provenance.material_definitions)
            {
                string path = DirectoryPath + "Materials/" + definition.name + ".mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(material, path);
                }
                // Blender's authored RGB values are linear; Unity's material colour property is authored in sRGB.
                material.SetColor("_BaseColor", new Color(definition.red, definition.green, definition.blue, 1).gamma);
                material.SetFloat("_Metallic", definition.metallic);
                material.SetFloat("_Smoothness", 1 - definition.roughness);
                if (definition.name == "Visibility_Orange") material.SetFloat("_Cull", 0);
                EditorUtility.SetDirty(material);
                materials.Add(definition.name, material);
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("DescentJet");
            SceneManager.MoveGameObjectToScene(root, preview);
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, preview);
                instance.transform.SetParent(root.transform, false);
                // The model's wheels touch y=0 when level; allow clearance at the documented descent attitudes.
                instance.transform.localPosition += Vector3.up * 0.4f;
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
                foreach (Renderer renderer in renderers)
                {
                    Material[] assigned = renderer.sharedMaterials;
                    for (int i = 0; i < assigned.Length; i++)
                    {
                        string name = assigned[i] != null ? assigned[i].name : string.Empty;
                        if (!materials.TryGetValue(name, out Material replacement))
                            throw new InvalidOperationException("Unmapped Blender material: " + name);
                        assigned[i] = replacement;
                    }
                    renderer.sharedMaterials = assigned;
                }

                Transform Find(string name) => instance.GetComponentsInChildren<Transform>().First(t => t.name == name);
                Vector3 nose = root.transform.InverseTransformPoint(Find("NoseReference").position);
                Vector3 tail = root.transform.InverseTransformPoint(Find("TailReference").position);
                Vector3 right = root.transform.InverseTransformPoint(Find("RightWingReference").position);
                Vector3 ground = root.transform.InverseTransformPoint(Find("GroundReference").position);
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
                Debug.Log($"JET_AXES nose={nose} tail={tail} right={right} ground={ground}; bounds={bounds.size}");
                if (nose.z <= tail.z || right.x <= 0 || Math.Abs(ground.y - 0.4f) > 0.01)
                    throw new InvalidOperationException("Jet axis conversion failed: Unity requires +Z forward, +X right and +Y up.");
                if (bounds.size.z < 14 || bounds.size.z > 17 || bounds.size.x < 10 || bounds.size.x > 12)
                    throw new InvalidOperationException("Jet metre-scale bounds are outside the authored design dimensions.");

                long triangles = 0;
                foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
                    for (int i = 0; i < filter.sharedMesh.subMeshCount; i++) triangles += filter.sharedMesh.GetIndexCount(i) / 3;
                if (triangles > 15000) throw new InvalidOperationException("Imported jet exceeds its triangle budget.");
                PrefabUtility.SaveAsPrefabAsset(root, "Assets/_Project/Prefabs/DescentJet.prefab");
                AssetDatabase.SaveAssets();
                Debug.Log($"DESCENT_JET_UNITY_VALIDATED triangles={triangles}; renderers={renderers.Length}; size_metres={bounds.size}; prefab=Assets/_Project/Prefabs/DescentJet.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
