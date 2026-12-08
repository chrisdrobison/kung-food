namespace KungFood.Contracts;

/// <param name="Name">A section name such as Sauce, up to 100 characters. Omitted for an unnamed group.</param>
/// <param name="Steps">The steps' text in order, each up to 5000 characters. Omitted means none.</param>
public sealed record NewStepGroup(string? Name, IReadOnlyList<string?>? Steps);
