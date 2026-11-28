using Descent.Presentation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Descent.UI
{
    public sealed partial class HUDController
    {
        private TimeOfDayController lighting;
        public bool EnvironmentOpen { get; private set; }

        private void SetupEnvironment()
        {
            lighting = FindAnyObjectByType<TimeOfDayController>();
            Bind("environment-button", ToggleEnvironment);
            Bind("menu-environment-button", ToggleEnvironment);
            Bind("close-environment-button", ToggleEnvironment);
            Bind("morning-button", () => lighting.SetHour(8));
            Bind("noon-button", () => lighting.SetHour(12));
            Bind("sunset-button", () => lighting.SetHour(17.5f));
            Bind("night-button", () => lighting.SetHour(21));
            root.Q<Slider>("environment-hour").RegisterValueChangedCallback(HourChanged);
            root.Q<Toggle>("environment-cycle").RegisterValueChangedCallback(CycleChanged);
            root.Q<DropdownField>("environment-speed").choices = new System.Collections.Generic.List<string> { "1 min", "5 min", "15 min" };
            root.Q<DropdownField>("environment-speed").RegisterValueChangedCallback(CycleSpeedChanged);
            root.Q<Button>("environment-button").SetEnabled(lighting != null);
            root.Q<Button>("menu-environment-button").SetEnabled(lighting != null);
            if (lighting != null) { lighting.LightingChanged += RefreshEnvironment; RefreshEnvironment(); }
        }

        private void CleanupEnvironment()
        {
            if (lighting != null) lighting.LightingChanged -= RefreshEnvironment;
            root?.Q<Slider>("environment-hour").UnregisterValueChangedCallback(HourChanged);
            root?.Q<Toggle>("environment-cycle").UnregisterValueChangedCallback(CycleChanged);
            root?.Q<DropdownField>("environment-speed").UnregisterValueChangedCallback(CycleSpeedChanged);
        }

        public void ToggleEnvironment()
        {
            if (lighting == null || ParametersOpen) return;
            EnvironmentOpen = !EnvironmentOpen;
            if (EnvironmentOpen) { Transport.Pause(); HelpOpen = false; InfoOpen = false; }
            RefreshVisibility();
            root.Q<Button>(EnvironmentOpen ? "close-environment-button" : MenuOpen ? "menu-environment-button" : "environment-button").Focus();
        }

        private void HourChanged(ChangeEvent<float> evt) => lighting?.SetHour(evt.newValue);
        private void CycleChanged(ChangeEvent<bool> evt) => lighting?.SetCycle(evt.newValue, lighting.CycleMinutes);
        private void CycleSpeedChanged(ChangeEvent<string> evt) => lighting?.SetCycle(lighting.CycleEnabled, evt.newValue == "1 min" ? 1 : evt.newValue == "15 min" ? 15 : 5);

        private void RefreshEnvironment()
        {
            root.Q<Slider>("environment-hour").SetValueWithoutNotify(lighting.Hour);
            int minutes = Mathf.FloorToInt(lighting.Hour * 60);
            root.Q<Label>("environment-time").text = $"Hora local · {minutes / 60:00}:{minutes % 60:00}";
            root.Q<Toggle>("environment-cycle").SetValueWithoutNotify(lighting.CycleEnabled);
            root.Q<DropdownField>("environment-speed").SetValueWithoutNotify(lighting.CycleMinutes + " min");
        }
    }
}
