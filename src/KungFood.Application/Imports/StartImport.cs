using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Records an import of a web page for the caller's household and queues its fetch.</summary>
public sealed record StartImport(Caller Caller, string? Url) : IHouseholdScoped;
