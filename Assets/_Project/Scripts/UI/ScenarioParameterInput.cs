using System;
using System.Globalization;
using Descent.Core;

namespace Descent.UI
{
    public static class ScenarioParameterInput
    {
        public static bool TryCreate(string vertical, string lateral, string distance, string speed,
            ScenarioParameters reference, out ScenarioParameters parameters, out string error)
        {
            parameters = null;
            error = null;
            if (!Read(vertical, -2, 2, "Desviación vertical", "°", out double v, out error)
                || !Read(lateral, -5, 5, "Desviación lateral", "°", out double l, out error)
                || !Read(distance, 1000, 8000, "Distancia inicial", "m", out double d, out error)
                || !Read(speed, 30, 150, "Velocidad de avance", "m/s", out double s, out error)) return false;
            try
            {
                parameters = new ScenarioParameters(Angles.ToRadians(v), Angles.ToRadians(l), d, s,
                    reference.ReferenceSlopeRadians, reference.AimingPointDistanceMetres);
                return true;
            }
            catch (ArgumentException)
            {
                error = "La senda resultante debe ser descendente y tener un ángulo entre 0° y 90°.";
                return false;
            }
        }

        private static bool Read(string text, double min, double max, string name, string unit, out double value, out string error)
        {
            bool valid = double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value)
                && value >= min && value <= max;
            error = valid ? null : $"{name}: escribe un número entre {min} y {max} {unit}. Usa punto o coma decimal, sin separadores de miles.";
            return valid;
        }
    }
}
