namespace KungFood.Contracts;

/// <summary>Why an import failed.</summary>
/// <param name="Code">The reason, for a client to branch on.</param>
/// <param name="Message">A sentence a person can read.</param>
public sealed record ImportFailureDetail(ImportFailureCode Code, string Message);
