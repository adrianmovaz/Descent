using Descent.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Descent.Presentation
{
    /// <summary>Labeled teaching magnifier: it does not enlarge the physical units or change the PAPI model.</summary>
    [DefaultExecutionOrder(350)]
    public sealed class PapiVisibilityAid : SimulationObserver
    {
        [SerializeField] private PAPIController papi;
        [SerializeField] private CameraRig cameras;
        [SerializeField] private UIDocument document;
        private VisualElement pane;
        private readonly Label[] lights = new Label[4];
        private Label distance;
        private PapiReading? reading;
        private int previousWhites = -2;
        private double distanceMetres;
        public bool IsVisible { get; private set; }
        public float PhysicalSpanPixels { get; private set; }

        protected override void OnEnable()
        {
            pane = document.rootVisualElement.Q("papi-magnifier");
            pane.pickingMode = PickingMode.Ignore;
            foreach (VisualElement element in pane.Query<VisualElement>().ToList()) element.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < 4; i++) lights[i] = pane.Q<Label>("magnifier-light-" + i);
            distance = pane.Q<Label>("magnifier-distance");
            previousWhites = -2;
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            IsVisible = false;
            if (pane != null) pane.style.display = DisplayStyle.None;
        }

        protected override void StateUpdated(AircraftState state, ApproachStatus status)
        {
            reading = state.Papi;
            distanceMetres = state.DistanceMetres;
            int whites = reading.HasValue ? reading.Value.WhiteLightCount : -1;
            if (whites != previousWhites)
            {
                for (int i = 0; i < 4; i++)
                {
                    bool white = reading.HasValue && reading.Value.IsWhite(i);
                    lights[i].text = white ? "B" : "R";
                    lights[i].EnableInClassList("white-light", white);
                    lights[i].EnableInClassList("red-light", reading.HasValue && !white);
                }
                previousWhites = whites;
            }
            distance.text = "Al umbral " + state.DistanceMetres.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m";
        }

        private void LateUpdate()
        {
            Camera observer = Camera.main;
            if (observer == null || pane?.panel == null) return;
            Vector3 outer = observer.WorldToScreenPoint(papi.GetLensWorldPosition(0));
            Vector3 inner = observer.WorldToScreenPoint(papi.GetLensWorldPosition(3));
            PhysicalSpanPixels = Vector2.Distance(outer, inner);
            Rect view = observer.pixelRect;
            Vector2 target = (outer + inner) * .5f;
            IsVisible = reading.HasValue && distanceMetres > 0 && cameras.SelectedView == CameraView.Cockpit
                && !cameras.IsBlending && outer.z > 0 && inner.z > 0 && view.Contains(target) && PhysicalSpanPixels < 24;
            pane.style.display = IsVisible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!IsVisible) return;
            VisualElement viewport = document.rootVisualElement.Q("viewport");
            Vector2 point = RuntimePanelUtils.ScreenToPanel(pane.panel, new Vector2(target.x, Screen.height - target.y));
            point -= viewport.worldBound.position;
            float width = float.IsNaN(pane.resolvedStyle.width) ? 210 : pane.resolvedStyle.width;
            float height = float.IsNaN(pane.resolvedStyle.height) ? 100 : pane.resolvedStyle.height;
            pane.style.left = Mathf.Clamp(point.x + 30, 4, Mathf.Max(4, viewport.resolvedStyle.width - width - 4));
            pane.style.top = Mathf.Clamp(point.y - height - 20, 4, Mathf.Max(4, viewport.resolvedStyle.height - height - 4));
        }
    }
}
