using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class EaterMapping
{
    public static EaterSummary ToSummary(this Domain.Eaters.Eater eater) =>
        new(
            eater.Id,
            eater.Name,
            eater.IsMember,
            [.. eater.DietaryFlags.Select(f => Enum.Parse<DietaryFlag>(f.ToString()))]
        );

    public static IReadOnlyList<Domain.Eaters.DietaryFlag> ToDomain(
        this IReadOnlyList<DietaryFlag>? flags
    ) => [.. (flags ?? []).Select(f => Enum.Parse<Domain.Eaters.DietaryFlag>(f.ToString()))];
}
