using KungFood.Domain.Admin;

namespace KungFood.Application.Admin;

/// <summary>Lists the server's households for the admin Households page, 50 to a page. Answers <c>Result&lt;AdminHouseholdPage&gt;</c>. The caller has already passed the instance admin policy.</summary>
/// <param name="Search">Part of a household's name or a member's email; empty or null means every household.</param>
/// <param name="Sort">How to order them.</param>
/// <param name="Page">From 1; anything lower reads as 1.</param>
public sealed record ListAdminHouseholds(string? Search, AdminHouseholdSort Sort, int Page);
