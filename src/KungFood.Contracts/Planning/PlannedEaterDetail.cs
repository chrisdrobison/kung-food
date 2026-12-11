namespace KungFood.Contracts;

/// <summary>Someone who eats in the household, as a week plan names them.</summary>
public sealed record PlannedEaterDetail(Guid Id, string Name);
