using System;
using Descent.Core;
using NUnit.Framework;

namespace Descent.Tests.EditMode
{
    public class ClassificationAndPapiTests
    {
        [TestCase(0, 0, VerticalStatus.OnSlope, LateralStatus.Centered)]
        [TestCase(0.3, 0.5, VerticalStatus.OnSlope, LateralStatus.Centered)]
        [TestCase(-0.3, -0.5, VerticalStatus.OnSlope, LateralStatus.Centered)]
        [TestCase(0.31, 0, VerticalStatus.High, LateralStatus.Centered)]
        [TestCase(-0.31, 0, VerticalStatus.Low, LateralStatus.Centered)]
        [TestCase(0, 0.51, VerticalStatus.OnSlope, LateralStatus.Right)]
        [TestCase(0, -0.51, VerticalStatus.OnSlope, LateralStatus.Left)]
        [TestCase(1, -2, VerticalStatus.High, LateralStatus.Left)]
        [TestCase(-1, 2, VerticalStatus.Low, LateralStatus.Right)]
        public void ClassifiesBothAxesIndependentlyWithInclusiveLimits(double vertical, double lateral,
            VerticalStatus expectedVertical, LateralStatus expectedLateral)
        {
            ApproachStatus status = new ApproachClassifier().Classify(Angles.ToRadians(vertical), Angles.ToRadians(lateral));
            Assert.That(status.Vertical, Is.EqualTo(expectedVertical));
            Assert.That(status.Lateral, Is.EqualTo(expectedLateral));
            Assert.That(status.IsCorrect, Is.EqualTo(expectedVertical == VerticalStatus.OnSlope && expectedLateral == LateralStatus.Centered));
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void ClassifierDetectsSmallExcursionsBeyondEitherBoundary(int sign)
        {
            var classifier = new ApproachClassifier();
            ApproachStatus status = classifier.Classify(sign * (classifier.VerticalToleranceRadians + 1e-9),
                sign * (classifier.LateralToleranceRadians + 1e-9));
            Assert.That(status.Vertical, Is.EqualTo(sign > 0 ? VerticalStatus.High : VerticalStatus.Low));
            Assert.That(status.Lateral, Is.EqualTo(sign > 0 ? LateralStatus.Right : LateralStatus.Left));
        }

        [Test]
        public void CustomClassificationTolerancesAreUsed()
        {
            var classifier = new ApproachClassifier(Angles.ToRadians(0.1), Angles.ToRadians(0.2));
            ApproachStatus status = classifier.Classify(Angles.ToRadians(0.15), Angles.ToRadians(-0.25));
            Assert.That(status.Vertical, Is.EqualTo(VerticalStatus.High));
            Assert.That(status.Lateral, Is.EqualTo(LateralStatus.Left));
        }

        [TestCase(2, 0, PapiIndication.VeryLow)]
        [TestCase(2.7, 1, PapiIndication.SlightlyLow)]
        [TestCase(3, 2, PapiIndication.OnSlope)]
        [TestCase(3.3, 3, PapiIndication.SlightlyHigh)]
        [TestCase(4, 4, PapiIndication.VeryHigh)]
        public void PapiIndicationsAndLightOrderMatchDocument(double degrees, int white, PapiIndication indication)
        {
            PapiReading reading = PapiModel.Evaluate(Angles.ToRadians(degrees));
            Assert.That(reading.WhiteLightCount, Is.EqualTo(white));
            Assert.That(reading.RedLightCount, Is.EqualTo(4 - white));
            Assert.That(reading.Indication, Is.EqualTo(indication));
            for (int i = 0; i < 4; i++) Assert.That(reading.IsWhite(i), Is.EqualTo(i < white));
        }

        [TestCase(0, 150)]
        [TestCase(1, 170)]
        [TestCase(2, 190)]
        [TestCase(3, 210)]
        public void EachPapiTransitionIsRedAtEqualityAndWhiteAbove(int index, int arcMinutes)
        {
            double angle = Angles.ToRadians(arcMinutes / 60.0);
            Assert.That(PapiModel.TransitionAngleRadians(index), Is.EqualTo(angle).Within(1e-15));
            Assert.That(PapiModel.Evaluate(angle - 1e-9).WhiteLightCount, Is.EqualTo(index));
            Assert.That(PapiModel.Evaluate(angle).WhiteLightCount, Is.EqualTo(index));
            Assert.That(PapiModel.Evaluate(angle + 1e-9).WhiteLightCount, Is.EqualTo(index + 1));
        }

        [Test]
        public void HudOnSlopeCanCoexistWithThreeWhitePapiLights()
        {
            AircraftState state = new ApproachEvaluator(new ScenarioParameters(Angles.ToRadians(0.2))).Evaluate(100);
            Assert.That(state.Status.Vertical, Is.EqualTo(VerticalStatus.OnSlope));
            Assert.That(state.Papi.Value.WhiteLightCount, Is.EqualTo(3));
        }

        [TestCase(-1)]
        [TestCase(4)]
        public void PapiRejectsInvalidLightIndices(int index)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => PapiModel.TransitionAngleRadians(index));
            Assert.Throws<ArgumentOutOfRangeException>(() => PapiModel.Evaluate(0).IsWhite(index));
        }
    }
}
