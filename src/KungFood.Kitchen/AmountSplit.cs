namespace KungFood.Kitchen;

/// <summary>An ingredient line cut after its amount. <paramref name="Spaced"/> says whether a space stood between the two.</summary>
public sealed record AmountSplit(string? Amount, string Rest, bool Spaced = false);
