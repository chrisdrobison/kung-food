using KungFood.Domain.Households;

namespace KungFood.Application.Models;

/// <summary>Reads what the caller's household has spent on model calls this month, against its cap.</summary>
public sealed record GetModelUsage(Caller Caller) : IHouseholdScoped;
