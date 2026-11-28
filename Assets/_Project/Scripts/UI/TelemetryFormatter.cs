using System;
using System.Globalization;
using System.Numerics;
using Descent.Core;

namespace Descent.UI
{
    public static class TelemetryFormatter
    {
        public static string Number(double value, int decimals = 1) => value.ToString("F" + decimals, CultureInfo.InvariantCulture);
        public static string Angle(double? radians) => radians.HasValue ? Number(Angles.ToDegrees(radians.Value)) + "°" : "—";

        public static string Attitude(Quaternion orientation)
        {
            Vector3 forward = Vector3.Transform(Vector3.UnitZ, orientation);
            Vector3 up = Vector3.Transform(Vector3.UnitY, orientation);
            Vector3 right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
            Vector3 levelUp = Vector3.Cross(forward, right);
            double pitch = Math.Asin(Math.Max(-1, Math.Min(1, forward.Y)));
            double heading = Math.Atan2(forward.X, forward.Z);
            double roll = Math.Atan2(-Vector3.Dot(up, right), Vector3.Dot(up, levelUp));
            return $"Cabeceo {Angle(pitch)} · Rumbo {Angle(heading)} · Alabeo {Angle(roll)}";
        }

        public static string Vertical(VerticalStatus status) => status == VerticalStatus.High ? "▲ Alta"
            : status == VerticalStatus.Low ? "▼ Baja" : "✓ En senda";
        public static string Lateral(LateralStatus status) => status == LateralStatus.Left ? "◀ Izquierda"
            : status == LateralStatus.Right ? "▶ Derecha" : "✓ Centrada";
    }
}
