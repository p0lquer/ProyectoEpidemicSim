# 🦠 EpidemicSim — Simulación Monte Carlo SIR en 2D

Proyecto universitario de **computación paralela**. Implementa el modelo epidemiológico SIR sobre una grilla 2D de 1 000×1 000 celdas (1 millón de agentes), comparando una ejecución secuencial contra una paralela con TPL (Task Parallel Library) de .NET 8.

---

## Equipo

| Dev | Rol | Módulo |
|-----|-----|--------|
| Dev 1 | Core & Secuencial | `src/Core/`, `src/Sequential/` |
| Dev 2 | Paralelo & Scaling | `src/Parallel/` |
| Dev 3 | Frontend & Docs | `frontend/`, `docs/` |

---

## Stack Tecnológico

- **Backend**: C# (.NET 8) — arreglos 1D con Double Buffering, TPL
- **Frontend**: HTML + Vanilla JS — renderizado con `ImageData` sobre `<canvas>`
- **Tests**: xUnit

---

## Prerrequisitos

```bash
# .NET 8 SDK
dotnet --version   # >= 8.0

# Navegador moderno (Chrome / Firefox / Edge)
```

---

## Instalación y Ejecución

```bash
# Clonar el repositorio
git clone <url-del-repo>
cd EpidemicSim

# Restaurar dependencias
dotnet restore

# ── Opción A: Simulación completa (secuencial + paralela) ──────────────────
dotnet run --project src/Runner --configuration Release

# ── Opción B: Solo experimento de Strong Scaling ──────────────────────────
dotnet run --project src/Runner --configuration Release -- --scaling-test

# ── Opción C: Parámetros personalizados ───────────────────────────────────
dotnet run --project src/Runner --configuration Release -- --days 30 --seed 99 --cores 4

# ── Tests ─────────────────────────────────────────────────────────────────
dotnet test
```

> ⚠️ **Usar siempre `--configuration Release`** para medir tiempos reales. El modo Debug desactiva optimizaciones JIT críticas.

---

## Visualización Frontend

Después de ejecutar la simulación, los archivos de datos quedarán en `output/`. Abrir el frontend:

```bash
# Opción simple (desde la raíz del proyecto)
# En macOS:
open frontend/index.html

# En Linux:
xdg-open frontend/index.html

# Opción recomendada: servidor local para evitar CORS con fetch()
cd frontend
python3 -m http.server 8080
# Abrir: http://localhost:8080
```

---

## Archivos Generados

```
output/
├── curves_sequential.csv     ← Curvas S/I/R del simulador secuencial
├── curves_parallel.csv       ← Curvas S/I/R del simulador paralelo
├── timings.csv               ← Tiempos de ejecución y métricas de scaling
└── snapshots/
    ├── seq_00000.bin         ← Estado de la grilla secuencial en el día 0
    ├── seq_00001.bin         ← ...
    ├── par_00000.bin         ← Estado de la grilla paralela en el día 0
    └── ...
```

**Formato `.bin`**: `[4 bytes Int32 width][4 bytes Int32 height][N bytes estados]`  
Cada byte es 0=Susceptible, 1=Infectado, 2=Removido.

---

## Parámetros del Modelo SIR

| Parámetro | Símbolo | Valor por defecto |
|---|---|---|
| Probabilidad de infección por vecino | β | 0.30 |
| Probabilidad de recuperación/muerte | γ | 0.05 |
| Infectados iniciales | I₀ | 10 (aleatorios) |
| Vecindario | — | 4-conectivo (N/S/E/O) |
| Condición de borde | — | Reflectiva |
| Semilla RNG | — | 42 |

---

## Arquitectura de la Solución

```
ISimulator (Core)
    │
    ├── SequentialSimulator  →  loop secuencial fila×columna
    │       └── GridInitializer  →  estado inicial reproducible
    │       └── CsvExporter      →  salida a disco
    │
    └── ParallelSimulator    →  Parallel.For sobre bloques de filas
            └── RowBlockPartitioner  →  rangos [startRow, endRow)
```

**Double Buffering**: durante cada día, todos los hilos leen de `GridState.Current` y escriben en `GridState.Next`. Solo al terminar el día se llama `SwapBuffers()` (O(1), solo intercambia referencias).

**Reducción paralela**: cada hilo acumula S/I/R localmente y al final suma con `Interlocked.Add`, eliminando la contención en el hot path.

---

## Resultados de Scaling (completar tras experimentos)

| Cores | Tiempo (ms) | Speedup | Eficiencia |
|---|---|---|---|
| 1 | — | 1.00× | 100% |
| 2 | — | —× | —% |
| 4 | — | —× | —% |
| 8 | — | —× | —% |

---

## Licencia

MIT — Uso académico.
