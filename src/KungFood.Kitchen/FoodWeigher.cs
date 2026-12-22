namespace KungFood.Kitchen;

/// <summary>Turns the amount of a known food into grams, exactly, from the food's portions. Null when no portion fits (ADR 0046).</summary>
/// <remarks>
/// The rules, in order. (1) An amount in a weight unit is converted to grams and needs no portion. (2) An amount in a volume unit
/// picks among the food's volume portions: the preparation the line names first and that a portion has, else the portions with no
/// preparation, else (the line names none, and every portion has the same one) that one; then the portion in the line's own unit,
/// else the largest measure; the amount is converted to that unit by the exact volume ratio. (3) A count picks the portion the line's
/// piece word names, else its size word, else the food's own default for an unsized count (<c>unsizedCount</c>, such as <c>large</c> for an egg) when it has a portion for it, else <c>medium</c>, else the food's only count portion. (4) A range gives a range, and
/// to taste, no amount or an unknown unit gives no weight.
/// </remarks>
public static class FoodWeigher
{
    public static FoodWeight? Weigh(
        Quantity? quantity,
        string? lineText,
        IReadOnlyList<WeightPortion> portions,
        string? unsizedCount = null
    )
    {
        if (quantity is null || quantity.Kind == QuantityKind.ToTaste)
            return null;

        return quantity.Dimension switch
        {
            Dimension.Mass => WeighStated(quantity),
            Dimension.Volume => WeighByVolume(quantity, LineReader.Read(lineText), portions),
            Dimension.Count => WeighByCount(
                quantity,
                LineReader.Read(lineText),
                portions,
                unsizedCount
            ),
            _ => null,
        };
    }

    private static FoodWeight WeighStated(Quantity quantity)
    {
        var grams = quantity.ConvertTo(Unit.Gram);
        return new FoodWeight(grams.Lo, grams.Hi, false);
    }

    private static FoodWeight? WeighByVolume(
        Quantity quantity,
        LineReading reading,
        IReadOnlyList<WeightPortion> portions
    )
    {
        var volume = SelectUsable(portions)
            .Where(p => PortionMeasures.IsVolume(p.Measure))
            .ToList();
        var candidates = ListVolumeCandidates(volume, reading.Preparations);
        if (candidates.Count == 0)
            return null;

        var own = candidates.FirstOrDefault(p => p.Measure == quantity.Unit!.Code);
        var portion = own ?? candidates.MaxBy(p => PortionMeasures.FindUnit(p.Measure)!.ToBase)!;
        var amount = quantity.ConvertTo(PortionMeasures.FindUnit(portion.Measure)!);
        return ScaleWeight(amount, portion);
    }

    private static List<WeightPortion> ListVolumeCandidates(
        List<WeightPortion> volume,
        IReadOnlyList<string> named
    )
    {
        foreach (var preparation in named)
        {
            var prepared = volume.Where(p => p.Preparation == preparation).ToList();
            if (prepared.Count > 0)
                return prepared;
        }

        var plain = volume.Where(p => p.Preparation is null).ToList();
        if (plain.Count > 0)
            return plain;

        var preparations = volume.Select(p => p.Preparation).Distinct().ToList();
        return named.Count == 0 && preparations.Count == 1 ? volume : [];
    }

    private static FoodWeight? WeighByCount(
        Quantity quantity,
        LineReading reading,
        IReadOnlyList<WeightPortion> portions,
        string? unsizedCount
    )
    {
        var counts = SelectUsable(portions).Where(p => PortionMeasures.IsCount(p.Measure)).ToList();
        var named = reading.Piece ?? reading.Size;
        var portion = named is not null
            ? counts.FirstOrDefault(p => p.Measure == named)
            : counts.FirstOrDefault(p => p.Measure == unsizedCount)
                ?? counts.FirstOrDefault(p => p.Measure == "medium")
                ?? (counts.Count == 1 ? counts[0] : null);
        return portion is null ? null : ScaleWeight(quantity, portion);
    }

    private static FoodWeight ScaleWeight(Quantity amount, WeightPortion portion)
    {
        var perOne = portion.GramsPerOne;
        return new FoodWeight(
            amount.Lo * perOne,
            amount.Hi is { } hi ? hi * perOne : null,
            true,
            new WeightBasis(portion.Measure, portion.Preparation, perOne),
            portion.Source
        );
    }

    private static IEnumerable<WeightPortion> SelectUsable(IReadOnlyList<WeightPortion> portions) =>
        portions.Where(p => p.Amount.Sign > 0 && p.Grams.Sign > 0);
}
