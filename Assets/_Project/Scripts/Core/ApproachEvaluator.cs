using System;

namespace Descent.Core
{
    /// <summary>Composes the core into a stateless evaluator; permits seeking and reproducible replay.</summary>
    public sealed class ApproachEvaluator
    {
        private readonly TrajectoryGenerator trajectory;
        private readonly ApproachClassifier classifier;
        private readonly ApproachStatus thresholdStatus;

        public ApproachEvaluator(ScenarioParameters parameters, ApproachClassifier classifier = null)
        {
            trajectory = new TrajectoryGenerator(parameters);
            this.classifier = classifier ?? new ApproachClassifier();
            // Every baseline trajectory is a straight line to the aiming point, with constant angular offsets.
            // Its limiting threshold classification can therefore be computed without mutable history.
            thresholdStatus = this.classifier.Classify(parameters.VerticalOffsetRadians, parameters.LateralOffsetRadians);
        }

        public AircraftState Evaluate(double timeSeconds)
        {
            TrajectorySample sample = trajectory.Evaluate(timeSeconds);
            if (sample.IsFinished)
                return new AircraftState(sample, null, thresholdStatus, null);

            DeviationMeasurements measurements = DeviationAnalyzer.Analyze(sample.DistanceMetres,
                sample.HeightMetres, sample.LateralDisplacementMetres, trajectory.Parameters);
            ApproachStatus status = sample.DistanceMetres < 0 ? thresholdStatus
                : classifier.Classify(measurements.VerticalDeviationRadians, measurements.LateralDeviationRadians);
            return new AircraftState(sample, measurements, status, PapiModel.Evaluate(measurements.PapiElevationRadians));
        }
    }
}
