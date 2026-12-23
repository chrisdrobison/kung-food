using KungFood.SampleData.Api;
using KungFood.SampleData.Model;

namespace KungFood.SampleData.Filling;

/// <summary>A sample household that is signed in, with the ids of its recipes by data key.</summary>
public sealed class Account(
    ApiClient api,
    HouseholdData data,
    Guid householdId,
    string householdName
)
{
    private readonly Dictionary<string, Guid> _recipes = [];

    public ApiClient Api { get; } = api;

    public HouseholdData Data { get; } = data;

    public Guid HouseholdId { get; } = householdId;

    public string HouseholdName { get; } = householdName;

    public string BuildPath(string rest) => $"/api/households/{HouseholdId}/{rest}";

    public void KeepRecipeId(string key, Guid id) => _recipes[key] = id;

    public Guid FindRecipeId(string key) =>
        _recipes.TryGetValue(key, out var id)
            ? id
            : throw new SampleDataException(
                $"{HouseholdName} has no recipe with the key \"{key}\"."
            );
}
