using System;
using System.Collections.Generic;
using Descent.Core;
using Descent.Data;
using Descent.Orchestration;
using Descent.Presentation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Descent.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class HUDController : SimulationObserver
    {
        [SerializeField] private ScenarioCatalog catalog;
        [SerializeField] private CameraRig cameras;
        [SerializeField] private PathRenderer paths;
        [SerializeField] private ComparisonManager comparison;
        [SerializeField] private ComparisonPresentation comparisonPresentation;
        private readonly List<(Button button, Action action)> bindings = new List<(Button, Action)>();
        private static readonly double[] Speeds = { 0.5, 1, 2, 4 };
        private VisualElement root;
        private int selectedScenario;
        private int selectedComparison = 1;
        private bool Comparing => comparison != null && comparison.IsActive;
        private IPlaybackController Transport => Comparing ? (IPlaybackController)comparison : simulation;
        public bool MenuOpen { get; private set; } = true;
        public bool HelpOpen { get; private set; }
        public bool PathsVisible { get; private set; } = true;
        public VisualElement Root => root;

        protected override void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.Q("app").pickingMode = PickingMode.Ignore;
            root.Q("hud").pickingMode = PickingMode.Ignore;
            root.Q("viewport").pickingMode = PickingMode.Ignore;
            PopulateScenarios();
            SetupLearningPanels();
            SetupEnvironment();
            root.Q<Toggle>("comparison-toggle").SetEnabled(comparison != null);
            root.Q<Toggle>("comparison-toggle").RegisterValueChangedCallback(ComparisonChoiceChanged);
            root.Q<DropdownField>("comparison-scenario").RegisterValueChangedCallback(ComparisonScenarioChanged);
            Bind("play-button", TogglePlayback);
            Bind("restart-button", Restart);
            Bind("paths-button", TogglePaths);
            Bind("menu-button", ToggleMenu);
            Bind("resume-button", CloseMenu);
            Bind("start-button", StartSelectedScenario);
            Bind("help-button", ToggleHelp);
            Bind("close-help-button", ToggleHelp);
            for (int i = 0; i < 5; i++)
            {
                CameraView view = (CameraView)i;
                Bind("camera-" + i, () => cameras.Select(view));
            }
            for (int i = 0; i < Speeds.Length; i++)
            {
                double speed = Speeds[i];
                Bind("speed-" + i, () => Transport.SetSpeed(speed));
            }
            root.RegisterCallback<KeyDownEvent>(SuppressShortcut, TrickleDown.TrickleDown);
            root.RegisterCallback<KeyUpEvent>(SuppressShortcut, TrickleDown.TrickleDown);
            simulation.OnSpeedChanged += SpeedChanged;
            cameras.OnCameraChanged += CameraChanged;
            if (comparison != null)
            {
                comparison.OnComparisonUpdated += ComparisonUpdated;
                comparison.OnModeChanged += ComparisonModeChanged;
            }
            base.OnEnable();
            RefreshVisibility();
            CameraChanged(cameras.SelectedView);
            ComparisonModeChanged(Comparing);
        }

        protected override void OnDisable()
        {
            CleanupLearningPanels();
            CleanupEnvironment();
            base.OnDisable();
            simulation.OnSpeedChanged -= SpeedChanged;
            cameras.OnCameraChanged -= CameraChanged;
            if (comparison != null)
            {
                comparison.OnComparisonUpdated -= ComparisonUpdated;
                comparison.OnModeChanged -= ComparisonModeChanged;
            }
            foreach (var binding in bindings) binding.button.clicked -= binding.action;
            bindings.Clear();
            root?.UnregisterCallback<KeyDownEvent>(SuppressShortcut, TrickleDown.TrickleDown);
            root?.UnregisterCallback<KeyUpEvent>(SuppressShortcut, TrickleDown.TrickleDown);
            root?.Q<Toggle>("comparison-toggle").UnregisterValueChangedCallback(ComparisonChoiceChanged);
            root?.Q<DropdownField>("comparison-scenario").UnregisterValueChangedCallback(ComparisonScenarioChanged);
        }

        private void Bind(string name, Action action)
        {
            Button button = root.Q<Button>(name);
            button.clicked += action;
            bindings.Add((button, action));
        }

        private void PopulateScenarios()
        {
            ScrollView list = root.Q<ScrollView>("scenario-list");
            list.Clear();
            root.Q<Button>("start-button").SetEnabled(catalog != null && catalog.Count > 0);
            if (catalog == null || catalog.Count == 0)
            {
                root.Q<Label>("menu-error").text = "No hay escenarios disponibles en el catálogo.";
                return;
            }
            for (int i = 0; i < catalog.Count; i++)
            {
                int index = i;
                ScenarioData scenario = catalog[i];
                if (scenario == null) continue;
                var button = new Button { name = "scenario-" + i };
                button.AddToClassList("scenario-choice");
                var title = new Label(scenario.DisplayName);
                title.AddToClassList("scenario-title");
                button.Add(title);
                var summary = new Label();
                summary.AddToClassList("scenario-summary");
                try
                {
                    ScenarioParameters parameters = scenario.ToParameters();
                    summary.text = $"Vertical {TelemetryFormatter.Angle(parameters.VerticalOffsetRadians)} · Lateral {TelemetryFormatter.Angle(parameters.LateralOffsetRadians)}";
                }
                catch (ArgumentException)
                {
                    summary.text = "Parámetros inválidos. Revisa el escenario.";
                    button.SetEnabled(false);
                }
                button.Add(summary);
                Action choose = () => SelectScenario(index);
                button.clicked += choose;
                bindings.Add((button, choose));
                list.Add(button);
            }
            SelectScenario(Mathf.Clamp(selectedScenario, 0, Math.Max(0, catalog.Count - 1)));
            var choices = new List<string>();
            for (int i = 0; i < catalog.Count; i++) choices.Add(catalog[i] != null ? catalog[i].DisplayName : "No disponible");
            DropdownField dropdown = root.Q<DropdownField>("comparison-scenario");
            dropdown.choices = choices;
            selectedComparison = Mathf.Clamp(selectedComparison, 0, choices.Count - 1);
            dropdown.index = selectedComparison;
        }

        public void SelectScenario(int index)
        {
            if (index < 0 || index >= catalog.Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (selectedScenario != index) draftA = null;
            selectedScenario = index;
            for (int i = 0; i < catalog.Count; i++)
                root.Q<Button>("scenario-" + i)?.EnableInClassList("selected", i == index);
            RefreshSelectedParametersSummary();
        }

        public void StartSelectedScenario()
        {
            try
            {
                bool paired = root.Q<Toggle>("comparison-toggle").value && comparison != null;
                BeginRun(catalog[selectedScenario], draftA ?? catalog[selectedScenario].ToParameters(),
                    paired ? catalog[selectedComparison] : null,
                    paired ? draftB ?? catalog[selectedComparison].ToParameters() : null, true);
                CloseMenu();
            }
            catch (ArgumentException)
            {
                root.Q<Label>("menu-error").text = "No se pudo cargar el escenario. Revisa sus parámetros.";
            }
        }

        public void TogglePlayback()
        {
            if (BlocksPlayback || !simulation.IsLoaded) return;
            if (Transport.PlaybackState == SimulationPlaybackState.Playing) Transport.Pause();
            else
            {
                if (Transport.PlaybackState == SimulationPlaybackState.Finished) Transport.Restart();
                Transport.Play();
            }
        }

        public void Restart()
        {
            if (!BlocksPlayback && simulation.IsLoaded) Transport.Restart();
        }

        public void ChangeSpeed(int direction)
        {
            if (BlocksPlayback || !simulation.IsLoaded) return;
            int current = Array.IndexOf(Speeds, Transport.Speed);
            Transport.SetSpeed(Speeds[Mathf.Clamp(current + Math.Sign(direction), 0, Speeds.Length - 1)]);
        }

        public void TogglePaths()
        {
            if (BlocksPlayback) return;
            PathsVisible = !PathsVisible;
            paths.SetVisible(PathsVisible);
            if (Comparing) comparisonPresentation.SetPathsVisible(PathsVisible);
            root.Q<Button>("paths-button").text = PathsVisible ? "Ocultar senda [T]" : "Mostrar senda [T]";
        }

        public void ToggleMenu()
        {
            if (EnvironmentOpen) { ToggleEnvironment(); return; }
            if (ParametersOpen) { CloseParameters(); return; }
            if (InfoOpen) { ToggleInfo(); return; }
            if (HelpOpen) { ToggleHelp(); return; }
            if (MenuOpen) CloseMenu();
            else
            {
                Transport.Pause();
                MenuOpen = true;
                RefreshVisibility();
                root.Q<Button>("start-button").Focus();
            }
        }

        public void CloseMenu()
        {
            if (!simulation.IsLoaded) return;
            MenuOpen = false;
            RefreshVisibility();
            root.Q<Button>("play-button").Focus();
        }

        public void ToggleHelp()
        {
            if (ParametersOpen) return;
            InfoOpen = false;
            HelpOpen = !HelpOpen;
            if (HelpOpen) Transport.Pause();
            RefreshVisibility();
            if (HelpOpen) root.Q<Button>("close-help-button").Focus();
            else root.Q<Button>(MenuOpen ? "start-button" : "play-button").Focus();
        }

        private void RefreshVisibility()
        {
            root.Q("environment-overlay").EnableInClassList("hidden", !EnvironmentOpen);
            root.Q("scenario-menu").EnableInClassList("hidden", !MenuOpen || EnvironmentOpen);
            root.Q("help-overlay").EnableInClassList("hidden", !HelpOpen);
            root.Q<Button>("resume-button").SetEnabled(simulation.IsLoaded);
            RefreshLearningVisibility();
        }

        protected override void StateUpdated(AircraftState state, ApproachStatus status)
        {
            if (!Comparing) DisplayState(state, status);
        }

        private void DisplayState(AircraftState state, ApproachStatus status)
        {
            if (root == null) return;
            root.Q<Label>("scenario-name").text = (Comparing ? "A · " : "") + simulation.CurrentScenario.DisplayName
                + (Comparing && state.IsFinished ? " · Finalizado" : "");
            Label vertical = root.Q<Label>("vertical-status");
            Label lateral = root.Q<Label>("lateral-status");
            vertical.text = TelemetryFormatter.Vertical(status.Vertical);
            lateral.text = TelemetryFormatter.Lateral(status.Lateral);
            vertical.EnableInClassList("good", status.Vertical == VerticalStatus.OnSlope);
            vertical.EnableInClassList("high", status.Vertical == VerticalStatus.High);
            vertical.EnableInClassList("low", status.Vertical == VerticalStatus.Low);
            lateral.EnableInClassList("good", status.Lateral == LateralStatus.Centered);
            lateral.EnableInClassList("lateral", status.Lateral != LateralStatus.Centered);
            root.Q<Label>("altitude").text = "Altitud " + TelemetryFormatter.Number(state.Trajectory.HeightMetres) + " m";
            root.Q<Label>("distance").text = "Al umbral " + TelemetryFormatter.Number(state.DistanceMetres, 0) + " m";
            root.Q<Label>("vertical-deviation").text = "Desviación vertical " + TelemetryFormatter.Angle(state.Measurements?.VerticalDeviationRadians);
            root.Q<Label>("lateral-deviation").text = "Desviación lateral " + TelemetryFormatter.Angle(state.Measurements?.LateralDeviationRadians);
            root.Q<Label>("attitude").text = TelemetryFormatter.Attitude(state.Orientation);
            ProgressBar progress = root.Q<ProgressBar>("progress");
            progress.value = (float)(100 * Transport.TimeSeconds / Transport.DurationSeconds);
            progress.title = string.Empty;
            root.Q<Label>("simulation-time").text = TelemetryFormatter.Number(Transport.TimeSeconds) + " / " + TelemetryFormatter.Number(Transport.DurationSeconds) + " s";
            root.Q<Label>("papi-reading").text = state.Papi.HasValue
                ? $"{state.Papi.Value.WhiteLightCount} blancas / {state.Papi.Value.RedLightCount} rojas" : "PAPI no disponible";
            for (int i = 0; i < 4; i++)
            {
                Label light = root.Q<Label>("papi-" + i);
                bool available = state.Papi.HasValue;
                bool white = available && state.Papi.Value.IsWhite(i);
                light.text = !available ? "—" : white ? "B" : "R";
                light.EnableInClassList("white-light", available && white);
                light.EnableInClassList("red-light", available && !white);
                light.EnableInClassList("unavailable-light", !available);
            }
            RefreshPlayback();
        }

        protected override void PlaybackChanged(SimulationPlaybackState state) { if (!Comparing) RefreshPlayback(); }
        private void SpeedChanged(double speed) { if (!Comparing) RefreshPlayback(); }

        private void RefreshPlayback()
        {
            if (root == null) return;
            SimulationPlaybackState state = Transport.PlaybackState;
            root.Q<Label>("playback-state").text = state == SimulationPlaybackState.Playing ? "REPRODUCIENDO"
                : state == SimulationPlaybackState.Paused ? "PAUSA" : state == SimulationPlaybackState.Finished ? "FINALIZADO" : "LISTO";
            root.Q<Button>("play-button").text = state == SimulationPlaybackState.Playing ? "Pausar [Espacio]"
                : state == SimulationPlaybackState.Finished ? "Repetir [Espacio]" : "Reproducir [Espacio]";
            if (root.Q("app").ClassListContains("compact"))
                root.Q<Button>("play-button").text = root.Q<Button>("play-button").text.Replace(" [Espacio]", "");
            for (int i = 0; i < Speeds.Length; i++) root.Q<Button>("speed-" + i).EnableInClassList("selected", Speeds[i] == Transport.Speed);
        }

        private void ComparisonChoiceChanged(ChangeEvent<bool> evt)
        {
            root.Q("comparison-choice").EnableInClassList("hidden", !evt.newValue);
            RefreshSelectedParametersSummary();
        }
        private void ComparisonScenarioChanged(ChangeEvent<string> evt)
        {
            int index = root.Q<DropdownField>("comparison-scenario").index;
            if (selectedComparison != index) draftB = null;
            selectedComparison = index;
            RefreshSelectedParametersSummary();
        }

        private void ComparisonModeChanged(bool active)
        {
            root.Q("comparison-card").EnableInClassList("hidden", !active);
            root.Q<Label>("papi-title").text = active ? "PAPI A" : "PAPI";
            root.Q<Button>("camera-0").text = active ? "1 Cabina A" : "1 Cabina";
            root.Q<Toggle>("comparison-toggle").SetValueWithoutNotify(active);
            RefreshSelectedParametersSummary();
            root.Q("comparison-choice").EnableInClassList("hidden", !active);
            if (active && comparison.Secondary.IsLoaded) ComparisonUpdated(comparison.Primary.CurrentState, comparison.Secondary.CurrentState);
            else if (simulation.IsLoaded) DisplayState(simulation.CurrentState, simulation.CurrentState.Status);
        }

        private void ComparisonUpdated(AircraftState first, AircraftState second)
        {
            DisplayState(first, first.Status);
            root.Q<Label>("comparison-name").text = "B · " + comparison.Secondary.CurrentScenario.DisplayName + (second.IsFinished ? " · Finalizado" : "");
            root.Q<Label>("comparison-status").text = TelemetryFormatter.Vertical(second.Status.Vertical) + " / " + TelemetryFormatter.Lateral(second.Status.Lateral);
            root.Q<Label>("comparison-telemetry").text = "Altitud " + TelemetryFormatter.Number(second.Trajectory.HeightMetres)
                + " m · Al umbral " + TelemetryFormatter.Number(second.DistanceMetres, 0) + " m\nΔ vertical "
                + TelemetryFormatter.Angle(second.Measurements?.VerticalDeviationRadians) + " · Δ lateral " + TelemetryFormatter.Angle(second.Measurements?.LateralDeviationRadians);
            root.Q<Label>("comparison-papi-reading").text = second.Papi.HasValue
                ? $"{second.Papi.Value.WhiteLightCount} blancas / {second.Papi.Value.RedLightCount} rojas" : "PAPI no disponible";
            for (int i = 0; i < 4; i++)
            {
                Label light = root.Q<Label>("comparison-papi-" + i);
                bool available = second.Papi.HasValue;
                bool white = available && second.Papi.Value.IsWhite(i);
                light.text = !available ? "—" : white ? "B" : "R";
                light.EnableInClassList("white-light", available && white);
                light.EnableInClassList("red-light", available && !white);
                light.EnableInClassList("unavailable-light", !available);
            }
        }

        private void CameraChanged(CameraView view)
        {
            for (int i = 0; i < 5; i++) root.Q<Button>("camera-" + i).EnableInClassList("selected", i == (int)view);
        }

        public bool PointerOverControls(Vector2 screenPosition)
        {
            if (root?.panel == null) return false;
            Vector2 point = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            return root.panel.Pick(point) != null;
        }

        private static bool IsShortcut(KeyCode code) => code == KeyCode.Space || code == KeyCode.R || code == KeyCode.T
            || code == KeyCode.L || code == KeyCode.H || code == KeyCode.I || code == KeyCode.P || code == KeyCode.F2 || code == KeyCode.Escape || code == KeyCode.Minus || code == KeyCode.Equals
            || code == KeyCode.Plus || code == KeyCode.KeypadPlus || code == KeyCode.KeypadMinus
            || (code >= KeyCode.Alpha1 && code <= KeyCode.Alpha5);

        private static void SuppressShortcut(KeyDownEvent evt)
        {
            if (!IsTextEntryTarget(evt.target as VisualElement) && IsShortcut(evt.keyCode)) evt.StopImmediatePropagation();
        }

        private static void SuppressShortcut(KeyUpEvent evt)
        {
            if (!IsTextEntryTarget(evt.target as VisualElement) && IsShortcut(evt.keyCode)) evt.StopImmediatePropagation();
        }
    }
}
