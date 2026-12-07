namespace KungFood.Web.Auth;

/// <summary>The account as ASP.NET Core Identity sees it while it runs a sign-in. It is not stored.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Email">The account's email, which is also its Identity user name.</param>
/// <param name="DisplayName">The name shown for the account.</param>
public sealed record SessionAccount(Guid Id, string Email, string DisplayName);
