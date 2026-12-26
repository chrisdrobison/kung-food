using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Interactors.Recipes;

/// <summary>Checks the yield, times, notes and tags of a create or an update and puts them on the recipe.</summary>
internal static class RecipeFactsBuilder
{
    public static Result<Recipe> Apply(Recipe recipe, RecipeFactsInput? facts)
    {
        if (facts is null)
            return Result.Ok(recipe);

        var yield = BuildYield(facts.Yield);
        if (yield.IsFailed)
            return yield.ToResult<Recipe>();
        foreach (
            var (field, minutes) in new[]
            {
                ("prepMinutes", facts.PrepMinutes),
                ("cookMinutes", facts.CookMinutes),
                ("totalMinutes", facts.TotalMinutes),
            }
        )
            if (minutes is not (null or >= 1 and <= RecipeRules.MinutesMax))
                return Result.Fail<Recipe>(
                    new RecipeInvalid(
                        field,
                        $"must be a whole number of minutes from 1 to {RecipeRules.MinutesMax}"
                    )
                );

        var notes = RecipeRules.CleanNotes(facts.Notes);
        if (notes.Count > RecipeRules.NotesMax)
            return Result.Fail<Recipe>(
                new RecipeInvalid("notes", $"has more than {RecipeRules.NotesMax} notes")
            );
        for (var i = 0; i < notes.Count; i++)
            if (notes[i].Length > RecipeRules.NoteTextMaxLength)
                return Result.Fail<Recipe>(
                    new RecipeInvalid(
                        $"notes[{i}]",
                        $"is over {RecipeRules.NoteTextMaxLength} characters"
                    )
                );

        var tags = BuildTags(facts.Tags);
        if (tags.IsFailed)
            return tags.ToResult<Recipe>();

        return Result.Ok(
            recipe with
            {
                Yield = yield.Value,
                PrepMinutes = facts.PrepMinutes,
                CookMinutes = facts.CookMinutes,
                TotalMinutes = facts.TotalMinutes,
                Notes = notes,
                Tags = tags.Value,
            }
        );
    }

    /// <summary>The typed tags cleaned, in order, or the first that is not valid.</summary>
    public static Result<IReadOnlyList<string>> BuildTags(IReadOnlyList<string?>? typed)
    {
        var tags = RecipeTags.CleanAll(typed);
        return RecipeTags.FindFirstFault(tags) is { } fault
            ? Result.Fail<IReadOnlyList<string>>(
                new RecipeTagInvalid(fault.Index is { } at ? $"tags[{at}]" : "tags", fault.Problem)
            )
            : Result.Ok(tags);
    }

    private static Result<RecipeYield?> BuildYield(YieldInput? draft)
    {
        if (draft is null)
            return Result.Ok<RecipeYield?>(null);

        var unit = RecipeRules.CleanOptional(draft.Unit);
        if (unit?.Length > RecipeRules.YieldUnitMaxLength)
            return Fail("yield.unit", $"is over {RecipeRules.YieldUnitMaxLength} characters");

        var amount = BuildAmount(draft.Numerator, draft.Denominator, "yield.amount");
        if (amount.IsFailed)
            return amount.ToResult<RecipeYield?>();
        var to = BuildAmount(draft.NumeratorTo, draft.DenominatorTo, "yield.amountTo");
        if (to.IsFailed)
            return to.ToResult<RecipeYield?>();

        if (to.Value is not null && amount.Value is null)
            return Fail("yield.amountTo", "needs an amount to range from");
        if (to.Value is { } high && high <= amount.Value)
            return Fail("yield.amountTo", "is not above the amount it ranges from");
        return amount.Value is null && unit is null
            ? Result.Ok<RecipeYield?>(null)
            : Result.Ok<RecipeYield?>(new RecipeYield(amount.Value, to.Value, unit));

        static Result<RecipeYield?> Fail(string field, string reason) =>
            Result.Fail<RecipeYield?>(new RecipeInvalid(field, reason));
    }

    private static Result<Rational?> BuildAmount(long? numerator, long? denominator, string field)
    {
        if (numerator is null && denominator is null)
            return Result.Ok<Rational?>(null);
        if (numerator is not > 0 || denominator is not > 0)
            return Result.Fail<Rational?>(
                new RecipeInvalid(field, "needs a numerator and a denominator above 0")
            );

        var value = new Rational(numerator.Value, denominator.Value);
        return value > RecipeRules.YieldAmountMax
            ? Result.Fail<Rational?>(
                new RecipeInvalid(field, $"is above {RecipeRules.YieldAmountMax}")
            )
            : Result.Ok<Rational?>(value);
    }
}
