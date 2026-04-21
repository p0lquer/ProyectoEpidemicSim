using System.Globalization;
using EpidemicSim.Core;

namespace EpidemicSim.Sequential;

public static class CsvExporter
{
    public static void ExportCurves(SimulationResult result, string filePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");

        using var writer = new StreamWriter(filePath, false);
        writer.WriteLine("Day,Susceptible,Infected,Removed,ElapsedMs");

        int days = result.SusceptiblePerDay.Length;
        for (int day = 0; day < days; day++)
        {
            writer.WriteLine(string.Join(',',
                day,
                result.SusceptiblePerDay[day],
                result.InfectedPerDay[day],
                result.RemovedPerDay[day],
                result.ElapsedMsPerDay[day].ToString("F4", CultureInfo.InvariantCulture)));
        }
    }

    public static void ExportScalingResults(IEnumerable<SimulationResult> results, string filePath)
    {
        var list = results.OrderBy(r => r.CoresUsed).ToList();
        if (list.Count == 0)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");

        double baseTime = list[0].TotalElapsedMs;

        using var writer = new StreamWriter(filePath, false);
        writer.WriteLine("Cores,TotalMs,Speedup,Efficiency");

        foreach (var row in list)
        {
            double speedup = row.TotalElapsedMs <= 0 ? 0 : baseTime / row.TotalElapsedMs;
            double efficiency = row.CoresUsed <= 0 ? 0 : speedup / row.CoresUsed;

            writer.WriteLine(string.Join(',',
                row.CoresUsed,
                row.TotalElapsedMs.ToString("F4", CultureInfo.InvariantCulture),
                speedup.ToString("F4", CultureInfo.InvariantCulture),
                efficiency.ToString("F4", CultureInfo.InvariantCulture)));
        }
    }

    public static void WriteGridSnapshot(string filePath, int width, int height, byte[] states)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");

        using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(stream);

        writer.Write(width);
        writer.Write(height);
        writer.Write(states);
    }
}
