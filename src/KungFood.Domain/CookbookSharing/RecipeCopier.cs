using KungFood.Domain.Recipes;

namespace KungFood.Domain.CookbookSharing;

/// <summary>The recipe a household saves from one it can read: what <see cref="SharedRecipe"/> shows, made new.</summary>
public static class RecipeCopier
{
    public static Recipe CopyRecipe(
        Recipe original,
        Guid id,
        string householdName,
        Guid cookbookId,
        DateTimeOffset now
    )
    {
        var shared = SharedRecipe.HidePrivateParts(original);
        var lineIds = shared
            .IngredientGroups.SelectMany(g => g.Lines)
            .ToDictionary(l => l.Id, _ => Guid.CreateVersion7());

        return shared with
        {
            Id = id,
            CreatedAt = now,
            UpdatedAt = now,
            Version = 1,
            Photo = null,
            FoodConflicts = null,
            CopiedFrom = new CopiedFrom(
                householdName,
                cookbookId,
                original.Id,
                original.Version,
                now
            ),
            IngredientGroups =
            [
                .. shared.IngredientGroups.Select(g =>
                    g with
                    {
                        Id = Guid.CreateVersion7(),
                        Lines =
                        [
                            .. g.Lines.Select(l =>
                                l with
                                {
                                    Id = lineIds[l.Id],
                                    SubRecipeId = null,
                                    SubRecipeTitle = null,
                                    SubRecipeYield = null,
                                }
                            ),
                        ],
                    }
                ),
            ],
            StepGroups =
            [
                .. shared.StepGroups.Select(g =>
                    g with
                    {
                        Id = Guid.CreateVersion7(),
                        Steps =
                        [
                            .. g.Steps.Select(s =>
                                s with
                                {
                                    Id = Guid.CreateVersion7(),
                                    Links =
                                    [
                                        .. s.Links.Select(l =>
                                            l with
                                            {
                                                LineId = lineIds[l.LineId],
                                            }
                                        ),
                                    ],
                                }
                            ),
                        ],
                    }
                ),
            ],
        };
    }
}
