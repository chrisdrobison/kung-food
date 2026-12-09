using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Lists the caller's household's imports that are not finished, newest first.</summary>
public sealed record ListImports(Caller Caller) : IHouseholdScoped;
