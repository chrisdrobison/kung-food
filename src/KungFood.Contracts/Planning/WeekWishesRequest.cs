namespace KungFood.Contracts;

/// <summary>A member's wishes for a week in their own words.</summary>
/// <param name="Days">The days a proposal will be asked for, <c>yyyy-MM-dd</c>: at least one, each a different day of the week. Wishes about other days are not understood.</param>
/// <param name="Text">What the member would like, 1 to 500 characters.</param>
public sealed record WeekWishesRequest(IReadOnlyList<DateOnly> Days, string Text);
