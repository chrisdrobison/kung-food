using FluentResults;
using KungFood.Domain.Models;

namespace KungFood.Application.Models;

public sealed class HouseholdModelKeyNotUsable(HouseholdModelKeyFault fault)
    : Error($"the household's own model key cannot be used: {fault}")
{
    public HouseholdModelKeyFault Fault { get; } = fault;
}
