namespace EpidemicSim.Parallel;

public static class RowBlockPartitioner
{
    public static (int StartRow, int EndRow)[] Partition(int totalRows, int blockCount)
    {
        if (totalRows < 0)
            throw new ArgumentOutOfRangeException(nameof(totalRows));
        if (blockCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(blockCount));
        if (totalRows == 0)
            return [(0, 0)];

        int effectiveBlocks = Math.Min(blockCount, totalRows);
        var ranges = new (int StartRow, int EndRow)[effectiveBlocks];

        int rowsPerBlock = totalRows / effectiveBlocks;
        int start = 0;

        for (int i = 0; i < effectiveBlocks; i++)
        {
            int end = i == effectiveBlocks - 1 ? totalRows : start + rowsPerBlock;
            ranges[i] = (start, end);
            start = end;
        }

        return ranges;
    }
}
