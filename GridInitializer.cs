using EpidemicSim.Core;

namespace EpidemicSim.Sequential;

public sealed class GridInitializer
{
    private readonly SimulationConfig _config;

    public GridInitializer(SimulationConfig config)
    {
        _config = config;
    }

    public GridState Initialize()
    {
        var grid = new GridState(_config.GridWidth, _config.GridHeight);
        InitializeBuffers(grid, _config.InitialInfected, _config.RandomSeed);
        return grid;
    }

    public static GridState InitializeSmall(int width, int height, int initialInfected, int? seed = 42)
    {
        var grid = new GridState(width, height);
        InitializeBuffers(grid, initialInfected, seed);
        return grid;
    }

    private static void InitializeBuffers(GridState grid, int initialInfected, int? seed)
    {
        Array.Fill(grid.Current, CellState.Susceptible);
        Array.Fill(grid.Next, CellState.Susceptible);

        var rng = seed.HasValue ? new Random(seed.Value) : new Random();
        var picked = new HashSet<int>();
        int target = Math.Clamp(initialInfected, 0, grid.Length);

        while (picked.Count < target)
        {
            int idx = rng.Next(0, grid.Length);
            if (!picked.Add(idx))
                continue;

            grid.Current[idx] = CellState.Infected;
            grid.Next[idx] = CellState.Infected;
        }
    }
}
