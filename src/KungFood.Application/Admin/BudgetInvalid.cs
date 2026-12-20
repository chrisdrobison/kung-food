using FluentResults;

namespace KungFood.Application.Admin;

public sealed class BudgetInvalid() : Error("a budget is from $0 to $10,000, in whole cents");
