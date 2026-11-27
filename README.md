
# Descent
 
**Simulación educativa que visualiza en 3D las aproximaciones a una pista**
 
[English](basicinfo_EN.md) · **Español** · [日本語](basicinfo_JP.md)
 
![Unity](https://img.shields.io/badge/Unity-LTS-000000?logo=unity&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white)
 
---
 
## Descripción
 
Descent es una simulación 3D en Unity para comparar aproximaciones correctas e incorrectas desde el mismo punto de vista.
Muestra en tiempo real cómo desviaciones pequeñas, de 1 a 2°, cambian lo que ve el piloto, la clasificación de la aproximación y las luces PAPI.
 
Proyecto de la materia Graficación por Computadora en ESCOM-IPN.

## Estado actual: división 1

Está implementado el núcleo matemático en `Assets/_Project/Scripts/Core/`, con pruebas EditMode en `Assets/_Project/Tests/EditMode/`. La escena disponible sigue siendo `Assets/Scenes/SampleScene.unity`; las funciones visuales, los menús y los controles descritos abajo están pendientes. Los resultados y las pruebas que el documento técnico declara como completados todavía deben verificarse contra la implementación real.

- `Descent.Core.asmdef` usa `noEngineReferences`: C# puro con `System.Numerics`, sin `UnityEngine`.
- `ScenarioParameters` define entradas inmutables. El valor predeterminado es una senda de 3°, punto de visada a 300 m, distancia inicial de 8000 m y velocidad de 70 m/s. Los cinco escenarios se expresan con desplazamientos verticales de 0°/±1° y laterales de 0°/±2°; los assets `ScenarioData` se crearán en la división 2.
- `TrajectoryGenerator` evalúa la posición analíticamente y orienta el eje local +Z en la dirección de avance mediante un cuaternión. La trayectoria termina exactamente en `(0, 0, 300)` con los parámetros predeterminados, sin sobrepasar el suelo.
- `DeviationAnalyzer`, `ApproachClassifier` y `PapiModel` calculan desviaciones, clasificación independiente por eje y las cuatro luces. `ApproachEvaluator` los reúne en un `AircraftState` inmutable, con evaluación reproducible sin depender del orden de llamadas.
- `SimulationClock` avanza con pasos de 0.02 s por defecto, admite 0.5×, 1×, 2× y 4× y limita el tiempo a la duración. La futura orquestación decidirá cuándo avanzar o pausar; reiniciar el reloj conserva la velocidad seleccionada.

Convenciones: metros, segundos y radianes en la API; `Angles` convierte grados para datos y presentación. La posición y orientación usan los tipos de precisión simple de `System.Numerics`; el tiempo y los cálculos escalares usan `double`. El origen está en el umbral, +Y arriba y +Z en el sentido del aterrizaje.

Decisiones de la división 1:

- Se conservan tolerancias inclusivas de ±0.3° vertical y ±0.5° lateral. Una holgura numérica de 1e-12 rad evita errores de redondeo en esos límites.
- El PAPI conserva la calibración del documento para 3°: 2°30′, 2°50′, 3°10′ y 3°30′, de exterior a interior. Cada luz es blanca solo por encima de su transición; en igualdad es roja. Cambiar la senda de referencia no recalibra automáticamente las luces.
- La banda «en senda» del PAPI es más estrecha que la clasificación vertical. Por ejemplo, a 3.2° el estado vertical sigue en senda y el PAPI muestra tres blancas.
- Se ignora la separación lateral de la caja PAPI en el cálculo, según el modelo simplificado del documento.
- Al cruzar el umbral se congela la clasificación. La animación continúa hasta el punto de visada; allí `Measurements` y `Papi` son nulos porque la geometría angular deja de estar definida. La clasificación final se conserva. El evaluador puede obtener ese estado directamente porque las trayectorias base son rectas de desviación angular constante.
- No se agregan todavía retardo de clasificación, cabeceo adicional ni curvas de corrección Catmull-Rom.
 
## Características previstas
 
- **5 escenarios** — correcta, alta, baja, desviación izquierda y derecha
- **Clasificación en dos ejes** — vertical (en senda / alta / baja) y lateral (centrada / izquierda / derecha), evaluados por separado
- **Luces PAPI** — 4 luces que cambian entre blanco y rojo según la posición de la aeronave
- **5 cámaras** — cabina, persecución, perfil lateral, planta y libre
- **Modo comparación** — dos trayectorias sincronizadas lado a lado
- **Controles de reproducción** — velocidad de 0.5× a 4×, pausa y reinicio
- **Accesibilidad** — cada estado se muestra con icono y texto, no solo con color
## Stack
 
| Uso | Tecnología |
|---|---|
| Motor | Unity [versión LTS] · URP |
| Lenguaje | C# |
| Matemática del núcleo | System.Numerics |
| Cámaras | Cinemachine |
| Interfaz | uGUI + TextMeshPro |
| Modelado | Blender |
| Pruebas | Unity Test Framework (NUnit) |
| Diagramas | PlantUML |
| Versiones | Git + Git LFS |
 
## Cómo empezar
 
### Requisitos
 
- Unity 6000.6.4f1
- Git LFS
- Plataforma de entrega prevista: macOS Apple Silicon (WebGL opcional futuro)
### Instalación
 
```bash
git lfs install
git clone [URL del repositorio]
```
 
1. Abre la carpeta del proyecto en Unity Hub
2. Abre `Assets/Scenes/SampleScene.unity` para ver la escena inicial; todavía no ejecuta la simulación.
3. Para validar el núcleo implementado, ejecuta las pruebas EditMode indicadas abajo. Las escenas Boot, MainMenu y Simulation son trabajo pendiente.
## Controles previstos
 
| Tecla | Acción |
|:---:|---|
| `Espacio` | Reproducir / pausar |
| `R` | Reiniciar |
| `+` / `−` | Cambiar velocidad |
| `1` – `5` | Cambiar de cámara |
| `T` | Mostrar u ocultar senda y traza |
| `I` | Mostrar u ocultar panel educativo |
| `H` | Ayuda |
| `Esc` | Volver al menú |
 
## Arquitectura
 
```
Datos → Simulación → Orquestación → Presentación / Interfaz
```
 
El núcleo de simulación está escrito en **C# puro, sin depender de UnityEngine**,
así que el modelo matemático se prueba sin abrir una escena.
 
```
Assets/_Project/
├── Scenes/                 Boot, MainMenu, Simulation
├── Scripts/
│   ├── Core/               Trayectorias, desviaciones y clasificación (C# puro)
│   ├── Data/               ScenarioData
│   ├── Orchestration/      SimulationManager, ComparisonManager
│   ├── Presentation/       Aeronave, trazas, PAPI y cámaras
│   └── UI/                 HUD, menús y panel educativo
├── ScriptableObjects/
│   └── Scenarios/          Escenarios (se agregan sin cambiar código)
└── Tests/EditMode/
```
 
## Pruebas
 
Unity → **Window › General › Test Runner › EditMode › Run All**
 
Las pruebas de `Descent.Tests.EditMode` comparan alturas, posiciones, desviaciones, orientación, clasificación y lecturas PAPI contra expectativas independientes. Cubren los cinco escenarios, desviaciones combinadas, límites inclusivos, las cuatro transiciones PAPI, las velocidades del reloj, el punto final y entradas inválidas.

Para ejecutar en batch, con el proyecto cerrado en el Editor (sustituir la ruta del ejecutable según la instalación):

```bash
"/Applications/Unity/Unity-6000.6.4f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -projectPath "$PWD" \
  -runTests -testPlatform EditMode \
  -testResults /tmp/descent-editmode-results.xml \
  -logFile /tmp/descent-editmode.log
```

Las pruebas no requieren montar una escena. La validación visual y de rendimiento corresponde a las divisiones posteriores.

Validación de la división 1 (27 de noviembre de 2026): **71 pruebas aprobadas, 0 fallidas y 0 omitidas**, ejecutadas con Unity 6000.6.4f1 y su Test Runner EditMode. Como el proyecto estaba abierto en el Editor, se ejecutó una copia temporal aislada del núcleo, las pruebas, `Packages/` y `ProjectSettings/`. No se realizó validación visual en esta división.
 
## Documentación
 
El documento técnico en español (requerimientos, arquitectura 4+1, modelo matemático y diseño de interfaz) está en [`docs/DocumentoTecnicoDescentV14.docx`](docs/DocumentoTecnicoDescentV14.docx). Se usa como especificación; este README identifica lo que ya está implementado.
 
## Aviso
 
Proyecto educativo. No sustituye entrenamiento de vuelo ni usa datos aeronáuticos certificados.
 
## Autor
