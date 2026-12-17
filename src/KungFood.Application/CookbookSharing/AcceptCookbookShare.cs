using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>The caller's household takes the cookbook a link was made for, to read it.</summary>
public sealed record AcceptCookbookShare(Caller Caller, string? Token) : IHouseholdScoped;
