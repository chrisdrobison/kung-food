namespace KungFood.Web.PublicPages;

/// <summary>A group of steps; <paramref name="Start"/> is the number of its first, counted through the groups before it.</summary>
public sealed record StepGroupView(string? Name, int Start, IReadOnlyList<string> Items);
