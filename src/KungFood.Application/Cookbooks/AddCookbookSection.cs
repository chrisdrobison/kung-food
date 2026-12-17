using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Makes an empty section at the end of a cookbook of the caller's household.</summary>
public sealed record AddCookbookSection(Caller Caller, Guid CookbookId, string Name)
    : IHouseholdScoped;
