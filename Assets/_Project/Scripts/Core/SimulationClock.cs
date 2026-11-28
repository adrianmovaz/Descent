using System;

namespace Descent.Core
{
    /// <summary>Bounded simulation time. The orchestrator decides whether to advance while playing.</summary>
    public sealed class SimulationClock
    {
        public const double DefaultStepSeconds = 0.02;
        public double DurationSeconds { get; }
        public double TimeSeconds { get; private set; }
        public double Speed { get; private set; } = 1;
        public bool IsFinished => TimeSeconds >= DurationSeconds;

        public SimulationClock(double durationSeconds)
        {
            Guard.Positive(durationSeconds, nameof(durationSeconds));
            DurationSeconds = durationSeconds;
        }

        public void SetSpeed(double speed)
        {
            if (speed != 0.5 && speed != 1 && speed != 2 && speed != 4)
                throw new ArgumentOutOfRangeException(nameof(speed), "Supported speeds are 0.5, 1, 2 and 4.");
            Speed = speed;
        }

        public void Advance(double stepSeconds = DefaultStepSeconds)
        {
            Guard.NonNegative(stepSeconds, nameof(stepSeconds));
            TimeSeconds = Math.Min(DurationSeconds, TimeSeconds + Speed * stepSeconds);
        }

        public void Reset() => TimeSeconds = 0;

        /// <summary>Applies an authoritative shared time, clamped to this scenario's duration.</summary>
        public void SetTime(double timeSeconds)
        {
            Guard.NonNegative(timeSeconds, nameof(timeSeconds));
            TimeSeconds = Math.Min(DurationSeconds, timeSeconds);
        }
    }
}
