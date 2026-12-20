using KungFood.Domain.Admin;

namespace KungFood.Application.Admin;

/// <summary>Sets who may create an account, and records it. Answers <c>Result</c>. Saving the mode the server already has changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin changing it.</param>
/// <param name="Mode">The mode to keep.</param>
public sealed record SetSignUpMode(Guid AdminId, SignUpMode Mode);
