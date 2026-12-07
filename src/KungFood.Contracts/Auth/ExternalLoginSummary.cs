namespace KungFood.Contracts;

/// <summary>An outside identity an account can sign in with.</summary>
/// <param name="Provider">The provider's name, for example <c>google</c>.</param>
/// <param name="LinkedAt">When the account gained this login.</param>
public sealed record ExternalLoginSummary(string Provider, DateTimeOffset LinkedAt);
