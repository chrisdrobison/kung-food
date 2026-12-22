using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

/// <summary>Saves and edits the history tests share.</summary>
internal static class RecipeHistoryScenes
{
    public static async Task<Recipe> CreatePancakes(UseCaseSystem app, Caller caller) =>
        (
            await app.Send<Result<Recipe>>(
                new CreateRecipe(
                    caller,
                    "Pancakes",
                    [
                        new IngredientGroupInput(
                            "Batter",
                            [
                                new IngredientLineInput("2 cups flour", 2, 1, "cup", "flour", null),
                                new IngredientLineInput("2 eggs", 2, 1, null, "egg", null),
                            ]
                        ),
                        new IngredientGroupInput(
                            "Topping",
                            [new("syrup", null, null, null, null, null)]
                        ),
                    ],
                    [new StepGroupInput(null, [new("Whisk."), new("Fry.")])]
                )
            )
        ).Value;

    /// <summary>Saves the recipe with the same structure, a new title and the given ingredient groups.</summary>
    public static Task<Result<Recipe>> Save(
        UseCaseSystem app,
        Caller caller,
        Recipe current,
        string title,
        IReadOnlyList<IngredientGroupInput>? ingredients = null,
        IReadOnlyList<StepGroupInput>? steps = null
    ) =>
        app.Send<Result<Recipe>>(
            new UpdateRecipe(
                caller,
                current.Id,
                current.Version,
                title,
                ingredients ?? [.. current.IngredientGroups.Select(ToDraft)],
                steps ?? [.. current.StepGroups.Select(ToDraft)]
            )
        );

    public static IngredientGroupInput ToDraft(IngredientGroup group) =>
        new(group.Name, [.. group.Lines.Select(ToDraft)], group.Id);

    public static StepGroupInput ToDraft(StepGroup group) =>
        new(
            group.Name,
            [
                .. group.Steps.Select(s => new StepInput(
                    s.Text,
                    s.Id,
                    [.. s.Links.Select(l => new StepLinkInput(l.LineId, null, l.Start, l.Length))]
                )),
            ],
            group.Id
        );

    public static IngredientLineInput ToDraft(IngredientLine line) =>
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

    public static IngredientLineInput WithAmount(
        IngredientLine line,
        long numerator,
        long denominator
    ) =>
        ToDraft(line) with
        {
            Text = $"{numerator}/{denominator} {line.Food}",
            Numerator = numerator,
            Denominator = denominator,
        };

    /// <summary>Makes the second caller a member of the first caller's household.</summary>
    public static async Task<Caller> JoinAsync(UseCaseSystem app, Caller owner, Caller newcomer)
    {
        var issued = (await app.Send<Result<IssuedInvitation>>(new CreateInvitation(owner))).Value;
        await app.Send<Result<Household>>(new AcceptInvitation(newcomer.AccountId, issued.Token));
        return (
            await app.Send<Result<Caller>>(new ResolveCaller(newcomer.AccountId, owner.HouseholdId))
        ).Value;
    }
}
