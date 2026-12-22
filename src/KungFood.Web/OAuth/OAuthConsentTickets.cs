using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

#pragma warning disable CS1591 // public only so a controller can take it; not part of the API document

namespace KungFood.Web.OAuth;

/// <summary>
/// The member's answer to a consent, carried from the consent page to the authorization endpoint in a short-lived cookie that only this server
/// can make. It names the account and the exact request it was given for, so another account or another request cannot use it.
/// </summary>
public sealed class OAuthConsentTickets(IDataProtectionProvider provider, TimeProvider clock)
{
    public const string CookieName = "kf.oauth-consent";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    private sealed record Ticket(
        Guid AccountId,
        string Binding,
        bool Allow,
        Guid HouseholdId,
        int Permissions,
        string[] Scopes,
        DateTimeOffset Until
    );

    public sealed record Answer(
        bool Allow,
        Guid HouseholdId,
        int Permissions,
        IReadOnlyList<string> Scopes
    );

    private readonly IDataProtector _protector = provider.CreateProtector("KungFood.OAuth.Consent");

    /// <summary>What binds an answer to one authorization request.</summary>
    public static string ComputeBinding(
        string? clientId,
        string? redirectUri,
        string? codeChallenge,
        string? scope,
        IEnumerable<string> resources
    ) =>
        Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(
                    string.Join(
                        '\n',
                        clientId,
                        redirectUri,
                        codeChallenge,
                        string.Join(
                            ' ',
                            (scope ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Order()
                        ),
                        string.Join(' ', resources.Order())
                    )
                )
            )
        );

    public string Issue(Guid accountId, string binding, Answer answer) =>
        _protector.Protect(
            JsonSerializer.Serialize(
                new Ticket(
                    accountId,
                    binding,
                    answer.Allow,
                    answer.HouseholdId,
                    answer.Permissions,
                    [.. answer.Scopes],
                    clock.GetUtcNow() + Lifetime
                )
            )
        );

    /// <summary>The answer, when the cookie is ours, fresh, and for this account and this request.</summary>
    public Answer? Read(string? cookie, Guid accountId, string binding)
    {
        if (string.IsNullOrEmpty(cookie))
            return null;
        try
        {
            var ticket = JsonSerializer.Deserialize<Ticket>(_protector.Unprotect(cookie));
            return
                ticket is not null
                && ticket.AccountId == accountId
                && ticket.Binding == binding
                && ticket.Until > clock.GetUtcNow()
                ? new Answer(ticket.Allow, ticket.HouseholdId, ticket.Permissions, ticket.Scopes)
                : null;
        }
        catch (Exception problem) when (problem is CryptographicException or JsonException)
        {
            return null;
        }
    }
}
