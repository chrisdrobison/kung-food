using System.ComponentModel;

namespace KungFood.DataSources.Smtp;

/// <summary>Outgoing email over SMTP. Leave <c>Host</c> out and the site sends no email, so it offers no password reset.</summary>
public sealed class SmtpOptions
{
    public const string Section = "Smtp";

    /// <summary>The SMTP server to send through. Leave it out to send no email.</summary>
    public string? Host { get; init; }

    /// <summary>The SMTP server's port. Port 465 starts TLS on connect; any other port starts it with STARTTLS.</summary>
    public int Port { get; init; } = 587;

    /// <summary>The user to sign in to the SMTP server as. Leave it out for a server that takes mail without signing in.</summary>
    public string? Username { get; init; }

    /// <summary>The password of <c>Username</c>.</summary>
    [PasswordPropertyText]
    public string? Password { get; init; }

    /// <summary>The address mail is sent from, for example <c>Kung Food &lt;kungfood@example.com&gt;</c>. Required when <c>Host</c> is set.</summary>
    public string? From { get; init; }

    /// <summary>Whether to refuse a server that does not offer TLS. Turn it off only for a local mail catcher: mail then crosses the network in the clear.</summary>
    public bool RequireTls { get; init; } = true;
}
