using System;

namespace Descent.Core
{
    public enum PapiIndication { VeryLow, SlightlyLow, OnSlope, SlightlyHigh, VeryHigh }

    public readonly struct PapiReading
    {
        public int WhiteLightCount { get; }
        public int RedLightCount => 4 - WhiteLightCount;
        public PapiIndication Indication => (PapiIndication)WhiteLightCount;

        internal PapiReading(int whiteLightCount) => WhiteLightCount = whiteLightCount;

        /// <param name="index">0 = outermost light, 3 = nearest the runway.</param>
        public bool IsWhite(int index)
        {
            if (index < 0 || index > 3) throw new ArgumentOutOfRangeException(nameof(index));
            return index < WhiteLightCount;
        }
    }

    public static class PapiModel
    {
        // Fixed calibration for the documented 3-degree reference approach.
        public static double TransitionAngleRadians(int index)
        {
            if (index < 0 || index > 3) throw new ArgumentOutOfRangeException(nameof(index));
            return Angles.ToRadians(2.5 + index / 3.0);
        }

        public static PapiReading Evaluate(double elevationRadians)
        {
            Guard.Finite(elevationRadians, nameof(elevationRadians));
            int white = 0;
            for (int i = 0; i < 4; i++)
                if (elevationRadians > TransitionAngleRadians(i)) white++;
            return new PapiReading(white);
        }
    }
}
