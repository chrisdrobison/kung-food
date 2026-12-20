namespace KungFood.Contracts;

/// <summary>Who may create an account on this server.</summary>
/// <param name="Mode">Open, or invite only.</param>
public sealed record SignUps(SignUpMode Mode);
