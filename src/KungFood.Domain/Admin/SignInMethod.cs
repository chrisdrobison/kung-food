namespace KungFood.Domain.Admin;

/// <summary>A way an account can sign in, in the order the admin list shows them.</summary>
public enum SignInMethod
{
    Passkey,
    Password,
    Google,
}
