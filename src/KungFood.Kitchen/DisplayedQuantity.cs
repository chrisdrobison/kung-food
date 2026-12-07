namespace KungFood.Kitchen;

/// <param name="Low">The amount, or the low end of a range. Null for to-taste.</param>
/// <param name="High">The high end of a range only.</param>
public sealed record DisplayedQuantity(QuantityKind Kind, DisplayAmount? Low, DisplayAmount? High)
{
    public string Text => Render(null);

    /// <summary>The text, with the noun after a count. The noun agrees with the displayed amount: singular up to and including 1 (but not 0), plural otherwise.</summary>
    public string Render(CountNames? names) => DisplayText.Render(this, names);
}
