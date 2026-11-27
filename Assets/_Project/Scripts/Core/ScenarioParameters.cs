using System;

namespace Descent.Core
{
    /// <summary>Immutable inputs. Distances are metres, speed is m/s, angles are radians.</summary>
    public sealed class ScenarioParameters
    {
        public double VerticalOffsetRadians { get; }
        public double LateralOffsetRadians { get; }
        public double InitialDistanceMetres { get; }
        public double GroundSpeedMetresPerSecond { get; }
        public double ReferenceSlopeRadians { get; }
        public double AimingPointDistanceMetres { get; }
        public double DurationSeconds { get; }
        public double ThresholdTimeSeconds => InitialDistanceMetres / GroundSpeedMetresPerSecond;

        public ScenarioParameters(
            double verticalOffsetRadians = 0,
            double lateralOffsetRadians = 0,
            double initialDistanceMetres = 8000,
            double groundSpeedMetresPerSecond = 70,
            double referenceSlopeRadians = Math.PI / 60,
            double aimingPointDistanceMetres = 300)
        {
            Guard.Finite(verticalOffsetRadians, nameof(verticalOffsetRadians));
            Guard.Finite(lateralOffsetRadians, nameof(lateralOffsetRadians));
            Guard.NonNegative(initialDistanceMetres, nameof(initialDistanceMetres));
            Guard.Positive(groundSpeedMetresPerSecond, nameof(groundSpeedMetresPerSecond));
            Guard.Positive(aimingPointDistanceMetres, nameof(aimingPointDistanceMetres));
            Guard.Positive(referenceSlopeRadians, nameof(referenceSlopeRadians));
            if (referenceSlopeRadians >= Math.PI / 2)
                throw new ArgumentOutOfRangeException(nameof(referenceSlopeRadians));
            double slope = referenceSlopeRadians + verticalOffsetRadians;
            if (slope <= 0 || slope >= Math.PI / 2)
                throw new ArgumentOutOfRangeException(nameof(verticalOffsetRadians), "Actual descent slope must be between 0 and pi/2.");
            if (Math.Abs(lateralOffsetRadians) >= Math.PI / 2)
                throw new ArgumentOutOfRangeException(nameof(lateralOffsetRadians));

            VerticalOffsetRadians = verticalOffsetRadians;
            LateralOffsetRadians = lateralOffsetRadians;
            InitialDistanceMetres = initialDistanceMetres;
            GroundSpeedMetresPerSecond = groundSpeedMetresPerSecond;
            ReferenceSlopeRadians = referenceSlopeRadians;
            AimingPointDistanceMetres = aimingPointDistanceMetres;
            DurationSeconds = (initialDistanceMetres + aimingPointDistanceMetres) / groundSpeedMetresPerSecond;
            Guard.Positive(DurationSeconds, nameof(DurationSeconds));
        }
    }
}
