using System;
using System.Collections.Generic;
using Descent.Core;
using Descent.Data;
using Descent.Orchestration;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Descent.Tests.EditMode
{
    public class SimulationManagerTests
    {
        private GameObject controller;
        private SimulationManager manager;
        private ScenarioData scenario;

        [SetUp]
        public void SetUp()
        {
            controller = new GameObject("SimulationManager test");
            manager = controller.AddComponent<SimulationManager>();
            manager.AutomaticUpdate = false;
            scenario = ScriptableObject.CreateInstance<ScenarioData>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(controller);
            Object.DestroyImmediate(scenario);
        }

        [Test]
        public void UnconfiguredManagerDoesNotAdvanceAndRequiresLoadForCommands()
        {
            manager.Advance(1);
            manager.Pause();
            Assert.That(manager.IsLoaded, Is.False);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.Throws<InvalidOperationException>(() => manager.Play());
            Assert.Throws<InvalidOperationException>(() => manager.Restart());
            Assert.Throws<InvalidOperationException>(() => manager.SetSpeed(2));
            Assert.Throws<InvalidOperationException>(() => { var state = manager.CurrentState; });
        }

        [Test]
        public void LoadPublishesCoherentInitialSnapshotWithoutStartingPlayback()
        {
            int updates = 0;
            manager.OnStateUpdated += (state, status) =>
            {
                updates++;
                Assert.That(manager.IsLoaded, Is.True);
                Assert.That(manager.CurrentScenario, Is.SameAs(scenario));
                Assert.That(manager.CurrentState.Position, Is.EqualTo(state.Position));
                Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
                Assert.That(state.TimeSeconds, Is.Zero);
                Assert.That(status.IsCorrect, Is.True);
                Assert.That(state.Papi.Value.WhiteLightCount, Is.EqualTo(2));
            };
            manager.LoadScenario(scenario);
            manager.Advance(1);
            Assert.That(updates, Is.EqualTo(1));
            Assert.That(manager.CurrentState.Position.Y, Is.EqualTo(434.98).Within(0.01));
        }

        [Test]
        public void PauseHoldsSnapshotAndResumeContinuesWithoutDuplicateTransitions()
        {
            var transitions = new List<SimulationPlaybackState>();
            int updates = 0;
            manager.OnPlaybackStateChanged += transitions.Add;
            manager.OnStateUpdated += (_, __) => updates++;
            manager.LoadScenario(scenario);
            manager.Play();
            manager.Play();
            manager.Advance(1);
            AircraftState paused = manager.CurrentState;
            manager.Pause();
            manager.Pause();
            manager.Advance(10);
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(1));
            Assert.That(manager.CurrentState.Position, Is.EqualTo(paused.Position));
            Assert.That(updates, Is.EqualTo(2));
            manager.Play();
            manager.Advance(1);
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(2));
            CollectionAssert.AreEqual(new[] { SimulationPlaybackState.Playing, SimulationPlaybackState.Paused,
                SimulationPlaybackState.Playing }, transitions);
        }

        [Test]
        public void SpeedChangesWhilePausedAffectOnlyFutureStepsAndNotifyOnce()
        {
            manager.LoadScenario(scenario);
            manager.Play();
            manager.Advance(1);
            manager.Pause();
            var speeds = new List<double>();
            manager.OnSpeedChanged += speeds.Add;
            manager.SetSpeed(4);
            manager.SetSpeed(4);
            manager.Advance(1);
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(1));
            manager.Play();
            manager.Advance(1);
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(5));
            CollectionAssert.AreEqual(new[] { 4.0 }, speeds);
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.SetSpeed(3));
            Assert.That(manager.Speed, Is.EqualTo(4));
        }

        [Test]
        public void RestartAppliesAssetEditsResetsToIdleAndPreservesSpeed()
        {
            manager.LoadScenario(scenario);
            manager.SetSpeed(2);
            manager.Play();
            manager.Advance(1);
            ScenarioTestAssets.SetDouble(scenario, "verticalOffsetDegrees", 0.5);
            ScenarioTestAssets.SetDouble(scenario, "groundSpeedMetresPerSecond", 50);
            Assert.That(manager.Parameters.GroundSpeedMetresPerSecond, Is.EqualTo(70));
            manager.Advance(1);
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(4));
            Assert.That(manager.CurrentState.Status.Vertical, Is.EqualTo(VerticalStatus.OnSlope));
            manager.Restart();
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.That(manager.CurrentState.TimeSeconds, Is.Zero);
            Assert.That(manager.Speed, Is.EqualTo(2));
            Assert.That(manager.Parameters.GroundSpeedMetresPerSecond, Is.EqualTo(50));
            Assert.That(manager.CurrentState.Status.Vertical, Is.EqualTo(VerticalStatus.High));
            Assert.That(Angles.ToDegrees(manager.CurrentState.Measurements.Value.VerticalDeviationRadians), Is.EqualTo(0.5).Within(1e-10));
            manager.Play();
            manager.Advance(1);
            Assert.That(manager.CurrentState.DistanceMetres, Is.EqualTo(7900));
        }

        [TestCase(SimulationPlaybackState.Idle)]
        [TestCase(SimulationPlaybackState.Playing)]
        [TestCase(SimulationPlaybackState.Paused)]
        [TestCase(SimulationPlaybackState.Finished)]
        public void RestartWorksFromEveryPlaybackState(SimulationPlaybackState state)
        {
            manager.LoadScenario(scenario);
            if (state != SimulationPlaybackState.Idle) manager.Play();
            if (state == SimulationPlaybackState.Paused) manager.Pause();
            if (state == SimulationPlaybackState.Finished) manager.Advance(1000);
            manager.Restart();
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.That(manager.CurrentState.TimeSeconds, Is.Zero);
            Assert.That(manager.CurrentState.IsFinished, Is.False);
        }

        [Test]
        public void LoadingAnotherScenarioResetsRunAndPreservesSpeed()
        {
            manager.LoadScenario(scenario);
            manager.SetSpeed(0.5);
            manager.Play();
            manager.Advance(10);
            manager.LoadScenario(ScenarioTestAssets.Load("Izquierda"));
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.That(manager.CurrentState.TimeSeconds, Is.Zero);
            Assert.That(manager.CurrentState.Status.Lateral, Is.EqualTo(LateralStatus.Left));
            Assert.That(manager.Speed, Is.EqualTo(0.5));
        }

        [Test]
        public void InvalidLoadAndInvalidRestartLeaveExistingRunIntact()
        {
            manager.LoadScenario(scenario);
            manager.Play();
            manager.Advance(1);
            AircraftState before = manager.CurrentState;
            ScenarioParameters parameters = manager.Parameters;
            int updates = 0;
            manager.OnStateUpdated += (_, __) => updates++;
            Assert.Throws<ArgumentNullException>(() => manager.LoadScenario(null));
            ScenarioTestAssets.SetDouble(scenario, "groundSpeedMetresPerSecond", 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.Restart());
            Assert.That(manager.CurrentState.Position, Is.EqualTo(before.Position));
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(before.TimeSeconds));
            Assert.That(manager.Parameters, Is.SameAs(parameters));
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Playing));
            Assert.That(updates, Is.Zero);
            manager.Advance(1);
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(2), "Existing immutable inputs remain usable.");
        }

        [TestCase(-1)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void InvalidStepCannotMutateLoadedSimulation(double step)
        {
            manager.LoadScenario(scenario);
            manager.Play();
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.Advance(step));
            Assert.That(manager.CurrentState.TimeSeconds, Is.Zero);
        }

        [Test]
        public void FinishedStatePublishesTouchdownOnceAndRequiresExplicitRestart()
        {
            manager.LoadScenario(scenario);
            int finishes = 0;
            int updates = 0;
            manager.OnPlaybackStateChanged += state =>
            {
                if (state != SimulationPlaybackState.Finished) return;
                finishes++;
                Assert.That(manager.CurrentState.IsFinished, Is.True);
            };
            manager.OnStateUpdated += (state, status) =>
            {
                updates++;
                Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Finished));
                Assert.That(state.IsFinished, Is.True);
                Assert.That(state.Position, Is.EqualTo(new System.Numerics.Vector3(0, 0, 300)));
                Assert.That(state.Measurements.HasValue, Is.False);
                Assert.That(state.Papi.HasValue, Is.False);
                Assert.That(status.IsCorrect, Is.True);
            };
            manager.Play();
            manager.Advance(1000);
            manager.Advance(1);
            manager.Play();
            manager.Pause();
            manager.Advance(1);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Finished));
            Assert.That(finishes, Is.EqualTo(1));
            Assert.That(updates, Is.EqualTo(1));
        }

        private static IEnumerable<TestCaseData> BaselineRuns()
        {
            foreach (string name in new[] { "Correcta", "Alta", "Baja", "Izquierda", "Derecha" })
                foreach (double speed in new[] { 0.5, 1, 2, 4 })
                    yield return new TestCaseData(name, speed);
        }

        [TestCaseSource(nameof(BaselineRuns))]
        public void EveryBaselineScenarioRunsAtEverySupportedSpeedAndReplaysIdentically(string name, double speed)
        {
            manager.LoadScenario(ScenarioTestAssets.Load(name));
            manager.SetSpeed(speed);
            manager.Play();
            for (int i = 0; i < 50; i++) manager.Advance(0.02);
            AircraftState first = manager.CurrentState;
            Assert.That(first.TimeSeconds, Is.EqualTo(speed).Within(1e-12));
            Assert.That(first.DistanceMetres, Is.EqualTo(8000 - 70 * speed).Within(1e-8));

            int steps = 0;
            while (manager.PlaybackState == SimulationPlaybackState.Playing && steps++ < 25000)
                manager.Advance(0.02);
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Finished));
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(118.57142857142857).Within(1e-12));
            Assert.That(manager.CurrentState.Position, Is.EqualTo(new System.Numerics.Vector3(0, 0, 300)));
            Assert.That(manager.CurrentState.Status.Vertical, Is.EqualTo(first.Status.Vertical));
            Assert.That(manager.CurrentState.Status.Lateral, Is.EqualTo(first.Status.Lateral));
            manager.Restart();
            manager.Play();
            for (int i = 0; i < 50; i++) manager.Advance(0.02);
            Assert.That(manager.CurrentState.Position, Is.EqualTo(first.Position));
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(first.TimeSeconds));
            Assert.That(manager.CurrentState.Orientation, Is.EqualTo(first.Orientation));
        }
    }
}
