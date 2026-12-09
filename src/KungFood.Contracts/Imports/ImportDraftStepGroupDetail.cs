namespace KungFood.Contracts;

/// <param name="Name">The section's heading, or null for steps outside any section.</param>
/// <param name="Steps">The steps' text in the page's order.</param>
public sealed record ImportDraftStepGroupDetail(string? Name, IReadOnlyList<string> Steps);
