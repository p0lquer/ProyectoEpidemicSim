namespace EpidemicSim.Core;

public sealed class SimulationResult
{
    public string SimulatorType { get; set; } = string.Empty;
    public int CoresUsed { get; set; }

    public int[] SusceptiblePerDay { get; set; } = [];
    public int[] InfectedPerDay { get; set; } = [];
    public int[] RemovedPerDay { get; set; } = [];
    public double[] ElapsedMsPerDay { get; set; } = [];

    public double TotalElapsedMs { get; set; }
    public int PeakInfectedDay { get; set; }
    public int PeakInfectedCount { get; set; }
}
