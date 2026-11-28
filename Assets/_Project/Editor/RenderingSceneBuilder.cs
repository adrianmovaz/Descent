using System.IO;
using Descent.Presentation;
using Descent.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Descent.Editor
{
    /// <summary>Explicit phase 7 upgrade. Run in a temporary project and review generated assets.</summary>
    public static class RenderingSceneBuilder
    {
        private const string Root = "Assets/_Project/Rendering/";

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Root.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/_Project", "Rendering");
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Simulation.unity");
            UniversalRendererData renderer = CopyAsset<UniversalRendererData>("Assets/Settings/PC_Renderer.asset", Root + "DescentRenderer.asset");
            renderer.rendererFeatures.Clear();
            renderer.renderingMode = RenderingMode.Forward;
            EditorUtility.SetDirty(renderer);
            UniversalRenderPipelineAsset pipeline = CopyAsset<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset", Root + "DescentPipeline.asset");
            var settings = new SerializedObject(pipeline);
            settings.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            settings.FindProperty("m_SoftShadowQuality").intValue = 1;
            settings.FindProperty("m_GPUResidentDrawerMode").intValue = 0;
            settings.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            pipeline.supportsHDR = true;
            pipeline.msaaSampleCount = 4;
            pipeline.renderScale = 1;
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.shadowDistance = 500;
            pipeline.shadowCascadeCount = 2;
            pipeline.useSRPBatcher = true;
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root + "DescentVolume.asset");
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, Root + "DescentVolume.asset"); }
            Bloom bloom = Effect<Bloom>(profile);
            bloom.intensity.Override(.3f); bloom.threshold.Override(1.1f); bloom.scatter.Override(.45f);
            bloom.highQualityFiltering.Override(false);
            Tonemapping tone = Effect<Tonemapping>(profile); tone.mode.Override(TonemappingMode.Neutral);
            EditorUtility.SetDirty(profile);
            GameObject volumeObject = GameObject.Find("Descent render volume") ?? new GameObject("Descent render volume");
            Volume volume = volumeObject.GetComponent<Volume>() ?? volumeObject.AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = profile;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.55f, .65f, .75f);
            RenderSettings.ambientEquatorColor = new Color(.36f, .40f, .42f);
            RenderSettings.ambientGroundColor = new Color(.25f, .23f, .20f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = .000035f; RenderSettings.fogColor = new Color(.70f, .81f, .87f);
            Light sun = GameObject.Find("Sun").GetComponent<Light>();
            sun.intensity = 1.3f; sun.color = new Color(1, .96f, .90f);
            sun.shadows = LightShadows.Soft; sun.shadowBias = .05f; sun.shadowNormalBias = .25f;
            sun.transform.rotation = Quaternion.Euler(42, -28, 0);
            RenderSettings.sun = sun;
            Camera camera = Camera.main;
            camera.allowHDR = true; camera.allowMSAA = true;
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true; cameraData.antialiasing = AntialiasingMode.None;
            cameraData.requiresDepthTexture = false; cameraData.requiresColorTexture = false;

            Material dashes = ReferenceMaterial();
            ActualMaterial();
            foreach (PathRenderer path in Object.FindObjectsByType<PathRenderer>(FindObjectsInactive.Include)) Set(path, "referenceMaterial", dashes);
            Transform environment = GameObject.Find("Aeropuerto genérico (1 unidad = 1 metro)").transform;
            foreach (Renderer item in environment.GetComponentsInChildren<Renderer>())
            {
                GameObjectUtility.SetStaticEditorFlags(item.gameObject, StaticEditorFlags.BatchingStatic);
                item.shadowCastingMode = ShadowCastingMode.Off;
            }
            PAPIController papi = Object.FindAnyObjectByType<PAPIController>();
            PapiVisibilityAid aid = papi.GetComponent<PapiVisibilityAid>() ?? papi.gameObject.AddComponent<PapiVisibilityAid>();
            Set(aid, "simulation", Object.FindAnyObjectByType<Descent.Orchestration.SimulationManager>());
            Set(aid, "papi", papi); Set(aid, "cameras", Object.FindAnyObjectByType<CameraRig>());
            Set(aid, "document", Object.FindAnyObjectByType<HUDController>().GetComponent<UIDocument>());
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("DESCENT_RENDERING_READY: forward HDR/MSAA, bloom, restrained fog, shared reference ribbons and cockpit magnifier.");
        }

        private static T CopyAsset<T>(string source, string target) where T : Object
        {
            if (AssetDatabase.LoadAssetAtPath<T>(target) == null && !AssetDatabase.CopyAsset(source, target))
                throw new IOException("Could not create rendering asset " + target);
            return AssetDatabase.LoadAssetAtPath<T>(target);
        }

        private static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>(true); AssetDatabase.AddObjectToAsset(component, profile); return component;
        }

        private static Material ReferenceMaterial()
        {
            Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "ReferenceDashMask.asset");
            if (mask == null)
            {
                mask = new Texture2D(150, 1, TextureFormat.RGBA32, false, true) { name = "90 m dash, 60 m gap", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
                for (int i = 0; i < 150; i++) mask.SetPixel(i, 0, i < 90 ? Color.white : Color.clear);
                mask.Apply(false, false); AssetDatabase.CreateAsset(mask, Root + "ReferenceDashMask.asset");
            }
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Root + "ReferencePath.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("Descent/Approach Path")) { name = "ReferencePath" };
                AssetDatabase.CreateAsset(material, Root + "ReferencePath.mat");
            }
            material.shader = Shader.Find("Descent/Approach Path");
            material.SetFloat("_NearClipMetres", 20);
            material.SetTexture("_BaseMap", mask); material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_AlphaClip", 1); material.SetFloat("_Cutoff", .5f);
            material.SetFloat("_AlphaToMask", 1); material.SetOverrideTag("RenderType", "TransparentCutout");
            material.EnableKeyword("_ALPHATEST_ON"); material.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(material); return material;
        }

        public static void UpgradePathMaterials()
        {
            ReferenceMaterial(); ActualMaterial(); AssetDatabase.SaveAssets();
        }

        private static void ActualMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Paths.mat");
            if (material == null) return;
            material.shader = Shader.Find("Descent/Approach Path");
            material.SetFloat("_NearClipMetres", 20); material.SetFloat("_AlphaClip", 0);
            material.SetFloat("_AlphaToMask", 1); material.DisableKeyword("_ALPHATEST_ON");
            EditorUtility.SetDirty(material);
        }

        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
