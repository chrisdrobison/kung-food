using System.Buffers;
using System.IO.Compression;
using KungFood.Domain.Archives;

namespace KungFood.Interactors.Archives;

/// <summary>Unpacks an entry while counting the bytes that actually come out, so no size the archive claims is trusted.</summary>
internal static class ArchiveEntryReader
{
    public static async Task<byte[]> ReadAsync(
        ZipArchiveEntry entry,
        UnpackBudget budget,
        CancellationToken cancellationToken
    )
    {
        using var content = new MemoryStream();
        await CopyAsync(entry, content, budget, cancellationToken);
        return content.ToArray();
    }

    public static Task DrainAsync(
        ZipArchiveEntry entry,
        UnpackBudget budget,
        CancellationToken cancellationToken
    ) => CopyAsync(entry, Stream.Null, budget, cancellationToken);

    private static async Task CopyAsync(
        ZipArchiveEntry entry,
        Stream destination,
        UnpackBudget budget,
        CancellationToken cancellationToken
    )
    {
        var buffer = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            await using var source = await entry.OpenAsync(cancellationToken);
            long read = 0;
            int count;
            while ((count = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                read += count;
                budget.Used += count;
                if (read > ArchiveRules.EntryMaxBytes)
                    throw new ArchiveGuardException(ArchiveProblem.EntryTooLarge);
                if (budget.Used > ArchiveRules.TotalMaxBytes)
                    throw new ArchiveGuardException(ArchiveProblem.TooMuchData);
                if (
                    read > ArchiveRules.RatioFloorBytes
                    && read > ArchiveRules.CompressionRatioMax * Math.Max(1, entry.CompressedLength)
                )
                    throw new ArchiveGuardException(ArchiveProblem.TooCompressed);
                await destination.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            }
        }
        catch (Exception damaged) when (damaged is InvalidDataException or NotSupportedException)
        {
            throw new ArchiveGuardException(ArchiveProblem.NotAZip);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
