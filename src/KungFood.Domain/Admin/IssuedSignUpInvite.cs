namespace KungFood.Domain.Admin;

/// <summary>A new sign-up invite with its plain token, which exists only in this value and is handed over once.</summary>
public sealed record IssuedSignUpInvite(SignUpInvite Invite, string Token);
