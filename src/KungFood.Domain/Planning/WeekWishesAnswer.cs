namespace KungFood.Domain.Planning;

/// <summary>What a model made of a member's wishes: the ones it could place, and the parts of the text it could not, quoted.</summary>
public sealed record WeekWishesAnswer(
    IReadOnlyList<WishItem> Items,
    IReadOnlyList<string> NotUnderstood
);
