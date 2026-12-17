using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Removes a section. Its recipes stay in the cookbook, at the end of those in no section, in their order.</summary>
public sealed record RemoveCookbookSection(Caller Caller, Guid CookbookId, Guid SectionId)
    : IHouseholdScoped;
