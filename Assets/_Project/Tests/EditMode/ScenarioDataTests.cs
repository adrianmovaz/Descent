using System;
using Descent.Core;
using Descent.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Descent.Tests.EditMode
{
    internal static class ScenarioTestAssets
    {
        internal const string Root = "Assets/_Project/ScriptableObjects/";
        internal const string PrefabPath = "Assets/_Project/Prefabs/SimulationController.prefab";

        internal static ScenarioData Load(string name)
        {
            var scenario = AssetDatabase.LoadAssetAtPath<ScenarioData>(Root + "Scenarios/" + name + ".asset");
            Assert.That(scenario, Is.Not.Null, "Scenario asset must import with a valid script reference.");
            return scenario;
        }

        internal static void SetDouble(ScenarioData scenario, string field, double value)
        {
            var serialized = new SerializedObject(scenario);
            serialized.FindProperty(field).doubleValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    public class ScenarioDataTests
    {
        [TestCase("Correcta", 0, 0)]
        [TestCase("Alta", 1, 0)]
        [TestCase("Baja", -1, 0)]
        [TestCase("Izquierda", 0, -2)]
        [TestCase("Derecha", 0, 2)]
        public void BaselineAssetsImportWithDocumentedParametersAndEducationalText(string name, double vertical, double lateral)
        {
            ScenarioData scenario = ScenarioTestAssets.Load(name);
            ScenarioParameters parameters = scenario.ToParameters();
            Assert.That(scenario.DisplayName, Is.EqualTo(name));
            Assert.That(scenario.EducationalText, Is.Not.Null.And.Not.Empty);
            Assert.That(Angles.ToDegrees(parameters.VerticalOffsetRadians), Is.EqualTo(vertical).Within(1e-12));
            Assert.That(Angles.ToDegrees(parameters.LateralOffsetRadians), Is.EqualTo(lateral).Within(1e-12));
            Assert.That(Angles.ToDegrees(parameters.ReferenceSlopeRadians), Is.EqualTo(3).Within(1e-12));
            Assert.That(parameters.InitialDistanceMetres, Is.EqualTo(8000));
            Assert.That(parameters.GroundSpeedMetresPerSecond, Is.EqualTo(70));
            Assert.That(parameters.AimingPointDistanceMetres, Is.EqualTo(300));
        }

        [Test]
        public void CatalogContainsAllFiveAssetsInPresentationOrder()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ScenarioCatalog>(ScenarioTestAssets.Root + "ScenarioCatalog.asset");
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Count, Is.EqualTo(5));
            string[] names = { "Correcta", "Alta", "Baja", "Izquierda", "Derecha" };
            for (int i = 0; i < names.Length; i++)
                Assert.That(catalog[i], Is.SameAs(ScenarioTestAssets.Load(names[i])));
        }

        [Test]
        public void NewlyCreatedScenarioCanBeConfiguredAndAddedToCatalogWithoutCodeChanges()
        {
            var scenario = ScriptableObject.CreateInstance<ScenarioData>();
            var catalog = ScriptableObject.CreateInstance<ScenarioCatalog>();
            try
            {
                ScenarioTestAssets.SetDouble(scenario, "verticalOffsetDegrees", 0.5);
                ScenarioTestAssets.SetDouble(scenario, "lateralOffsetDegrees", -1);
                ScenarioTestAssets.SetDouble(scenario, "groundSpeedMetresPerSecond", 50);
                var serialized = new SerializedObject(catalog);
                SerializedProperty list = serialized.FindProperty("scenarios");
                list.arraySize = 1;
                list.GetArrayElementAtIndex(0).objectReferenceValue = scenario;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(catalog.Count, Is.EqualTo(1));
                ScenarioParameters snapshot = catalog[0].ToParameters();
                Assert.That(Angles.ToDegrees(snapshot.VerticalOffsetRadians), Is.EqualTo(0.5).Within(1e-12));
                Assert.That(Angles.ToDegrees(snapshot.LateralOffsetRadians), Is.EqualTo(-1).Within(1e-12));
                Assert.That(snapshot.GroundSpeedMetresPerSecond, Is.EqualTo(50));
                ScenarioTestAssets.SetDouble(scenario, "groundSpeedMetresPerSecond", 100);
                Assert.That(snapshot.GroundSpeedMetresPerSecond, Is.EqualTo(50), "Core parameters are an immutable snapshot.");
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(scenario);
            }
        }

        [TestCase("groundSpeedMetresPerSecond", 0)]
        [TestCase("initialDistanceMetres", -1)]
        [TestCase("verticalOffsetDegrees", -3)]
        [TestCase("lateralOffsetDegrees", 90)]
        [TestCase("referenceSlopeDegrees", 90)]
        [TestCase("aimingPointDistanceMetres", 0)]
        public void InvalidAuthoredParametersAreRejectedAtCoreBoundary(string field, double value)
        {
            var scenario = ScriptableObject.CreateInstance<ScenarioData>();
            try
            {
                ScenarioTestAssets.SetDouble(scenario, field, value);
                Assert.Throws<ArgumentOutOfRangeException>(() => scenario.ToParameters());
            }
            finally { Object.DestroyImmediate(scenario); }
        }
    }
}
