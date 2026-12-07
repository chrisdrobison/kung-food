namespace KungFood.Contracts;

/// <summary>The token of an invitation to accept.</summary>
/// <param name="Token">The secret an owner shared.</param>
public sealed record InvitationToken(string? Token);
