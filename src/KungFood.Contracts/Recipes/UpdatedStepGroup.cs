namespace KungFood.Contracts;

/// <param name="Id">The id of a step group of this recipe, to keep it. Omitted for a new group.</param>
/// <param name="Name">A section name such as Sauce, up to 100 characters. Omitted for an unnamed group.</param>
/// <param name="Steps">The steps in order. Omitted means none.</param>
public sealed record UpdatedStepGroup(Guid? Id, string? Name, IReadOnlyList<UpdatedStep>? Steps);
