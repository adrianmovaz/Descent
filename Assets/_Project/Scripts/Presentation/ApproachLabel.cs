using Descent.Core;
using UnityEngine;

namespace Descent.Presentation
{
    [DefaultExecutionOrder(300)]
    public sealed class ApproachLabel : SimulationObserver
    {
        [SerializeField] private TextMesh label;
        [SerializeField] private Transform aircraft;
        [SerializeField] private Camera observerCamera;

        protected override void StateUpdated(AircraftState state, ApproachStatus status)
        {
            if (label == null) return;
            string vertical = status.Vertical == VerticalStatus.High ? "ALTA"
                : status.Vertical == VerticalStatus.Low ? "BAJA" : "EN SENDA";
            string lateral = status.Lateral == LateralStatus.Left ? "IZQUIERDA"
                : status.Lateral == LateralStatus.Right ? "DERECHA" : "CENTRADA";
            string papi = state.Papi.HasValue
                ? $"PAPI: {state.Papi.Value.WhiteLightCount} blancas / {state.Papi.Value.RedLightCount} rojas"
                : "PAPI: no disponible (punto de visada)";
            string content = $"{simulation.CurrentScenario.DisplayName} · {vertical} / {lateral}\n{papi}";
            if (label.text != content) label.text = content;
        }

        private void LateUpdate()
        {
            if (label == null || aircraft == null || observerCamera == null) return;
            label.transform.position = aircraft.position + Vector3.up * 20;
            label.transform.rotation = observerCamera.transform.rotation;
        }
    }
}
