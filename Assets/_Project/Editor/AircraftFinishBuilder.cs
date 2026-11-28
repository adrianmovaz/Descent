using System.IO;
using UnityEditor;
using UnityEngine;

namespace Descent.Editor
{
    /// <summary>Original tileable panel/grain/roughness maps over the jet's existing UV islands.</summary>
    public static class AircraftFinishBuilder
    {
        private const string Root = "Assets/_Project/Models/DescentJet/Finishes/";

        public static void Build()
        {
            Directory.CreateDirectory(Root); AssetDatabase.Refresh();
            const int n = 512;
            var albedo = new Texture2D(n, n, TextureFormat.RGB24, false);
            var normal = new Texture2D(n, n, TextureFormat.RGB24, false, true);
            var metal = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            var paint = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            var rubber = new Texture2D(n, n, TextureFormat.RGB24, false);
            var random = new System.Random(1228);
            float Height(int x, int y) => x % 128 < 2 || y % 256 < 2 ? -.15f : 0;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                bool seam = x % 128 < 2 || y % 256 < 2;
                bool rivet = ((x % 128 == 7 || x % 128 == 121) && y % 24 < 2);
                float grain = (float)random.NextDouble();
                float tone = seam ? .78f : rivet ? .70f : .96f + grain * .04f;
                albedo.SetPixel(x, y, new Color(tone, tone, tone));
                Vector3 direction = new Vector3((Height(x - 1, y) - Height(x + 1, y)) * .35f,
                    (Height(x, y - 1) - Height(x, y + 1)) * .35f, 1).normalized;
                normal.SetPixel(x, y, new Color(direction.x * .5f + .5f, direction.y * .5f + .5f, direction.z * .5f + .5f));
                metal.SetPixel(x, y, new Color(1, 0, 0, seam ? .32f : .78f + grain * .16f));
                paint.SetPixel(x, y, new Color(.16f, 0, 0, seam ? .28f : .65f + grain * .15f));
                float tread = x % 40 < 3 ? .70f : .94f + grain * .06f;
                rubber.SetPixel(x, y, new Color(tread, tread, tread));
            }
            Texture2D baseMap = Save(albedo, "PanelPaint", false, false);
            Texture2D normalMap = Save(normal, "PanelNormal", true, true);
            Texture2D metalMap = Save(metal, "PanelMetalSmoothness", false, true);
            Texture2D paintMap = Save(paint, "PaintMetalSmoothness", false, true);
            Texture2D tyres = Save(rubber, "RubberGrain", false, false);
            foreach (string name in new[] { "Airframe_Ivory", "Airframe_Navy", "Visibility_Orange", "Hardware_Metal", "Nozzle_DarkMetal", "Tyres_And_Intake", "Canopy_Teal" })
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Models/DescentJet/Materials/" + name + ".mat");
                bool glass = name == "Canopy_Teal", tyre = name == "Tyres_And_Intake", hardware = name.Contains("Metal");
                mat.SetTexture("_BaseMap", glass ? null : tyre ? tyres : baseMap);
                mat.SetTexture("_BumpMap", glass || tyre ? null : normalMap);
                mat.SetTexture("_MetallicGlossMap", glass || tyre ? null : hardware ? metalMap : paintMap);
                mat.SetTextureScale("_BaseMap", Vector2.one * (hardware ? 3 : 2));
                mat.SetTextureScale("_BumpMap", Vector2.one * (hardware ? 3 : 2));
                mat.SetTextureScale("_MetallicGlossMap", Vector2.one * (hardware ? 3 : 2));
                mat.SetFloat("_Metallic", glass ? .45f : tyre ? 0 : hardware ? .85f : .16f);
                // Metallic-map red controls metalness when enabled; map is shared but paint stays dielectric.
                mat.SetFloat("_Smoothness", glass ? .94f : tyre ? .20f : hardware ? .8f : .65f);
                if (!glass && !tyre)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetFloat("_BumpScale", .3f);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                mat.SetFloat("_EnvironmentReflections", 1); mat.SetFloat("_SpecularHighlights", 1);
                EditorUtility.SetDirty(mat);
            }
            File.WriteAllText(Root + "provenance.json", "{\"source\":\"Assets/_Project/Editor/AircraftFinishBuilder.cs\",\"description\":\"Original panel seams, rivets, normal, metal/smoothness and tyre grain maps; existing Blender UVs and livery retained. No third-party textures.\"}\n");
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        }

        private static Texture2D Save(Texture2D image, string name, bool normal, bool linear)
        {
            image.Apply(); string path = Root + name + ".png";
            File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image); AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !linear; importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true; importer.anisoLevel = 8; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
