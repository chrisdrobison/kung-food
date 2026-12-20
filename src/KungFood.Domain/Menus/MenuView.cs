namespace KungFood.Domain.Menus;

/// <summary>A menu as it is read: its dishes with their recipes' current state, and the timeline counted back from serving.</summary>
public sealed record MenuView(Menu Menu, IReadOnlyList<MenuDishView> Dishes, MenuTimeline Timeline);
