using EpidemicSim.Core;
using EpidemicSim.Parallel;
using EpidemicSim.Sequential;

var options = ParseArgs(args);

var config = new SimulationConfig
{
    GridWidth = options.Width,
    GridHeight = options.Height,
    TotalDays = options.Days,
    InfectionProbability = options.Beta,
    RecoveryProbability = options.Gamma,
    InitialInfected = options.InitialInfected,
    RandomSeed = options.Seed,
    DegreeOfParallelism = options.Cores,
    OutputDirectory = options.OutputDirectory,
};

Directory.CreateDirectory(config.OutputDirectory);
Directory.CreateDirectory(Path.Combine(config.OutputDirectory, "snapshots"));

if (options.ScalingTest)
{
    var scalingPath = Path.Combine(config.OutputDirectory, "timings.csv");
    ParallelSimulator.RunStrongScalingExperiment(config, scalingPath);
    Console.WriteLine($"Scaling exportado en: {scalingPath}");
    return;
}

Console.WriteLine("Ejecutando simulación secuencial...");
var sequential = new SequentialSimulator(config);
var seqResult = sequential.RunSimulation();

Console.WriteLine("Ejecutando simulación paralela...");
var parallel = new ParallelSimulator(config);
var parResult = parallel.RunSimulation();

var seqCurvesPath = Path.Combine(config.OutputDirectory, "curves_sequential.csv");
var parCurvesPath = Path.Combine(config.OutputDirectory, "curves_parallel.csv");
var timingsPath = Path.Combine(config.OutputDirectory, "timings.csv");

CsvExporter.ExportCurves(seqResult, seqCurvesPath);
CsvExporter.ExportCurves(parResult, parCurvesPath);
CsvExporter.ExportScalingResults(new[]
{
    new SimulationResult { CoresUsed = 1, TotalElapsedMs = seqResult.TotalElapsedMs },
    new SimulationResult { CoresUsed = Math.Max(1, config.DegreeOfParallelism), TotalElapsedMs = parResult.TotalElapsedMs }
}, timingsPath);

for (int day = 0; day < config.TotalDays; day++)
{
    var seqSnapPath = Path.Combine(config.OutputDirectory, "snapshots", $"seq_{day:D5}.bin");
    var parSnapPath = Path.Combine(config.OutputDirectory, "snapshots", $"par_{day:D5}.bin");

    CsvExporter.WriteGridSnapshot(seqSnapPath, config.GridWidth, config.GridHeight, sequential.GetGridSnapshot(day));
    CsvExporter.WriteGridSnapshot(parSnapPath, config.GridWidth, config.GridHeight, parallel.GetGridSnapshot(day));
}

Console.WriteLine("Simulación finalizada.");
Console.WriteLine($"Curvas: {seqCurvesPath} | {parCurvesPath}");
Console.WriteLine($"Timings: {timingsPath}");

static RunnerOptions ParseArgs(string[] args)
{
    var options = new RunnerOptions();

    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--scaling-test":
                options.ScalingTest = true;
                break;
            case "--days":
                options.Days = ReadInt(args, ++i, options.Days);
                break;
            case "--width":
                options.Width = ReadInt(args, ++i, options.Width);
                break;
            case "--height":
                options.Height = ReadInt(args, ++i, options.Height);
                break;
            case "--seed":
                options.Seed = ReadInt(args, ++i, options.Seed ?? 42);
                break;
            case "--cores":
                options.Cores = ReadInt(args, ++i, options.Cores);
                break;
            case "--beta":
                options.Beta = ReadDouble(args, ++i, options.Beta);
                break;
            case "--gamma":
                options.Gamma = ReadDouble(args, ++i, options.Gamma);
                break;
            case "--initial-infected":
                options.InitialInfected = ReadInt(args, ++i, options.InitialInfected);
                break;
            case "--output":
                options.OutputDirectory = ReadString(args, ++i, options.OutputDirectory);
                break;
        }
    }

    options.Days = Math.Max(1, options.Days);
    options.Width = Math.Max(1, options.Width);
    options.Height = Math.Max(1, options.Height);
    options.Cores = Math.Max(1, options.Cores);
    options.InitialInfected = Math.Max(0, options.InitialInfected);
    options.Beta = Math.Clamp(options.Beta, 0, 1);
    options.Gamma = Math.Clamp(options.Gamma, 0, 1);

    return options;
}

static int ReadInt(string[] args, int index, int fallback)
    => index < args.Length && int.TryParse(args[index], out var value) ? value : fallback;

static double ReadDouble(string[] args, int index, double fallback)
    => index < args.Length && double.TryParse(args[index], out var value) ? value : fallback;

static string ReadString(string[] args, int index, string fallback)
    => index < args.Length ? args[index] : fallback;

sealed class RunnerOptions
{
    public bool ScalingTest { get; set; }
    public int Days { get; set; } = 365;
    public int Width { get; set; } = 1000;
    public int Height { get; set; } = 1000;
    public int? Seed { get; set; } = 42;
    public int Cores { get; set; } = Environment.ProcessorCount;
    public double Beta { get; set; } = 0.30;
    public double Gamma { get; set; } = 0.05;
    public int InitialInfected { get; set; } = 10;
    public string OutputDirectory { get; set; } = "output";
}
