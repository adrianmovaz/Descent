using System;

namespace Descent.Core
{
    public static class Angles
    {
        public static double ToRadians(double degrees) => degrees * (Math.PI / 180.0);
        public static double ToDegrees(double radians) => radians * (180.0 / Math.PI);
    }

    internal static class Guard
    {
        internal static void Finite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Value must be finite.");
        }

        internal static void Positive(double value, string name)
        {
            Finite(value, name);
            if (value <= 0) throw new ArgumentOutOfRangeException(name, "Value must be positive.");
        }

        internal static void NonNegative(double value, string name)
        {
            Finite(value, name);
            if (value < 0) throw new ArgumentOutOfRangeException(name, "Value must be nonnegative.");
        }
    }
}
