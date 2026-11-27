using System;
using Descent.Core;
using NUnit.Framework;

namespace Descent.Tests.EditMode
{
    public class ClockAndValidationTests
    {
        [TestCase(0.5, 0.5)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(4, 4)]
        public void FiftyFixedStepsAdvanceAtSelectedSpeed(double speed, double expectedSeconds)
        {
            var clock = new SimulationClock(120);
            clock.SetSpeed(speed);
            for (int i = 0; i < 50; i++) clock.Advance();
            Assert.That(clock.TimeSeconds, Is.EqualTo(expectedSeconds).Within(1e-12));
        }

        [Test]
        public void SpeedChangesAccumulateAndResetPreservesSelectedSpeed()
        {
            var clock = new SimulationClock(120);
            clock.Advance(1);
            clock.SetSpeed(4);
            clock.Advance(1);
            clock.SetSpeed(0.5);
            clock.Advance(2);
            Assert.That(clock.TimeSeconds, Is.EqualTo(6));
            clock.Reset();
            Assert.That(clock.TimeSeconds, Is.Zero);
            Assert.That(clock.Speed, Is.EqualTo(0.5));
            Assert.That(clock.IsFinished, Is.False);
        }

        [Test]
        public void ClockClampsAtDurationAndRemainsFinishedUntilReset()
        {
            var parameters = new ScenarioParameters();
            var clock = new SimulationClock(parameters.DurationSeconds);
            clock.SetSpeed(4);
            for (int i = 0; i < 2000; i++) clock.Advance();
            Assert.That(clock.TimeSeconds, Is.EqualTo(118.57142857142857).Within(1e-12));
            Assert.That(clock.IsFinished, Is.True);
            Assert.That(new ApproachEvaluator(parameters).Evaluate(clock.TimeSeconds).IsFinished, Is.True);
            clock.Advance();
            Assert.That(clock.TimeSeconds, Is.EqualTo(parameters.DurationSeconds));
            clock.Reset();
            Assert.That(clock.IsFinished, Is.False);
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(3)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void ClockRejectsUnsupportedSpeeds(double speed)
        {
            var clock = new SimulationClock(10);
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetSpeed(speed));
            Assert.That(clock.Speed, Is.EqualTo(1));
        }

        [TestCase(-1)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void InvalidTimeInputsAreRejectedWithoutChangingClock(double time)
        {
            var clock = new SimulationClock(10);
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(time));
            Assert.That(clock.TimeSeconds, Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => new TrajectoryGenerator(new ScenarioParameters()).Evaluate(time));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void NonFiniteGeometryIsRejected(double value)
        {
            var parameters = new ScenarioParameters();
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(verticalOffsetRadians: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(lateralOffsetRadians: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(referenceSlopeRadians: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(initialDistanceMetres: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(groundSpeedMetresPerSecond: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(aimingPointDistanceMetres: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ApproachClassifier(value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ApproachClassifier(lateralToleranceRadians: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ApproachClassifier().Classify(value, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ApproachClassifier().Classify(0, value));
            Assert.Throws<ArgumentOutOfRangeException>(() => PapiModel.Evaluate(value));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeviationAnalyzer.Analyze(value, 0, 0, parameters));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeviationAnalyzer.Analyze(0, value, 0, parameters));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeviationAnalyzer.Analyze(0, 0, value, parameters));
        }

        [Test]
        public void InvalidPhysicalParametersAreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(initialDistanceMetres: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(groundSpeedMetresPerSecond: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(aimingPointDistanceMetres: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(referenceSlopeRadians: Math.PI / 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(verticalOffsetRadians: Angles.ToRadians(-3)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(verticalOffsetRadians: Math.PI / 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScenarioParameters(lateralOffsetRadians: Math.PI / 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ApproachClassifier(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationClock(0));
        }

        [Test]
        public void MissingParametersAreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new TrajectoryGenerator(null));
            Assert.Throws<ArgumentNullException>(() => new ApproachEvaluator(null));
            Assert.Throws<ArgumentNullException>(() => DeviationAnalyzer.ReferenceHeight(0, null));
            Assert.Throws<ArgumentNullException>(() => DeviationAnalyzer.Analyze(0, 0, 0, null));
        }
    }
}
