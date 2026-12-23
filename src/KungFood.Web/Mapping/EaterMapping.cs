using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class EaterMapping
{
    public static EaterDetail ToSummary(this Domain.Eaters.Eater eater) =>
        new(
            eater.Id,
            eater.Name,
            eater.IsMember,
            [.. eater.DietaryFlags.Select(f => Enum.Parse<DietaryFlag>(f.ToString()))],
            [
                .. eater.FoodExclusions.Select(f => new EaterFoodDetail(
                    f.FoodId,
                    f.FoodName,
                    f.Kind.ToContract()
                )),
            ]
        );

    public static FoodExclusionKind ToContract(this Domain.Eaters.FoodExclusionKind kind) =>
        Enum.Parse<FoodExclusionKind>(kind.ToString());

    public static IReadOnlyList<Domain.Eaters.EaterFoodExclusion> ToDomain(
        this IReadOnlyList<EaterFoodRequest>? foods
    ) =>
        [
            .. (foods ?? []).Select(f => new Domain.Eaters.EaterFoodExclusion(
                f.Food ?? "",
                Enum.Parse<Domain.Eaters.FoodExclusionKind>(f.Kind.ToString())
            )),
        ];

    public static RecipeFoodConflictDetail ToDetail(
        this Domain.Eaters.RecipeFoodConflict conflict
    ) =>
        new(
            conflict.EaterId,
            conflict.EaterName,
            conflict.FoodId,
            conflict.FoodName,
            conflict.Kind.ToContract(),
            conflict.LineIds
        );

    /// <summary>Puts a search's match in the form the API answers with.</summary>
    public static FoundFoodDetail ToDetail(this Domain.Foods.FoodMatch match) =>
        new(
            match.Food.Id,
            match.Food.Name,
            match.Food.Category.ToString(),
            match.Food.Aisle.ToString(),
            match.Exact,
            match.MatchedName
        );

    public static KnownFoodDetail ToDetail(this Domain.Foods.Food food) =>
        new(
            food.Id,
            food.Name,
            food.Category.ToString(),
            food.Aisle.ToString(),
            Enum.Parse<KnownFoodScaleMode>(food.ScaleMode.ToString())
        );

    public static IReadOnlyList<Domain.Eaters.DietaryFlag> ToDomain(
        this IReadOnlyList<DietaryFlag>? flags
    ) => [.. (flags ?? []).Select(f => Enum.Parse<Domain.Eaters.DietaryFlag>(f.ToString()))];
}
