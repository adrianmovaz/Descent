# Descent

**An educational 3D aircraft approach comparison in Unity.**

English · [Español](README.md) · [日本語](basicinfo_JP.md)

Descent shows how small vertical and lateral deviations affect an approach to a runway. It was developed for Computer Graphics at ESCOM-IPN. The application interface is in Spanish.

## Features

- Five scenarios: correct, high, low, left, and right.
- Independent vertical and lateral classification, four PAPI lights, and live telemetry.
- Five cameras: cockpit, chase, side, top, and free orbit.
- Synchronized A/B comparison in a shared view.
- Play, pause, restart, and 0.5×, 1×, 2×, and 4× playback.
- Parameter editing, educational explanations, and 100%, 125%, and 150% interface scales.
- Text cues alongside colors, keyboard controls, and visible button focus.
- Regional airport scenery, aircraft surface maps, selectable time of day, and optional day/night cycling.

## Run from source

Use Unity **6000.6.4f1**, URP **17.6.0**, and the committed package manifest. The delivery target is **macOS Apple Silicon**, minimum macOS 12. WebGL is future optional work.

```sh
git lfs install
git clone https://github.com/adrianmovaz/Descent.git
```

Open the project in Unity Hub, open `Assets/_Project/Scenes/Simulation.unity`, and press Play. Choose a scenario and select **Comenzar aproximación**. Enable **Comparar dos aproximaciones (A y B)** to compare two scenarios. Both aircraft appear in the same view; the physical runway PAPI represents A.

## Controls

| Input | Action |
|---|---|
| Space | Play / pause |
| R | Restart at time zero; press Play to continue |
| + / − | Playback speed |
| 1–5 | Camera |
| T | Show / hide paths |
| Right drag / wheel | Free camera orbit / zoom |
| H | Help |
| I | Educational explanation |
| P | Parameter editor |
| L | Environment controls |
| F2 | Interface scale |
| Esc | Close the active panel or open the scenario menu |

Opening a panel pauses playback. Closing it preserves the pause. Parameters and interface settings last for the current session. Cmd+Q exits the macOS app.

## Validation and delivery

The pure C# simulation lives in `Scripts/Core` without UnityEngine dependencies. EditMode tests cover geometry, classification, PAPI, playback, comparison, UI, environment, and rendering. Run them from **Window → General → Test Runner → EditMode**; graphical tests require a visible Game View.

See the [phase 9 acceptance report](docs/Phase9Acceptance.md) for delivery instructions, evidence, and remaining limitations. The [Spanish technical document](docs/DocumentoTecnicoDescentV14.docx) contains requirements and historical design material.

This application is educational. It does not replace flight training or use certified aeronautical data. It models kinematic paths rather than aircraft flight dynamics.

Carlos Adrián Vázquez Montero — ESCOM-IPN.
