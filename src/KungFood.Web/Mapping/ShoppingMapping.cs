using KungFood.Application.Shopping;
using KungFood.Contracts;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;

namespace KungFood.Web.Mapping;

internal static class ShoppingMapping
{
    public static ShoppingListDetail ToDetail(this ShoppingListView view) =>
        new(
            [
                .. view.Aisles.Select(a => new ShoppingAisleDetail(
                    [.. a.Items.Select(ToDetail)],
                    a.Aisle?.ToString()
                )),
            ],
            view.Version
        );

    public static AddRecipeToShoppingList ToCommand(
        this AddRecipeToShoppingListRequest request,
        Domain.Households.Caller caller,
        Guid recipeId
    ) =>
        new(
            caller,
            recipeId,
            request.Scale?.Numerator,
            request.Scale?.Denominator,
            [.. request.LeftOut ?? []]
        );

    private static ShoppingItemDetail ToDetail(ShoppingItemView view) =>
        new(
            view.Item.Id,
            view.Item.Text,
            view.Item.Checked,
            ToDetail(view.Amount),
            [.. view.Item.Contributions.Select(ToDetail)],
            view.Item.FoodId
        );

    // An amount too large for a fraction of 64-bit parts is left out rather than shown wrong.
    private static ShoppingAmountDetail ToDetail(ShoppingAmount amount)
    {
        var parts = amount.Parts.Select(Part).ToList();
        return parts.Any(p => p is null)
            ? new ShoppingAmountDetail([], false)
            : new ShoppingAmountDetail(
                [.. parts.Select(p => p!)],
                amount.Estimate,
                amount.Estimate ? "usda" : null
            );
    }

    private static ShoppingAmountPartDetail? Part(Quantity quantity) =>
        TryFraction(quantity.Lo) is { } lo
        && (quantity.Hi is null || TryFraction(quantity.Hi.Value) is not null)
            ? new ShoppingAmountPartDetail(
                lo,
                quantity.Hi is { } hi ? TryFraction(hi) : null,
                quantity.Unit?.Code
            )
            : null;

    private static ShoppingContributionDetail ToDetail(ShoppingContribution contribution)
    {
        var quantity = contribution.Quantity is { } stated ? Part(stated) : null;
        return new ShoppingContributionDetail(
            contribution.Id,
            contribution.LineText,
            TryFraction(contribution.Scale) ?? new Fraction(1, 1),
            contribution.RecipeId,
            contribution.RecipeTitle,
            quantity?.Quantity,
            quantity?.QuantityTo,
            quantity?.Unit
        );
    }

    private static Fraction? TryFraction(Rational amount) =>
        amount.Numerator <= long.MaxValue && amount.Denominator <= long.MaxValue
            ? new Fraction((long)amount.Numerator, (long)amount.Denominator)
            : null;
}
