using KungFood.Contracts;
using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.Web.Mapping;

internal static class FoodWeightMapping
{
    public static HouseholdFoodWeightDetail ToDetail(this HouseholdFoodWeight weight) =>
        new(
            weight.FoodId,
            weight.Measure,
            weight.Preparation,
            ExactDecimal
                .ToDecimal(weight.Grams)
                .ToString(System.Globalization.CultureInfo.InvariantCulture)
        );
}
