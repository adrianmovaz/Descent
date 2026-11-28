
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

## Estado actual: divisiones 1 y 2

Están implementados el núcleo matemático, los datos de los cinco escenarios y el controlador de reproducción, con pruebas en `Assets/_Project/Tests/EditMode/`. La escena disponible sigue siendo `Assets/Scenes/SampleScene.unity`; la presentación 3D, los menús y los controles de teclado descritos abajo están pendientes. Los resultados que el documento técnico declara como completados todavía deben verificarse contra la implementación real.

- `Descent.Core.asmdef` usa `noEngineReferences`: C# puro con `System.Numerics`, sin `UnityEngine`.
- `ScenarioParameters` define entradas inmutables. El valor predeterminado es una senda de 3°, punto de visada a 300 m, distancia inicial de 8000 m y velocidad de 70 m/s. Los cinco escenarios se expresan con desplazamientos verticales de 0°/±1° y laterales de 0°/±2°.
- `TrajectoryGenerator` evalúa la posición analíticamente y orienta el eje local +Z en la dirección de avance mediante un cuaternión. La trayectoria termina exactamente en `(0, 0, 300)` con los parámetros predeterminados, sin sobrepasar el suelo.
- `DeviationAnalyzer`, `ApproachClassifier` y `PapiModel` calculan desviaciones, clasificación independiente por eje y las cuatro luces. `ApproachEvaluator` los reúne en un `AircraftState` inmutable, con evaluación reproducible sin depender del orden de llamadas.
- `SimulationClock` avanza con pasos de 0.02 s por defecto, admite 0.5×, 1×, 2× y 4× y limita el tiempo a la duración. `SimulationManager` decide cuándo avanzar o pausar; reiniciar conserva la velocidad seleccionada.

Convenciones: metros, segundos y radianes en la API; `Angles` convierte grados para datos y presentación. La posición y orientación usan los tipos de precisión simple de `System.Numerics`; el tiempo y los cálculos escalares usan `double`. El origen está en el umbral, +Y arriba y +Z en el sentido del aterrizaje.

Decisiones de la división 1:

- Se conservan tolerancias inclusivas de ±0.3° vertical y ±0.5° lateral. Una holgura numérica de 1e-12 rad evita errores de redondeo en esos límites.
- El PAPI conserva la calibración del documento para 3°: 2°30′, 2°50′, 3°10′ y 3°30′, de exterior a interior. Cada luz es blanca solo por encima de su transición; en igualdad es roja. Cambiar la senda de referencia no recalibra automáticamente las luces.
- La banda «en senda» del PAPI es más estrecha que la clasificación vertical. Por ejemplo, a 3.2° el estado vertical sigue en senda y el PAPI muestra tres blancas.
- Se ignora la separación lateral de la caja PAPI en el cálculo, según el modelo simplificado del documento.
- Al cruzar el umbral se congela la clasificación. La animación continúa hasta el punto de visada; allí `Measurements` y `Papi` son nulos porque la geometría angular deja de estar definida. La clasificación final se conserva. El evaluador puede obtener ese estado directamente porque las trayectorias base son rectas de desviación angular constante.
- No se agregan todavía retardo de clasificación, cabeceo adicional ni curvas de corrección Catmull-Rom.

### División 2: datos y reproducción

`Descent.Data` contiene `ScenarioData` y `ScenarioCatalog`. Los assets Correcta, Alta, Baja, Izquierda y Derecha están en `Assets/_Project/ScriptableObjects/Scenarios/`, con sus parámetros y explicaciones educativas. `Assets/_Project/ScriptableObjects/ScenarioCatalog.asset` conserva su orden de presentación para el futuro menú. Para agregar un escenario, usar **Assets → Create → Descent → Scenario**, configurar sus datos y agregarlo al catálogo; no se necesita cambiar código. La conversión `ToParameters()` valida los datos y convierte los grados del Inspector a radianes.

`Descent.Orchestration` contiene `SimulationManager`. El prefab `Assets/_Project/Prefabs/SimulationController.prefab` carga Correcta en `Awake`, sin empezar a reproducir. Puede agregarse a una escena y recibir comandos por su API o desde el menú contextual **Simulation** del componente durante Play Mode. Todavía no dibuja objetos ni ofrece interfaz o atajos.

| Comando o estado | Comportamiento implementado |
|---|---|
| `LoadScenario(asset)` | Valida y carga una instantánea en t = 0 / Idle; conserva la velocidad seleccionada. |
| `Play()` | Pasa de Idle o Paused a Playing; repetirlo no duplica la transición. |
| `Pause()` | Playing → Paused; conserva tiempo, posición y orientación. |
| `Restart()` | Relee el asset y vuelve a t = 0 / Idle; conserva la velocidad. Requiere Play para continuar. |
| `SetSpeed(k)` | Admite 0.5, 1, 2 o 4; no modifica el tiempo ya transcurrido. |
| Finished | Detiene el reloj exactamente en el punto de visada. Play no rebobina; se requiere Restart o cargar otro escenario. |

Los cambios en el asset no alteran una ejecución en curso: se aplican al cargar o reiniciar. Si los parámetros nuevos son inválidos, la operación lanza una excepción y conserva la ejecución anterior.

Mientras está Playing, el controlador avanza en `FixedUpdate` con `Time.fixedDeltaTime`, sin cambiar `Time.timeScale`. `AutomaticUpdate = false` permite que un futuro controlador compartido invoque `Advance(deltaSeconds)`. Deshabilitar el componente o su GameObject pausa la reproducción; volver a habilitarlo no la reanuda automáticamente.

La presentación podrá leer `CurrentState`, `Parameters`, `CurrentScenario`, `PlaybackState` y `Speed`, y suscribirse a:

- `OnStateUpdated(AircraftState, ApproachStatus)`: al cargar, reiniciar y en cada paso que avanza; no publica pasos en pausa ni repite el punto final.
- `OnPlaybackStateChanged(SimulationPlaybackState)`: solo cuando cambia Idle/Playing/Paused/Finished; el estado interno ya está actualizado al notificar.
- `OnSpeedChanged(double)`: cuando cambia la velocidad seleccionada.

Los suscriptores que se conecten después de `Awake` deben leer primero `CurrentState` si `IsLoaded` es verdadero. Sin escenario cargado, leer la instantánea o ejecutar Play, Restart o SetSpeed lanza `InvalidOperationException`; Pause y los pasos automáticos permanecen inactivos.
 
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
3. Para validar el núcleo, los escenarios y la reproducción, ejecuta las pruebas indicadas abajo. Las escenas Boot, MainMenu y Simulation son trabajo pendiente.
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

Las pruebas de la división 2 verifican además la importación de los assets y el prefab, la edición de parámetros, las transiciones de reproducción, los eventos y la repetición de los cinco escenarios a las cuatro velocidades. Una prueba de ciclo de vida entra temporalmente en Play Mode para verificar `Awake`, `FixedUpdate`, pausa, deshabilitación y avance manual; después vuelve a Edit Mode.

Para ejecutar en batch, con el proyecto cerrado en el Editor (sustituir la ruta del ejecutable según la instalación):

```bash
"/Applications/Unity/Unity-6000.6.4f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -projectPath "$PWD" \
  -runTests -testPlatform EditMode \
  -testResults /tmp/descent-editmode-results.xml \
  -logFile /tmp/descent-editmode.log
```

Las pruebas no requieren montar una escena manualmente. La validación visual y de rendimiento corresponde a las divisiones posteriores.

Validación de la división 1 (27 de noviembre de 2026): **71 pruebas aprobadas, 0 fallidas y 0 omitidas**, ejecutadas con Unity 6000.6.4f1 y su Test Runner EditMode. Como el proyecto estaba abierto en el Editor, se ejecutó una copia temporal aislada del núcleo, las pruebas, `Packages/` y `ProjectSettings/`. No se realizó validación visual en esta división.

Validación de la división 2 (27 de noviembre de 2026): **120 pruebas aprobadas en total, 0 fallidas y 0 omitidas** (71 anteriores + 49 nuevas), con Unity 6000.6.4f1 en una copia temporal aislada de los assets del proyecto, `Packages/` y `ProjectSettings/`. Incluye la prueba de ciclo de vida que entra en Play Mode. Se usó `--burst-disable-compilation` porque el enlazador Burst instalado no tiene permiso de ejecución; estos módulos no usan Burst y no se cambiaron sus ajustes ni las versiones de paquetes. Todavía no se realizó validación visual de una escena de simulación.
 
## Documentación
 
El documento técnico en español (requerimientos, arquitectura 4+1, modelo matemático y diseño de interfaz) está en [`docs/DocumentoTecnicoDescentV14.docx`](docs/DocumentoTecnicoDescentV14.docx). Se usa como especificación; este README identifica lo que ya está implementado.
 
## Aviso
 
Proyecto educativo. No sustituye entrenamiento de vuelo ni usa datos aeronáuticos certificados.
 
## Autor
