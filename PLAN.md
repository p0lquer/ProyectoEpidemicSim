# PLAN.md — EpidemicSim: Simulación Monte Carlo SIR

> Proyecto universitario · Equipo de 3 desarrolladores  
> Stack: C# (.NET 8) + HTML/Vanilla JS · Grilla 1 000×1 000 · 365 días

---

## Árbol de Directorios

```
EpidemicSim/
│
├── src/
│   ├── Core/                          ← Contratos compartidos (NO tocar sin consenso)
│   │   ├── ISimulator.cs              ← Interfaz que implementan Dev 1 y Dev 2
│   │   ├── SimulationConfig.cs        ← Parámetros inmutables (record)
│   │   ├── SimulationResult.cs        ← DTO de resultados con métricas
│   │   └── GridState.cs               ← Arreglo 1D + Double Buffering + SwapBuffers()
│   │
│   ├── Sequential/                    ← DOMINIO DE DEV 1
│   │   ├── GridInitializer.cs         ← Inicializa la grilla (reproducible con seed)
│   │   ├── SequentialSimulator.cs     ← Implementa ISimulator (single-thread)
│   │   └── CsvExporter.cs             ← Exporta curvas SIR y timings a CSV/binario
│   │
│   ├── Parallel/                      ← DOMINIO DE DEV 2
│   │   ├── ParallelSimulator.cs       ← Implementa ISimulator con TPL
│   │   └── RowBlockPartitioner.cs     ← Calcula rangos de filas por bloque
│   │
│   └── Runner/
│       └── Program.cs                 ← Entry point: ejecuta ambas sims y exporta
│
├── frontend/                          ← DOMINIO DE DEV 3
│   ├── index.html
│   ├── js/
│   │   ├── api.js                     ← Carga CSVs y .bin desde el filesystem
│   │   └── renderer.js                ← Renderiza con ImageData (ultrarrápido)
│   └── css/
│       └── style.css
│
├── experiments/
│   └── results/                       ← CSVs de scaling (generados por Dev 2)
│
├── tests/
│   ├── Core.Tests/                    ← Tests de contratos (cualquier dev)
│   └── Sequential.Tests/             ← Tests del simulador secuencial (Dev 1)
│
├── docs/
│   └── report/                        ← Informe final en LaTeX o Markdown (Dev 3)
│
├── EpidemicSim.sln
├── PLAN.md                            ← Este archivo
└── README.md                          ← Dev 3 lo completa al final
```

---

## Diagrama de Dependencias

```
Core (ISimulator, SimulationConfig, SimulationResult, GridState)
 ├── Sequential  →  depende de Core
 ├── Parallel    →  depende de Core + reutiliza GridInitializer de Sequential
 └── Runner      →  depende de Core + Sequential + Parallel
                         ↑
                      Frontend (Lee archivos generados por Runner)
```

> **Regla de oro**: `Core` nunca depende de `Sequential` ni de `Parallel`.  
> `Sequential` nunca depende de `Parallel` (y viceversa).  
> Esto garantiza trabajo en paralelo sin conflictos de merge.

---

## Contratos Críticos (NO modificar sin avisar al equipo)

### `ISimulator` (src/Core/ISimulator.cs)

| Miembro | Tipo | Descripción |
|---|---|---|
| `Config` | `SimulationConfig` | Configuración inmutable |
| `RunSimulation()` | `SimulationResult` | Ejecuta los N días |
| `GetGridSnapshot(day)` | `byte[]` | Estado de la grilla en el día `day` |
| `DayCompleted` | `event Action<int,int,int,int>` | Progreso por día |

### `GridState` (src/Core/GridState.cs)

- **Arreglo 1D obligatorio**: `byte[] Current` y `byte[] Next`
- **Mapeo**: `index = row * Width + col`
- **Double Buffering**: leer de `Current`, escribir en `Next`, llamar `SwapBuffers()` al final de cada día
- `CreateSnapshot()` devuelve copia defensiva para el frontend

### Protocolo de archivos (Runner → Frontend)

| Archivo | Formato | Generado por |
|---|---|---|
| `output/curves_sequential.csv` | Day,Susceptible,Infected,Removed,ElapsedMs | Dev 1 (CsvExporter) |
| `output/curves_parallel.csv` | ídem | Dev 2 (via CsvExporter) |
| `output/timings.csv` | Cores,TotalMs,Speedup,Efficiency | Dev 2 (via CsvExporter) |
| `output/snapshots/seq_DDDDD.bin` | [4B width][4B height][N bytes states] | Dev 1 (CsvExporter.WriteGridSnapshot) |
| `output/snapshots/par_DDDDD.bin` | ídem | Dev 2 |

---

## ✅ Checklist Dev 1 — Core y Simulación Secuencial

### Hito 1: Implementación Secuencial Correcta

**`GridInitializer.cs`**
- [ ] Implementar `Initialize()`: llenar con `CellState.Susceptible` usando `Array.Fill`
- [ ] Colocar `InitialInfected` infectados en posiciones únicas (usar `HashSet<int>`)
- [ ] Implementar `InitializeSmall()` para tests con grillas de cualquier tamaño
- [ ] Verificar que `grid.Current` y `grid.Next` estén en estado consistente al retornar

**`SequentialSimulator.cs`**
- [ ] Implementar `AdvanceOneDay()` con reglas SIR:
  - [ ] Susceptible → Infected: para cada vecino infectado, aplicar β con `rng.NextDouble()`
  - [ ] Infected → Removed: aplicar γ con `rng.NextDouble()`
  - [ ] Removed → Removed (estado absorbente)
- [ ] Vecindario 4-conectivo (N, S, E, O) con borde reflectivo (clamp de índices)
- [ ] Leer SIEMPRE de `grid.Current`, escribir SIEMPRE en `grid.Next`
- [ ] Llamar `grid.SwapBuffers()` al finalizar cada día
- [ ] Acumular conteos S/I/R en `result`
- [ ] Guardar snapshots en `_snapshots` para `GetGridSnapshot()`

**`CsvExporter.cs`**
- [ ] Implementar `ExportCurves()`: CSV con encabezado + 365 filas de datos
- [ ] Implementar `ExportScalingResults()`: CSV con métricas de scaling para Dev 2
- [ ] Implementar `WriteGridSnapshot()`: formato binario `[4B width][4B height][N bytes]`
- [ ] Usar `StreamWriter` con `using` para cerrar archivos correctamente
- [ ] Crear directorio de destino si no existe (`Directory.CreateDirectory`)

**Validación con casos pequeños**
- [ ] Test 5×5 con 1 infectado central, β=1.0, γ=0: al día 1 deben infectarse los 4 vecinos
- [ ] Test 3×3 con 1 infectado, β=0, γ=1.0: al día 1 el infectado pasa a Removed sin propagación
- [ ] Test cualquier tamaño: S(t)+I(t)+R(t) == N para todos los días

**Tests (`tests/Sequential.Tests/`)**
- [ ] Completar todos los tests en `SequentialSimulatorTests.cs`
- [ ] Agregar test de conservación de población
- [ ] Ejecutar `dotnet test` sin errores

---

## ✅ Checklist Dev 2 — Arquitectura Paralela y Scaling

> **Prerequisito**: esperar a que Dev 1 complete `GridInitializer.cs` y el contrato `ISimulator`. Mientras tanto, puedes trabajar en `RowBlockPartitioner.cs`.

### Hito 2: Paralelización con TPL

**`RowBlockPartitioner.cs`**
- [ ] Implementar `Partition(totalRows, blockCount)` → array de `(StartRow, EndRow)`
- [ ] El último bloque absorbe el remanente: `endRow = totalRows` para el último bloque
- [ ] Testear con `PrintPartition(1000, 4)` → bloques de 250 filas exactas
- [ ] Testear con `PrintPartition(1000, 3)` → bloques 333/333/334

**`ParallelSimulator.cs`**
- [ ] Implementar `AdvanceOneDayParallel()` con `Parallel.For` sobre bloques de filas
- [ ] Implementar `ProcessRows(startRow, endRow, rng, ...)` con misma lógica que Dev 1
- [ ] Verificar que NO hay escrituras en `grid.Current` (solo lecturas)
- [ ] Verificar que NO hay lecturas de `grid.Next` durante el procesamiento
- [ ] Llamar `grid.SwapBuffers()` SOLO después de que `Parallel.For` complete
- [ ] Los accesos a vecinos fuera del bloque son solo lectura → seguro sin locks

### Hito 3: Reducción Paralela para Estadísticas

- [ ] Crear array local por hilo: `int[] localS, localI, localR` indexados por `blockIdx`
- [ ] Acumular conteos S/I/R dentro de cada `ProcessRows` sin locks
- [ ] Combinar con `Interlocked.Add` al final de cada bloque
- [ ] Medir la diferencia de rendimiento vs usar `lock` en el hot path
- [ ] **PROHIBIDO**: `lock` dentro del loop de celdas (destruye el speedup)

### Hito 4: Experimento de Strong Scaling

- [ ] Implementar `RunStrongScalingExperiment()` con cores = [1, 2, 4, 8]
- [ ] Ejecutar con la grilla completa 1000×1000 por 365 días en cada configuración
- [ ] Calcular Speedup relativo al caso de 1 core: `S(p) = T(1) / T(p)`
- [ ] Calcular Eficiencia: `E(p) = S(p) / p`
- [ ] Exportar resultados con `CsvExporter.ExportScalingResults()`
- [ ] Guardar CSVs en `experiments/results/scaling_YYYYMMDD.csv`
- [ ] Verificar que el resultado paralelo con 1 core es **idéntico** al secuencial (misma seed)
- [ ] Documentar la configuración del hardware: modelo CPU, nº de cores físicos/lógicos

**Análisis a reportar:**
- [ ] ¿En qué número de cores se alcanza la saturación?
- [ ] ¿La eficiencia cae por debajo del 70% en algún punto? ¿Por qué?
- [ ] Comparar con la ley de Amdahl (estimar la fracción paralela)

---

## ✅ Checklist Dev 3 — Frontend, Integración y Documentación

> **Prerequisito**: que Dev 1 finalice `CsvExporter.WriteGridSnapshot()` y el formato `.bin`  
> Mientras tanto: construir el CSS, la estructura HTML y la lógica de curvas.

### Hito 5: Visualización Frontend

**`index.html` + `style.css`**
- [ ] Layout de dos columnas (secuencial | paralelo) responsivo
- [ ] Slider de día con etiqueta numérica actualizada en tiempo real
- [ ] Botones Play/Pausa/Reset funcionales
- [ ] Selector de velocidad (lento/normal/rápido/máximo)
- [ ] Panel de estadísticas bajo cada canvas (S/I/R del día actual)

**`api.js`**
- [ ] Implementar `loadCurves()`: parsear ambos CSVs con `parseCsv()`
- [ ] Implementar `loadTimings()`: parsear CSV de scaling
- [ ] Implementar `loadSnapshot(type, day)`: cargar `.bin` con `ArrayBuffer + DataView`
- [ ] Manejar errores de red con mensaje amigable al usuario
- [ ] Agregar caché de los últimos 10 snapshots visitados (Map con LRU simple)

**`renderer.js`**
- [ ] Implementar `renderGrid()` con `ImageData + Uint32Array` (NO `fillRect`)
- [ ] Verificar performance < 16 ms por frame en grilla 1000×1000
- [ ] Implementar `drawCurves()`:
  - [ ] Eje X: días (0–364), Eje Y: número de personas
  - [ ] Tres líneas por simulación: S (azul), I (rojo), R (verde)
  - [ ] Secuencial sólido, paralelo punteado (o diferenciar por opacidad)
  - [ ] Línea vertical en el día actual (sincronizada con slider)
  - [ ] Leyenda en la esquina superior derecha
- [ ] Implementar `populateTimingsTable()`: rellenar tabla con datos de scaling

**Integración con C#**
- [ ] Coordinar con Dev 1 el formato exacto del `.bin` y verificarlo con un archivo de prueba
- [ ] Probar con datos reales de una simulación pequeña (30×30, 10 días)
- [ ] Probar con la simulación completa (1000×1000, 365 días)

### Hito 6: Documentación

**`README.md`**
- [ ] Descripción del proyecto y del modelo SIR
- [ ] Instrucciones de instalación (.NET 8, navegador moderno)
- [ ] Cómo ejecutar: `dotnet run`, `dotnet run -- --scaling-test`
- [ ] Cómo abrir el frontend: `open frontend/index.html` o servidor local
- [ ] Descripción de los archivos generados en `output/`
- [ ] Captura de pantalla del frontend animado

**Informe técnico (`docs/report/`)**
- [ ] Sección 1 – Introducción al modelo SIR y decisiones de diseño (½ página)
- [ ] Sección 2 – Arquitectura de la solución: diagrama de clases, Double Buffering (1 página)
- [ ] Sección 3 – Resultados de Strong Scaling: tabla + gráfico Speedup vs Cores (1 página)
- [ ] Sección 4 – Análisis y conclusiones: Ley de Amdahl, cuellos de botella, trabajos futuros (½ página)
- [ ] Revisar que el informe no supere 4 páginas
- [ ] Exportar a PDF antes de la entrega

---

## Cronograma Sugerido (2 semanas)

| Semana | Dev 1 | Dev 2 | Dev 3 |
|---|---|---|---|
| **S1 – Días 1-3** | Core completo + GridInitializer | RowBlockPartitioner + leer ISimulator | HTML/CSS base + api.js (CSV) |
| **S1 – Días 4-7** | SequentialSimulator + tests | ParallelSimulator Hito 2 | renderer.js (curvas + tabla) |
| **S2 – Días 8-10** | CsvExporter completo (.csv + .bin) | Hito 3 (reducción) + Hito 4 (scaling) | Integración snapshots .bin + render grilla |
| **S2 – Días 11-14** | Code review + soporte a Dev 2/3 | Análisis resultados scaling | Informe + README + demo final |

---

## Reglas de Git para el equipo

```bash
# Ramas por feature (nunca trabajar directo en main)
git checkout -b dev1/sequential-core
git checkout -b dev2/parallel-tpl
git checkout -b dev3/frontend-renderer

# Merge solo via Pull Request con al menos 1 review
# Archivos en src/Core/ requieren review de los 3
```

**Archivos compartidos con riesgo de conflicto:**
| Archivo | Riesgo | Estrategia |
|---|---|---|
| `src/Core/*.cs` | Alto | PR con review obligatorio de los 3 |
| `src/Runner/Program.cs` | Medio | Dev 3 hace el merge final cuando todo esté listo |
| `EpidemicSim.sln` | Bajo | Resolver conflictos con `dotnet sln` |

---

## Parámetros del Modelo SIR a usar

| Parámetro | Símbolo | Valor base | Notas |
|---|---|---|---|
| Probabilidad de infección por vecino | β | 0.30 | Ajustable en config |
| Probabilidad de recuperación/muerte | γ | 0.05 | Ajustable en config |
| Infectados iniciales | I₀ | 10 | Colocados aleatoriamente |
| Vecindario | – | 4-conectivo | N/S/E/O, borde reflectivo |
| Semilla RNG | – | 42 | Para reproducibilidad |
| Tamaño grilla | – | 1000×1000 | Arreglo 1D de 1M bytes |
| Días simulados | – | 365 | ~1 año |
