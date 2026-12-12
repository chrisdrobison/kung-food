namespace KungFood.Application.Recipes;

/// <summary>The access token an assistant saved a recipe through, by its id and the name it had at that moment.</summary>
public sealed record AssistantSource(Guid TokenId, string TokenName);
