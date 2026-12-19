namespace KungFood.Application.Admin;

/// <summary>Lists the server's accounts for the admin Accounts page, 50 to a page. Answers <c>Result&lt;AdminAccountPage&gt;</c>. The caller has already passed the instance admin policy.</summary>
/// <param name="Search">Part of an email or display name; empty or null means everyone.</param>
/// <param name="Page">From 1; anything lower reads as 1.</param>
public sealed record ListAdminAccounts(string? Search, int Page);
