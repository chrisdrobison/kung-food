namespace KungFood.Contracts;

/// <summary>Which outside sign-in providers this server has been set up for, and whether it can email a password reset.</summary>
/// <param name="Google">Whether the Google endpoints work. When false they answer with a not-configured problem.</param>
/// <param name="PasswordReset">Whether the server can send email. When false the password reset request answers with a not-configured problem.</param>
public sealed record SignInAvailability(bool Google, bool PasswordReset);
