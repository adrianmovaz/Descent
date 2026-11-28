using System;
using Descent.Core;
using Descent.Data;
using Descent.Orchestration;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Descent.Tests.EditMode
{
    public class ComparisonManagerTests
    {
        private GameObject a, b, owner;
        private SimulationManager first, second;
        private ComparisonManager pair;
        private ScenarioData correct, high;

        [SetUp]
        public void Setup()
        {
            a = new GameObject("A"); b = new GameObject("B"); owner = new GameObject("Pair");
            first = a.AddComponent<SimulationManager>(); second = b.AddComponent<SimulationManager>();
            b.SetActive(false);
            pair = owner.AddComponent<ComparisonManager>();
            var serialized = new SerializedObject(pair);
            serialized.FindProperty("primary").objectReferenceValue = first;
            serialized.FindProperty("secondary").objectReferenceValue = second;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            pair.AutomaticUpdate = false;
            correct = ScriptableObject.CreateInstance<ScenarioData>();
            high = ScriptableObject.CreateInstance<ScenarioData>();
            ScenarioTestAssets.SetDouble(high, "verticalOffsetDegrees", 1);
        }

        [TearDown]
        public void Cleanup()
        {
            pair.StopComparison();
            Object.DestroyImmediate(owner); Object.DestroyImmediate(a); Object.DestroyImmediate(b);
            Object.DestroyImmediate(correct); Object.DestroyImmediate(high);
        }

        [TestCase(0.5)] [TestCase(1)] [TestCase(2)] [TestCase(4)]
        public void OneClockEvaluatesTwoIndependentApproaches(double speed)
        {
            pair.StartComparison(correct, high); pair.SetSpeed(speed); pair.Play();
            int pairs = 0;
            pair.OnComparisonUpdated += (left, right) => {
                pairs++;
                Assert.That(left.TimeSeconds, Is.EqualTo(right.TimeSeconds));
                Assert.That(left.TimeSeconds, Is.EqualTo(pair.TimeSeconds));
            };
            for (int i = 0; i < 50; i++) pair.Advance(.02);
            Assert.That(pairs, Is.EqualTo(50));
            Assert.That(pair.TimeSeconds, Is.EqualTo(speed).Within(1e-12));
            Assert.That(first.CurrentState.DistanceMetres, Is.EqualTo(8000 - 70 * speed).Within(1e-8));
            Assert.That(first.CurrentState.Position.Y, Is.EqualTo((8300 - 70 * speed) * Math.Tan(Math.PI / 60)).Within(.001));
            Assert.That(second.CurrentState.Position.Y, Is.EqualTo((8300 - 70 * speed) * Math.Tan(4 * Math.PI / 180)).Within(.001));
            Assert.That(first.CurrentState.Papi.Value.WhiteLightCount, Is.EqualTo(2));
            Assert.That(second.CurrentState.Papi.Value.WhiteLightCount, Is.EqualTo(4));
            Assert.That(first.AutomaticUpdate || second.AutomaticUpdate, Is.False);
        }

        [Test]
        public void ShorterApproachHoldsAtTouchdownWhileOtherContinues()
        {
            ScenarioTestAssets.SetDouble(high, "groundSpeedMetresPerSecond", 35);
            pair.StartComparison(correct, high); pair.Play(); pair.Advance(120);
            Assert.That(first.PlaybackState, Is.EqualTo(SimulationPlaybackState.Finished));
            Assert.That(first.TimeSeconds, Is.EqualTo(8300d / 70));
            Assert.That(second.TimeSeconds, Is.EqualTo(120));
            Assert.That(second.CurrentState.DistanceMetres, Is.EqualTo(3800));
            Assert.That(pair.PlaybackState, Is.EqualTo(SimulationPlaybackState.Playing));
            pair.Pause(); pair.Advance(10);
            Assert.That(first.PlaybackState, Is.EqualTo(SimulationPlaybackState.Finished));
            Assert.That(second.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            Assert.That(pair.TimeSeconds, Is.EqualTo(120));
            pair.Play(); pair.Advance(1000);
            Assert.That(pair.TimeSeconds, Is.EqualTo(8300d / 35));
            Assert.That(pair.PlaybackState, Is.EqualTo(SimulationPlaybackState.Finished));
            Assert.That(second.CurrentState.IsFinished, Is.True);
            pair.Play(); pair.Advance(10);
            Assert.That(pair.TimeSeconds, Is.EqualTo(8300d / 35));
        }

        [Test]
        public void RestartRefreshesBothSnapshotsPreservesSpeedAndReturnsToIdle()
        {
            pair.StartComparison(correct, high); pair.SetSpeed(2); pair.Play(); pair.Advance(10); pair.Pause();
            ScenarioTestAssets.SetDouble(correct, "lateralOffsetDegrees", -2);
            ScenarioTestAssets.SetDouble(high, "verticalOffsetDegrees", -1);
            pair.Restart();
            Assert.That(pair.TimeSeconds, Is.Zero);
            Assert.That(pair.Speed, Is.EqualTo(2));
            Assert.That(pair.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.That(first.CurrentState.Status.Lateral, Is.EqualTo(LateralStatus.Left));
            Assert.That(second.CurrentState.Status.Vertical, Is.EqualTo(VerticalStatus.Low));
            pair.Play(); pair.Advance(1);
            Assert.That(first.TimeSeconds, Is.EqualTo(2)); Assert.That(second.TimeSeconds, Is.EqualTo(2));
        }

        [Test]
        public void InvalidSecondInputOrStepCannotPartiallyReplaceCurrentPair()
        {
            pair.StartComparison(correct, high); pair.Play(); pair.Advance(10);
            var parameters = first.Parameters;
            ScenarioTestAssets.SetDouble(high, "groundSpeedMetresPerSecond", 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => pair.Restart());
            Assert.Throws<ArgumentNullException>(() => pair.StartComparison(correct, null));
            foreach (double invalid in new[] { -1d, double.NaN, double.PositiveInfinity })
                Assert.Throws<ArgumentOutOfRangeException>(() => pair.Advance(invalid));
            Assert.Throws<ArgumentOutOfRangeException>(() => pair.SetSpeed(3));
            Assert.That(first.Parameters, Is.SameAs(parameters));
            Assert.That(pair.TimeSeconds, Is.EqualTo(10)); Assert.That(second.TimeSeconds, Is.EqualTo(10));
            Assert.That(pair.PlaybackState, Is.EqualTo(SimulationPlaybackState.Playing));
            pair.Advance(1); Assert.That(second.TimeSeconds, Is.EqualTo(11));
        }

        [TestCase(true)] [TestCase(false)]
        public void LeavingComparisonRestoresSingleControllerOwnership(bool automatic)
        {
            first.AutomaticUpdate = automatic;
            pair.StartComparison(correct, high); pair.Play(); pair.Advance(10); pair.StopComparison();
            Assert.That(pair.IsActive, Is.False); Assert.That(b.activeSelf, Is.False);
            Assert.That(first.AutomaticUpdate, Is.EqualTo(automatic));
            Assert.That(first.IsFixedStepDriven, Is.EqualTo(automatic));
            Assert.That(first.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            first.Play(); first.Advance(1);
            Assert.That(first.TimeSeconds, Is.EqualTo(11)); Assert.That(second.TimeSeconds, Is.EqualTo(10));
        }

        [Test]
        public void AuthoritativeClockTimeClampsRewindsAndRejectsInvalidValues()
        {
            var clock = new SimulationClock(10); clock.SetSpeed(4);
            clock.SetTime(20); Assert.That(clock.IsFinished, Is.True);
            clock.SetTime(3); Assert.That(clock.IsFinished, Is.False);
            foreach (double invalid in new[] { -1d, double.NaN, double.PositiveInfinity })
                Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetTime(invalid));
            Assert.That(clock.TimeSeconds, Is.EqualTo(3)); Assert.That(clock.Speed, Is.EqualTo(4));
        }
    }
}
