namespace KungFood.Contracts;

/// <summary>The suggested tags a member accepted, whole or in part.</summary>
/// <param name="Tags">Each tag with the recipes to put it on. It goes after a recipe's own tags, in this order.</param>
public sealed record AcceptedCookbookTags(IReadOnlyList<AcceptedCookbookTag>? Tags);
