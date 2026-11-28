using System;
using Descent.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Descent.Presentation
{
    public enum CameraView { Cockpit, Chase, Side, Top, Free }

    [DefaultExecutionOrder(200)]
    public sealed class CameraRig : SimulationObserver
    {
        [SerializeField] private AircraftView aircraft;
        [SerializeField] private Transform cockpitAnchor;
        [SerializeField] private CinemachineBrain brain;
        [SerializeField] private CinemachineCamera[] viewpoints = new CinemachineCamera[5];
        [SerializeField] private Renderer[] aircraftRenderers;
        private float orbitYaw = 25;
        private float orbitPitch = 20;
        private float orbitDistance = 140;

        public CameraView SelectedView { get; private set; } = CameraView.Chase;
        public event Action<CameraView> OnCameraChanged;
        public bool IsBlending => brain != null && brain.IsBlending;

        protected override void OnEnable()
        {
            base.OnEnable();
            Select(SelectedView);
        }

        protected override void StateUpdated(AircraftState state, ApproachStatus status) { }

        public void Select(CameraView view)
        {
            if ((int)view < 0 || (int)view >= viewpoints.Length) throw new ArgumentOutOfRangeException(nameof(view));
            bool changed = SelectedView != view;
            SelectedView = view;
            for (int i = 0; i < viewpoints.Length; i++)
                if (viewpoints[i] != null) viewpoints[i].Priority = i == (int)view ? 20 : 0;
            // The camera sits at the pilot's eye; the exterior model must not occlude the view.
            foreach (Renderer model in aircraftRenderers)
                if (model != null) model.enabled = view != CameraView.Cockpit;
            if (changed) OnCameraChanged?.Invoke(view);
        }

        public void Orbit(Vector2 delta)
        {
            if (SelectedView != CameraView.Free) return;
            orbitYaw += delta.x * 0.2f;
            orbitPitch = Mathf.Clamp(orbitPitch - delta.y * 0.2f, 5, 85);
        }

        public void Zoom(float scroll)
        {
            if (SelectedView == CameraView.Free)
                orbitDistance = Mathf.Clamp(orbitDistance * Mathf.Exp(-scroll * 0.0015f), 30, 3500);
        }

        private void LateUpdate()
        {
            if (aircraft == null || brain == null || !simulation.IsLoaded) return;
            Vector3 position = aircraft.transform.position;
            float distance = (float)-position.z;
            float referenceY = (float)DeviationAnalyzer.ReferenceHeight(Math.Max(distance, -simulation.Parameters.AimingPointDistanceMetres), simulation.Parameters);
            float profileY = (position.y + referenceY) * 0.5f;
            Pose(0, cockpitAnchor != null ? cockpitAnchor.position
                : position + aircraft.transform.rotation * new Vector3(0, 3.4f, 4.5f), aircraft.transform.rotation);
            Look(1, position + new Vector3(26, 18, -75), position + new Vector3(0, 4, 110), Vector3.up);
            Look(2, new Vector3(position.x + 1000, profileY, position.z), new Vector3(0, profileY, position.z), Vector3.up);
            viewpoints[2].Lens.OrthographicSize = Mathf.Max(80, Mathf.Abs(position.y - referenceY) * 0.7f + 40);
            Look(3, new Vector3(position.x * 0.5f, 1500, position.z), new Vector3(position.x * 0.5f, 0, position.z), Vector3.forward);
            viewpoints[3].Lens.OrthographicSize = Mathf.Max(100, Mathf.Abs(position.x) * 0.65f + 50);
            Vector3 orbit = Quaternion.Euler(orbitPitch, orbitYaw, 0) * Vector3.back * orbitDistance;
            Look(4, position + orbit, position, Vector3.up);
            brain.ManualUpdate();
        }

        private void Pose(int index, Vector3 position, Quaternion rotation) => viewpoints[index].transform.SetPositionAndRotation(position, rotation);
        private void Look(int index, Vector3 position, Vector3 target, Vector3 up) => Pose(index, position, Quaternion.LookRotation(target - position, up));
    }
}
