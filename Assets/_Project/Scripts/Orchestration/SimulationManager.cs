using System;
using Descent.Core;
using Descent.Data;
using UnityEngine;

namespace Descent.Orchestration
{
    /// <summary>Owns playback and publishes snapshots. Presentation subscribes without changing the model.</summary>
    [DisallowMultipleComponent]
    public sealed class SimulationManager : MonoBehaviour, IPlaybackController
    {
        [SerializeField] private ScenarioData initialScenario;
        [SerializeField, Tooltip("Disable when a shared controller advances the simulation explicitly.")]
        private bool automaticUpdate = true;

        private SimulationClock clock;
        private ApproachEvaluator evaluator;
        private AircraftState currentState;

        public event Action<AircraftState, ApproachStatus> OnStateUpdated;
        public event Action<SimulationPlaybackState> OnPlaybackStateChanged;
        public event Action<double> OnSpeedChanged;

        public bool IsLoaded => clock != null;
        public ScenarioData CurrentScenario { get; private set; }
        public ScenarioParameters Parameters { get; private set; }
        public SimulationPlaybackState PlaybackState { get; private set; }
        public bool AutomaticUpdate { get => automaticUpdate; set => automaticUpdate = value; }
        public double Speed => IsLoaded ? clock.Speed : 1;
        public double TimeSeconds => IsLoaded ? clock.TimeSeconds : 0;
        public double DurationSeconds => IsLoaded ? clock.DurationSeconds : 0;
        internal bool ExternalFixedUpdate { get; set; }
        public bool IsFixedStepDriven => automaticUpdate || ExternalFixedUpdate;
        public AircraftState CurrentState
        {
            get
            {
                RequireLoaded();
                return currentState;
            }
        }

        private void Awake()
        {
            // An explicit load by another component's Awake takes precedence over the default.
            if (!IsLoaded && initialScenario != null) LoadScenario(initialScenario);
        }

        private void FixedUpdate()
        {
            if (automaticUpdate) Advance(Time.fixedDeltaTime);
        }

        private void OnDisable()
        {
            if (PlaybackState == SimulationPlaybackState.Playing) Pause();
        }

        /// <summary>Loads at t=0 in Idle, preserving playback speed. Invalid input leaves the current run intact.</summary>
        public void LoadScenario(ScenarioData scenario)
        {
            if (scenario == null) throw new ArgumentNullException(nameof(scenario));
            ScenarioParameters parameters = scenario.ToParameters();
            LoadSnapshot(scenario, parameters);
        }

        internal void LoadSnapshot(ScenarioData scenario, ScenarioParameters parameters)
        {
            var nextEvaluator = new ApproachEvaluator(parameters);
            var nextClock = new SimulationClock(parameters.DurationSeconds);
            nextClock.SetSpeed(Speed);
            AircraftState initialState = nextEvaluator.Evaluate(0);

            CurrentScenario = scenario;
            Parameters = parameters;
            evaluator = nextEvaluator;
            clock = nextClock;
            currentState = initialState;
            SetPlaybackState(SimulationPlaybackState.Idle);
            PublishState();
        }

        internal void Synchronize(double timeSeconds, SimulationPlaybackState state)
        {
            RequireLoaded();
            clock.SetTime(timeSeconds);
            currentState = evaluator.Evaluate(clock.TimeSeconds);
            SetPlaybackState(clock.IsFinished ? SimulationPlaybackState.Finished : state);
            PublishState();
        }

        [ContextMenu("Simulation/Play")]
        public void Play()
        {
            RequireLoaded();
            // Completion is terminal until Restart or LoadScenario; Play does not silently rewind.
            if (PlaybackState == SimulationPlaybackState.Finished) return;
            SetPlaybackState(SimulationPlaybackState.Playing);
        }

        [ContextMenu("Simulation/Pause")]
        public void Pause()
        {
            if (PlaybackState == SimulationPlaybackState.Playing)
                SetPlaybackState(SimulationPlaybackState.Paused);
        }

        /// <summary>Rereads scenario data, resets to t=0 / Idle, and preserves the selected speed.</summary>
        [ContextMenu("Simulation/Restart")]
        public void Restart()
        {
            RequireLoaded();
            LoadScenario(CurrentScenario);
        }

        public void SetSpeed(double speed)
        {
            RequireLoaded();
            double previous = clock.Speed;
            clock.SetSpeed(speed);
            if (previous != speed) OnSpeedChanged?.Invoke(speed);
        }

        /// <summary>Fixed simulation step. No time or snapshot updates occur outside Playing.</summary>
        public void Advance(double stepSeconds)
        {
            if (double.IsNaN(stepSeconds) || double.IsInfinity(stepSeconds) || stepSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(stepSeconds));
            if (!IsLoaded || PlaybackState != SimulationPlaybackState.Playing || stepSeconds == 0) return;

            clock.Advance(stepSeconds);
            currentState = evaluator.Evaluate(clock.TimeSeconds);
            if (clock.IsFinished) SetPlaybackState(SimulationPlaybackState.Finished);
            PublishState();
        }

        private void SetPlaybackState(SimulationPlaybackState state)
        {
            if (PlaybackState == state) return;
            PlaybackState = state;
            OnPlaybackStateChanged?.Invoke(state);
        }

        private void PublishState() => OnStateUpdated?.Invoke(currentState, currentState.Status);

        private void RequireLoaded()
        {
            if (!IsLoaded) throw new InvalidOperationException("Load a scenario before controlling or reading the simulation.");
        }
    }
}
