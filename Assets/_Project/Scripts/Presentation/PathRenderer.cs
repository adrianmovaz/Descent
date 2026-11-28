using Descent.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Descent.Presentation
{
    public sealed class PathRenderer : SimulationObserver
    {
        [SerializeField] private Material lineMaterial;
        [SerializeField] private Material referenceMaterial;
        [SerializeField] private float widthMetres = 0.6f;
        [SerializeField] private float dashLengthMetres = 90;
        [SerializeField] private float gapLengthMetres = 60;
        private Transform referenceRoot;
        private LineRenderer actual;
        private ScenarioParameters parameters;
        private bool visible = true;

        public LineRenderer ActualPath => actual;
        public Transform ReferencePath => referenceRoot;

        protected override void StateUpdated(AircraftState state, ApproachStatus status)
        {
            if (parameters != simulation.Parameters) Rebuild();
            Color color = status.Vertical == VerticalStatus.High ? new Color32(201, 138, 43, 255)
                : status.Vertical == VerticalStatus.Low ? new Color32(178, 58, 46, 255)
                : status.Lateral != LateralStatus.Centered ? new Color32(63, 111, 176, 255)
                : new Color32(58, 125, 68, 255);
            actual.startColor = actual.endColor = color;
        }

        private void Rebuild()
        {
            if (actual != null) Remove(actual.gameObject);
            if (referenceRoot != null) Remove(referenceRoot.gameObject);
            parameters = simulation.Parameters;
            var generator = new TrajectoryGenerator(parameters);
            actual = CreateLine("Trayectoria del escenario", transform,
                AircraftView.ToUnity(generator.Evaluate(0).Position),
                AircraftView.ToUnity(generator.Evaluate(parameters.DurationSeconds).Position), Color.white);

            referenceRoot = new GameObject("Senda de referencia (discontinua)").transform;
            referenceRoot.SetParent(transform, false);
            Vector3 start = new Vector3(0, (float)DeviationAnalyzer.ReferenceHeight(parameters.InitialDistanceMetres, parameters),
                (float)-parameters.InitialDistanceMetres);
            Vector3 end = new Vector3(0, 0, (float)parameters.AimingPointDistanceMetres);
            float length = Vector3.Distance(start, end);
            float dash = Mathf.Max(1, dashLengthMetres);
            float step = dash + Mathf.Max(1, gapLengthMetres);
            if (referenceMaterial != null)
            {
                // The repeated alpha mask keeps all dashes in one camera-facing ribbon and draw call.
                LineRenderer reference = CreateLine("Referencia", referenceRoot, start, end, new Color32(46, 74, 125, 255));
                reference.sharedMaterial = referenceMaterial;
                reference.textureMode = LineTextureMode.Tile;
                reference.textureScale = new Vector2(1 / step, 1);
            }
            else
            {
                // Compatibility with the explicit, older scene generators.
                for (float distance = 0; distance < length; distance += step)
                    CreateLine("Referencia", referenceRoot, Vector3.Lerp(start, end, distance / length),
                        Vector3.Lerp(start, end, Mathf.Min(distance + dash, length) / length), new Color32(46, 74, 125, 255));
            }
            SetVisible(visible);
        }

        private LineRenderer CreateLine(string label, Transform parent, Vector3 start, Vector3 end, Color color)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, start + Vector3.up * 0.05f);
            line.SetPosition(1, end + Vector3.up * 0.05f);
            line.startWidth = line.endWidth = Mathf.Max(0.01f, widthMetres);
            if (parent == referenceRoot) line.startWidth = line.endWidth = Mathf.Max(0.01f, widthMetres) * 2.2f;
            line.startColor = line.endColor = color;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (actual != null) actual.enabled = value;
            if (referenceRoot != null) referenceRoot.gameObject.SetActive(value);
        }

        private static void Remove(GameObject target)
        {
            target.SetActive(false);
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
