using System.Numerics;

namespace Descent.Core
{
    /// <summary>Immutable snapshot. Angular measurements and PAPI are absent at touchdown.</summary>
    public readonly struct AircraftState
    {
        public TrajectorySample Trajectory { get; }
        public double TimeSeconds => Trajectory.TimeSeconds;
        public double DistanceMetres => Trajectory.DistanceMetres;
        public Vector3 Position => Trajectory.Position;
        public Quaternion Orientation => Trajectory.Orientation;
        public bool IsFinished => Trajectory.IsFinished;
        public DeviationMeasurements? Measurements { get; }
        public ApproachStatus Status { get; }
        public PapiReading? Papi { get; }
        public bool IsClassificationFrozen => DistanceMetres < 0;

        internal AircraftState(TrajectorySample trajectory, DeviationMeasurements? measurements,
            ApproachStatus status, PapiReading? papi)
        {
            Trajectory = trajectory;
            Measurements = measurements;
            Status = status;
            Papi = papi;
        }
    }
}
