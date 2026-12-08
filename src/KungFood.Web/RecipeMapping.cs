using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Kitchen;

namespace KungFood.Web;

internal static class RecipeMapping
{
    public static RecipeDetail ToDetail(this Domain.Recipes.Recipe recipe) =>
        new(
            recipe.Id,
            recipe.Title,
            recipe.CreatedAt,
            recipe.UpdatedAt,
            recipe.Version,
            [
                .. recipe.IngredientGroups.Select(g => new IngredientGroupDetail(
                    g.Id,
                    g.Name,
                    [.. g.Lines.Select(ToDetail)]
                )),
            ],
            [
                .. recipe.StepGroups.Select(g => new StepGroupDetail(
                    g.Id,
                    g.Name,
                    [.. g.Steps.Select(s => new StepDetail(s.Id, s.Text))]
                )),
            ]
        );

    public static RecipeListItem ToListItem(this Domain.Recipes.RecipeListing listing) =>
        new(listing.Id, listing.Title, listing.CreatedAt);

    public static CreateRecipe ToCommand(this NewRecipe request, Domain.Households.Caller caller) =>
        new(
            caller,
            request.Title,
            [
                .. (request.IngredientGroups ?? []).Select(g => new IngredientGroupDraft(
                    g.Name,
                    [.. (g.Lines ?? []).Select(ToDraft)]
                )),
            ],
            [
                .. (request.StepGroups ?? []).Select(g => new StepGroupDraft(
                    g.Name,
                    [.. (g.Steps ?? []).Select(s => new StepDraft(s))]
                )),
            ]
        );

    public static UpdateRecipe ToCommand(
        this UpdatedRecipe request,
        Domain.Households.Caller caller,
        Guid recipeId
    ) =>
        new(
            caller,
            recipeId,
            request.Version,
            request.Title,
            [
                .. (request.IngredientGroups ?? []).Select(g => new IngredientGroupDraft(
                    g.Name,
                    [.. (g.Lines ?? []).Select(ToDraft)],
                    g.Id
                )),
            ],
            [
                .. (request.StepGroups ?? []).Select(g => new StepGroupDraft(
                    g.Name,
                    [.. (g.Steps ?? []).Select(s => new StepDraft(s.Text, s.Id))],
                    g.Id
                )),
            ]
        );

    internal static IngredientLineDetail ToDetail(this Domain.Recipes.IngredientLine line) =>
        new(
            line.Id,
            line.Text,
            line.Quantity is { } quantity
                ? new Fraction((long)quantity.Lo.Numerator, (long)quantity.Lo.Denominator)
                : null,
            line.Quantity?.Unit?.Code,
            line.Food,
            line.Note,
            line.Quantity is { Kind: QuantityKind.Range, Hi: { } hi }
                ? new Fraction((long)hi.Numerator, (long)hi.Denominator)
                : null
        );

    private static IngredientLineDraft ToDraft(NewIngredientLine line) =>
        new(
            line.Text,
            line.Quantity?.Numerator,
            line.Quantity?.Denominator,
            line.Unit,
            line.Food,
            line.Note,
            line.QuantityTo?.Numerator,
            line.QuantityTo?.Denominator
        );

    private static IngredientLineDraft ToDraft(UpdatedIngredientLine line) =>
        new(
            line.Text,
            line.Quantity?.Numerator,
            line.Quantity?.Denominator,
            line.Unit,
            line.Food,
            line.Note,
            line.QuantityTo?.Numerator,
            line.QuantityTo?.Denominator,
            line.Id
        );
}
