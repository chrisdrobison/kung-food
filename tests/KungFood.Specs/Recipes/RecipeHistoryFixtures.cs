using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;

namespace KungFood.Specs.Recipes;

// Saves and edits shared by the history specs.
internal static class RecipeHistoryFixtures
{
    public static async Task<Recipe> CreatePancakes(SpecSystem system, Caller caller) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    caller,
                    "Pancakes",
                    [
                        new IngredientGroupDraft(
                            "Batter",
                            [
                                new IngredientLineDraft("2 cups flour", 2, 1, "cup", "flour", null),
                                new IngredientLineDraft("2 eggs", 2, 1, null, "egg", null),
                            ]
                        ),
                        new IngredientGroupDraft(
                            "Topping",
                            [new("syrup", null, null, null, null, null)]
                        ),
                    ],
                    [new StepGroupDraft(null, [new("Whisk."), new("Fry.")])]
                )
            )
        ).Value;

    /// <summary>Saves the recipe with the same structure, a new title and the given ingredient groups.</summary>
    public static Task<Result<Recipe>> Save(
        SpecSystem system,
        Caller caller,
        Recipe current,
        string title,
        IReadOnlyList<IngredientGroupDraft>? ingredients = null,
        IReadOnlyList<StepGroupDraft>? steps = null
    ) =>
        system.Send<Result<Recipe>>(
            new UpdateRecipe(
                caller,
                current.Id,
                current.Version,
                title,
                ingredients ?? [.. current.IngredientGroups.Select(Keep)],
                steps ?? [.. current.StepGroups.Select(Keep)]
            )
        );

    public static IngredientGroupDraft Keep(IngredientGroup group) =>
        new(group.Name, [.. group.Lines.Select(Keep)], group.Id);

    public static StepGroupDraft Keep(StepGroup group) =>
        new(
            group.Name,
            [
                .. group.Steps.Select(s => new StepDraft(
                    s.Text,
                    s.Id,
                    [.. s.Links.Select(l => new StepLinkDraft(l.LineId, null, l.Start, l.Length))]
                )),
            ],
            group.Id
        );

    public static IngredientLineDraft Keep(IngredientLine line) =>
        new(
            line.Text,
            (long?)line.Quantity?.Lo.Numerator,
            (long?)line.Quantity?.Lo.Denominator,
            line.Quantity?.Unit?.Code,
            line.Food,
            line.Note,
            (long?)line.Quantity?.Hi?.Numerator,
            (long?)line.Quantity?.Hi?.Denominator,
            line.Id
        );

    public static IngredientLineDraft WithAmount(
        IngredientLine line,
        long numerator,
        long denominator
    ) =>
        Keep(line) with
        {
            Text = $"{numerator}/{denominator} {line.Food}",
            Numerator = numerator,
            Denominator = denominator,
        };

    public static async Task<SignedUpAccount> JoinAsync(
        SpecSystem system,
        SignedUpAccount owner,
        SignedUpAccount newcomer
    )
    {
        var issued = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(owner.Caller))
        ).Value;
        await system.Send<Result<Household>>(
            new AcceptInvitation(newcomer.AccountId, issued.Token)
        );
        var caller = await system.Send<Result<Caller>>(
            new ResolveCaller(newcomer.AccountId, owner.Caller.HouseholdId)
        );
        return newcomer with { Caller = caller.Value };
    }
}
