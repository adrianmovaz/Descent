using System.Collections;
using Descent.Orchestration;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Descent.Tests.EditMode
{
    public class SimulationLifecycleTests
    {
        private GameObject instance;

        [UnitySetUp]
        public IEnumerator EnterRuntime() { yield return new EnterPlayMode(); }

        [UnityTearDown]
        public IEnumerator ExitRuntime()
        {
            if (instance != null) Object.Destroy(instance);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator PrefabLoadsDefaultScenarioAndFixedUpdateObeysPlaybackAndDisable()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScenarioTestAssets.PrefabPath);
            Assert.That(prefab, Is.Not.Null);
            instance = Object.Instantiate(prefab);
            var manager = instance.GetComponent<SimulationManager>();
            Assert.That(manager, Is.Not.Null);
            Assert.That(manager.IsLoaded, Is.True, "Awake must load the serialized default scenario.");
            Assert.That(manager.CurrentScenario.DisplayName, Is.EqualTo("Correcta"));
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Idle));
            Assert.That(manager.AutomaticUpdate, Is.True);
            yield return WaitForFixedSteps();
            Assert.That(manager.CurrentState.TimeSeconds, Is.Zero);

            int updates = 0;
            manager.OnStateUpdated += (_, __) => updates++;
            manager.Play();
            yield return WaitForFixedSteps();
            Assert.That(manager.CurrentState.TimeSeconds, Is.GreaterThan(0));
            Assert.That(updates, Is.GreaterThan(0));
            manager.Pause();
            double paused = manager.CurrentState.TimeSeconds;
            yield return WaitForFixedSteps();
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(paused));

            manager.Play();
            manager.enabled = false;
            Assert.That(manager.PlaybackState, Is.EqualTo(SimulationPlaybackState.Paused));
            yield return WaitForFixedSteps();
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(paused));
            manager.enabled = true;
            yield return WaitForFixedSteps();
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(paused), "Re-enabling must not silently resume.");

            manager.AutomaticUpdate = false;
            manager.Play();
            yield return WaitForFixedSteps();
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(paused));
            manager.Advance(0.5);
            Assert.That(manager.CurrentState.TimeSeconds, Is.EqualTo(paused + 0.5).Within(1e-10));
        }

        private static IEnumerator WaitForFixedSteps()
        {
            // EditMode tests are pumped by Editor updates even after EnterPlayMode.
            // Wait for the actual physics clock rather than assuming a yield instruction advances it.
            double target = Time.fixedTimeAsDouble + 3 * Time.fixedDeltaTime;
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            while (Time.fixedTimeAsDouble < target && timeout.Elapsed.TotalSeconds < 5)
                yield return null;
            Assert.That(Time.fixedTimeAsDouble, Is.GreaterThanOrEqualTo(target), "Runtime fixed updates must occur.");
        }
    }
}
