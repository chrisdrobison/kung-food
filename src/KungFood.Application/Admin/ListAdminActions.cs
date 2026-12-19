namespace KungFood.Application.Admin;

/// <summary>Lists the audit log of admin actions, newest first, 50 to a page. Answers <c>Result&lt;AdminActionPage&gt;</c>. The caller has already passed the instance admin policy.</summary>
/// <param name="Admin">Only the actions of this admin; null means any.</param>
/// <param name="Target">Only the actions done to this target; null means any.</param>
/// <param name="Page">From 1; anything lower reads as 1.</param>
public sealed record ListAdminActions(Guid? Admin, Guid? Target, int Page);
