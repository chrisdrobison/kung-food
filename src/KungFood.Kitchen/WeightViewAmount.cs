namespace KungFood.Kitchen;

/// <summary>A line's amount in the weight view. <paramref name="IsEstimate"/> is true for a weight taken from USDA's average weights, which the text marks with a leading "~".</summary>
public sealed record WeightViewAmount(DisplayedQuantity Shown, bool IsEstimate)
{
    public string Text => IsEstimate ? $"~{Shown.Text}" : Shown.Text;
}
