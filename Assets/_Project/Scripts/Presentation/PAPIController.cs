using Descent.Core;
using UnityEngine;

namespace Descent.Presentation
{
    public sealed class PAPIController : SimulationObserver
    {
        [SerializeField, Tooltip("Exterior to interior: index 0 is farthest from the runway.")]
        private Renderer[] lenses = new Renderer[4];
        private MaterialPropertyBlock properties;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public PapiReading? Reading { get; private set; }

        public Vector3 GetLensWorldPosition(int index)
        {
            if (index < 0 || index >= lenses.Length || lenses[index] == null)
                throw new System.ArgumentOutOfRangeException(nameof(index));
            return lenses[index].transform.position;
        }

        protected override void StateUpdated(AircraftState state, ApproachStatus status)
        {
            Reading = state.Papi;
            if (properties == null) properties = new MaterialPropertyBlock();
            for (int i = 0; i < lenses.Length && i < 4; i++)
            {
                if (lenses[i] == null) continue;
                Color color = !Reading.HasValue ? new Color(0.15f, 0.15f, 0.15f)
                    : Reading.Value.IsWhite(i) ? Color.white * 3 : new Color(3, 0.015f, 0.015f);
                color.a = 1;
                properties.SetColor(BaseColor, color);
                lenses[i].SetPropertyBlock(properties);
            }
        }
    }
}
