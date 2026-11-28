using System;
using Descent.Core;
using Descent.Data;
using UnityEngine;

namespace Descent.Orchestration
{
    /// <summary>One clock controls two independently evaluated approaches. A shorter run holds at touchdown.</summary>
    public sealed class ComparisonManager : MonoBehaviour, IPlaybackController
    {
        [SerializeField] private SimulationManager primary;
        [SerializeField] private SimulationManager secondary;
        [SerializeField] private bool automaticUpdate = true;
        private SimulationClock clock;
        private bool originalPrimaryAutomaticUpdate;

        public event Action<bool> OnModeChanged;
        public event Action<AircraftState, AircraftState> OnComparisonUpdated;
        public bool IsActive { get; private set; }
        public bool IsLoaded => IsActive && clock != null;
        public SimulationManager Primary => primary;
        public SimulationManager Secondary => secondary;
        public SimulationPlaybackState PlaybackState { get; private set; }
        public double Speed => IsLoaded ? clock.Speed : primary.Speed;
        public double TimeSeconds => IsLoaded ? clock.TimeSeconds : 0;
        public double DurationSeconds => IsLoaded ? clock.DurationSeconds : 0;
        public bool AutomaticUpdate
        {
            get => automaticUpdate;
            set { automaticUpdate = value; UpdateInterpolation(); }
        }

        private void FixedUpdate()
        {
            if (automaticUpdate && IsActive) Advance(Time.fixedDeltaTime);
        }

        private void OnDisable()
        {
            if (IsActive) Pause();
        }

        public void StartComparison(ScenarioData first, ScenarioData second)
        {
            if (primary == null || secondary == null || primary == secondary)
                throw new InvalidOperationException("Comparison requires two different simulation controllers.");
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            // Validate both before changing the current run. Publish the pair only after both snapshots exist.
            ScenarioParameters a = first.ToParameters();
            ScenarioParameters b = second.ToParameters();
            var nextClock = new SimulationClock(Math.Max(a.DurationSeconds, b.DurationSeconds));
            nextClock.SetSpeed(Speed);
            if (!IsActive) originalPrimaryAutomaticUpdate = primary.AutomaticUpdate;
            IsActive = true;
            primary.AutomaticUpdate = false;
            secondary.AutomaticUpdate = false;
            secondary.gameObject.SetActive(true);
            clock = nextClock;
            PlaybackState = SimulationPlaybackState.Idle;
            primary.LoadSnapshot(first, a);
            secondary.LoadSnapshot(second, b);
            primary.SetSpeed(clock.Speed);
            secondary.SetSpeed(clock.Speed);
            UpdateInterpolation();
            OnModeChanged?.Invoke(true);
            Publish();
        }

        public void StopComparison()
        {
            if (!IsActive) return;
            Pause();
            IsActive = false;
            primary.ExternalFixedUpdate = false;
            secondary.ExternalFixedUpdate = false;
            primary.AutomaticUpdate = originalPrimaryAutomaticUpdate;
            secondary.gameObject.SetActive(false);
            OnModeChanged?.Invoke(false);
        }

        public void Play()
        {
            RequireLoaded();
            if (PlaybackState == SimulationPlaybackState.Finished || PlaybackState == SimulationPlaybackState.Playing) return;
            PlaybackState = SimulationPlaybackState.Playing;
            Synchronize();
        }

        public void Pause()
        {
            if (!IsActive || PlaybackState != SimulationPlaybackState.Playing) return;
            PlaybackState = SimulationPlaybackState.Paused;
            Synchronize();
        }

        public void Restart()
        {
            RequireLoaded();
            StartComparison(primary.CurrentScenario, secondary.CurrentScenario);
        }

        public void SetSpeed(double speed)
        {
            RequireLoaded();
            clock.SetSpeed(speed);
            primary.SetSpeed(speed);
            secondary.SetSpeed(speed);
            Publish();
        }

        public void Advance(double stepSeconds)
        {
            if (double.IsNaN(stepSeconds) || double.IsInfinity(stepSeconds) || stepSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(stepSeconds));
            if (!IsLoaded || PlaybackState != SimulationPlaybackState.Playing || stepSeconds == 0) return;
            clock.Advance(stepSeconds);
            if (clock.IsFinished) PlaybackState = SimulationPlaybackState.Finished;
            Synchronize();
        }

        private void Synchronize()
        {
            primary.Synchronize(clock.TimeSeconds, PlaybackState);
            secondary.Synchronize(clock.TimeSeconds, PlaybackState);
            Publish();
        }

        private void UpdateInterpolation()
        {
            if (!IsActive) return;
            primary.ExternalFixedUpdate = automaticUpdate;
            secondary.ExternalFixedUpdate = automaticUpdate;
        }

        private void Publish() => OnComparisonUpdated?.Invoke(primary.CurrentState, secondary.CurrentState);
        private void RequireLoaded()
        {
            if (!IsLoaded) throw new InvalidOperationException("Start a comparison before controlling its playback.");
        }
    }
}
