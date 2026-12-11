namespace KungFood.Contracts;

/// <summary>Someone who eats in a household.</summary>
/// <param name="Id">The eater's id. For a member it is their account id.</param>
/// <param name="Name">What the household calls them.</param>
/// <param name="HasLogin">Whether they are a member with an account, as opposed to an eater such as a child with none.</param>
/// <param name="DietaryFlags">The diets and avoidances they keep, without repeats.</param>
/// <param name="Foods">The catalogue foods they do not eat: allergies first, then by name.</param>
public sealed record EaterSummary(
    Guid Id,
    string Name,
    bool HasLogin,
    IReadOnlyList<DietaryFlag> DietaryFlags,
    IReadOnlyList<EaterFoodDetail> Foods
);
