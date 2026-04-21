namespace EpidemicSim.Core;

/// <summary>
/// Estados posibles de cada celda. Byte para minimizar uso de caché.
/// </summary>
public static class CellState
{
    public const byte Susceptible = 0;
    public const byte Infected    = 1;
    public const byte Removed     = 2;   // Recuperado o muerto
}

/// <summary>
/// Encapsula el arreglo 1D que representa la grilla 2D.
/// NUNCA usar arreglos 2D (byte[,]): penaliza severamente el caché L1/L2.
///
/// Mapeo: index = row * Width + col
///        row   = index / Width
///        col   = index % Width
/// </summary>
public sealed class GridState
{
    public int Width  { get; }
    public int Height { get; }
    public int Length => Width * Height;

    /// <summary>Buffer activo (lectura durante la actualización).</summary>
    public byte[] Current { get; private set; }

    /// <summary>Buffer de escritura (Double Buffering). Swap al final de cada día.</summary>
    public byte[] Next    { get; private set; }

    public GridState(int width, int height)
    {
        Width   = width;
        Height  = height;
        Current = new byte[width * height];
        Next    = new byte[width * height];
    }

    /// <summary>
    /// Swap O(1): intercambia referencias. Dev 2 llama esto al terminar cada día.
    /// </summary>
    public void SwapBuffers() => (Current, Next) = (Next, Current);

    /// <summary>Acceso inline al arreglo 1D.</summary>
    public byte GetCell(int row, int col) => Current[row * Width + col];

    /// <summary>Escritura siempre sobre el buffer Next (no contamina la lectura).</summary>
    public void SetNextCell(int row, int col, byte state) =>
        Next[row * Width + col] = state;

    /// <summary>Copia defensiva del estado actual para el frontend.</summary>
    public byte[] CreateSnapshot() => (byte[])Current.Clone();
}
