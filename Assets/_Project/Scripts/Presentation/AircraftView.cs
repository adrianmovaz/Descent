using System;
using Descent.Core;
using Descent.Orchestration;
using UnityEngine;

namespace Descent.Presentation
{
    public sealed class AircraftView : SimulationObserver
    {
        private AircraftState previous;
        private AircraftState latest;
        private ScenarioParameters parameters;
        public double RenderedTimeSeconds { get; private set; }

        protected override void OnDisable()
        {
            base.OnDisable();
            parameters = null;
        }

        protected override void StateUpdated(AircraftState state, ApproachStatus status)
        {
            bool reset = parameters != simulation.Parameters || state.TimeSeconds <= latest.TimeSeconds;
            previous = reset ? state : latest;
            latest = state;
            parameters = simulation.Parameters;
            if (reset || state.IsFinished || simulation.PlaybackState != SimulationPlaybackState.Playing)
                RenderInterpolated(1);
        }

        protected override void PlaybackChanged(SimulationPlaybackState state)
        {
            if (state != SimulationPlaybackState.Playing && parameters != null) RenderInterpolated(1);
        }

        private void LateUpdate()
        {
            if (parameters == null) return;
            float alpha = simulation.IsFixedStepDriven && simulation.PlaybackState == SimulationPlaybackState.Playing
                ? (float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Time.fixedDeltaTime) : 1;
            RenderInterpolated(Mathf.Clamp01(alpha));
        }

        /// <summary>Interpolates buffered fixed-step states; paused, finished and reloaded states snap immediately.</summary>
        public void RenderInterpolated(float alpha)
        {
            if (float.IsNaN(alpha) || float.IsInfinity(alpha) || alpha < 0 || alpha > 1)
                throw new ArgumentOutOfRangeException(nameof(alpha));
            if (parameters == null) return;
            Vector3 from = ToUnity(previous.Position);
            Vector3 to = ToUnity(latest.Position);
            transform.SetPositionAndRotation(Vector3.Lerp(from, to, alpha),
                Quaternion.Slerp(ToUnity(previous.Orientation), ToUnity(latest.Orientation), alpha));
            RenderedTimeSeconds = previous.TimeSeconds + (latest.TimeSeconds - previous.TimeSeconds) * alpha;
        }

        public static Vector3 ToUnity(System.Numerics.Vector3 value) => new Vector3(value.X, value.Y, value.Z);
        public static Quaternion ToUnity(System.Numerics.Quaternion value) => new Quaternion(value.X, value.Y, value.Z, value.W);
    }
}
