using Descent.Orchestration;
using UnityEngine;
using UnityEngine.UIElements;

namespace Descent.Presentation
{
    [DefaultExecutionOrder(300)]
    public sealed class ComparisonPresentation : MonoBehaviour
    {
        [SerializeField] private ComparisonManager comparison;
        [SerializeField] private AircraftView primaryAircraft;
        [SerializeField] private AircraftView secondaryAircraft;
        [SerializeField] private CameraRig cameras;
        [SerializeField] private PathRenderer secondaryPaths;
        [SerializeField] private UIDocument document;
        [SerializeField] private Renderer[] secondaryRenderers;
        private Label primaryLabel;
        private Label secondaryLabel;
        private string primaryName, secondaryName;
        private bool wasCoincident;
        private bool namesDirty = true;

        private void OnEnable()
        {
            VisualElement root = document.rootVisualElement;
            root.Q("aircraft-labels").pickingMode = PickingMode.Ignore;
            primaryLabel = root.Q<Label>("aircraft-label-a");
            secondaryLabel = root.Q<Label>("aircraft-label-b");
            primaryLabel.pickingMode = secondaryLabel.pickingMode = PickingMode.Ignore;
            comparison.OnModeChanged += ModeChanged;
            ModeChanged(comparison.IsActive);
        }

        private void OnDisable()
        {
            if (comparison != null) comparison.OnModeChanged -= ModeChanged;
            if (cameras != null) cameras.SetComparisonAircraft(null);
            if (primaryLabel != null) primaryLabel.style.display = DisplayStyle.None;
            if (secondaryLabel != null) secondaryLabel.style.display = DisplayStyle.None;
        }

        private void ModeChanged(bool active)
        {
            namesDirty = true;
            cameras.SetComparisonAircraft(active ? secondaryAircraft : null);
            primaryLabel.style.display = secondaryLabel.style.display = DisplayStyle.None;
        }

        public void SetPathsVisible(bool visible) => secondaryPaths.SetVisible(visible);

        private void LateUpdate()
        {
            if (!comparison.IsActive || !comparison.Secondary.IsLoaded) return;
            bool coincident = Vector3.Distance(primaryAircraft.transform.position, secondaryAircraft.transform.position) < 0.05f;
            foreach (Renderer renderer in secondaryRenderers) renderer.enabled = !coincident;
            string aName = comparison.Primary.CurrentScenario.DisplayName;
            string bName = comparison.Secondary.CurrentScenario.DisplayName;
            if (namesDirty || coincident != wasCoincident || aName != primaryName || bName != secondaryName)
            {
                primaryLabel.text = coincident ? $"A/B · {aName} / {bName}" : "A · " + aName;
                secondaryLabel.text = "B · " + bName;
                primaryName = aName; secondaryName = bName; wasCoincident = coincident; namesDirty = false;
            }
            float offsetA = 0, offsetB = 0;
            Camera observer = Camera.main;
            if (!coincident && observer != null)
            {
                Vector3 a = observer.WorldToScreenPoint(primaryAircraft.transform.position);
                Vector3 b = observer.WorldToScreenPoint(secondaryAircraft.transform.position);
                float uiScale = Screen.height / document.rootVisualElement.resolvedStyle.height;
                // Separate nearby tags without hiding either aircraft when projector text is enlarged.
                if (Mathf.Abs(a.x - b.x) < 110 * uiScale && Mathf.Abs(a.y - b.y) < 75 * uiScale)
                {
                    offsetA = a.x > b.x + 1 ? 55 : -55;
                    offsetB = -offsetA;
                }
            }
            PositionLabel(primaryLabel, primaryAircraft.transform.position, cameras.SelectedView != CameraView.Cockpit, offsetA);
            PositionLabel(secondaryLabel, secondaryAircraft.transform.position, !coincident, offsetB);
        }

        private void PositionLabel(Label label, Vector3 position, bool visible, float horizontalOffset)
        {
            Camera observer = Camera.main;
            if (observer == null || document.rootVisualElement.panel == null) return;
            Vector3 point = observer.WorldToScreenPoint(position);
            bool inside = visible && point.z > 0 && point.x >= 0 && point.x <= Screen.width && point.y >= 0 && point.y <= Screen.height;
            label.style.display = inside ? DisplayStyle.Flex : DisplayStyle.None;
            if (!inside) return;
            Vector2 panelPoint = RuntimePanelUtils.ScreenToPanel(document.rootVisualElement.panel,
                new Vector2(point.x, Screen.height - point.y));
            label.style.left = panelPoint.x + horizontalOffset;
            label.style.top = panelPoint.y - 26;
        }
    }
}
