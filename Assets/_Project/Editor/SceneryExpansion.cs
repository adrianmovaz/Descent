using System.Collections.Generic;
using Descent.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Descent.Editor
{
    public static partial class ScenerySceneBuilder
    {
        private static void ExpandAirport()
        {
            Material white = Surface("MarkingIvory", new Color(.93f, .92f, .85f));
            Material windows = Surface("AirportGlass", new Color(.12f, .26f, .32f));
            windows.SetFloat("_Smoothness", .88f); windows.SetFloat("_Metallic", .35f);
            Material glow = Surface("AirportGlow", new Color(.74f, .59f, .30f));
            glow.EnableKeyword("_EMISSION"); glow.SetColor("_EmissionColor", new Color(1, .63f, .22f) * .08f);
            Material leaf = Surface("LeafSage", new Color(.38f, .43f, .24f));

            DecorativeRunway(new Vector3(950, 0, 250), 1500, 0, white, "18 / 36");
            DecorativeRunway(new Vector3(640, 0, 1730), 850, 65, white, "07 / 25");
            Box("East expansion taxiway", new Vector3(770, -.06f, 1000), new Vector3(16, .04f, 1600), asphalt);
            Box("Terminal apron", new Vector3(515, -.06f, 650), new Vector3(360, .04f, 550), concrete);
            Box("Apron connector", new Vector3(760, -.06f, 600), new Vector3(180, .04f, 18), asphalt);
            Box("Terminal concourse", new Vector3(530, 7, 950), new Vector3(230, 14, 28), cream);
            Box("Terminal glass facade", new Vector3(530, 7, 935.8f), new Vector3(220, 8, .2f), windows);
            Box("Terminal roof", new Vector3(530, 14.5f, 950), new Vector3(238, 1, 35), metal);
            for (int i = 0; i < 14; i++)
            {
                Box("Facade mullion", new Vector3(425 + i * 16, 7, 935.5f), new Vector3(.5f, 8, .4f), navy);
                Box("Terminal night window", new Vector3(426 + i * 16, 9.5f, 935.3f), new Vector3(9, .5f, .2f), glow);
            }
            for (int i = 0; i < 4; i++)
            {
                Hangar(new Vector3(420 + i * 95, 0, 1150));
                Box("Hangar access apron", new Vector3(420 + i * 95, -.065f, 1085), new Vector3(70, .03f, 65), concrete);
            }
            // Ground service vehicles and cargo give the apron a sense of scale.
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = new Vector3(390 + i % 4 * 75, 0, 440 + i / 4 * 155);
                Box("Service van", p + new Vector3(0, 1, 0), new Vector3(2.3f, 2, 5), i % 3 == 0 ? yellow : cream);
                Box("Van windscreen", p + new Vector3(0, 1.5f, 2.51f), new Vector3(1.8f, .6f, .05f), windows);
                for (int j = 0; j < 3; j++) Box("Cargo container", p + new Vector3(12 + j * 4, .9f, 0), new Vector3(3, 1.8f, 2), metal);
            }
            for (int i = 0; i < 7; i++)
            {
                Vector3 p = new Vector3(i < 2 ? 150 : 400 + (i - 2) * 50, 0, i < 2 ? 560 + i * 90 : 760);
                ParkedJet(p, i % 2 == 0 ? 90 : -90);
            }
            Mesh crown = CrownMesh();
            var random = new System.Random(4221);
            for (int i = 0; i < 360; i++)
            {
                float x, z;
                if (i < 170) { x = -125 - (float)random.NextDouble() * 200; z = 500 + (float)random.NextDouble() * 1700; }
                else if (i < 270) { x = 360 + (float)random.NextDouble() * 240; z = -700 + (float)random.NextDouble() * 850; }
                else { x = 1450 + (float)random.NextDouble() * 200; z = 150 + (float)random.NextDouble() * 2100; }
                float height = 6 + (float)random.NextDouble() * 9;
                Box("Grove trunk", new Vector3(x, height * .22f, z), new Vector3(.65f, height * .44f, .65f), bark);
                var tree = new GameObject("Grove crown"); tree.transform.SetParent(scenery, false);
                tree.transform.position = new Vector3(x, height * .2f, z); tree.transform.localScale = new Vector3(height * .65f, height * .8f, height * .65f);
                tree.AddComponent<MeshFilter>().sharedMesh = crown; tree.AddComponent<MeshRenderer>().sharedMaterial = i % 3 == 0 ? leaf : foliage;
            }
            for (int z = 50; z < 2000; z += 100)
                foreach (float x in new[] { -14f, 14f }) Box("Runway lamp", new Vector3(x, .32f, z), new Vector3(.22f, .18f, .22f), glow);
            foreach (float x in new[] { 320f, 670f })
            {
                Box("Apron flood mast", new Vector3(x, 9, 660), new Vector3(.3f, 18, .3f), metal);
                Box("Apron lamp housing", new Vector3(x, 18, 660), new Vector3(3, .4f, 1), glow);
            }
        }

        private static void DecorativeRunway(Vector3 threshold, float length, float heading, Material marking, string designation)
        {
            Quaternion rotation = Quaternion.Euler(0, heading, 0);
            void Part(string name, Vector3 offset, Vector3 size, Material mat)
            {
                var part = Box(name, threshold + rotation * offset, size, mat); part.transform.rotation = rotation;
            }
            Part("Decorative runway " + designation, new Vector3(0, -.07f, length / 2), new Vector3(30, .04f, length), asphalt);
            for (int z = 30; z < length - 30; z += 60)
                Part("Decorative centerline", new Vector3(0, -.035f, z), new Vector3(.6f, .01f, 25), marking);
            foreach (float x in new[] { -14f, 14f }) Part("Decorative edge", new Vector3(x, -.035f, length / 2), new Vector3(.25f, .01f, length), marking);
            for (int i = 0; i < 8; i++) foreach (float z in new[] { 12f, length - 12 })
                Part("Decorative threshold", new Vector3(-10.5f + i * 3, -.035f, z), new Vector3(1.5f, .01f, 16), marking);
            // Large X marks distinguish these closed, cosmetic runways from the active educational runway.
            foreach (float z in new[] { 60f, length - 60 }) foreach (float angle in new[] { -45f, 45f })
            {
                var cross = Box("Closed runway X", threshold + rotation * new Vector3(0, -.02f, z), new Vector3(1.5f, .01f, 20), yellow);
                cross.transform.rotation = rotation * Quaternion.Euler(0, angle, 0);
            }
        }

        private static void ParkedJet(Vector3 position, float heading)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/DescentJet.prefab");
            var jet = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            jet.name = "Parked jet (decoration only)"; jet.transform.SetParent(scenery, false);
            jet.transform.position = position; jet.transform.rotation = Quaternion.Euler(0, heading, 0);
            // CombineStaticGeometry bakes the existing original model, without simulation or camera components.
        }

        private static Mesh CrownMesh()
        {
            var vertices = new Vector3[18]; var uv = new Vector2[18]; var triangles = new List<int>();
            vertices[16] = Vector3.up; vertices[17] = Vector3.zero;
            for (int ring = 0; ring < 2; ring++) for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4, radius = ring == 0 ? .27f : .5f;
                vertices[ring * 8 + i] = new Vector3(Mathf.Cos(angle) * radius, ring == 0 ? 0 : .45f, Mathf.Sin(angle) * radius);
                int next = (i + 1) % 8;
                if (ring == 0) triangles.AddRange(new[] { i, next, i + 8, next, next + 8, i + 8, 17, next, i });
                else triangles.AddRange(new[] { i + 8, next + 8, 16 });
            }
            for (int i = 0; i < triangles.Count; i += 3)
            { int swap = triangles[i + 1]; triangles[i + 1] = triangles[i + 2]; triangles[i + 2] = swap; }
            return SaveMesh("GroveCrown", vertices, uv, triangles.ToArray());
        }

        private static void InstallLighting()
        {
            var existing = GameObject.Find("Daylight and reflections"); if (existing != null) Object.DestroyImmediate(existing);
            var root = new GameObject("Daylight and reflections");
            var controller = root.AddComponent<TimeOfDayController>();
            var moon = new GameObject("Moon fill").AddComponent<Light>(); moon.transform.SetParent(root.transform, false);
            moon.type = LightType.Directional; moon.shadows = LightShadows.None; moon.intensity = 0;
            var probes = new List<ReflectionProbe>();
            for (int i = 0; i < 2; i++)
            {
                var probe = new GameObject(i == 0 ? "Approach environment reflection" : "Airport local reflection").AddComponent<ReflectionProbe>();
                probe.transform.SetParent(root.transform, false); probe.transform.position = i == 0 ? new Vector3(0, 80, 300) : new Vector3(400, 15, 680);
                probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces; probe.resolution = i == 0 ? 64 : 128;
                probe.size = i == 0 ? new Vector3(20000, 5000, 25000) : new Vector3(1100, 250, 1800);
                probe.importance = i; probe.boxProjection = i == 1; probe.intensity = 1;
                probe.farClipPlane = 14000; probe.cullingMask = i == 0 ? 0 : ~0;
                probes.Add(probe);
            }
            var lamps = new List<Light>();
            foreach (float x in new[] { 320f, 670f })
            {
                var lamp = new GameObject("Apron night flood").AddComponent<Light>(); lamp.transform.SetParent(root.transform, false);
                lamp.transform.position = new Vector3(x, 17.5f, 660); lamp.transform.rotation = Quaternion.Euler(65, x < 400 ? 90 : -90, 0);
                lamp.type = LightType.Spot; lamp.range = 180; lamp.spotAngle = 115; lamp.color = new Color(1, .78f, .48f);
                lamp.intensity = 0; lamp.shadows = LightShadows.None; lamps.Add(lamp);
            }
            var emitters = new List<Renderer>(); foreach (var renderer in scenery.GetComponentsInChildren<Renderer>())
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.name == "AirportGlow") emitters.Add(renderer);
            var data = new SerializedObject(controller);
            data.FindProperty("sun").objectReferenceValue = GameObject.Find("Sun").GetComponent<Light>();
            data.FindProperty("moon").objectReferenceValue = moon;
            void Array(string name, Object[] values)
            {
                var property = data.FindProperty(name); property.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            Array("probes", probes.ToArray()); Array("apronLights", lamps.ToArray()); Array("nightEmitters", emitters.ToArray());
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
