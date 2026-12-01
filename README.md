# Descent

**Simulación 3D educativa de aproximaciones a una pista.**

[English](basicinfo_EN.md) · **Español** · [日本語](basicinfo_JP.md)

## Descripción general

Descent permite observar cómo desviaciones verticales de ±1° y laterales de ±2° cambian la geometría de una aproximación y la lectura PAPI. Incluye cinco escenarios —Correcta, Alta, Baja, Izquierda y Derecha—, cinco cámaras, clasificación independiente por eje y comparación A/B sincronizada desde un mismo punto de vista.

El usuario puede reproducir, pausar, reiniciar, variar la velocidad, editar parámetros y consultar explicaciones educativas. El aeropuerto regional incluye terreno con relieve, un modelo original Descent J-01, texturas, sombras, hora del día y luces nocturnas. La interfaz ofrece escalas 100%, 125% y 150%, y expresa los estados con texto además del color.

Proyecto individual de **Graficación por Computadora**, ESCOM-IPN, semestre agosto–diciembre de 2026. La aplicación usa trayectorias cinemáticas; no simula dinámica de vuelo ni sustituye entrenamiento o datos aeronáuticos certificados.

## Tecnologías utilizadas

| Componente | Tecnología |
|---|---|
| Motor | Unity **6000.6.4f1** |
| Renderizado | URP **17.6.0**, Forward, HDR, MSAA 4×, bloom y tonemapping |
| Simulación | C# puro, `System.Numerics`, sin `UnityEngine` en Core |
| Cámaras | Cinemachine **6.6.0** |
| Interfaz | UI Toolkit: UXML, USS y C# |
| Entrada | Input System **1.20.0** |
| Modelado | Blender **5.3.0**, generación mediante Python y exportación FBX |
| Pruebas | Unity Test Framework **1.8.0** y NUnit |
| Diagramas | PlantUML |
| Control de versiones | Git; Git LFS para el flujo de binarios |
| Entrega | macOS Apple Silicon, ARM64 Release; macOS 12 o posterior |

Las versiones reproducibles están en [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) y [manifest.json](Packages/manifest.json). WebGL, Windows e Intel no forman parte de la entrega actual.

## Integrante

**Carlos Adrián Vázquez Montero** — Ingeniería en Sistemas Computacionales, Escuela Superior de Cómputo, Instituto Politécnico Nacional.

**Profesora:** Rosaura Palma Orozco. **Asignatura:** Graficación por Computadora. **Semestre:** agosto–diciembre de 2026.

## Instrucciones de instalación

### Desde el código fuente

Instalar Unity Hub, Unity **6000.6.4f1**, Git y Git LFS. Conservar las versiones de paquetes del proyecto.

```sh
git lfs install
git clone https://github.com/adrianmovaz/Descent.git
cd Descent
git lfs pull
```

Agregar la carpeta del proyecto a Unity Hub y abrirla con la versión indicada. Unity importará los assets y resolverá los paquetes declarados. El código y los recursos de aplicación están en `Assets/_Project/`.

### Aplicación compilada

El artefacto local de entrega es `Builds/Descent-0.1.0-macOS-arm64.zip`, acompañado de su archivo `.zip.sha256`. Descomprimirlo en un Mac con Apple Silicon y macOS 12 o posterior. El paquete contiene `Descent.app`, instrucciones y evidencias de validación.

`Builds/` está excluido de Git: clonar el repositorio no descarga ese ZIP. La firma es ad-hoc local, verificada; no incluye Developer ID ni notarización para distribución pública. La [guía de entrega](docs/Phase9Acceptance.md) describe cómo reconstruir y comprobar el ejecutable.

## Instrucciones de ejecución

### Unity Editor

1. Abrir `Assets/_Project/Scenes/Simulation.unity`.
2. Pulsar **Play** y usar la vista **Game**.
3. Elegir un escenario y pulsar **Comenzar aproximación**. La selección predeterminada permite iniciar con un clic.
4. Para comparar, marcar **Comparar dos aproximaciones (A y B)**, elegir B y comenzar. Ambas aeronaves comparten reloj y aparecen superpuestas en la misma vista.

### Player macOS

Abrir `Descent.app` y seguir el mismo menú. **Cmd+Q** cierra la aplicación. La escena de entrada es `Simulation.unity`; el menú está integrado y no requiere escenas Boot o MainMenu.

| Entrada | Acción |
|---|---|
| `Espacio` | Reproducir / pausar |
| `R` | Reiniciar en t = 0; pulsar Reproducir para continuar |
| `+` / `−` | Velocidades 0.5×, 1×, 2× y 4× |
| `1`–`5` | Cabina, Persecución, Perfil, Planta y Libre |
| `T` | Mostrar / ocultar trayectorias |
| Botón derecho + arrastre / rueda | Orbitar / acercar en cámara Libre |
| `H` | Ayuda |
| `I` | Panel educativo |
| `P` | Editor de parámetros |
| `L` | Hora del día y ciclo visual |
| `F2` | Escala de interfaz |
| `Esc` | Cerrar el panel activo o volver al menú |

Abrir un panel pausa el vuelo; cerrarlo conserva la pausa. Al editar números, los atajos de vuelo se bloquean. Se aceptan punto y coma decimal. Los ajustes duran la sesión y no modifican los escenarios originales. En comparación, el PAPI físico y su ampliación representan a A; B tiene lectura independiente en el HUD.

## Evidencias visuales del funcionamiento

**Cinco escenarios desde cabina.** Capturas reales de la regresión gráfica, reunidas y rotuladas para comparar sus vistas.

![Cinco escenarios en cabina](docs/figures/fig13-scenarios.jpg)

**Comparación sincronizada A/B.** Correcta y Alta desde Perfil y Planta; capturas del player final.

![Comparación Correcta y Alta](docs/figures/fig18-comparison.jpg)

**Modelo y aeropuerto desarrollados.** J-01 con acabado diurno y escenario regional ampliado.

![Aeropuerto y aeronave J-01](docs/figures/fig19-airport-aircraft.jpg)

Las [figuras 13 a 20](docs/figures/) están embebidas, numeradas y descritas en el documento técnico. La [hoja de revisión del player](docs/screenshots/phase9-delivery-review.jpg) reúne cámaras, escalas y paneles. Los montajes usan capturas existentes; no sustituyen la presentación ni el video de demostración.

## Documento técnico y estructura de la rúbrica

El [Documento Técnico Final](docs/DocumentoTecnicoDescentV14.docx) sigue los 16 capítulos de la [rúbrica del curso](docs/Proyecto%20final%20Ru%CC%81brica.docx):

1. Resumen.
2. Introducción.
3. Planteamiento del Problema.
4. Objetivos.
5. Marco Teórico.
6. Estado del Arte.
7. Metodología de Desarrollo.
8. Diseño de la Solución: arquitectura, casos de uso, interfaces, escenarios y recursos gráficos.
9. Implementación: herramientas, tecnologías, recursos, módulos y técnicas de graficación.
10. Resultados.
11. Pruebas y Validación.
12. Discusión de Resultados.
13. Conclusiones.
14. Trabajo Futuro.
15. Referencias Bibliográficas.
16. Anexos.

Incluye portada, declaración de autoría, firma existente, índice, fundamentos, diagramas, fragmentos del código implementado, capturas y uso de IA. El detalle por divisiones y las mediciones históricas se conservan en el [registro técnico de desarrollo](docs/DevelopmentHistory.md).

### Pruebas y validación

En Unity: **Window → General → Test Runner → EditMode → Run All**. Las pruebas gráficas requieren Game View visible, sin `-batchmode` ni `-nographics`. Usar una copia aislada si el proyecto principal está abierto.

| Evidencia | Resultado registrado |
|---|---|
| [Regresión final](docs/validation/phase9-editmode.xml) | **214 aprobadas**, 0 fallidas, 0 omitidas |
| [Chequeo del player](docs/validation/phase9-player.json) | **15 comprobaciones** y **21 capturas** |
| Inicio del player final | **3.30 s** desde el lanzamiento hasta el primer frame |
| [Benchmark previo del entorno final](docs/performance/rendering-artifact-player.json) | **57 casos**; mínimo de FPS medios por caso: **1026.4** |

Mediciones locales en Apple M4, 16 GB, Metal, ARM64 Release a 1280 × 720. El benchmark usa ventanas de tres segundos, cachés existentes y VSync desactivado. La fase 9 verificó el player final; no realizó un nuevo benchmark de FPS. No se afirma una evaluación pedagógica con estudiantes. La [aceptación final](docs/Phase9Acceptance.md) identifica condiciones y límites.

### Arquitectura y procedencia

El código se separa en Core, Data, Orchestration, Presentation y UI. El núcleo calcula posiciones, desviaciones y PAPI; los managers controlan reproducción y sincronización; las vistas muestran el estado. Los escenarios se definen como assets y catálogo, y las clasificaciones vertical y lateral se evalúan por separado.

El modelo J-01, sus mapas y la escenografía son originales del proyecto, generados mediante código con asistencia de Codex. Se conservan el [generador Blender](Assets/_Project/ArtSource~/generate_descent_jet.py), la [procedencia del avión](Assets/_Project/Models/DescentJet/DescentJet.provenance.json) y la [procedencia de escenografía](Assets/_Project/Scenery/provenance.json). Las herramientas y paquetes externos mantienen sus propias licencias.

### Uso de Herramientas de IA

Codex (OpenAI) asistió en código C#, pruebas, scripts Blender Python, generación procedural de modelos y texturas, iluminación, diagnóstico, builds y actualización documental. La documentación original también declara apoyo de Claude (Anthropic) en redacción, organización, diagramas y consulta de fuentes. No se usó generación de imágenes por difusión para los assets descritos; sí existe asistencia de IA en el código que produce los recursos visuales. El documento técnico detalla alcance, contribuciones y responsabilidad del integrante.

### Entregables académicos por aportar

La revisión local no acredita la publicación de todos los cambios en el remoto. No se localizaron en `docs/` archivos o enlaces verificables de la **presentación PowerPoint** ni del **video de demostración** exigidos por la rúbrica. Deben incorporarse a la entrega académica cuando estén disponibles. La explicación y defensa técnica corresponden al integrante.
