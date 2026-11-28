using Descent.Core;
using UnityEngine;

namespace Descent.Data
{
    /// <summary>Authoring data in degrees and SI units, converted at the boundary to the pure C# core.</summary>
    [CreateAssetMenu(fileName = "Scenario", menuName = "Descent/Scenario")]
    public sealed class ScenarioData : ScriptableObject
    {
        [SerializeField] private string displayName = "Nuevo escenario";
        [SerializeField, TextArea(3, 8)] private string educationalText;
        [Header("Angles (degrees)")]
        [SerializeField] private double verticalOffsetDegrees;
        [SerializeField] private double lateralOffsetDegrees;
        [SerializeField] private double referenceSlopeDegrees = 3;
        [Header("Distances (metres) and ground speed (m/s)")]
        [SerializeField] private double initialDistanceMetres = 8000;
        [SerializeField] private double groundSpeedMetresPerSecond = 70;
        [SerializeField] private double aimingPointDistanceMetres = 300;

        public string DisplayName => displayName;
        public string EducationalText => educationalText;

        /// <summary>Session-only variant; the authored asset remains unchanged.</summary>
        public ScenarioData CreateRuntimeVariant(ScenarioParameters parameters)
        {
            if (parameters == null) throw new System.ArgumentNullException(nameof(parameters));
            var variant = CreateInstance<ScenarioData>();
            variant.hideFlags = HideFlags.DontSave;
            variant.displayName = displayName + " (ajustado)";
            variant.name = variant.displayName;
            variant.educationalText = educationalText;
            variant.verticalOffsetDegrees = Angles.ToDegrees(parameters.VerticalOffsetRadians);
            variant.lateralOffsetDegrees = Angles.ToDegrees(parameters.LateralOffsetRadians);
            variant.initialDistanceMetres = parameters.InitialDistanceMetres;
            variant.groundSpeedMetresPerSecond = parameters.GroundSpeedMetresPerSecond;
            variant.referenceSlopeDegrees = Angles.ToDegrees(parameters.ReferenceSlopeRadians);
            variant.aimingPointDistanceMetres = parameters.AimingPointDistanceMetres;
            return variant;
        }

        /// <summary>Creates a validated immutable snapshot; later asset edits cannot change a running approach.</summary>
        public ScenarioParameters ToParameters() => new ScenarioParameters(
            Angles.ToRadians(verticalOffsetDegrees),
            Angles.ToRadians(lateralOffsetDegrees),
            initialDistanceMetres,
            groundSpeedMetresPerSecond,
            Angles.ToRadians(referenceSlopeDegrees),
            aimingPointDistanceMetres);
    }
}
