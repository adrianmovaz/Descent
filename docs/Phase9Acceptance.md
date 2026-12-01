# Revisión final y entrega de Descent

La entrega comprende la aplicación educativa para macOS Apple Silicon, con interfaz en español, cinco escenarios, clasificación independiente por eje, PAPI, cinco cámaras y comparación A/B superpuesta. Este informe relaciona los criterios de aceptación del documento técnico con la implementación y sus pruebas. La revisión se realiza el 1 de diciembre de 2026 con Unity 6000.6.4f1, sin cambiar versiones de paquetes.

## Criterios de aceptación

| Requisito | Evidencia de aceptación |
|---|---|
| RF-01 · Escena con aeronave, pista y terreno; carga < 5 s | `PresentationTests`, `SceneryIntegrationTests` y lanzamiento del player. El player final registra 3.30 s de proceso a primer frame y 2.50 s de tiempo interno del motor en Apple M4. |
| RF-02 · Cinco escenarios seleccionables | `ScenarioDataTests.CatalogContainsAllFiveAssetsInPresentationOrder` e `InterfaceTests.ScenarioSelectionAndStartButtonsLoadSelectedApproachInTwoActions`. |
| RF-03 · Reproducción, pausa, reinicio y cuatro velocidades | `ClockAndValidationTests`, `SimulationManagerTests`, `SimulationLifecycleTests` y controles del player distribuible. |
| RF-04 · Referencia y trayectoria distinguibles | `PresentationTests`, `RenderingIntegrationTests` y `RenderingArtifactTests`; referencia discontinua y trayectoria continua. |
| RF-05 · Clasificación por instante y por eje | `ClassificationAndPapiTests` y `GeometryTests`, con expectativas calculadas independientemente. |
| RF-06 · Al menos cuatro cámaras y transición < 0.5 s | `InterfaceTests.AllFiveCamerasCompleteTransitionsWithinHalfASecondAndKeepCorrectProjection`; cinco cámaras configuradas con transición de 0.3 s. |
| RF-07 · Altitud, distancia, desviaciones y actitud | `InterfaceTests` y `TelemetryFormatter`; la actitud se oculta en el diseño compacto para reservar espacio. |
| RF-08 · PAPI coherente con geometría | `ClassificationAndPapiTests`, `PresentationTests` y `RenderingIntegrationTests`; transición roja en igualdad y blanca por encima. |
| RF-09 · Dos trayectorias sincronizadas | `ComparisonManagerTests`, `ComparisonRuntimeTests` y smoke check del player. |
| RF-10 · Explicación educativa | `LearningInterfaceTests.EducationalPanelDescribesEveryScenarioAndNeverResumesOnClose`. |
| RF-11 · Edición de parámetros | `ScenarioParameterInputTests`, `LearningInterfaceTests`: validación atómica, coma/punto decimal, restauración y variantes temporales. |
| RNF-01 · ≥ 60 FPS en equipo de referencia | `performance/rendering-artifact-player.json`: 57 casos, mínimo de FPS medios 1026.4, Apple M4/16 GB, Metal, ARM64 Release, 1280 × 720, ventanas de 3 s y VSync desactivado. Es evidencia local, no una garantía para otros equipos. |
| RNF-02 · Inicio ≤ 10 s | `validation/phase9-player.json`: 3.30 s desde lanzamiento hasta primer frame, con cachés de la sesión y sondeo cada 0.05 s. |
| RNF-03 · Error de posición renderizada ≤ 0.1 m | `PresentationTests.InterpolatedPositionMatchesAnalyticalPositionAtRenderedTimeAndPauseSnaps`: se compara con p(t) en el tiempo interpolado, no con el último paso fijo. |
| RNF-04 · Inicio en ≤ 3 clics | Menú con selección predeterminada: un clic para iniciar; dos al elegir otro escenario. Prueba automatizada del flujo; no se afirma un estudio con usuarios nuevos. |
| RNF-05 · macOS Apple Silicon | Build ARM64 Release de `Simulation.unity`, verificación del binario y smoke check ejecutado fuera del Editor. |
| RNF-06 · Escenarios como datos | `ScenarioDataTests.NewlyCreatedScenarioCanBeConfiguredAndAddedToCatalogWithoutCodeChanges`; assets y catálogo editables. |
| RNF-07 · Estados identificables sin color | Textos vertical/lateral y B/R en PAPI. `InterfaceTests.EveryScenarioHasReadableStatusAndPapiWithoutRelyingOnColor` verifica contraste ≥ 4.5:1 en las superficies opacas de los indicadores. |

## Accesibilidad y comportamiento de interfaz

La revisión incluye foco visible, activación de botones con Enter, navegación con Tab, bloqueo de atajos al editar números, pausa al abrir paneles y conservación de la pausa al cerrarlos. `InterfaceTests` verifica teclado Input System, foco y conflicto de Espacio; `LearningInterfaceTests` comprueba campos y controles dentro del área de interfaz a 100%, 125% y 150%. Las capturas del player permiten revisar las cinco cámaras a las tres escalas, los cuatro paneles y la iluminación nocturna.

Esta revisión no certifica compatibilidad con lectores de pantalla ni accesibilidad en cualquier resolución. La resolución de aceptación del player es 1280 × 720. El escenario, los colores y el PAPI físico se complementan con textos y lecturas de pantalla.

## Compilación reproducible

Trabajar en una copia aislada de `Assets/`, `Packages/` y `ProjectSettings/` si el proyecto principal está abierto. No ejecutar los generadores de escena para preparar la entrega: la escena de autoría ya contiene los recursos finales.

```sh
export DESCENT_DELIVERY_DIRECTORY=/ruta/nueva/Descent-macOS-arm64
"/Applications/Unity/Unity-6000.6.4f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics --burst-disable-compilation \
  -projectPath /ruta/copia-aislada \
  -executeMethod Descent.Editor.DeliveryBuild.Build -quit \
  -logFile /tmp/descent-delivery-build.log
```

El directorio de salida debe ser nuevo. `DeliveryBuild` compila únicamente `Simulation.unity`, sin Development Build, sin `SampleScene` y sin controlador de benchmark. Guarda `build-summary.json`, usa el identificador `com.adrianmovaz.descent` y restaura los ajustes temporales del Editor, incluidos el identificador y la empresa. La limitación local del enlazador Burst requiere `--burst-disable-compilation`; la simulación no depende de Burst.

Unity puede dejar una firma inválida en una biblioteca anidada. Antes del chequeo y de crear el ZIP, renovar la firma ad-hoc local y verificar el conjunto:

```sh
codesign --force --deep --sign - /ruta/nueva/Descent-macOS-arm64/Descent.app
codesign --verify --deep --strict /ruta/nueva/Descent-macOS-arm64/Descent.app
```

Para comprobar esa misma aplicación, con un nombre de informe nuevo:

```sh
python3 Tools/run_delivery_smoke.py \
  /ruta/nueva/Descent-macOS-arm64/Descent.app \
  /ruta/evidencia/delivery-smoke.json
```

Sin `--descent-smoke-report`, el player abre el menú normal. Con ese argumento, el chequeo automatizado toma el control, genera 21 capturas, escribe su informe y cierra la aplicación con código 0 si pasa, o 1 si falla. El chequeo usa activación de controles UI Toolkit; las pruebas del Editor cubren la entrada de teclado y ratón.

## Uso de la aplicación entregada

Abrir `Descent.app`, seleccionar un escenario y pulsar **Comenzar aproximación**. Para comparación, marcar **Comparar dos aproximaciones (A y B)** y elegir B. **Ayuda [H]** contiene los atajos; **Aprender [I]**, **Parámetros [P]** y **Ambiente [L]** abren los paneles. **F2** alterna las escalas. **Cmd+Q** sale de la aplicación.

Se entrega para macOS 12 o posterior en Apple Silicon. El build local no incluye notarización ni firma de distribución Developer ID. La distribución pública mediante Gatekeeper requeriría esas credenciales y un proceso de publicación aparte. No se incluye una versión Windows, Intel o WebGL.

## Decisiones y límites de la entrega

- Trayectorias rectas y cinemáticas; no hay pilotaje, dinámica de vuelo, viento ni clima. Catmull-Rom y correcciones graduales son extensiones futuras.
- Clasificación vertical ±0.3° y lateral ±0.5°, inclusivas; se conserva al cruzar el umbral. En el punto de visada, la medición angular y el PAPI quedan no disponibles.
- PAPI calibrado a 3°, con transiciones 2°30′, 2°50′, 3°10′ y 3°30′. La banda de clasificación es distinta de la banda PAPI. La separación física lateral se ignora en el modelo angular.
- A 8 km, las unidades físicas PAPI ocupan menos de un píxel; una ampliación didáctica etiquetada mantiene la lectura. En comparación, las luces físicas y la ampliación representan A; B tiene lectura independiente en el HUD.
- Cabina sin interior detallado y tren de aterrizaje sin animación. Las dos pistas adicionales y los aviones estacionados son decorativos.
- Parámetros, escala y ambiente se conservan durante la sesión; no se guardan entre ejecuciones. Boot y MainMenu separados no son necesarios para el menú integrado.
- El documento técnico conserva material histórico. Este informe y el README describen la implementación actual; los registros históricos de pruebas no sustituyen los resultados de fase 9.

## Estado de validación y artefactos

La fase 9 está completada para entrega local. Resultados del 1 de diciembre de 2026:

- **214 pruebas aprobadas**, 0 fallidas y 0 omitidas, con gráficos habilitados y Game View visible en una copia aislada. Duración: 150.63 s. [Resultados XML](validation/phase9-editmode.xml).
- **15 comprobaciones aprobadas y 21 capturas** del player final firmado ad-hoc: reproducción, A/B, cinco cámaras a tres escalas, noche, apertura/cierre de cuatro paneles y estado final. Resolución 1280 × 720, Apple M4, Metal, ARM64 Release. [Informe del player](validation/phase9-player.json) y [hoja de revisión](screenshots/phase9-delivery-review.jpg).
- Primer frame a **3.30 s desde el lanzamiento**; tiempo interno del motor **2.50 s**. Se cumplen los presupuestos de carga en esta ejecución local, con cachés existentes.
- Build de `Simulation.unity` con 0 errores y 1 advertencia: Unity no subió símbolos nativos por falta de token de Unity Cloud. El build y su ejecución local se completaron. [Resumen de compilación](validation/phase9-build.json).
- Binario ARM64, versión 0.1.0, macOS mínimo 12.0, identificador `com.adrianmovaz.descent`; `codesign --verify --deep --strict` aprobado tras renovar la firma ad-hoc. La firma no es Developer ID ni notarización.
- Los informes de rendimiento de 57 casos se conservan como evidencia previa del mismo entorno visual; la fase 9 repite la regresión y verifica el player de entrega, sin presentar un benchmark nuevo de FPS.
- Se revisaron capturas del Editor y del player. El contraste de texto de estados y PAPI cumple 4.5:1 en los cinco escenarios; los controles y paneles permanecen utilizables a las tres escalas. No se afirma un estudio con usuarios externos.
- README, resúmenes inglés/japonés, contexto de AGENTS y documento técnico reconciliados; enlaces locales y lectura del DOCX comprobados. Los ajustes locales preexistentes de Unity se conservaron byte a byte.

El paquete local es `Builds/Descent-0.1.0-macOS-arm64.zip`. Incluye `Descent.app`, instrucciones, documentación, herramientas de chequeo y `Validation/` con las 21 capturas completas, resultados XML e informe del player. [Manifest de entrega](validation/phase9-delivery.json). La suma SHA-256 del archivo se entrega por separado junto al ZIP, en `Descent-0.1.0-macOS-arm64.zip.sha256`. `Builds/` está excluido de Git; conservar el ZIP como artefacto de entrega. Esta fase no realiza commit, push ni publicación externa.
