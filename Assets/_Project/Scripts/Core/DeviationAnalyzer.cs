using System;

namespace Descent.Core
{
    public readonly struct DeviationMeasurements
    {
        public double VerticalDisplacementMetres { get; }
        public double VerticalDeviationRadians { get; }
        public double LateralDeviationRadians { get; }
        public double PapiElevationRadians { get; }

        internal DeviationMeasurements(double displacement, double vertical, double lateral, double elevation)
        {
            VerticalDisplacementMetres = displacement;
            VerticalDeviationRadians = vertical;
            LateralDeviationRadians = lateral;
            PapiElevationRadians = elevation;
        }
    }

    public static class DeviationAnalyzer
    {
        public static double ReferenceHeight(double distanceMetres, ScenarioParameters parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            Guard.Finite(distanceMetres, nameof(distanceMetres));
            if (distanceMetres < -parameters.AimingPointDistanceMetres)
                throw new ArgumentOutOfRangeException(nameof(distanceMetres));
            return (distanceMetres + parameters.AimingPointDistanceMetres) * Math.Tan(parameters.ReferenceSlopeRadians);
        }

        /// <summary>Uses profile distance; the visual PAPI's lateral offset is intentionally ignored.</summary>
        public static DeviationMeasurements Analyze(double distanceMetres, double heightMetres,
            double lateralDisplacementMetres, ScenarioParameters parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            Guard.Finite(distanceMetres, nameof(distanceMetres));
            Guard.Finite(heightMetres, nameof(heightMetres));
            Guard.Finite(lateralDisplacementMetres, nameof(lateralDisplacementMetres));
            double range = distanceMetres + parameters.AimingPointDistanceMetres;
            if (range <= 0)
                throw new ArgumentOutOfRangeException(nameof(distanceMetres), "Angular geometry requires d + dA > 0.");
            double elevation = Math.Atan2(heightMetres, range);
            return new DeviationMeasurements(
                heightMetres - ReferenceHeight(distanceMetres, parameters),
                elevation - parameters.ReferenceSlopeRadians,
                Math.Atan2(lateralDisplacementMetres, range), elevation);
        }
    }
}
