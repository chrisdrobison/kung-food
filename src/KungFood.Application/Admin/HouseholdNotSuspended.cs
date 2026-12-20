using FluentResults;

namespace KungFood.Application.Admin;

public sealed class HouseholdNotSuspended() : Error("only a suspended household can be deleted");
