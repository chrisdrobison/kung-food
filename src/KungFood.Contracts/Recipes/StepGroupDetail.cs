namespace KungFood.Contracts;

/// <param name="Id">The group's id.</param>
/// <param name="Name">The section name, or null for an unnamed group.</param>
/// <param name="Steps">The steps in order.</param>
public sealed record StepGroupDetail(Guid Id, string? Name, IReadOnlyList<StepDetail> Steps);
