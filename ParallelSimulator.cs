using System.Diagnostics;
using EpidemicSim.Core;
using EpidemicSim.Sequential;  // GridInitializer y CsvExporter son reutilizados

namespace EpidemicSim.Parallel;

/// <summary>
/// [DEV 2] Implementación paralela con TPL (Task Parallel Library).
/// Estrategia: Split por bloques de filas. Cada bloque es independiente
/// porque en memoria compartida no hay ghost-cells reales: todos los hilos
/// leen de grid.Current (inmutable durante el día) y escriben en grid.Next.
/// Hitos 2, 3 y 4.
/// </summary>
public sealed class ParallelSimulator : ISimulator
{
    // ── ISimulator ────────────────────────────────────────────────────────
    public SimulationConfig Config { get; }
    public event Action<int, int, int, int>? DayCompleted;

    // ── Estado interno ────────────────────────────────────────────────────
    private GridState? _grid;
    private readonly List<byte[]> _snapshots = [];
    private readonly int _effectiveCores;

    public ParallelSimulator(SimulationConfig config)
    {
        Config         = config;
        _effectiveCores = config.DegreeOfParallelism > 0
            ? config.DegreeOfParallelism
            : Environment.ProcessorCount;
    }

    // ── API pública ───────────────────────────────────────────────────────

    public SimulationResult RunSimulation()
    {
        var initializer = new GridInitializer(Config);
        _grid = initializer.Initialize();

        var result = new SimulationResult
        {
            SimulatorType     = "Parallel",
            CoresUsed         = _effectiveCores,
            SusceptiblePerDay = new int[Config.TotalDays],
            InfectedPerDay    = new int[Config.TotalDays],
            RemovedPerDay     = new int[Config.TotalDays],
            ElapsedMsPerDay   = new double[Config.TotalDays],
        };

        var totalTimer = Stopwatch.StartNew();
        // Una semilla por hilo para evitar contención en el RNG
        var rngPerThread = CreatePerThreadRngs(_effectiveCores);

        for (int day = 0; day < Config.TotalDays; day++)
        {
            var dayTimer = Stopwatch.StartNew();

            // TODO (Dev 2 – Hito 2 + 3): AdvanceOneDayParallel(rngPerThread, result, day)
            AdvanceOneDayParallel(rngPerThread, result, day);

            dayTimer.Stop();
            result.ElapsedMsPerDay[day] = dayTimer.Elapsed.TotalMilliseconds;

            DayCompleted?.Invoke(
                day,
                result.SusceptiblePerDay[day],
                result.InfectedPerDay[day],
                result.RemovedPerDay[day]);

            _snapshots.Add(_grid.CreateSnapshot());
        }

        totalTimer.Stop();
        result.TotalElapsedMs = totalTimer.Elapsed.TotalMilliseconds;
        ComputePeak(result);

        return result;
    }

    public byte[] GetGridSnapshot(int day)
    {
        if (_snapshots.Count == 0)
            throw new InvalidOperationException("RunSimulation() debe ejecutarse primero.");
        if (day < 0 || day >= _snapshots.Count)
            throw new ArgumentOutOfRangeException(nameof(day));

        return _snapshots[day];
    }

    // ── Métodos privados (stubs para Dev 2) ───────────────────────────────

    private void AdvanceOneDayParallel(Random[] rngPerThread, SimulationResult result, int day)
    {
        if (_grid is null)
            throw new InvalidOperationException("La grilla no está inicializada.");

        int blockCount = Math.Max(1, Math.Min(_effectiveCores, _grid.Height));
        var blocks = RowBlockPartitioner.Partition(_grid.Height, blockCount);
        var localS = new int[blocks.Length];
        var localI = new int[blocks.Length];
        var localR = new int[blocks.Length];

        global::System.Threading.Tasks.Parallel.For(0, blocks.Length, new ParallelOptions { MaxDegreeOfParallelism = blockCount }, blockIdx =>
        {
            var block = blocks[blockIdx];
            ProcessRows(
                block.StartRow,
                block.EndRow,
                rngPerThread[blockIdx % rngPerThread.Length],
                out localS[blockIdx],
                out localI[blockIdx],
                out localR[blockIdx]);
        });

        int s = 0;
        int i = 0;
        int r = 0;
        for (int b = 0; b < blocks.Length; b++)
        {
            s += localS[b];
            i += localI[b];
            r += localR[b];
        }

        _grid.SwapBuffers();
        result.SusceptiblePerDay[day] = s;
        result.InfectedPerDay[day]    = i;
        result.RemovedPerDay[day]     = r;
    }

    private void ProcessRows(
        int startRow, int endRow,
        Random rng,
        out int localS, out int localI, out int localR)
    {
        localS = localI = localR = 0;
        if (_grid is null)
            throw new InvalidOperationException("La grilla no está inicializada.");

        for (int row = startRow; row < endRow; row++)
        {
            for (int col = 0; col < _grid.Width; col++)
            {
                var current = _grid.GetCell(row, col);
                byte next;

                if (current == CellState.Susceptible)
                {
                    int infectedNeighbors = CountInfectedNeighbors(_grid, row, col);
                    bool infected = false;

                    for (int n = 0; n < infectedNeighbors; n++)
                    {
                        if (rng.NextDouble() < Config.InfectionProbability)
                        {
                            infected = true;
                            break;
                        }
                    }

                    next = infected ? CellState.Infected : CellState.Susceptible;
                }
                else if (current == CellState.Infected)
                {
                    next = rng.NextDouble() < Config.RecoveryProbability
                        ? CellState.Removed
                        : CellState.Infected;
                }
                else
                {
                    next = CellState.Removed;
                }

                _grid.SetNextCell(row, col, next);

                switch (next)
                {
                    case CellState.Susceptible: localS++; break;
                    case CellState.Infected:    localI++; break;
                    default:                    localR++; break;
                }
            }
        }
    }

    // ── Experimento de Strong Scaling (Hito 4) ────────────────────────────

    /// <summary>
    /// Ejecuta la simulación con 1, 2, 4 y 8 cores y exporta el CSV de scaling.
    /// Llamado desde Program.cs cuando se pasa --scaling-test.
    /// </summary>
    public static void RunStrongScalingExperiment(SimulationConfig baseConfig, string outputCsv)
    {
        int[] coreCounts = [1, 2, 4, 8];
        var results = new List<SimulationResult>(coreCounts.Length);

        foreach (int cores in coreCounts)
        {
            var cfg = baseConfig with { DegreeOfParallelism = cores };
            var sim = new ParallelSimulator(cfg);
            results.Add(sim.RunSimulation());
        }

        CsvExporter.ExportScalingResults(results, outputCsv);
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private Random[] CreatePerThreadRngs(int count)
    {
        var seed = Config.RandomSeed ?? Environment.TickCount;
        return Enumerable.Range(0, count)
            .Select(i => new Random(seed + i * 31))
            .ToArray();
    }

    private static void ComputePeak(SimulationResult result)
    {
        for (int d = 0; d < result.InfectedPerDay.Length; d++)
        {
            if (result.InfectedPerDay[d] > result.PeakInfectedCount)
            {
                result.PeakInfectedCount = result.InfectedPerDay[d];
                result.PeakInfectedDay   = d;
            }
        }
    }

    private static int CountInfectedNeighbors(GridState grid, int row, int col)
    {
        int up    = row == 0 ? 0 : row - 1;
        int down  = row == grid.Height - 1 ? grid.Height - 1 : row + 1;
        int left  = col == 0 ? 0 : col - 1;
        int right = col == grid.Width - 1 ? grid.Width - 1 : col + 1;

        int infected = 0;
        if (grid.GetCell(up, col) == CellState.Infected) infected++;
        if (grid.GetCell(down, col) == CellState.Infected) infected++;
        if (grid.GetCell(row, left) == CellState.Infected) infected++;
        if (grid.GetCell(row, right) == CellState.Infected) infected++;
        return infected;
    }
}
