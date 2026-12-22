using KungFood.Domain.Recipes;
using KungFood.Domain.Text;
using KungFood.Repositories;

namespace KungFood.Interactors.Archives;

/// <summary>
/// The recipes a household has, as far as telling whether a recipe is already here goes: same title by <see cref="TextKey"/>, and then the same
/// content by <see cref="RecipeContentKey"/>. Only recipes with a matching title are loaded, once each; recipes added meanwhile are remembered.
/// </summary>
internal sealed class DuplicateRecipeFinder(Guid householdId, IRecipeRepository recipes)
{
    private readonly Dictionary<string, List<(Guid Id, string? Key)>> _byTitle = new(
        StringComparer.Ordinal
    );
    private bool _loaded;

    public async Task<Guid?> FindSameAsync(Recipe recipe, CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
        var key = RecipeContentKey.Compute(recipe);
        if (!_byTitle.TryGetValue(TextKey.BuildTextKey(recipe.Title), out var candidates))
            return null;

        for (var i = 0; i < candidates.Count; i++)
        {
            var (id, known) = candidates[i];
            if (known is null)
            {
                if (await recipes.FindAsync(householdId, id, cancellationToken) is not { } held)
                    continue;
                known = RecipeContentKey.Compute(held);
                candidates[i] = (id, known);
            }
            if (known == key)
                return id;
        }
        return null;
    }

    public void Remember(Recipe added)
    {
        var title = TextKey.BuildTextKey(added.Title);
        if (!_byTitle.TryGetValue(title, out var candidates))
            _byTitle[title] = candidates = [];
        candidates.Add((added.Id, RecipeContentKey.Compute(added)));
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        if (_loaded)
            return;

        foreach (
            var listing in await recipes.ListAsync(
                householdId,
                cancellationToken: cancellationToken
            )
        )
        {
            var title = TextKey.BuildTextKey(listing.Title);
            if (!_byTitle.TryGetValue(title, out var candidates))
                _byTitle[title] = candidates = [];
            candidates.Add((listing.Id, null));
        }
        _loaded = true;
    }
}
