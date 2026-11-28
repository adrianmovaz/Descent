using Descent.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Descent.UI
{
    public sealed class SimulationInput : MonoBehaviour
    {
        [SerializeField] private HUDController hud;
        [SerializeField] private CameraRig cameras;

        private void Update() => ProcessInput();

        public void ProcessInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) { hud.ToggleMenu(); return; }
                if (hud.EnvironmentOpen)
                {
                    if (keyboard.lKey.wasPressedThisFrame) hud.ToggleEnvironment();
                    if (keyboard.f2Key.wasPressedThisFrame) hud.CycleInterfaceScale();
                    return;
                }
                if (hud.TextEntryFocused) return;
                if (keyboard.lKey.wasPressedThisFrame) { hud.ToggleEnvironment(); return; }
                if (keyboard.iKey.wasPressedThisFrame) { hud.ToggleInfo(); return; }
                if (keyboard.pKey.wasPressedThisFrame) { hud.ToggleParameters(); return; }
                if (keyboard.f2Key.wasPressedThisFrame) { hud.CycleInterfaceScale(); return; }
                if (keyboard.hKey.wasPressedThisFrame) { hud.ToggleHelp(); return; }
                if (!hud.BlocksPlayback)
                {
                    if (keyboard.spaceKey.wasPressedThisFrame) hud.TogglePlayback();
                    if (keyboard.rKey.wasPressedThisFrame) hud.Restart();
                    if (keyboard.tKey.wasPressedThisFrame) hud.TogglePaths();
                    if (keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame) hud.ChangeSpeed(1);
                    if (keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame) hud.ChangeSpeed(-1);
                    for (int i = 0; i < 5; i++)
                        if (keyboard[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) cameras.Select((CameraView)i);
                }
            }
            Mouse mouse = Mouse.current;
            if (mouse == null || hud.BlocksPlayback || hud.PointerOverControls(mouse.position.ReadValue())) return;
            if (mouse.rightButton.isPressed) cameras.Orbit(mouse.delta.ReadValue());
            cameras.Zoom(mouse.scroll.ReadValue().y);
        }
    }
}
