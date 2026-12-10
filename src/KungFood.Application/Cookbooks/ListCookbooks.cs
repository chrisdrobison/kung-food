using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Lists the caller's household's cookbooks with how many recipes each holds.</summary>
public sealed record ListCookbooks(Caller Caller) : IHouseholdScoped;
