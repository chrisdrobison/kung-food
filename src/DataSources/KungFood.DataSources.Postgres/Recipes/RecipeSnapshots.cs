using System.Numerics;
using System.Text.Json;
using KungFood.Kitchen;

namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>Writes a recipe's content as the JSON kept with a version and reads it back exactly.</summary>
internal static class RecipeSnapshots
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static RecipeVersion ToVersion(
        this Domain.Recipes.Recipe recipe,
        Guid householdId,
        Domain.Recipes.RecipeSavedBy savedBy
    ) =>
        new()
        {
            HouseholdId = householdId,
            RecipeId = recipe.Id,
            Version = recipe.Version,
            SavedBy = savedBy.AccountId,
            SavedByHouseholdId = savedBy.OtherHouseholdId,
            TagsOnly = savedBy.TagsOnly,
            SavedAt = recipe.UpdatedAt,
            Snapshot = JsonSerializer.Serialize(ToSnapshot(recipe), Options),
        };

    public static Domain.Recipes.Recipe ToRecipe(this RecipeVersion version)
    {
        var snapshot = JsonSerializer.Deserialize<RecipeSnapshot>(version.Snapshot, Options)
            ?? throw new InvalidOperationException("A stored recipe snapshot is empty.");
        return new(
            version.RecipeId,
            snapshot.Title,
            [
                .. snapshot.IngredientGroups.Select(g => new Domain.Recipes.IngredientGroup(
                    g.Id,
                    g.Name,
                    [.. g.Lines.Select(ToLine)]
                )),
            ],
            [
                .. snapshot.StepGroups.Select(g => new Domain.Recipes.StepGroup(
                    g.Id,
                    g.Name,
                    [
                        .. g.Steps.Select(s => new Domain.Recipes.Step(
                            s.Id,
                            s.Text,
                            [
                                .. (s.Links ?? []).Select(l => new Domain.Recipes.IngredientLink(
                                    l.LineId,
                                    l.Start,
                                    l.Length
                                )),
                            ]
                        )),
                    ]
                )),
            ],
            snapshot.CreatedAt,
            version.SavedAt,
            version.Version
        )
        {
            Yield = snapshot.Yield is { } yield ? ToYield(yield) : null,
            PrepMinutes = snapshot.PrepMinutes,
            CookMinutes = snapshot.CookMinutes,
            TotalMinutes = snapshot.TotalMinutes,
            Notes = [.. snapshot.Notes ?? []],
            Tags = [.. snapshot.Tags ?? []],
        };
    }

    private static Domain.Recipes.RecipeYield ToYield(YieldSnapshot yield) =>
        new(
            ParseFraction(yield.Numerator, yield.Denominator),
            ParseFraction(yield.NumeratorTo, yield.DenominatorTo),
            yield.Unit
        );

    private static Rational? ParseFraction(string? numerator, string? denominator) =>
        numerator is not null && denominator is not null
            ? new Rational(BigInteger.Parse(numerator), BigInteger.Parse(denominator))
            : null;

    private static YieldSnapshot? ToSnapshot(Domain.Recipes.RecipeYield? yield) =>
        yield is null
            ? null
            : new(
                yield.Amount?.Numerator.ToString(),
                yield.Amount?.Denominator.ToString(),
                yield.AmountTo?.Numerator.ToString(),
                yield.AmountTo?.Denominator.ToString(),
                yield.Unit
            );

    private static RecipeSnapshot ToSnapshot(Domain.Recipes.Recipe recipe) =>
        new(
            recipe.Title,
            recipe.CreatedAt,
            [
                .. recipe.IngredientGroups.Select(g => new IngredientGroupSnapshot(
                    g.Id,
                    g.Name,
                    [.. g.Lines.Select(ToSnapshot)]
                )),
            ],
            [
                .. recipe.StepGroups.Select(g => new StepGroupSnapshot(
                    g.Id,
                    g.Name,
                    [
                        .. g.Steps.Select(s => new StepSnapshot(
                            s.Id,
                            s.Text,
                            [
                                .. s.Links.Select(l => new StepLinkSnapshot(
                                    l.LineId,
                                    l.Start,
                                    l.Length
                                )),
                            ]
                        )),
                    ]
                )),
            ],
            ToSnapshot(recipe.Yield),
            recipe.PrepMinutes,
            recipe.CookMinutes,
            recipe.TotalMinutes,
            [.. recipe.Notes],
            [.. recipe.Tags]
        );

    private static IngredientLineSnapshot ToSnapshot(Domain.Recipes.IngredientLine line)
    {
        if (line.Quantity is { Kind: not (QuantityKind.Exact or QuantityKind.Range) })
            throw new InvalidOperationException("Only exact amounts and ranges are stored.");

        return new(
            line.Id,
            line.Text,
            line.Quantity?.Lo.Numerator.ToString(),
            line.Quantity?.Lo.Denominator.ToString(),
            line.Quantity?.Hi?.Numerator.ToString(),
            line.Quantity?.Hi?.Denominator.ToString(),
            line.Quantity?.Unit?.Code,
            line.Food,
            line.Note,
            line.SubRecipeId
        );
    }

    private static Domain.Recipes.IngredientLine ToLine(IngredientLineSnapshot line)
    {
        Quantity? quantity = null;
        if (line.Numerator is not null && line.Denominator is not null)
        {
            var unit = line.Unit is null ? null : Unit.Find(line.Unit);
            var lo = new Rational(
                BigInteger.Parse(line.Numerator),
                BigInteger.Parse(line.Denominator)
            );
            quantity =
                line.NumeratorTo is not null && line.DenominatorTo is not null
                    ? Quantity.Range(
                        lo,
                        new Rational(
                            BigInteger.Parse(line.NumeratorTo),
                            BigInteger.Parse(line.DenominatorTo)
                        ),
                        unit
                    )
                    : Quantity.Exact(lo, unit);
        }
        return new(line.Id, line.Text, quantity, line.Food, line.Note)
        {
            SubRecipeId = line.SubRecipeId,
        };
    }
}
