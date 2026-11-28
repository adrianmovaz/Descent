using System;
using System.Collections.Generic;
using System.Globalization;
using Descent.Core;
using Descent.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Descent.UI
{
    public sealed partial class HUDController
    {
        private ScenarioParameters draftA, draftB;
        private ScenarioData activeSourceA, activeSourceB, editorSourceA, editorSourceB;
        private ScenarioParameters editorReferenceA, editorReferenceB;
        private readonly List<ScenarioData> runtimeVariants = new List<ScenarioData>();
        private PanelSettings sessionPanel;
        private bool editorFromMenu;
        public bool InfoOpen { get; private set; }
        public bool ParametersOpen { get; private set; }
        public bool BlocksPlayback => MenuOpen || HelpOpen || InfoOpen || ParametersOpen || EnvironmentOpen;
        public bool TextEntryFocused => IsTextEntryTarget(root?.panel?.focusController.focusedElement as VisualElement);
        public int InterfaceScalePercent { get; private set; } = 100;

        private void Awake()
        {
            UIDocument document = GetComponent<UIDocument>();
            sessionPanel = Instantiate(document.panelSettings);
            sessionPanel.hideFlags = HideFlags.DontSave;
            sessionPanel.scale = 1;
            document.panelSettings = sessionPanel;
        }

        private void OnDestroy()
        {
            foreach (ScenarioData variant in runtimeVariants) if (variant != null) Destroy(variant);
            if (sessionPanel != null) Destroy(sessionPanel);
        }

        private void SetupLearningPanels()
        {
            Bind("info-button", ToggleInfo);
            Bind("menu-info-button", ToggleInfo);
            root.Q<Button>("menu-info-button").SetEnabled(catalog != null && catalog.Count > 0);
            root.Q<Button>("menu-parameters-button").SetEnabled(catalog != null && catalog.Count > 0);
            Bind("close-info-button", ToggleInfo);
            Bind("parameters-button", ToggleParameters);
            Bind("menu-parameters-button", ToggleParameters);
            Bind("cancel-parameters-button", CloseParameters);
            Bind("apply-parameters-button", ApplyParameters);
            Bind("defaults-parameters-button", ResetParameterFields);
            foreach (int percent in new[] { 100, 125, 150 })
            {
                int choice = percent;
                Bind("scale-" + percent, () => SetInterfaceScale(choice));
                Bind("menu-scale-" + percent, () => SetInterfaceScale(choice));
            }
            SetInterfaceScale(InterfaceScalePercent);
            root.RegisterCallback<GeometryChangedEvent>(LayoutChanged);
            LayoutChanged(null);
            RefreshSelectedParametersSummary();
        }

        private void CleanupLearningPanels()
        {
            root?.UnregisterCallback<GeometryChangedEvent>(LayoutChanged);
        }

        private void LayoutChanged(GeometryChangedEvent evt)
        {
            bool compact = root.resolvedStyle.width < 1100;
            root.Q("app").EnableInClassList("compact", compact);
            root.Q<Button>("restart-button").text = compact ? "Reiniciar" : "Reiniciar [R]";
            RefreshPlayback();
        }

        public void SetInterfaceScale(int percent)
        {
            if (percent != 100 && percent != 125 && percent != 150) throw new ArgumentOutOfRangeException(nameof(percent));
            InterfaceScalePercent = percent;
            sessionPanel.scale = percent / 100f;
            foreach (int choice in new[] { 100, 125, 150 })
            {
                root.Q<Button>("scale-" + choice).EnableInClassList("selected", choice == percent);
                root.Q<Button>("menu-scale-" + choice).EnableInClassList("selected", choice == percent);
            }
        }

        public void CycleInterfaceScale() => SetInterfaceScale(InterfaceScalePercent == 100 ? 125 : InterfaceScalePercent == 125 ? 150 : 100);

        private void LateUpdate()
        {
            // Reserve the actual scene area so scaling the UI cannot cover the aircraft.
            Camera camera = Camera.main;
            Rect scene = root.Q("viewport").worldBound;
            float width = root.resolvedStyle.width, height = root.resolvedStyle.height;
            if (camera != null && width > 0 && height > 0 && scene.height > 1)
                camera.rect = new Rect(scene.x / width, 1 - scene.yMax / height, scene.width / width, scene.height / height);
        }

        private void BeginRun(ScenarioData sourceA, ScenarioParameters a, ScenarioData sourceB, ScenarioParameters b, bool play)
        {
            // Build and validate both candidates before replacing either live controller.
            ScenarioData nextA = null, nextB = null;
            try
            {
                nextA = Candidate(sourceA, a);
                if (sourceB != null) nextB = Candidate(sourceB, b);
                if (nextB != null)
                {
                    comparison.StartComparison(nextA, nextB);
                    if (play) comparison.Play();
                    if (play) cameras.Select(Descent.Presentation.CameraView.Side);
                    comparisonPresentation.SetPathsVisible(PathsVisible);
                }
                else
                {
                    comparison?.StopComparison();
                    simulation.LoadScenario(nextA);
                    if (play) simulation.Play();
                }
            }
            catch
            {
                if (nextA != null && nextA != sourceA) Destroy(nextA);
                if (nextB != null && nextB != sourceB) Destroy(nextB);
                throw;
            }
            foreach (ScenarioData previous in runtimeVariants) if (previous != null) Destroy(previous);
            runtimeVariants.Clear();
            if (nextA != sourceA) runtimeVariants.Add(nextA);
            if (nextB != null && nextB != sourceB) runtimeVariants.Add(nextB);
            activeSourceA = sourceA; activeSourceB = sourceB;
        }

        private static ScenarioData Candidate(ScenarioData source, ScenarioParameters parameters)
        {
            ScenarioParameters baseline = source.ToParameters();
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            bool same = Math.Abs(baseline.VerticalOffsetRadians - parameters.VerticalOffsetRadians) < 1e-12
                && Math.Abs(baseline.LateralOffsetRadians - parameters.LateralOffsetRadians) < 1e-12
                && baseline.InitialDistanceMetres == parameters.InitialDistanceMetres
                && baseline.GroundSpeedMetresPerSecond == parameters.GroundSpeedMetresPerSecond
                && Math.Abs(baseline.ReferenceSlopeRadians - parameters.ReferenceSlopeRadians) < 1e-12
                && baseline.AimingPointDistanceMetres == parameters.AimingPointDistanceMetres;
            return same ? source : source.CreateRuntimeVariant(parameters);
        }

        public void ToggleParameters()
        {
            if (ParametersOpen) { CloseParameters(); return; }
            if (HelpOpen || InfoOpen || (MenuOpen && (catalog == null || catalog.Count == 0))) return;
            Transport.Pause();
            editorFromMenu = MenuOpen;
            editorSourceA = MenuOpen ? catalog[selectedScenario] : activeSourceA ?? simulation.CurrentScenario;
            bool paired = MenuOpen ? root.Q<Toggle>("comparison-toggle").value : Comparing;
            editorSourceB = paired ? (MenuOpen ? catalog[selectedComparison] : activeSourceB ?? comparison.Secondary.CurrentScenario) : null;
            editorReferenceA = MenuOpen ? draftA ?? editorSourceA.ToParameters() : simulation.Parameters;
            editorReferenceB = editorSourceB == null ? null : MenuOpen ? draftB ?? editorSourceB.ToParameters() : comparison.Secondary.Parameters;
            FillEditor("a", editorSourceA, editorReferenceA);
            root.Q("parameters-b").EnableInClassList("hidden", editorSourceB == null);
            if (editorSourceB != null) FillEditor("b", editorSourceB, editorReferenceB);
            root.Q<Label>("parameters-error").text = "";
            root.Q<Label>("parameters-description").text = editorFromMenu
                ? "Guarda los ajustes de esta selección y pulsa Comenzar. Los escenarios originales se conservan."
                : "Aplicar vuelve al inicio en pausa. Pulsa Reproducir para observar los cambios.";
            root.Q<Button>("apply-parameters-button").text = editorFromMenu ? "Guardar selección" : "Aplicar y reiniciar";
            ParametersOpen = true; RefreshVisibility();
            root.Q<TextField>("param-a-vertical").Focus();
        }

        private void FillEditor(string slot, ScenarioData source, ScenarioParameters parameters)
        {
            root.Q<Label>("parameters-" + slot + "-title").text = slot.ToUpperInvariant() + " · " + source.DisplayName;
            void Set(string field, double value) => root.Q<TextField>("param-" + slot + "-" + field).SetValueWithoutNotify(value.ToString("G15", CultureInfo.InvariantCulture));
            Set("vertical", Angles.ToDegrees(parameters.VerticalOffsetRadians)); Set("lateral", Angles.ToDegrees(parameters.LateralOffsetRadians));
            Set("distance", parameters.InitialDistanceMetres); Set("speed", parameters.GroundSpeedMetresPerSecond);
        }

        private bool ReadEditor(string slot, ScenarioParameters reference, out ScenarioParameters parameters, out string error)
        {
            string Field(string field) => root.Q<TextField>("param-" + slot + "-" + field).value;
            bool valid = ScenarioParameterInput.TryCreate(Field("vertical"), Field("lateral"), Field("distance"), Field("speed"), reference, out parameters, out error);
            if (!valid) error = slot.ToUpperInvariant() + " · " + error;
            return valid;
        }

        private void ApplyParameters()
        {
            if (!ReadEditor("a", editorReferenceA, out ScenarioParameters a, out string error))
            { root.Q<Label>("parameters-error").text = error; return; }
            ScenarioParameters b = null;
            if (editorSourceB != null && !ReadEditor("b", editorReferenceB, out b, out error))
            { root.Q<Label>("parameters-error").text = error; return; }
            if (editorFromMenu) { draftA = a; draftB = b; }
            else
            {
                BeginRun(editorSourceA, a, editorSourceB, b, false);
                if (catalog[selectedScenario] == editorSourceA) draftA = a;
                if (editorSourceB != null && catalog[selectedComparison] == editorSourceB) draftB = b;
            }
            RefreshSelectedParametersSummary();
            CloseParameters();
        }

        private void RefreshSelectedParametersSummary()
        {
            Label summary = root.Q<Label>("selection-parameters-summary");
            string Describe(string slot, ScenarioParameters p) => slot + " · Vertical " + TelemetryFormatter.Angle(p.VerticalOffsetRadians)
                + " · Lateral " + TelemetryFormatter.Angle(p.LateralOffsetRadians) + " · "
                + TelemetryFormatter.Number(p.InitialDistanceMetres, 0) + " m · " + TelemetryFormatter.Number(p.GroundSpeedMetresPerSecond, 0) + " m/s";
            summary.text = draftA == null ? "" : Describe("A", draftA);
            if (draftB != null && root.Q<Toggle>("comparison-toggle").value)
                summary.text += (summary.text.Length > 0 ? "\n" : "") + Describe("B", draftB);
        }

        private void ResetParameterFields()
        {
            FillEditor("a", editorSourceA, editorSourceA.ToParameters());
            if (editorSourceB != null) FillEditor("b", editorSourceB, editorSourceB.ToParameters());
            root.Q<Label>("parameters-error").text = "";
        }

        private void CloseParameters()
        {
            ParametersOpen = false; RefreshVisibility();
            root.Q<Button>(MenuOpen ? "menu-parameters-button" : "parameters-button").Focus();
        }

        public void ToggleInfo()
        {
            if (ParametersOpen || HelpOpen || (MenuOpen && (catalog == null || catalog.Count == 0))) return;
            InfoOpen = !InfoOpen;
            if (InfoOpen)
            {
                Transport.Pause();
                ScenarioData a = MenuOpen ? catalog[selectedScenario] : activeSourceA ?? simulation.CurrentScenario;
                ScenarioParameters pa = MenuOpen ? draftA ?? a.ToParameters() : simulation.Parameters;
                PopulateInfo("a", a, pa);
                bool paired = MenuOpen ? root.Q<Toggle>("comparison-toggle").value : Comparing;
                root.Q("info-b").EnableInClassList("hidden", !paired);
                if (paired)
                {
                    ScenarioData b = MenuOpen ? catalog[selectedComparison] : activeSourceB ?? comparison.Secondary.CurrentScenario;
                    PopulateInfo("b", b, MenuOpen ? draftB ?? b.ToParameters() : comparison.Secondary.Parameters);
                }
            }
            RefreshVisibility();
            root.Q<Button>(InfoOpen ? "close-info-button" : MenuOpen ? "menu-info-button" : "info-button").Focus();
        }

        private void PopulateInfo(string slot, ScenarioData source, ScenarioParameters parameters)
        {
            AircraftState initial = new ApproachEvaluator(parameters).Evaluate(0);
            root.Q<Label>("info-" + slot + "-title").text = slot.ToUpperInvariant() + " · " + source.DisplayName;
            root.Q<Label>("info-" + slot + "-current").text = "Configuración actual\n"
                + $"Senda real {TelemetryFormatter.Angle(parameters.ReferenceSlopeRadians + parameters.VerticalOffsetRadians)} · Referencia {TelemetryFormatter.Angle(parameters.ReferenceSlopeRadians)}\n"
                + $"Desviación vertical {TelemetryFormatter.Angle(parameters.VerticalOffsetRadians)} · Lateral {TelemetryFormatter.Angle(parameters.LateralOffsetRadians)}\n"
                + $"Inicio {TelemetryFormatter.Number(parameters.InitialDistanceMetres, 0)} m · Avance {TelemetryFormatter.Number(parameters.GroundSpeedMetresPerSecond, 0)} m/s · Duración {TelemetryFormatter.Number(parameters.DurationSeconds)} s\n"
                + $"{TelemetryFormatter.Vertical(initial.Status.Vertical)} / {TelemetryFormatter.Lateral(initial.Status.Lateral)}\n"
                + $"PAPI inicial: {initial.Papi.Value.WhiteLightCount} blancas / {initial.Papi.Value.RedLightCount} rojas";
            root.Q<Label>("info-" + slot + "-example").text = "Ejemplo original (sin ajustes)\n" + source.EducationalText;
        }

        private void RefreshLearningVisibility()
        {
            root.Q("parameters-overlay").EnableInClassList("hidden", !ParametersOpen);
            root.Q("info-overlay").EnableInClassList("hidden", !InfoOpen);
            root.Q("hud").SetEnabled(!BlocksPlayback);
            root.Q("scenario-menu").SetEnabled(!HelpOpen && !InfoOpen && !ParametersOpen && !EnvironmentOpen);
            root.Q("help-overlay").SetEnabled(!InfoOpen && !ParametersOpen);
        }

        private static bool IsTextEntryTarget(VisualElement element)
        {
            for (; element != null; element = element.parent) if (element is TextField || element.name == "environment-overlay") return true;
            return false;
        }
    }
}
