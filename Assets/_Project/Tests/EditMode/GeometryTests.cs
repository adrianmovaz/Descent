using System;
using System.Numerics;
using Descent.Core;
using NUnit.Framework;

namespace Descent.Tests.EditMode
{
    public class GeometryTests
    {
        [TestCase(0, 15.72)]
        [TestCase(1000, 68.13)]
        [TestCase(3000, 172.95)]
        [TestCase(5000, 277.76)]
        [TestCase(8000, 434.98)]
        public void ReferenceHeightMatchesDocumentHandCalculations(double distance, double expected)
        {
            Assert.That(DeviationAnalyzer.ReferenceHeight(distance, new ScenarioParameters()), Is.EqualTo(expected).Within(0.01));
        }

        [TestCase(0, 0, 434.98, 0, VerticalStatus.OnSlope, LateralStatus.Centered, 2)]
        [TestCase(1, 0, 580.39, 0, VerticalStatus.High, LateralStatus.Centered, 4)]
        [TestCase(-1, 0, 289.84, 0, VerticalStatus.Low, LateralStatus.Centered, 0)]
        [TestCase(0, -2, 434.98, -289.84, VerticalStatus.OnSlope, LateralStatus.Left, 2)]
        [TestCase(0, 2, 434.98, 289.84, VerticalStatus.OnSlope, LateralStatus.Right, 2)]
        [TestCase(1, -2, 580.39, -289.84, VerticalStatus.High, LateralStatus.Left, 4)]
        public void InitialStateMatchesIndependentExpectedValues(double vertical, double lateral,
            double height, double displacement, VerticalStatus expectedVertical, LateralStatus expectedLateral, int white)
        {
            var evaluator = new ApproachEvaluator(new ScenarioParameters(Angles.ToRadians(vertical), Angles.ToRadians(lateral)));
            AircraftState state = evaluator.Evaluate(0);
            Assert.That(state.Position.X, Is.EqualTo(displacement).Within(0.01));
            Assert.That(state.Position.Y, Is.EqualTo(height).Within(0.01));
            Assert.That(state.Position.Z, Is.EqualTo(-8000));
            Assert.That(state.Status.Vertical, Is.EqualTo(expectedVertical));
            Assert.That(state.Status.Lateral, Is.EqualTo(expectedLateral));
            Assert.That(state.Papi.Value.WhiteLightCount, Is.EqualTo(white));
            Assert.That(Angles.ToDegrees(state.Measurements.Value.VerticalDeviationRadians), Is.EqualTo(vertical).Within(1e-10));
            Assert.That(Angles.ToDegrees(state.Measurements.Value.LateralDeviationRadians), Is.EqualTo(lateral).Within(1e-10));
        }

        [Test]
        public void AnalysisOfMeasuredPositionMatchesIndependentCalculation()
        {
            // At d=1000, the aiming point is 1300m away. These are tan(4deg)*1300 and tan(-2deg)*1300.
            DeviationMeasurements result = DeviationAnalyzer.Analyze(1000, 90.90485552656354,
                -45.39700033927205, new ScenarioParameters());
            Assert.That(result.VerticalDisplacementMetres, Is.EqualTo(22.77474245861).Within(1e-8));
            Assert.That(Angles.ToDegrees(result.VerticalDeviationRadians), Is.EqualTo(1).Within(1e-10));
            Assert.That(Angles.ToDegrees(result.LateralDeviationRadians), Is.EqualTo(-2).Within(1e-10));
            Assert.That(Angles.ToDegrees(result.PapiElevationRadians), Is.EqualTo(4).Within(1e-10));
        }

        [Test]
        public void CorrectApproachAtOneKilometreMatchesDocumentTelemetry()
        {
            AircraftState state = new ApproachEvaluator(new ScenarioParameters()).Evaluate(100);
            Assert.That(state.DistanceMetres, Is.EqualTo(1000));
            Assert.That(state.Position.Y, Is.EqualTo(68.13).Within(0.01));
            Assert.That(state.Measurements.Value.VerticalDisplacementMetres, Is.EqualTo(0).Within(1e-10));
            Assert.That(state.Status.IsCorrect, Is.True);
            Assert.That(state.Papi.Value.WhiteLightCount, Is.EqualTo(2));
        }

        [TestCase(0, 0)]
        [TestCase(1, 0)]
        [TestCase(-1, 0)]
        [TestCase(0, -2)]
        [TestCase(0, 2)]
        public void AngularOffsetsAreConstantThroughoutApproach(double vertical, double lateral)
        {
            var evaluator = new ApproachEvaluator(new ScenarioParameters(Angles.ToRadians(vertical), Angles.ToRadians(lateral)));
            foreach (double time in new[] { 0.0, 50, 100, 114, 115, 118 })
            {
                AircraftState state = evaluator.Evaluate(time);
                Assert.That(Angles.ToDegrees(state.Measurements.Value.VerticalDeviationRadians), Is.EqualTo(vertical).Within(1e-9));
                Assert.That(Angles.ToDegrees(state.Measurements.Value.LateralDeviationRadians), Is.EqualTo(lateral).Within(1e-9));
            }
        }

        [Test]
        public void ThresholdAndTouchdownRespectCoordinateConvention()
        {
            var parameters = new ScenarioParameters(lateralOffsetRadians: Angles.ToRadians(2));
            var evaluator = new ApproachEvaluator(parameters);
            AircraftState threshold = evaluator.Evaluate(parameters.ThresholdTimeSeconds);
            Assert.That(threshold.Position.Z, Is.EqualTo(0).Within(1e-5));
            Assert.That(threshold.Position.X, Is.EqualTo(10.48).Within(0.01));
            Assert.That(threshold.Position.Y, Is.EqualTo(15.72).Within(0.01));
            Assert.That(threshold.IsClassificationFrozen, Is.False);

            AircraftState afterThreshold = evaluator.Evaluate(parameters.ThresholdTimeSeconds + 1);
            Assert.That(afterThreshold.IsClassificationFrozen, Is.True);
            Assert.That(afterThreshold.Status.Lateral, Is.EqualTo(threshold.Status.Lateral));
            Assert.That(afterThreshold.Measurements.HasValue, Is.True);

            foreach (double time in new[] { parameters.DurationSeconds, parameters.DurationSeconds + 100 })
            {
                AircraftState end = evaluator.Evaluate(time);
                Assert.That(end.Position, Is.EqualTo(new Vector3(0, 0, 300)));
                Assert.That(end.TimeSeconds, Is.EqualTo(parameters.DurationSeconds));
                Assert.That(end.IsFinished, Is.True);
                Assert.That(end.Status.Lateral, Is.EqualTo(LateralStatus.Right));
                Assert.That(end.Measurements.HasValue, Is.False);
                Assert.That(end.Papi.HasValue, Is.False);
            }
        }

        [Test]
        public void EvaluationIsIndependentOfCallOrder()
        {
            var evaluator = new ApproachEvaluator(new ScenarioParameters(Angles.ToRadians(1), Angles.ToRadians(-2)));
            AircraftState first = evaluator.Evaluate(50);
            evaluator.Evaluate(1000);
            evaluator.Evaluate(0);
            AircraftState replay = evaluator.Evaluate(50);
            Assert.That(replay.Position, Is.EqualTo(first.Position));
            Assert.That(replay.Orientation, Is.EqualTo(first.Orientation));
            Assert.That(replay.Status.Vertical, Is.EqualTo(first.Status.Vertical));
            Assert.That(replay.Status.Lateral, Is.EqualTo(first.Status.Lateral));
        }

        [Test]
        public void OrientationMatchesKnownThreeDegreeDescentQuaternion()
        {
            Quaternion rotation = new TrajectoryGenerator(new ScenarioParameters()).Evaluate(0).Orientation;
            // Pure +3deg rotation about X takes local +Z downward in the project's coordinates.
            Assert.That(rotation.X, Is.EqualTo(0.0261769483).Within(1e-7));
            Assert.That(rotation.Y, Is.EqualTo(0).Within(1e-7));
            Assert.That(rotation.Z, Is.EqualTo(0).Within(1e-7));
            Assert.That(rotation.W, Is.EqualTo(0.9996573250).Within(1e-7));
        }

        [TestCase(0, 0)]
        [TestCase(1, -2)]
        [TestCase(-1, 2)]
        public void OrientationAlignsNoseWithMotionAndPreservesOrthonormalAxes(double vertical, double lateral)
        {
            var generator = new TrajectoryGenerator(new ScenarioParameters(Angles.ToRadians(vertical), Angles.ToRadians(lateral)));
            TrajectorySample start = generator.Evaluate(0);
            Vector3 velocityDirection = Vector3.Normalize(generator.Evaluate(1).Position - start.Position);
            Vector3 nose = Vector3.Transform(Vector3.UnitZ, start.Orientation);
            Vector3 right = Vector3.Transform(Vector3.UnitX, start.Orientation);
            Vector3 up = Vector3.Transform(Vector3.UnitY, start.Orientation);
            Assert.That(Vector3.Distance(nose, velocityDirection), Is.LessThan(1e-5));
            Assert.That(start.Orientation.Length(), Is.EqualTo(1).Within(1e-6));
            Assert.That(Vector3.Dot(right, up), Is.EqualTo(0).Within(1e-6));
            Assert.That(Vector3.Dot(nose, up), Is.EqualTo(0).Within(1e-6));
            Assert.That(Vector3.Distance(Vector3.Cross(right, up), nose), Is.LessThan(1e-6));
            Assert.That(up.Y, Is.GreaterThan(0));
        }

        [Test]
        public void CustomParametersChangeGeometryAndDuration()
        {
            var parameters = new ScenarioParameters(initialDistanceMetres: 900, groundSpeedMetresPerSecond: 50,
                referenceSlopeRadians: Angles.ToRadians(5), aimingPointDistanceMetres: 100);
            var generator = new TrajectoryGenerator(parameters);
            Assert.That(parameters.DurationSeconds, Is.EqualTo(20));
            Assert.That(generator.Evaluate(0).Position.Y, Is.EqualTo(87.4886635).Within(0.0001));
            Assert.That(generator.Evaluate(18).Position.Y, Is.EqualTo(8.74886635).Within(0.0001));
            Assert.That(generator.Evaluate(20).Position, Is.EqualTo(new Vector3(0, 0, 100)));
        }

        [TestCase(-300)]
        [TestCase(-301)]
        public void AngularAnalysisRejectsUndefinedDomain(double distance)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DeviationAnalyzer.Analyze(distance, 0, 0, new ScenarioParameters()));
        }
    }
}
