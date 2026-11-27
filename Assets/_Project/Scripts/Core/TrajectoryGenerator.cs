using System;
using System.Numerics;

namespace Descent.Core
{
    public readonly struct TrajectorySample
    {
        public double TimeSeconds { get; }
        public double DistanceMetres { get; }
        public double HeightMetres { get; }
        public double LateralDisplacementMetres { get; }
        public Vector3 Position { get; }
        public Quaternion Orientation { get; }
        public bool IsFinished { get; }

        internal TrajectorySample(double time, double distance, double height, double lateral,
            Quaternion orientation, bool finished)
        {
            TimeSeconds = time;
            DistanceMetres = distance;
            HeightMetres = height;
            LateralDisplacementMetres = lateral;
            Position = new Vector3((float)lateral, (float)height, (float)-distance);
            Orientation = orientation;
            IsFinished = finished;
        }
    }

    public sealed class TrajectoryGenerator
    {
        public ScenarioParameters Parameters { get; }
        private readonly double verticalGradient;
        private readonly double lateralGradient;
        private readonly Quaternion orientation;

        public TrajectoryGenerator(ScenarioParameters parameters)
        {
            Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            verticalGradient = Math.Tan(parameters.ReferenceSlopeRadians + parameters.VerticalOffsetRadians);
            lateralGradient = Math.Tan(parameters.LateralOffsetRadians);

            // Local +Z is the nose. Numerics transforms local axes using matrix rows.
            Vector3 forward = Vector3.Normalize(new Vector3((float)-lateralGradient, (float)-verticalGradient, 1));
            Vector3 right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
            Vector3 up = Vector3.Cross(forward, right);
            var basis = new Matrix4x4(
                right.X, right.Y, right.Z, 0,
                up.X, up.Y, up.Z, 0,
                forward.X, forward.Y, forward.Z, 0,
                0, 0, 0, 1);
            orientation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis));
        }

        /// <summary>Evaluates analytically, clamping at touchdown. Negative time is invalid.</summary>
        public TrajectorySample Evaluate(double timeSeconds)
        {
            Guard.NonNegative(timeSeconds, nameof(timeSeconds));
            bool finished = timeSeconds >= Parameters.DurationSeconds;
            double time = Math.Min(timeSeconds, Parameters.DurationSeconds);
            double distance = finished ? -Parameters.AimingPointDistanceMetres
                : Parameters.InitialDistanceMetres - Parameters.GroundSpeedMetresPerSecond * time;
            double range = distance + Parameters.AimingPointDistanceMetres;
            return new TrajectorySample(time, distance, range * verticalGradient,
                range * lateralGradient, orientation, finished);
        }
    }
}
