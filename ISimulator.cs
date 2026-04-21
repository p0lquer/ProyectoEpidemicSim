namespace EpidemicSim.Core;

/// <summary>
/// Contrato principal que DEBEN implementar tanto SequentialSimulator (Dev 1)
/// como ParallelSimulator (Dev 2). Garantiza intercambiabilidad total.
/// </summary>
public interface ISimulator
{
    /// <summary>
    /// Ejecuta la simulación completa por el número de días definido en config.
    /// </summary>
    /// <returns>Un SimulationResult con métricas y tiempos de ejecución.</returns>
    SimulationResult RunSimulation();

    /// <summary>
    /// Devuelve una copia del estado de la grilla en el día indicado.
    /// Usado por Dev 3 para alimentar el frontend.
    /// </summary>
    /// <param name="day">Día entre 0 y Config.TotalDays - 1.</param>
    byte[] GetGridSnapshot(int day);

    /// <summary>
    /// Configuración inmutable de la simulación.
    /// </summary>
    SimulationConfig Config { get; }

    /// <summary>
    /// Evento disparado al finalizar cada día. Permite progreso en tiempo real.
    /// Args: (día actual, S count, I count, R count)
    /// </summary>
    event Action<int, int, int, int>? DayCompleted;
}
