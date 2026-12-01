
# Registro técnico de desarrollo de Descent

**Simulación educativa que visualiza en 3D las aproximaciones a una pista**

[English](../basicinfo_EN.md) · **Español** · [日本語](../basicinfo_JP.md)

![Unity](https://img.shields.io/badge/Unity-LTS-000000?logo=unity&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white)

---

Este registro conserva el detalle por divisiones y las validaciones históricas. La descripción actual, instalación y evidencias se encuentran en [README](../README.md); el documento técnico y la rúbrica se enlazan desde allí.

## Descripción

Descent es una simulación 3D en Unity para comparar aproximaciones correctas e incorrectas desde el mismo punto de vista.
Muestra en tiempo real cómo desviaciones pequeñas, de 1 a 2°, cambian lo que ve el piloto, la clasificación de la aproximación y las luces PAPI.

Proyecto de la materia Graficación por Computadora en ESCOM-IPN.

## Estado actual: divisiones 1 a 9

Están implementados el núcleo matemático, los cinco escenarios, la reproducción, una escena 3D funcional, selección de escenarios, HUD, atajos, cinco cámaras, comparación sincronizada A/B, edición de parámetros, panel educativo y escala de interfaz en `Assets/_Project/Scenes/Simulation.unity`, con pruebas en `Assets/_Project/Tests/EditMode/`. Se integraron un perfil de renderizado, mediciones de rendimiento locales y un escenario regional con terreno, texturas y decoración; la revisión final y la compilación de entrega están completadas. La [aceptación de la división 9](Phase9Acceptance.md) registra 214 pruebas aprobadas y la validación del player de entrega.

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

`Descent.Data` contiene `ScenarioData` y `ScenarioCatalog`. Los assets Correcta, Alta, Baja, Izquierda y Derecha están en `Assets/_Project/ScriptableObjects/Scenarios/`, con sus parámetros y explicaciones educativas. `Assets/_Project/ScriptableObjects/ScenarioCatalog.asset` conserva su orden en el menú. Para agregar un escenario, usar **Assets → Create → Descent → Scenario**, configurar sus datos y agregarlo al catálogo; no se necesita cambiar código. La conversión `ToParameters()` valida los datos y convierte los grados del Inspector a radianes.

`Descent.Orchestration` contiene `SimulationManager`. El prefab `Assets/_Project/Prefabs/SimulationController.prefab` carga Correcta en `Awake`, sin empezar a reproducir. Puede agregarse a una escena y recibir comandos por su API o desde el menú contextual **Simulation** del componente durante Play Mode. En la escena Simulation, la presentación y el HUD de las divisiones 3 y 4 proporcionan la visualización y los controles.

| Comando o estado | Comportamiento implementado |
|---|---|
| `LoadScenario(asset)` | Valida y carga una instantánea en t = 0 / Idle; conserva la velocidad seleccionada. |
| `Play()` | Pasa de Idle o Paused a Playing; repetirlo no duplica la transición. |
| `Pause()` | Playing → Paused; conserva tiempo, posición y orientación. |
| `Restart()` | Relee el asset y vuelve a t = 0 / Idle; conserva la velocidad. Requiere Play para continuar. |
| `SetSpeed(k)` | Admite 0.5, 1, 2 o 4; no modifica el tiempo ya transcurrido. |
| Finished | Detiene el reloj exactamente en el punto de visada. Play no rebobina; se requiere Restart o cargar otro escenario. |

Los cambios en el asset no alteran una ejecución en curso: se aplican al cargar o reiniciar. Si los parámetros nuevos son inválidos, la operación lanza una excepción y conserva la ejecución anterior.

Mientras está Playing, el controlador avanza en `FixedUpdate` con `Time.fixedDeltaTime`, sin cambiar `Time.timeScale`. `AutomaticUpdate = false` permite controlar los pasos manualmente; en comparación, `ComparisonManager` aplica el tiempo compartido a ambos controladores. Deshabilitar el componente o su GameObject pausa la reproducción; volver a habilitarlo no la reanuda automáticamente.

La presentación podrá leer `CurrentState`, `Parameters`, `CurrentScenario`, `PlaybackState` y `Speed`, y suscribirse a:

- `OnStateUpdated(AircraftState, ApproachStatus)`: al cargar, reiniciar y en cada paso que avanza; no publica pasos en pausa ni repite el punto final.
- `OnPlaybackStateChanged(SimulationPlaybackState)`: solo cuando cambia Idle/Playing/Paused/Finished; el estado interno ya está actualizado al notificar.
- `OnSpeedChanged(double)`: cuando cambia la velocidad seleccionada.

Los suscriptores que se conecten después de `Awake` deben leer primero `CurrentState` si `IsLoaded` es verdadero. Sin escenario cargado, leer la instantánea o ejecutar Play, Restart o SetSpeed lanza `InvalidOperationException`; Pause y los pasos automáticos permanecen inactivos.

### División 3: escena 3D funcional

`Simulation.unity` conecta el controlador con `Descent.Presentation`:

- `AircraftView` convierte los vectores y cuaterniones del núcleo a Unity. Interpola entre los dos últimos pasos fijos con Lerp/Slerp y ajusta inmediatamente la posición al cargar, pausar, reiniciar o terminar. `RenderedTimeSeconds` identifica el tiempo interpolado; durante reproducción automática la vista tiene un retardo de hasta un paso fijo frente al último estado. El error geométrico debe compararse con p(t) en ese tiempo renderizado.
- `PathRenderer` dibuja la trayectoria completa del escenario como una línea continua y la referencia de 3° como segmentos discontinuos. Reconstruye la geometría al cargar o reiniciar, sin acumular puntos por frame. Las líneas se elevan 0.05 m para evitar conflicto con la superficie de la pista. El color sigue el estado vertical y, si está en senda pero descentrado, el lateral.
- `PAPIController` aplica la lectura de cada luz en orden exterior-interior mediante `MaterialPropertyBlock`; no modifica los materiales compartidos. En el punto de visada apaga las luces y la lectura queda no disponible.
- En la división 3, `ApproachLabel` mostraba ambos estados y el número de luces blancas/rojas junto a la aeronave y `FollowCamera` proporcionaba una sola vista. La escena actual usa el HUD y `CameraRig` de la división 4; esos dos componentes provisionales se conservan como código, pero ya no se incluyen en la escena.

La pista genérica conserva sus dimensiones de 2000 × 24 m y sus marcas de umbral, eje y punto de visada. El terreno de 12000 × 14000 m tiene relieve fuera del corredor de aproximación y permanece plano junto a la pista. La aeronave activa es el modelo original Descent J-01 descrito abajo. Las cuatro unidades PAPI están en z = 300 m, con x = −24, −21, −18 y −15 m. Su colocación visual no cambia el modelo geométrico simplificado del núcleo. La división 7 integra renderizado, bloom, una ampliación didáctica del PAPI a distancia y mediciones de rendimiento; la división 8 incorpora el escenario, texturas y decoración.

Los assets incluyen `AircraftPlaceholder.prefab` y materiales URP. El generador `Descent.Editor.SimulationSceneBuilder.Build` permite reconstruir explícitamente los assets de esta división en un proyecto temporal; sobrescribe su escena, prefab de aeronave y materiales generados. No se ejecuta automáticamente ni se expone en un menú del Editor.

### División 4: cámaras, menú y HUD

La escena arranca con un menú generado desde `ScenarioCatalog`: seleccionar una fila y pulsar **Comenzar aproximación** carga y reproduce ese escenario. La selección predeterminada permite comenzar con un solo clic. El menú y el HUD son capas de UI Toolkit en la misma escena; no se requieren escenas Boot o MainMenu para este flujo.

`HUDController` muestra el estado vertical y lateral por separado, con palabras/iconos y colores, y actualiza altitud, distancia al umbral, desviaciones angulares, cabeceo, rumbo, alabeo, tiempo y velocidad. El PAPI de pantalla usa B/R y un recuento además del color; al terminar muestra «no disponible» y las desviaciones angulares se sustituyen por —. La banda de clasificación vertical sigue siendo distinta de la banda PAPI, como se explicó en la división 1.

Los botones controlan reproducción, pausa, reinicio, cuatro velocidades, cámaras y visibilidad de líneas. El botón **Repetir** al finalizar ejecuta explícitamente Restart y Play. Abrir escenarios o ayuda pausa; cerrar un panel conserva la pausa. Los botones admiten navegación por Tab y activación con Enter, y muestran el foco. `SimulationInput` utiliza Input System sin modificar `Assets/InputSystem_Actions.inputactions`. Los atajos globales se bloquean durante los paneles, salvo H y Esc; Espacio se reserva para reproducción, evitando activar además el botón que tenga foco.

`CameraRig` configura cinco cámaras virtuales y un `CinemachineBrain` con transiciones EaseInOut de 0.3 s, después de interpolar la aeronave. Se añadió Cinemachine **6.6.0**, suministrado con este Editor; se conservaron las versiones de todas las dependencias anteriores y se resolvieron sus dependencias nuevas. Las vistas son:

| Tecla | Vista | Proyección y comportamiento |
|---|---|---|
| 1 | Cabina | Perspectiva desde el ojo del piloto; oculta el modelo propio para no obstruir la pista. |
| 2 | Persecución | Perspectiva desde atrás y arriba; vista inicial. |
| 3 | Perfil | Ortográfica lateral; encuadra la posición y altura de referencia. |
| 4 | Planta | Ortográfica cenital con +Z hacia arriba; encuadra la desviación lateral. |
| 5 | Libre | Perspectiva orbital; arrastre con botón derecho y rueda, incluso en pausa. |

La órbita no responde encima de los controles ni con menús abiertos. `Simulation.uxml`, `Simulation.uss`, `RuntimeTheme.tss` y `SimulationPanel.asset` viven en `Assets/_Project/UI/`. Se adoptó **UI Toolkit**, según el documento técnico, resolviendo el anterior marcador uGUI + TextMeshPro del README. Se usa la fuente predeterminada de UI Toolkit. La escala ajustable desde la aplicación se implementó en la división 6; las fuentes personalizadas quedan para el acabado visual.

`SimulationInterfaceBuilder.Build` actualiza explícitamente la escena generada de la división 3 con cámaras e interfaz y pone Simulation primero en Build Settings, preservando las otras escenas. No se ejecuta automáticamente; debe usarse en una copia temporal para no sobrescribir ediciones de escena.

### División 5: comparación sincronizada

El menú permite elegir dos escenarios del catálogo y observarlos superpuestos desde una misma cámara. Cada jet lleva una etiqueta A/B y su nombre, proyectada en UI Toolkit con tamaño legible y fondo claro; la vista inicia en Perfil para contrastar las alturas. Planta permite comparar las desviaciones laterales. Persecución, Perfil, Planta y Libre ajustan el encuadre para incluir ambos aviones; Cabina conserva el punto de vista de A. Si las posiciones coinciden, se muestra una sola geometría con una etiqueta A/B para evitar superficies duplicadas.

`ComparisonManager` controla un único `SimulationClock` y evalúa cada escenario con su propia instantánea inmutable. Reproducir, pausar, cambiar velocidad y reiniciar se aplican a ambos. El tiempo compartido termina al completar la aproximación más larga; la más corta permanece en su punto final y conserva su clasificación. Reiniciar relee ambos assets y conserva la velocidad. Si cualquiera de los escenarios es inválido, la comparación anterior permanece intacta. Deshabilitar el controlador pausa ambos; volver a habilitarlo no reanuda la reproducción.

El HUD principal corresponde a A. La tarjeta B muestra clasificación vertical y lateral, altitud, distancia, desviaciones y sus cuatro luces PAPI con B/R y recuentos. El PAPI físico de la pista corresponde exclusivamente a A, indicado en pantalla; B usa su lectura independiente del HUD. Mostrar/ocultar sendas afecta a ambas trayectorias. Para volver al modo individual, abrir Escenarios, desmarcar la comparación y comenzar el escenario elegido.

`ComparisonSceneBuilder.Build` agrega explícitamente el segundo controlador, jet, trayectorias y etiquetas, y conecta los controles de la escena existente. Debe ejecutarse en una copia temporal, como los otros generadores de escena. No agrega paquetes ni altera la geometría del núcleo. La comparación usa la misma escena y cámaras; no implementa pantallas divididas.

### División 6: parámetros, aprendizaje y accesibilidad

**Parámetros [P]** abre un editor con campos independientes para A y B. Se aceptan punto o coma decimal, sin separadores de miles. Estos límites son decisiones de la interfaz para experimentar dentro del entorno actual; no cambian los límites matemáticos del núcleo:

| Campo | Rango permitido |
|---|---|
| Desviación vertical respecto a la referencia | −2° a +2° |
| Desviación lateral | −5° a +5° |
| Distancia inicial al umbral | 1000 a 8000 m |
| Velocidad de avance | 30 a 150 m/s |

La referencia angular y el punto de visada conservan los valores del escenario. Se valida también que la senda resultante sea descendente. Los errores identifican el campo y la aeronave; si B es inválido, tampoco se aplican los cambios de A.

Desde el menú, **Guardar selección** conserva un borrador y muestra un resumen de los ajustes. Se aplican al pulsar **Comenzar aproximación**. Elegir otro escenario descarta el borrador de ese puesto, sin afectar al otro. Durante una ejecución, **Aplicar y reiniciar** vuelve a t = 0 / Idle y conserva la velocidad de reproducción y la cámara; requiere Reproducir para continuar. Los ajustes se mantienen al reiniciar y al volver a iniciar la misma selección desde el menú. **Restaurar originales** recupera los campos del asset, que se aplican al confirmar. Cancelar descarta las ediciones del panel y conserva la ejecución pausada.

`ScenarioParameterInput` valida el texto y produce parámetros inmutables. `ScenarioData.CreateRuntimeVariant()` crea una variante temporal marcada `DontSave` solo si cambian los valores; el nombre incorpora «ajustado». El HUD destruye las variantes reemplazadas y las libera al cerrar la escena. Los cinco assets originales permanecen intactos; los ajustes y la escala pertenecen a la sesión y no se guardan entre ejecuciones de la aplicación.

**Aprender [I]** muestra por separado la configuración actual y el ejemplo original de cada escenario. Incluye los ángulos, distancia inicial, velocidad, duración, clasificación y PAPI inicial calculados con los parámetros elegidos; también explica las dos clasificaciones, las transiciones PAPI, sus diferencias de tolerancia y el comportamiento al finalizar. En comparación aparecen A y B. Abrir la explicación o los parámetros pausa la reproducción; cerrarlos con su botón o Esc no la reanuda automáticamente.

Los botones **100% / 125% / 150%**, disponibles en el menú y durante la simulación, ajustan la escala de interfaz; **F2** recorre esas tres opciones. Se clona `PanelSettings` en memoria para conservar el asset. Los menús y paneles tienen desplazamiento; la distribución compacta acorta los botones de reproducción y oculta la fila secundaria de actitud. La cámara usa el área reservada a la escena para que los controles ampliados no tapen los aviones; las etiquetas próximas se separan para evitar solapamientos. La calidad visual del entorno sigue correspondiendo a la división 8.

La navegación usa Tab y Enter, con foco visible. Los paneles deshabilitan los controles de fondo. Al escribir en un campo numérico, los atajos globales de reproducción y cámara no interceptan números, signos ni espacios; Esc sigue cerrando el panel. Las clasificaciones conservan palabras e iconos además del color.

### División 7: renderizado, PAPI lejano y rendimiento

`Assets/_Project/Rendering/` contiene un perfil propio de URP para la calidad PC: renderizado Forward con HDR, MSAA 4×, SRP Batcher, dos cascadas de sombras hasta 500 m y sin copias de textura opaca/profundidad ni SSAO. Un volumen global aplica bloom moderado (intensidad 0.3, umbral 1.1) y tonemapping Neutral. La iluminación usa ambiente Trilight y una luz direccional; la niebla exponencial tiene densidad 0.000035. El terreno, pista y marcas se preparan para static batching y reciben sombras sin proyectar sombras innecesarias. Esta división no sustituyó modelos, texturas ni decoración; la división 8 añade ese trabajo sobre el perfil de renderizado.

A 8 km, las cuatro unidades PAPI a escala real se proyectan en menos de un píxel de anchura total en la configuración probada. Para distinguir las cuatro lecturas en cabina, `PapiVisibilityAid` presenta un recuadro anclado a su posición proyectada, rotulado **PAPI · vista ampliada / Escala didáctica**. Conserva las dimensiones físicas de las cajas y lentes. La ampliación aparece cuando el grupo visible ocupa menos de 24 píxeles y se oculta al salir de cabina o al finalizar; en comparación corresponde a A. Usa el mismo estado matemático que el PAPI físico y el HUD, con B/R además del color. El bloom mejora el brillo de las luces físicas a distancias donde se pueden resolver sus píxeles; la ampliación permite leer el patrón lejano.

La senda discontinua usa una única cinta `LineRenderer` por aeronave, con máscara alfa repetida de 90 m visibles y 60 m vacíos. Se mantienen la alineación hacia la cámara, el ancho, los extremos y la referencia geométrica. Antes se creaba un renderer por segmento: con los parámetros base se pasa de 56 referencias a una. Las dos aeronaves comparten material y máscara. También se evita recrear los textos de las etiquetas cuando no cambian y se eliminan los arrays temporales de los cálculos de encuadre.

`RenderingSceneBuilder.Build` aplica esta actualización explícitamente a una copia temporal de Simulation y genera los assets con GUIDs estables. Los generadores antiguos se conservan para sus divisiones; el camino compatible de `PathRenderer` mantiene los segmentos individuales si una escena antigua no tiene asignado el nuevo material.

#### Medición reproducible en macOS Apple Silicon

`PerformanceBuild.BuildOptimized` crea una escena temporal de benchmark y un player ARM64 sin Development Build; elimina esa escena al terminar y restaura los ajustes temporales de arquitectura, Retina y captura de timings. No agrega el benchmark a la escena de entrega. El player se ejecuta solo si recibe `--descent-report`; mide a 1280 × 720, con VSync desactivado y velocidad simulada 4×. Tras cuatro segundos iniciales de calentamiento, cada caso tiene 0.8 s adicionales y una ventana de tres segundos.

Se cubren 37 casos: cinco escenarios individuales × cinco cámaras, dos parejas de comparación × cinco cámaras y dos casos de comparación en Perfil a escalas 125/150%. El informe incluye FPS, tiempos de frame p95/p99, GPU y contadores disponibles. El muestreo final se contrasta con los contadores de frames del motor y de renderizado. Los contadores de draw calls y asignación GC no estuvieron disponibles en el player Release; sus valores cero no representan mediciones de ausencia de trabajo o de asignaciones.

Para repetir la medición, usar una copia temporal del proyecto, ejecutar Unity con `-executeMethod Descent.Editor.PerformanceBuild.BuildOptimized` y después:

```bash
python3 Tools/run_rendering_benchmark.py \
  /ruta/temporal/descent-phase7-optimized/Descent.app \
  /tmp/descent-nueva-medicion.json
```

La ruta de la aplicación se imprime en el log de construcción y depende de la carpeta temporal del sistema. El script exige una ruta nueva para conservar las mediciones previas. Mide además el tiempo desde el lanzamiento del proceso hasta el primer frame renderizado, con sondeo cada 0.05 s. `BuildBaseline` se utilizó en la copia previa a esta división (fase 6, `a25db25`, más la instrumentación); no restaura automáticamente esa versión histórica.

#### Resultados locales de la división 7 (28 de noviembre de 2026)

Equipo: Apple M4, 16 GB, macOS, Metal, player ARM64 Release sin VSync a 1280 × 720. Son mediciones de renderizado sin límite de FPS, con las cachés existentes de esta sesión y ventanas de tres segundos por caso.

| Métrica | Base de la fase 6 | Perfil final de la fase 7 |
|---|---:|---:|
| Casos medidos a 4× | 37 | 37 |
| Menor FPS medio entre casos | 1412.0 | 700.0 |
| Mediana de los FPS medios | 1660.8 | 938.4 |
| Mayor p95 de tiempo por frame | 1.61 ms | 3.82 ms |
| Mayor tiempo GPU medio | 0.58 ms | 1.53 ms |
| Lanzamiento a primer frame | 4.84 s | 4.52 s |

El perfil final incorpora el costo de MSAA 4× y postproceso. Todos los casos medidos cumplen el objetivo de 60 FPS y el lanzamiento medido queda por debajo de los 10 s de RNF-02. Estas cifras describen esta configuración local y se volverán a medir con el escenario decorado. Los datos completos están en [informe base](performance/phase7-baseline.json) e [informe final](performance/phase7-final.json). El informe final registra tanto las muestras como los frames del motor y de renderizado; difieren en una muestra inicial por ventana, tolerada por el verificador.

### Prototipo original en Blender: Descent J-01

Se creó un prototipo de reactor bimotor estilizado con Blender 5.3.0 y un script Python elaborado con asistencia de Codex. Su geometría y materiales se construyen mediante código, sin modelos, texturas ni fuentes descargadas de terceros. Es un diseño visual educativo; no representa dinámica de vuelo específica de un reactor.

- Fuente editable: `Assets/_Project/ArtSource~/DescentJet.blend`.
- Generador reproducible: `Assets/_Project/ArtSource~/generate_descent_jet.py`.
- Exportación y procedencia: `Assets/_Project/Models/DescentJet/DescentJet.fbx` y `DescentJet.provenance.json`.
- Prefab utilizado en la escena, con siete materiales URP: `Assets/_Project/Prefabs/DescentJet.prefab`.

La carpeta `ArtSource~` se excluye de la importación de Unity por su sufijo; así se conserva el archivo editable sin importar a la vez el `.blend` y el FBX. El modelo mide aproximadamente 15.01 m de largo, 11.02 m de envergadura y 4.36 m de alto, con 41 objetos de malla. Blender reporta 4254 triángulos; Unity importa 4246 tras su procesamiento. El generador limita el prototipo a 15000 triángulos. Conserva ruedas y piezas del tren separadas, canopy opaco y anclajes de nariz, cola, alas y cabina; no tiene interior de cabina detallado ni tren animado.

`Descent.Editor.JetPrototypeBuilder.Build` crea el prefab y convierte la paleta a materiales URP. Verifica escala en metros, +Z hacia delante, +X a la derecha, +Y arriba, anclaje del suelo y presupuesto de triángulos. El prefab eleva la geometría 0.4 m para dar margen al tren en las actitudes de descenso. Los materiales del FBX por sí solos no son la configuración URP final: usar el prefab preparado.

Se revisaron renders frontal, posterior y superior en Blender y se validó la importación en una copia aislada de Unity. El J-01 está integrado en `Simulation.unity`; el recurso `AircraftPlaceholder.prefab` se conserva en el proyecto. El interior detallado de cabina y la animación del tren siguen pendientes.

`JetSceneIntegrator.Integrate` reemplaza explícitamente la rama visual del avión en una copia de la escena, conserva el objeto con `AircraftView` y sus referencias, y enlaza los 41 renderers con `CameraRig`. La posición y orientación del núcleo siguen aplicándose a la raíz de simulación: el margen visual del tren no altera la trayectoria, clasificación, PAPI ni telemetría.

La cámara de cabina usa el `CockpitAnchor` del modelo, a `(0, 3.55, 2.80)` m respecto a esa raíz, y conserva la orientación analítica de vuelo. Oculta el exterior del jet en cabina y lo restaura al salir de esa vista. La persecución se encuadra desde `(26, 18, −75)` m y la órbita libre inicia a 140 m para hacer legible la envergadura de 11.02 m. Perfil y planta mantienen sus proyecciones ortográficas. `SimulationInterfaceBuilder` también reconoce el anclaje al reconstruir las cámaras.

Para reconstruirlo desde la raíz del proyecto:

```bash
"/Applications/Blender.app/Contents/MacOS/Blender" --background --factory-startup \
  --python "Assets/_Project/ArtSource~/generate_descent_jet.py"
```

El generador sobrescribe el `.blend`, FBX y procedencia. Para conservar cambios manuales, trabajar en una copia del `.blend` o incorporar los cambios al script. Los renders de revisión se escriben en la carpeta temporal `descent-jet-review`; el estudio, cámaras y luces de Blender no se exportan al FBX.

## Hoja de ruta

Las divisiones 1 a 9 están completadas. La evidencia y las instrucciones de entrega están en [Revisión final y entrega](Phase9Acceptance.md).

| División | Alcance | Estado |
|---|---|---|
| 8 · Escenario, texturas y decoración | Terreno, pista, materiales, vegetación, edificios y elementos ambientales. | Implementada; validación descrita abajo |
| 9 · Revisión final y entrega | Regresión, accesibilidad, documentación y compilación macOS ARM64. | Completada; 214 pruebas y 15 comprobaciones del player aprobadas |

### División 8: escenario, texturas y decoración

![Vista general del aeropuerto ampliado](screenshots/airport-expanded-day.png)

`ScenerySceneBuilder.Build` actualiza explícitamente una copia temporal de `Simulation.unity`. Reemplaza la malla del terreno provisional, asigna materiales y texturas originales y crea la rama **Escenario regional**. Conserva las posiciones y dimensiones de pista, marcas, punto de visada y PAPI, así como todos los controladores y referencias de simulación.

- Terreno de 12000 × 14000 m con 7857 vértices en la superficie y 353 en el cierre inferior: corredor plano de ±600 m y relieve gradual fuera de él. El terreno mantiene su cota de −0.1 m junto a la pista.
- Texturas repetibles de césped, asfalto y concreto, con mipmaps y filtrado anisotrópico. Las superficies añadidas usan coordenadas en metros; la pista conserva su geometría y recibe una textura propia.
- Márgenes de pista, calle de rodaje lateral con tres conexiones, líneas de guía y espera, plataforma y cinco puestos de estacionamiento. La señalización es ilustrativa de un aeropuerto genérico; no representa una instalación certificada.
- Tres hangares, torre de control, edificio de operaciones, vial de servicio, vallas, señales A, manga de viento estática y marcadores bajos de borde. Los edificios altos quedan al este de la pista y las cajas PAPI conservan su emplazamiento original al oeste.
- 640 árboles: los 280 iniciales y 360 copas de baja complejidad en grupos próximos al aeropuerto y su ampliación. Las mallas de decoración se agrupan por material y tramos de 1000 m para reducir renderers conservando descarte por cámara; no hay generación por frame ni colliders nuevos.
- Cielo procedural y paleta de verde, marfil, azul oscuro y ocre, manteniendo la iluminación, bloom, niebla y distancia de sombras verificados en la división 7.

Los recursos de `Assets/_Project/Scenery/` se generan de forma determinista desde código, con primitivas y shaders incluidos en Unity, sin descargas de terceros. Su procedencia está registrada en `provenance.json`. El generador conserva GUIDs al regenerar assets existentes; reemplaza la decoración generada y debe ejecutarse en una copia para preservar cambios manuales de escena. No reconstruye los generadores antiguos.

Las pruebas de la división 8 comprueban el corredor plano, relieve, dimensiones de pista, separación de decoración y PAPI, texturas y renderizado. Las capturas de los cinco escenarios × cinco cámaras, cuatro parejas A/B × cinco cámaras, las tres escalas de interfaz y una vista general del aeropuerto se guardan en la carpeta temporal `descent-phase8-review`.

Para repetir el benchmark con este entorno, ejecutar `Descent.Editor.PerformanceBuild.BuildScenery` en una copia temporal y pasar la aplicación `descent-phase8-scenery/Descent.app` a `Tools/run_rendering_benchmark.py`, eligiendo una ruta nueva para el informe. Se conservan los mismos 37 casos y condiciones de la división 7. La división 9 completa la revisión y la compilación distribuible local para macOS ARM64.

#### Ampliación visual: acabados y hora del día

![Acabado del J-01 por la mañana, al mediodía, al atardecer y de noche](screenshots/aircraft-lighting-cycle.jpg)

[Vista nocturna del aeropuerto](screenshots/airport-expanded-night.png) · [Panel de ambiente](screenshots/environment-controls.png)

**Ambiente [L]**, disponible en el menú y en vuelo, abre un panel lateral con deslizador de 0 a 24 h y botones **Mañana (08:00)**, **Mediodía (12:00)**, **Atardecer (17:30)** y **Noche (21:00)**. El ciclo automático es opcional: un día visual dura 1, 5 o 15 minutos reales. Arranca desactivado a las 12:00; los ajustes pertenecen a la sesión. Abrir el panel pausa el vuelo y cerrarlo con su botón, L o Esc conserva la pausa. El ciclo visual usa tiempo real y puede continuar mientras el vuelo está pausado; F2 sigue disponible y el resto de atajos de vuelo se bloquea dentro del panel.

`TimeOfDayController` rota la luz solar y ajusta su color/intensidad, cielo, ambiente, niebla y reflejos. La noche utiliza una luz de relleno azul, luces de plataforma y emisión en ventanas y bordes de la pista original. Es una dirección de arte para comparar superficies, sin ubicación geográfica ni cálculo astronómico. El brillo ambiental mínimo mantiene visibles las aeronaves y la información educativa.

Dos sondas de reflexión en tiempo real cubren el entorno de aproximación (64 px) y el aeropuerto (128 px, con proyección de caja). Renderizan caras repartidas entre frames, con una actualización como máximo cada dos segundos y solo al cambiar al menos 15 minutos visuales. La sonda general capta el cielo y la local incluye edificios y aviones. El cielo se clona en memoria; cambiar la hora no modifica los assets originales. El controlador habilita las sondas en tiempo real durante la sesión y restaura el ajuste anterior al salir; el perfil guardado del proyecto se conserva. Unity documenta ese interruptor en [QualitySettings.realtimeReflectionProbes](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/qualitysettings/realtimereflectionprobes).

`AircraftFinishBuilder.Build` conserva los materiales, geometría y UV del J-01 y añade texturas originales de paneles, remaches, normales, metal/suavidad y goma en `Models/DescentJet/Finishes/`. La pintura tiene metalicidad baja y rugosidad variable, el herraje refleja más, el cristal es más liso y los neumáticos son mates. Las cubiertas metálicas, fachadas de cristal, concreto, vegetación y asfalto también tienen respuestas distintas a la luz. La procedencia queda registrada junto a los mapas. `JetPrototypeBuilder` reconstruye el prototipo base; ejecutar después el generador de acabados para restaurar esta mejora.

El aeropuerto añade una terminal acristalada, cuatro hangares, plataforma y rodaje adicionales, siete jets estacionados, doce vehículos de servicio y contenedores. La ampliación del terreno mantiene una explanada al este. Dos pistas decorativas —paralela de 1500 × 30 m y oblicua de 850 × 30 m— llevan marcas de eje/umbral y cruces amarillas de cierre. No tienen controladores, PAPI, colisiones ni escenarios propios. La pista original de 2000 × 24 m conserva toda su función educativa y sus referencias.

Para reconstruir el conjunto, ejecutar `ScenerySceneBuilder.Build` en una copia temporal; incluye acabados y conexión del controlador de luz. Para medir el conjunto, usar `PerformanceBuild.BuildEnvironment` y:

```bash
python3 Tools/run_rendering_benchmark.py \
  /ruta/temporal/descent-phase8-environment/Descent.app \
  /tmp/descent-ambiente-nueva-medicion.json --lighting
```

Además de los 37 casos habituales al mediodía, `--lighting` añade 15 casos de comparación en mañana/atardecer/noche y cinco del ciclo rápido de un minuto. Estos 20 casos comienzan a 95 s de simulación, cerca del aeropuerto, para medir la decoración, iluminación nocturna y actualizaciones de reflejos. Las capturas de acabados, cuatro horas del día, cámaras y panel a tres escalas se guardan en la carpeta temporal `descent-environment-review`.

#### Validación de la ampliación visual (28 de noviembre de 2026)

**209 pruebas aprobadas, 0 fallidas y 0 omitidas** (202 anteriores + 7 nuevas), con Unity 6000.6.4f1 y Game View visible en una copia temporal aislada. Se verificaron presets, dirección/color del sol, relleno nocturno, invariancia de tiempo/posición/PAPI, vuelta de medianoche, validación de entradas, selección por UI, L/Esc, bloqueo de reproducción dentro del panel, mapas de materiales y ausencia de controladores/colliders en la decoración. La lectura de píxeles del cubemap comprueba que los reflejos renderizados cambian entre mediodía y noche. Las comprobaciones geométricas mantienen la vegetación fuera de la plataforma y los jets estacionados dentro de superficies pavimentadas. Se revisaron 41 capturas nuevas de cuatro horas, cinco cámaras, comparación, acabados, vista general y panel a 100/125/150%, además de las capturas de regresión.

El player ARM64 Release completó los **57 casos** a 1280 × 720, Metal, simulación 4× y VSync desactivado en Apple M4 de 16 GB. Este informe histórico es anterior al ajuste del preavance del benchmark: sus 20 casos adicionales se muestrearon con las aeronaves ya en el punto final. La comprobación del acercamiento en movimiento y las capturas del player se describen en la corrección de artefactos, más abajo. El informe confirma sondas en tiempo real habilitadas y **dos sondas renderizadas**. El menor FPS medio fue **881.6**, la mediana **1060.3**, el mayor p95 **3.86 ms** y el mayor tiempo GPU medio **1.49 ms**. El primer frame apareció a los **3.63 s**. Todos los casos superan 60 FPS y la comprobación de muestras contra frames renderizados pasó. Son mediciones locales de ventanas de tres segundos y cachés de esta sesión; los contadores de draw calls y GC no estuvieron disponibles. Datos completos: [informe de ambiente y acabados](performance/environment-final.json).

#### Corrección de polígonos y áreas negras

![Comparación de las vistas antes y después de la corrección](screenshots/rendering-artifacts-comparison.jpg)

El terreno era una superficie abierta. En Perfil, la mitad inferior del encuadre ortográfico podía mirar bajo ella y mostrar el hemisferio negro del cielo nocturno. Ahora la malla incluye paredes y fondo a −2000 m, con material de subsuelo visible desde el interior. La superficie, pista, vegetación y geometría de simulación conservan sus posiciones. Una prueba comprueba que cada arista tiene exactamente dos caras y que el volumen está orientado hacia fuera.

Las cintas de las trayectorias podían cruzar el ojo de la cámara y proyectarse como grandes cuñas en Cabina. `Descent/Approach Path` recorta solo sus fragmentos a menos de 20 m frente a cada cámara; conserva los puntos originales, colores, período de 90/60 m y posición de los guiones. No cambia el recorte de aeronaves, pista ni PAPI. `RenderingSceneBuilder.UpgradePathMaterials` actualiza explícitamente los dos materiales compartidos y también se incluye al generar el escenario.

Las pruebas comparan imágenes con/sin trayectorias y examinan píxeles de la zona inferior de Perfil nocturno. En las capturas de 1280 × 739, la mayor franja de trayectoria pasa de 146 a 18 píxeles; la fracción de negro puro en la región de subsuelo muestreada pasa de 100% a 0%. Se revisan además 90 vistas: tres escenarios, tres tiempos, cinco cámaras y dos horas del día. Las capturas originales y corregidas quedan en las carpetas temporales `descent-artifact-before` y `descent-artifact-after`. La regresión completa pasó **213 pruebas, sin fallos ni omisiones**.

El benchmark compensa la velocidad 4× al preavanzar hasta t = 95 s y bloquea la entrada manual durante la automatización. Su verificador exige que los 20 casos de acercamiento terminen entre 100 y 115 s, antes del punto final, y que no haya paneles abiertos. `--captures /ruta/nueva` guarda un PNG de cada caso después de cerrar la ventana de medición; registra también el viewport y detecta materiales cian/magenta sin compilar. Las capturas se producen fuera del tiempo muestreado y antes del siguiente calentamiento. El player ARM64 completó **57 casos y 57 capturas**, sin paneles inesperados ni materiales sin compilar. Los 20 casos de acercamiento se muestrearon entre 110.28 y 110.36 s. La región de subsuelo del Perfil nocturno también tiene 0% de negro puro en el player. El menor FPS medio fue 1026.4; son mediciones locales en Apple M4 a 1280 × 720, con VSync desactivado, ventanas de tres segundos y cachés de la sesión. [Validación de artefactos](performance/rendering-artifact-validation.json) · [Informe del player](performance/rendering-artifact-player.json) · [Perfil nocturno empaquetado](screenshots/artifact-native-night-profile.png).

#### Validación inicial de la división 8 (28 de noviembre de 2026)

**202 pruebas aprobadas, 0 fallidas y 0 omitidas** (199 anteriores + 3 nuevas), con Unity 6000.6.4f1, Game View visible y una copia temporal aislada. Se revisaron 49 capturas: 25 de escenarios/cámaras, 20 de comparación, tres escalas y una vista general del aeropuerto. Tras ajustar el encuadre de la vista general, se repitieron las tres pruebas de escenografía: todas aprobadas. Se conservó `--burst-disable-compilation` por la limitación local del enlazador.

El player ARM64 Release completó los **37 casos** con el entorno final a 1280 × 720, Metal, simulación 4× y VSync desactivado en Apple M4 de 16 GB. El menor FPS medio fue **1105.0**, la mediana **1141.6**, el mayor p95 **1.71 ms**, y el mayor tiempo GPU medio **0.99 ms**. El primer frame apareció **4.89 s** después del lanzamiento. Todos los casos superan 60 FPS y la comprobación de muestras frente a frames renderizados pasó. Son mediciones locales de ventanas de tres segundos y cachés de esta sesión; no establecen rendimiento en otros equipos. Los contadores de draw calls y GC no estuvieron disponibles. Datos completos: [informe de la división 8](performance/phase8-final.json).

## Características implementadas

- **5 escenarios** — correcta, alta, baja, desviación izquierda y derecha
- **Clasificación en dos ejes** — vertical (en senda / alta / baja) y lateral (centrada / izquierda / derecha), evaluados por separado
- **Luces PAPI** — 4 luces que cambian entre blanco y rojo según la posición de la aeronave
- **5 cámaras** — cabina, persecución, perfil lateral, planta y libre
- **Modo comparación** — dos aeronaves y trayectorias sincronizadas en una misma vista
- **Controles de reproducción** — velocidad de 0.5× a 4×, pausa y reinicio
- **Accesibilidad** — cada estado se muestra con icono y texto, no solo con color
- **Ambiente** — hora del día seleccionable, ciclo visual opcional, reflejos y luces nocturnas
- **Aeropuerto ampliado** — terminal, hangares, vegetación, vehículos, jets estacionados y dos pistas decorativas
## Stack

| Uso | Tecnología |
|---|---|
| Motor | Unity 6000.6.4f1 · URP 17.6.0 |
| Lenguaje | C# |
| Matemática del núcleo | System.Numerics |
| Cámaras | Cinemachine 6.6.0 |
| Interfaz | UI Toolkit |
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
git clone https://github.com/adrianmovaz/Descent.git
```

1. Abre la carpeta del proyecto en Unity Hub
2. Abre `Assets/_Project/Scenes/Simulation.unity`.
3. Presiona ▶ en Unity. Elige un escenario y pulsa **Comenzar aproximación** en la vista Game. Para comparar, marca **Comparar dos aproximaciones (A y B)**: la lista superior elige A y el desplegable **Escenario B** elige B.
4. Usa los botones visibles o los atajos de abajo. Restart vuelve a Idle; Espacio reanuda.
5. Simulation es la primera escena habilitada para compilación. `SampleScene` se conserva; el menú está integrado en Simulation y no requiere escenas Boot o MainMenu.
## Controles implementados

| Tecla | Acción |
|:---:|---|
| `Espacio` | Reproducir / pausar |
| `R` | Reiniciar |
| `+` / `−` | Cambiar velocidad |
| `1` – `5` | Cambiar de cámara |
| `T` | Mostrar u ocultar senda y traza |
| Botón derecho + arrastre | Orbitar en cámara Libre |
| Rueda del ratón | Acercar / alejar en cámara Libre |
| `H` | Ayuda |
| `I` | Abrir/cerrar la explicación del escenario |
| `P` | Abrir/cerrar el editor de parámetros |
| `L` | Luz, hora del día y ciclo visual |
| `F2` | Alternar escala de interfaz: 100%, 125% y 150% |
| `Esc` | Cerrar el panel activo o volver al menú |

`I`, `P`, `L` y `F2` funcionan también desde el menú. Mientras se escribe en los campos numéricos, solo Esc actúa como atajo global; Tab y Enter conservan su navegación habitual.

## Arquitectura

```
Datos → Simulación → Orquestación → Presentación / Interfaz
```

El núcleo de simulación está escrito en **C# puro, sin depender de UnityEngine**,
así que el modelo matemático se prueba sin abrir una escena.

```
Assets/_Project/
├── Scenes/                 Simulation (incluye el menú)
├── Scripts/
│   ├── Core/               Trayectorias, desviaciones y clasificación (C# puro)
│   ├── Data/               ScenarioData
│   ├── Orchestration/      SimulationManager, ComparisonManager
│   ├── Presentation/       Aeronave, trazas, PAPI y cámaras
│   └── UI/                 HUD, menús, editor de parámetros y panel educativo
├── ScriptableObjects/
│   └── Scenarios/          Escenarios (se agregan sin cambiar código)
└── Tests/EditMode/
```

## Pruebas

Unity → **Window › General › Test Runner › EditMode › Run All**

Las pruebas de `Descent.Tests.EditMode` comparan alturas, posiciones, desviaciones, orientación, clasificación y lecturas PAPI contra expectativas independientes. Cubren los cinco escenarios, desviaciones combinadas, límites inclusivos, las cuatro transiciones PAPI, las velocidades del reloj, el punto final y entradas inválidas.

Las pruebas de la división 2 verifican además la importación de los assets y el prefab, la edición de parámetros, las transiciones de reproducción, los eventos y la repetición de los cinco escenarios a las cuatro velocidades. Una prueba de ciclo de vida entra temporalmente en Play Mode para verificar `Awake`, `FixedUpdate`, pausa, deshabilitación y avance manual; después vuelve a Edit Mode.

Las pruebas de presentación cargan `Simulation.unity` en Play Mode y comprueban posiciones, interpolación, reinicio, suscripciones, geometría de líneas, patrones PAPI, texto y visibilidad. Una prueba gráfica captura los cinco escenarios y las lecturas PAPI correcta/alta/baja para revisión visual en la carpeta temporal `descent-phase3-review`; al ejecutar con `-nographics`, esa prueba se omite explícitamente. Para incluirla, quitar `-nographics` del comando siguiente.

Las pruebas de interfaz verifican los botones a través de eventos de UI Toolkit, la selección, telemetría, reproducción, paneles, entrada de teclado y las cinco transiciones de cámara. Las capturas de interfaz necesitan un Game View activo y un fin de frame real; se omiten en batch y guardan imágenes en la carpeta temporal `descent-phase4-review`. Para incluir todas las capturas, ejecutar desde el Test Runner del Editor o quitar tanto `-batchmode` como `-nographics` del comando siguiente. El test prepara el Game View en el proyecto de pruebas.

Las pruebas de comparación verifican el reloj compartido, las cuatro velocidades, geometría independiente, pausas, reinicios, duraciones diferentes, validación atómica, restauración del modo individual y los controles del HUD. Las capturas de las cuatro parejas correcta/alta/baja/izquierda/derecha y las cinco cámaras se guardan en la carpeta temporal `descent-phase5-review`.

Las pruebas de la división 6 verifican entradas decimales, límites, geometría de los ajustes, variantes sin cambios en los assets originales, aplicación atómica A/B, cancelación, restauración, reinicio, borradores de selección, panel educativo, teclado y las tres escalas. Las capturas de comparación, parámetros, explicación y menú se guardan en la carpeta temporal `descent-phase6-review`.

Las pruebas de la división 7 verifican el perfil URP, bloom y sombras, la máscara y el período de las cintas, ausencia de acumulación al reiniciar y los cinco patrones PAPI a 8 km en cabina. Verifican además que la ampliación sigue a A en comparación y se oculta en otras vistas y al finalizar. Las capturas están en la carpeta temporal `descent-phase7-review`.

Para ejecutar en batch, con el proyecto cerrado en el Editor (sustituir la ruta del ejecutable según la instalación):

```bash
"/Applications/Unity/Unity-6000.6.4f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -projectPath "$PWD" \
  -runTests -testPlatform EditMode \
  -testResults /tmp/descent-editmode-results.xml \
  -logFile /tmp/descent-editmode.log
```

Las pruebas no requieren montar una escena manualmente. Las mediciones con el entorno final y las correcciones de renderizado se documentan en la división 8.

Validación de la división 1 (27 de noviembre de 2026): **71 pruebas aprobadas, 0 fallidas y 0 omitidas**, ejecutadas con Unity 6000.6.4f1 y su Test Runner EditMode. Como el proyecto estaba abierto en el Editor, se ejecutó una copia temporal aislada del núcleo, las pruebas, `Packages/` y `ProjectSettings/`. No se realizó validación visual en esta división.

Validación de la división 2 (27 de noviembre de 2026): **120 pruebas aprobadas en total, 0 fallidas y 0 omitidas** (71 anteriores + 49 nuevas), con Unity 6000.6.4f1 en una copia temporal aislada de los assets del proyecto, `Packages/` y `ProjectSettings/`. Incluye la prueba de ciclo de vida que entra en Play Mode. Se usó `--burst-disable-compilation` porque el enlazador Burst instalado no tiene permiso de ejecución; estos módulos no usan Burst y no se cambiaron sus ajustes ni las versiones de paquetes. Todavía no se realizó validación visual de una escena de simulación.

Validación de la división 3 (27 de noviembre de 2026): **131 pruebas aprobadas en total, 0 fallidas y 0 omitidas** (120 anteriores + 11 nuevas), con Unity 6000.6.4f1 en una copia temporal aislada y gráficos habilitados. Se revisaron capturas renderizadas de los escenarios y primeros planos PAPI: correcta con 2 blancas/2 rojas, alta con 4 blancas y baja con 4 rojas. Se verificaron interpolación, reinicio, reconexión de vistas, texto y líneas. Se mantuvo `--burst-disable-compilation` por la limitación local descrita arriba. Esta revisión valida la escena provisional, sin certificar aún rendimiento ni visibilidad del PAPI a 8 km.

Validación de la división 4 (27 de noviembre de 2026): **143 pruebas aprobadas en total, 0 fallidas y 0 omitidas** (131 anteriores adaptadas al HUD + 12 nuevas), con Unity 6000.6.4f1 en una copia temporal aislada, sin batch y con Game View visible. Se verificaron selección e inicio mediante botones, telemetría, teclado Input System, foco, pausa de paneles, reinicio, finalización, las cinco cámaras, proyecciones, transiciones completadas a los 0.4 s y órbita/zoom en pausa. La prueba de ratón usa un frame del jugador para respetar las coordenadas del Game View. Se revisaron capturas del menú y las cinco vistas con HUD, y el contraste de los colores de texto sobre Papel supera 4.5:1. Se mantuvo `--burst-disable-compilation` por la limitación local anterior; no se certifica todavía el rendimiento final.

Validación de la integración del J-01 (27 de noviembre de 2026): **150 pruebas aprobadas en total, 0 fallidas y 0 omitidas** (143 anteriores + 7 nuevas), con Unity 6000.6.4f1 en una copia temporal aislada y Game View visible. Los casos nuevos verifican escala, ejes, materiales URP y presupuesto de malla; que ninguna pieza intersecta la pista al terminar los cinco escenarios; y que la cabina sigue su anclaje y restaura el exterior al volver a persecución en todos ellos. Se revisaron las cinco vistas con el jet integrado y las lecturas PAPI. Las pruebas gráficas compilan los shaders de forma síncrona durante su ejecución, restauran la configuración anterior y rechazan capturas con placeholders cian o magenta. Se mantuvo `--burst-disable-compilation`; la medición de FPS sigue pendiente.

Validación de la división 5 (27 de noviembre de 2026): **165 pruebas aprobadas en total, 0 fallidas y 0 omitidas** (150 anteriores + 15 nuevas), con Unity 6000.6.4f1 en una copia temporal aislada y Game View visible. Se verificaron sincronización a las cuatro velocidades, alturas calculadas de forma independiente, PAPI por aeronave, duraciones distintas, pausa/reinicio, validación de ambas entradas, modo individual, interpolación automática y controles del HUD. Se revisaron las cuatro parejas de contraste, el menú y las cinco cámaras. Las capturas verifican que los dos aviones quedan dentro de la vista y entre las barras del HUD en las vistas exteriores; las etiquetas usan UI Toolkit para mantener texto legible. Se mantuvo `--burst-disable-compilation`; siguen pendientes las mediciones de rendimiento y el acabado gráfico final.

Validación de la división 6 (28 de noviembre de 2026): **193 pruebas aprobadas en total, 0 fallidas y 0 omitidas** (165 anteriores + 28 nuevas), con Unity 6000.6.4f1 en una copia temporal aislada, Game View visible y `--burst-disable-compilation`. Se verificaron coma y punto decimal, límites de entrada, geometría calculada independientemente, conservación de assets, variantes temporales, cancelación, restauración de originales, reinicio, borradores por puesto A/B, rechazo atómico de un B inválido, distintas duraciones, preservación de velocidad y cámara, textos educativos, captura de teclado y las escalas 100/125/150%. Se revisaron capturas de los paneles, comparación y menú; los controles caben en el Game View y se reserva un área visible para la escena en las tres escalas. La medición de FPS sigue pendiente para la división 7 y el acabado del escenario para la división 8.

Validación de la división 7 (28 de noviembre de 2026): **199 pruebas aprobadas en total, 0 fallidas y 0 omitidas** (193 anteriores + 6 nuevas), con Unity 6000.6.4f1, Game View visible y una copia temporal aislada. Se verificaron el perfil Forward/HDR/MSAA, bloom, sombras y niebla, material compartido y geometría de referencia, reinicios sin acumulación y la ampliación PAPI de los cinco escenarios a 8 km. Se revisaron capturas de las cinco cámaras y aproximaciones a 100 m del umbral. Dos builds ARM64 Release completaron los 37 casos de benchmark; el informe final pasó la comprobación de frames muestreados frente a frames renderizados. Se conservó `--burst-disable-compilation` por la limitación del enlazador local. La escenografía, texturas y decoración siguen planificadas para la división 8.

## Documentación

El documento técnico en español (requerimientos, arquitectura 4+1, modelo matemático y diseño de interfaz) está en [`docs/DocumentoTecnicoDescentV14.docx`](DocumentoTecnicoDescentV14.docx). Conserva el diseño y los registros históricos; su nota de implementación y el [informe de aceptación](Phase9Acceptance.md) identifican las diferencias y la evidencia de entrega.

## Aviso

Proyecto educativo. No sustituye entrenamiento de vuelo ni usa datos aeronáuticos certificados.

## Autor
