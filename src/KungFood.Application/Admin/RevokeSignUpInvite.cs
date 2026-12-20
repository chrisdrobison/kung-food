namespace KungFood.Application.Admin;

/// <summary>An admin withdraws an open sign-up invite and records it. Answers <c>Result</c>; refuses with <c>NoSuchSignUpInvite</c> when it is unknown, used, expired or already revoked. The caller has already passed the instance admin policy.</summary>
public sealed record RevokeSignUpInvite(Guid AdminId, Guid InviteId);
