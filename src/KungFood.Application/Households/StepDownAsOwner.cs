using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>An owner becomes a member, while another owner remains. The answer is the household as changed.</summary>
public sealed record StepDownAsOwner(Caller Caller) : IHouseholdScoped;
