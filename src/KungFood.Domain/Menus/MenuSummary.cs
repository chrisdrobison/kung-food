namespace KungFood.Domain.Menus;

/// <summary>A menu as a list shows it.</summary>
public sealed record MenuSummary(
    Guid Id,
    string Name,
    DateOnly Date,
    TimeOnly ServeTime,
    int DishCount
);
