using System.Diagnostics;
using EpidemicSim.Core;

namespace EpidemicSim.Sequential;

/// <summary>
/// [DEV 1] Implementación secuencial de referencia.
/// Single-threaded, correcta por definición. Hito 1.
/// </summary>
public sealed class SequentialSimulator : ISimulator
{
    // ── ISimulator ────────────────────────────────────────────────────────
    public SimulationConfig Config { get; }
    public event Action<int, int, int, int>? DayCompleted;

    // ── Estado interno ────────────────────────────────────────────────────
    private GridState? _grid;

    /// <summary>
    /// Snapshots guardados por día (opcional, solo si Config.OutputDirectory != null).
    /// Dev 3 los leerá desde disco.
    /// </summary>
    private readonly List<byte[]> _snapshots = [];

    public SequentialSimulator(SimulationConfig config)
    {
        Config = config;
    }

    // ── API pública ───────────────────────────────────────────────────────

    public SimulationResult RunSimulation()
    {
        var initializer = new GridInitializer(Config);
        _grid = initializer.Initialize();

        var result = new SimulationResult
        {
            SimulatorType    = "Sequential",
            CoresUsed        = 1,
            SusceptiblePerDay = new int[Config.TotalDays],
            InfectedPerDay    = new int[Config.TotalDays],
            RemovedPerDay     = new int[Config.TotalDays],
            ElapsedMsPerDay   = new double[Config.TotalDays],
        };

        var rng         = Config.RandomSeed.HasValue
            ? new Random(Config.RandomSeed.Value + 1)   // +1 ≠ semilla de init
            : new Random();
        var totalTimer  = Stopwatch.StartNew();

        for (int day = 0; day < Config.TotalDays; day++)
        {
            var dayTimer = Stopwatch.StartNew();

            // TODO (Dev 1 – Hito 1): AdvanceOneDay(rng, result, day)
            AdvanceOneDay(rng, result, day);

            dayTimer.Stop();
            result.ElapsedMsPerDay[day] = dayTimer.Elapsed.TotalMilliseconds;

            // Notificar progreso al Runner / frontend
            DayCompleted?.Invoke(
                day,
                result.SusceptiblePerDay[day],
                result.InfectedPerDay[day],
                result.RemovedPerDay[day]);

            // Guardar snapshot para Dev 3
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

    // ── Métodos privados (stubs para Dev 1) ───────────────────────────────

    private void AdvanceOneDay(Random rng, SimulationResult result, int day)
    {
        if (_grid is null)
            throw new InvalidOperationException("La grilla no está inicializada.");

        int s = 0;
        int i = 0;
        int r = 0;

        for (int row = 0; row < _grid.Height; row++)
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
                    case CellState.Susceptible: s++; break;
                    case CellState.Infected:    i++; break;
                    default:                    r++; break;
                }
            }
        }

        _grid.SwapBuffers();
        result.SusceptiblePerDay[day] = s;
        result.InfectedPerDay[day]    = i;
        result.RemovedPerDay[day]     = r;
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
}
