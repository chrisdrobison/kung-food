namespace KungFood.Interactors.Archives;

/// <summary>How many bytes have been unpacked from one archive so far in one pass.</summary>
internal sealed class UnpackBudget
{
    public long Used { get; set; }
}
