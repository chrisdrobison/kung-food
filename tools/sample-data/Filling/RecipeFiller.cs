using KungFood.Contracts;
using KungFood.SampleData.Model;

namespace KungFood.SampleData.Filling;

/// <summary>Adds the recipes a household does not have yet, and the photos they lack.</summary>
public static class RecipeFiller
{
    public static async Task<List<Guid>> FillRecipesAsync(
        Account account,
        SampleSet sample,
        Tally tally
    )
    {
        var existing = await account.Api.GetAsync<List<RecipeListItem>>(
            account.BuildPath("recipes"),
            "The recipes"
        );
        var photographed = new List<Guid>();
        foreach (var recipe in sample.Recipes.Where(r => r.Household == account.Data.Key))
        {
            var found = existing.FirstOrDefault(r =>
                r.Title.Equals(recipe.Title, StringComparison.OrdinalIgnoreCase)
            );
            Guid id;
            if (found is null)
            {
                var created = await account.Api.PostAsync<RecipeDetail>(
                    account.BuildPath("recipes"),
                    RecipeRequestBuilder.BuildRequest(recipe),
                    $"Recipe {recipe.Title}"
                );
                id = created.Id;
                tally.CountAdded();
            }
            else
            {
                id = found.Id;
                tally.CountKept();
            }
            account.KeepRecipeId(recipe.Key, id);

            if (recipe.Photo is { } photo && found?.Photo is null)
            {
                await account.Api.PutFileAsync(
                    account.BuildPath($"recipes/{id}/photo"),
                    Path.Combine(sample.PhotoFolder, photo),
                    "image/jpeg",
                    $"Photo of {recipe.Title}"
                );
                photographed.Add(id);
            }
        }
        return photographed;
    }
}
