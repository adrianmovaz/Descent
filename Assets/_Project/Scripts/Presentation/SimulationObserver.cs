using Descent.Core;
using Descent.Orchestration;
using UnityEngine;

namespace Descent.Presentation
{
    public abstract class SimulationObserver : MonoBehaviour
    {
        [SerializeField] protected SimulationManager simulation;

        protected virtual void OnEnable()
        {
            if (simulation == null) return;
            simulation.OnStateUpdated += StateUpdated;
            simulation.OnPlaybackStateChanged += PlaybackChanged;
            if (simulation.IsLoaded) StateUpdated(simulation.CurrentState, simulation.CurrentState.Status);
        }

        protected virtual void OnDisable()
        {
            if (simulation == null) return;
            simulation.OnStateUpdated -= StateUpdated;
            simulation.OnPlaybackStateChanged -= PlaybackChanged;
        }

        protected abstract void StateUpdated(AircraftState state, ApproachStatus status);
        protected virtual void PlaybackChanged(SimulationPlaybackState state) { }
    }
}
