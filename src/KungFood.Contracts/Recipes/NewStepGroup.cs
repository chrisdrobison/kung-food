namespace KungFood.Contracts;

/// <param name="Name">A section name such as Sauce, up to 100 characters. Omitted for an unnamed group.</param>
/// <param name="Steps">The steps in order. Omitted means none.</param>
public sealed record NewStepGroup(string? Name, IReadOnlyList<NewStep>? Steps);
