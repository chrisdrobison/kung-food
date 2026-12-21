using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Has a model read the kept page or text of a drafted import again and replaces the draft's ingredients and steps with what it copied. A refusal leaves the draft as it was.</summary>
public sealed record ReadImportWithAi(Caller Caller, Guid ImportId) : IHouseholdScoped;
