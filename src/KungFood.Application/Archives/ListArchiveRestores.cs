using KungFood.Domain.Households;

namespace KungFood.Application.Archives;

/// <summary>Lists the archives most recently brought into the caller's household, newest first.</summary>
public sealed record ListArchiveRestores(Caller Caller) : IHouseholdScoped;
