using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Domain.AccessTokens;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// EdgeOnlySite with /mcp in front: a secret answers as the token made for it, and a token's permissions are checked as the interactor
/// checks them.
/// </summary>
internal sealed class McpSite : IDisposable
{
    private readonly EdgeOnlySite _site = new();
    private readonly HashSet<string> _secrets = [];

    public McpSite()
    {
        _site.Member(Account, Household);
        Bus.WhenInvokedMessageOf<ResolveAccessToken>(asked =>
                !_secrets.Contains(asked.Secret ?? "")
            )
            .RespondWith(Result.Fail<AccessTokenOwner>(new AccessTokenInvalid()));
        Bus.WhenInvokedMessageOf<CheckAccessTokenPermission>(check =>
                AccessTokenRules.HasPermissions(check.Held, check.Needed)
            )
            .RespondWith(Result.Ok());
        Bus.WhenInvokedMessageOf<CheckAccessTokenPermission>(check =>
                !AccessTokenRules.HasPermissions(check.Held, check.Needed)
            )
            .RespondWith(Result.Fail(new AccessTokenPermissionMissing()));
        Client = _site.Client();
    }

    public Guid Household { get; } = Guid.NewGuid();

    public Guid Account { get; } = Guid.NewGuid();

    public TestMessageContext Bus => _site.Bus;

    public HttpClient Client { get; }

    public string Token(
        AccessTokenPermissions permissions = AccessTokenPermissions.ReadOnly,
        string name = "Laptop",
        Guid? id = null
    ) => Issue(new AccessTokenOwner(id ?? Guid.NewGuid(), Account, Household, permissions, name));

    public string TokenOfAnAccountThatLeft() =>
        Issue(new AccessTokenOwner(Guid.NewGuid(), Guid.NewGuid(), Household));

    public Task<McpAnswer> CallAsync(string token, string tool, object? arguments = null) =>
        McpWire.CallAsync(Client, token, tool, arguments);

    public Task<McpAnswer> ListToolsAsync(string token) =>
        McpWire.PostAsync(Client, $"Bearer {token}", "tools/list");

    public void Answer<TMessage>(object response) =>
        Bus.WhenInvokedMessageOf<TMessage>().RespondWith(response);

    public void Answer<TMessage>(Func<TMessage, bool> asked, object response) =>
        Bus.WhenInvokedMessageOf(asked).RespondWith(response);

    public IReadOnlyList<TMessage> Sent<TMessage>() =>
        [.. Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<TMessage>()];

    public void Dispose()
    {
        Client.Dispose();
        _site.Dispose();
    }

    private string Issue(AccessTokenOwner owner)
    {
        var secret = AccessTokenRules.GenerateSecret();
        _secrets.Add(secret);
        Bus.WhenInvokedMessageOf<ResolveAccessToken>(asked => asked.Secret == secret)
            .RespondWith(Result.Ok(owner));
        return secret;
    }
}
