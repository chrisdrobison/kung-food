namespace KungFood.Contracts;

/// <summary>Which outside sign-in providers this server has been set up for.</summary>
/// <param name="Google">Whether the Google endpoints work. When false they answer with a not-configured problem.</param>
public sealed record ExternalProviders(bool Google);
