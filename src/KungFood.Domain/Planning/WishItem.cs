namespace KungFood.Domain.Planning;

/// <summary>
/// One wish as a model read it, in one flat shape. <paramref name="Kind"/> is <c>nights</c>, <c>day</c>, <c>use-food</c>, <c>avoid-food</c>
/// or <c>night-minutes</c>; the other fields are null unless the kind uses them. <paramref name="Source"/> is the words of the wish it came from.
/// </summary>
public sealed record WishItem(
    string Kind,
    string Source,
    string? Tag,
    string? Group,
    bool? Meatless,
    int? Min,
    int? Max,
    string? Day,
    string? Food,
    int? Minutes
);
