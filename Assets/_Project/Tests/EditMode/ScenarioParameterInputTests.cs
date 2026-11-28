using System;
using Descent.Core;
using Descent.Data;
using Descent.UI;
using NUnit.Framework;
using UnityEngine;

namespace Descent.Tests.EditMode
{
    public class ScenarioParameterInputTests
    {
        [TestCase("0.5")] [TestCase("0,5")] [TestCase(" +0,5 ")]
        public void DecimalInputsProduceIndependentGeometricExpectations(string vertical)
        {
            Assert.That(ScenarioParameterInput.TryCreate(vertical, "-2", "4000", "50", new ScenarioParameters(), out var parameters, out string error), Is.True, error);
            var state = new ApproachEvaluator(parameters).Evaluate(20);
            Assert.That(parameters.DurationSeconds, Is.EqualTo(86));
            Assert.That(state.Position.Z, Is.EqualTo(-3000));
            Assert.That(state.Position.Y, Is.EqualTo(3300 * Math.Tan(3.5 * Math.PI / 180)).Within(.001));
            Assert.That(state.Position.X, Is.EqualTo(3300 * Math.Tan(-2 * Math.PI / 180)).Within(.001));
            Assert.That(state.Status.Vertical, Is.EqualTo(VerticalStatus.High));
            Assert.That(state.Status.Lateral, Is.EqualTo(LateralStatus.Left));
        }

        [TestCase("", "0", "8000", "70")]
        [TestCase("NaN", "0", "8000", "70")]
        [TestCase("Infinity", "0", "8000", "70")]
        [TestCase("2.01", "0", "8000", "70")]
        [TestCase("-2.01", "0", "8000", "70")]
        [TestCase("0", "5.01", "8000", "70")]
        [TestCase("0", "-5.01", "8000", "70")]
        [TestCase("0", "0", "999", "70")]
        [TestCase("0", "0", "8001", "70")]
        [TestCase("0", "0", "8,000", "70")]
        [TestCase("0", "0", "8000", "29")]
        [TestCase("0", "0", "8000", "151")]
        public void InvalidValuesReturnAnActionableErrorAndNoSnapshot(string v, string l, string d, string s)
        {
            Assert.That(ScenarioParameterInput.TryCreate(v, l, d, s, new ScenarioParameters(), out var parameters, out string error), Is.False);
            Assert.That(parameters, Is.Null); Assert.That(error, Does.Contain("entre"));
        }

        [TestCase(-2, -5, 1000, 30)] [TestCase(2, 5, 8000, 150)]
        public void ClassroomRangeBoundariesAreInclusive(double v, double l, double d, double s)
        {
            Assert.That(ScenarioParameterInput.TryCreate(v.ToString(System.Globalization.CultureInfo.InvariantCulture), l.ToString(System.Globalization.CultureInfo.InvariantCulture),
                d.ToString(), s.ToString(), new ScenarioParameters(), out var p, out string error), Is.True, error);
            Assert.That(p.InitialDistanceMetres, Is.EqualTo(d)); Assert.That(p.GroundSpeedMetresPerSecond, Is.EqualTo(s));
        }

        [Test]
        public void InvalidCombinedSlopeIsRejectedEvenWhenIndividualFieldsAreInRange()
        {
            var shallowReference = new ScenarioParameters(referenceSlopeRadians: Math.PI / 180);
            Assert.That(ScenarioParameterInput.TryCreate("-2", "0", "8000", "70", shallowReference, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("senda resultante"));
        }

        [Test]
        public void RuntimeVariantPreservesAuthoredDataAndCopiesAllParameters()
        {
            ScenarioData source = ScenarioTestAssets.Load("Alta");
            string before = JsonUtility.ToJson(source);
            var parameters = new ScenarioParameters(Math.PI / 360, -Math.PI / 90, 4000, 50);
            ScenarioData variant = source.CreateRuntimeVariant(parameters);
            try
            {
                Assert.That(variant, Is.Not.SameAs(source));
                Assert.That(variant.hideFlags, Is.EqualTo(HideFlags.DontSave));
                Assert.That(variant.DisplayName, Does.Contain("ajustado"));
                Assert.That(variant.EducationalText, Is.EqualTo(source.EducationalText));
                Assert.That(variant.ToParameters().GroundSpeedMetresPerSecond, Is.EqualTo(50));
                Assert.That(variant.ToParameters().VerticalOffsetRadians, Is.EqualTo(Math.PI / 360).Within(1e-12));
                Assert.That(variant.ToParameters().LateralOffsetRadians, Is.EqualTo(-Math.PI / 90).Within(1e-12));
                Assert.That(variant.ToParameters().InitialDistanceMetres, Is.EqualTo(4000));
                Assert.That(JsonUtility.ToJson(source), Is.EqualTo(before));
            }
            finally { UnityEngine.Object.DestroyImmediate(variant); }
        }
    }
}
