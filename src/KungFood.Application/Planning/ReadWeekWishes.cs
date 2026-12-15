using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>
/// Reads a member's free-text wishes for the week that starts on <paramref name="Monday"/>, to be proposed for <paramref name="Days"/>,
/// into preferences and night limits the member sees before anything applies. A model reads the text; nothing is kept.
/// </summary>
public sealed record ReadWeekWishes(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<DateOnly> Days,
    string Text
) : IHouseholdScoped;
