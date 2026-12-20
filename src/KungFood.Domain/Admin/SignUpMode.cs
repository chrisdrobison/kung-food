namespace KungFood.Domain.Admin;

/// <summary>Who may create an account on this server.</summary>
public enum SignUpMode
{
    /// <summary>Anyone who opens the server. The default.</summary>
    Open,

    /// <summary>Only a person holding a usable household invitation.</summary>
    InviteOnly,
}
