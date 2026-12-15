namespace KungFood.Domain.Pantry;

/// <summary>How much of a food the household has in a place: enough, running low, or none.</summary>
public enum StockState
{
    Have,
    Low,
    Out,
}
