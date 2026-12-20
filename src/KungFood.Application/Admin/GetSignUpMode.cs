namespace KungFood.Application.Admin;

/// <summary>Asks who may create an account. Answers <c>Result&lt;SignUpMode&gt;</c>. Asked by the admin page and, anonymously, by the sign-up screen.</summary>
public sealed record GetSignUpMode;
