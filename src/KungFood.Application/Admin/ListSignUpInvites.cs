namespace KungFood.Application.Admin;

/// <summary>Asks for the sign-up invites that can still be used, oldest first. Answers <c>Result&lt;IReadOnlyList&lt;OpenSignUpInvite&gt;&gt;</c>. The caller has already passed the instance admin policy.</summary>
public sealed record ListSignUpInvites;
