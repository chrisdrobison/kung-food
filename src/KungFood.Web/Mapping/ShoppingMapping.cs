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

    public static ChangeShoppingItemAmount ToCommand(
        this ShoppingItemAmount request,
        Domain.Households.Caller caller,
        Guid itemId
    ) =>
        new(
            caller,
            itemId,
            request.Quantity?.Numerator,
            request.Quantity?.Denominator,
            request.QuantityTo?.Numerator,
            request.QuantityTo?.Denominator,
            request.Unit
        );

    private static ShoppingItemDetail ToDetail(ShoppingItemView view) =>
        new(
            view.Item.Id,
            view.Item.Text,
            view.Item.Checked,
            ToDetail(view.Amount),
            [.. view.Item.Contributions.Select(ToDetail)],
            view.Item.FoodId,
            view.Needed is { } needed ? ToDetail(needed) : null
        );

    /// <summary>The amount, with no parts when a fraction exceeds 64 bits.</summary>
    internal static ShoppingAmountDetail ToDetail(ShoppingAmount amount)
    {
        var parts = amount.Parts.Select(ToAmountPart).ToList();
        return parts.Any(p => p is null)
            ? new ShoppingAmountDetail([], false)
            : new ShoppingAmountDetail(
                [.. parts.Select(p => p!)],
                amount.Estimate,
                amount.Estimate ? "usda" : null
            );
    }

    private static ShoppingAmountPartDetail? ToAmountPart(Quantity quantity) =>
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
        var quantity = contribution.Quantity is { } stated ? ToAmountPart(stated) : null;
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
