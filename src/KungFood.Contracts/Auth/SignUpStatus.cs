namespace KungFood.Contracts;

/// <summary>What a visitor needs to know before creating an account.</summary>
/// <param name="InviteOnly">Whether only a person with an invitation can create an account.</param>
public sealed record SignUpStatus(bool InviteOnly);
