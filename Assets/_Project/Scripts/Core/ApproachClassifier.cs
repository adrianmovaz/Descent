using System;

namespace Descent.Core
{
    public sealed class ApproachClassifier
    {
        // Absorbs roundoff in atan2/tan at an inclusive boundary (~6e-11 degrees).
        private const double BoundaryRoundoffRadians = 1e-12;
        public double VerticalToleranceRadians { get; }
        public double LateralToleranceRadians { get; }

        public ApproachClassifier(
            double verticalToleranceRadians = Math.PI / 600,
            double lateralToleranceRadians = Math.PI / 360)
        {
            Guard.NonNegative(verticalToleranceRadians, nameof(verticalToleranceRadians));
            Guard.NonNegative(lateralToleranceRadians, nameof(lateralToleranceRadians));
            VerticalToleranceRadians = verticalToleranceRadians;
            LateralToleranceRadians = lateralToleranceRadians;
        }

        public ApproachStatus Classify(double verticalDeviationRadians, double lateralDeviationRadians)
        {
            Guard.Finite(verticalDeviationRadians, nameof(verticalDeviationRadians));
            Guard.Finite(lateralDeviationRadians, nameof(lateralDeviationRadians));
            VerticalStatus vertical = Math.Abs(verticalDeviationRadians) <= VerticalToleranceRadians + BoundaryRoundoffRadians
                ? VerticalStatus.OnSlope
                : verticalDeviationRadians > 0 ? VerticalStatus.High : VerticalStatus.Low;
            LateralStatus lateral = Math.Abs(lateralDeviationRadians) <= LateralToleranceRadians + BoundaryRoundoffRadians
                ? LateralStatus.Centered
                : lateralDeviationRadians > 0 ? LateralStatus.Right : LateralStatus.Left;
            return new ApproachStatus(vertical, lateral);
        }
    }
}
