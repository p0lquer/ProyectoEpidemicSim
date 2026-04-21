namespace EpidemicSim.Core;

public sealed record SimulationConfig
{
    public int GridWidth { get; init; } = 1000;
    public int GridHeight { get; init; } = 1000;
    public int TotalDays { get; init; } = 365;
    public double InfectionProbability { get; init; } = 0.30;
    public double RecoveryProbability { get; init; } = 0.05;
    public int InitialInfected { get; init; } = 10;
    public int? RandomSeed { get; init; } = 42;
    public int DegreeOfParallelism { get; init; } = Environment.ProcessorCount;
    public string OutputDirectory { get; init; } = "output";
}
