namespace KungFood.Domain.Planning;

public enum WishContradictionKind
{
    /// <summary>Two different kinds of meal asked for the same day.</summary>
    SameDay,

    /// <summary>The same food to use and to avoid.</summary>
    FoodBoth,

    /// <summary>The minimums of the kinds add up to more nights than the week has.</summary>
    TooManyNights,

    /// <summary>A minimum of a kind above a maximum of the same kind.</summary>
    MinAboveMax,
}
