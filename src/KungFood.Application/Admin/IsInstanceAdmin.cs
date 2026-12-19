namespace KungFood.Application.Admin;

/// <summary>Asks whether the account is an instance admin. Answers <c>Result&lt;bool&gt;</c>.</summary>
public sealed record IsInstanceAdmin(Guid AccountId);
