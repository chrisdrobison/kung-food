using System.Buffers.Binary;

namespace KungFood.Domain.Planning;

/// <summary>
/// What equal points are broken by: FNV-1a 64 over the week's Monday (its day number, 4 bytes, little-endian) then the recipe id
/// (16 bytes in the order of its text), smaller first. Fixed arithmetic, so the same on every machine and in every process.
/// </summary>
public static class WeekTieBreak
{
    private const ulong Offset = 14695981039346656037;
    private const ulong Prime = 1099511628211;

    public static ulong ComputeKey(Guid recipeId, DateOnly monday)
    {
        Span<byte> bytes = stackalloc byte[20];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, monday.DayNumber);
        recipeId.TryWriteBytes(bytes[4..], bigEndian: true, out _);
        var hash = Offset;
        foreach (var b in bytes)
            hash = (hash ^ b) * Prime;
        return hash;
    }
}
