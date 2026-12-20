namespace KungFood.Domain.Menus;

/// <summary>A planned meal for a day: a name, a day, a serving time on the household's own clock, and its dishes in the order added.</summary>
public sealed record Menu(
    Guid Id,
    string Name,
    DateOnly Date,
    TimeOnly ServeTime,
    IReadOnlyList<MenuDish> Dishes
);
