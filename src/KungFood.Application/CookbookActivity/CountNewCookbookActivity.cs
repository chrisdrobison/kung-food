using KungFood.Domain.Households;

namespace KungFood.Application.CookbookActivity;

/// <summary>Counts what is new for the caller in each cookbook the household reads and each of its own that another household reads.</summary>
public sealed record CountNewCookbookActivity(Caller Caller) : IHouseholdScoped;
