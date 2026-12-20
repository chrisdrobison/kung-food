using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>Reads one menu with its dishes and timeline.</summary>
public sealed record GetMenu(Caller Caller, Guid MenuId) : IHouseholdScoped;
