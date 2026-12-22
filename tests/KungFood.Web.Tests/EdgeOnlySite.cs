using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.StandIns;
using KungFood.Web.OAuth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The API host with nothing behind it: Wolverine's own test bus answers each message with what the test told it to, so a request runs the
/// route, the access policy, the binding and the mapping to HTTP, and no handler or repository.
/// </summary>
internal sealed class EdgeOnlySite : IDisposable
{
    // Identity's name for the session cookie's scheme, spelled out because Identity stays in the web project.
    public const string ApplicationCookieScheme = "Identity.Application";

    private readonly WebApplicationFactory<Program> _site;
    private readonly List<(Guid Account, Guid Household)> _members = [];
    private readonly List<Guid> _admins = [];
    private readonly List<Guid> _disabled = [];

    public EdgeOnlySite(
        bool sendsEmail = false,
        bool importsFromDrive = false,
        bool cookieSessions = false,
        TimeProvider? clock = null,
        string? googleAuthority = null
    )
    {
        Bus.WhenInvokedMessageOf<ResolveCaller>(asked =>
                !_members.Contains((asked.AccountId, asked.HouseholdId))
            )
            .RespondWith(Result.Fail<Caller>(new NoSuchHousehold()));
        Bus.WhenInvokedMessageOf<IsInstanceAdmin>(asked => !_admins.Contains(asked.AccountId))
            .RespondWith(Result.Ok(false));
        Bus.WhenInvokedMessageOf<CheckSignIn>(asked => !_disabled.Contains(asked.AccountId))
            .RespondWith(Result.Ok());
        Bus.WhenInvokedMessageOf<RecordSignIn>().RespondWith(Result.Ok());
        _site = new StubbedWebRootSite().WithWebHostBuilder(builder =>
        {
            if (sendsEmail)
            {
                builder.UseSetting("Smtp:Host", "mail.example.test");
                builder.UseSetting("Smtp:From", "Kung Food <kungfood@example.test>");
            }

            if (importsFromDrive)
            {
                builder.UseSetting("Google:ClientId", "client.apps.example");
                builder.UseSetting("Google:ClientSecret", "a-secret");
                builder.UseSetting("GoogleDrive:ApiKey", "picker-key");
                builder.UseSetting("GoogleDrive:AppId", "123456789012");
            }

            if (googleAuthority is not null)
            {
                builder.UseSetting("Google:ClientId", StandInGoogle.ClientId);
                builder.UseSetting("Google:ClientSecret", StandInGoogle.ClientSecret);
                builder.UseSetting("Google:Authority", googleAuthority);
            }

            builder.ConfigureServices(services =>
            {
                if (clock is not null)
                {
                    services.RemoveAll<TimeProvider>();
                    services.AddSingleton(clock);
                    services.PostConfigure<CookieAuthenticationOptions>(
                        ApplicationCookieScheme,
                        options => options.TimeProvider = clock
                    );
                }

                services.RemoveAll<IMessageBus>();
                services.RemoveAll<IOAuthAccessTokens>();
                services.AddSingleton<IOAuthAccessTokens, NoOAuthAccessTokens>();
                services.AddSingleton<IMessageBus>(Bus);
                if (cookieSessions)
                    return;

                services
                    .AddAuthentication()
                    .AddScheme<AuthenticationSchemeOptions, TestAccountAuthentication>(
                        TestAccountAuthentication.Name,
                        _ => { }
                    );
                services.Configure<AuthenticationOptions>(options =>
                {
                    options.DefaultAuthenticateScheme = TestAccountAuthentication.Name;
                    options.DefaultChallengeScheme = TestAccountAuthentication.Name;
                });
            });
        });
    }

    public TestMessageContext Bus { get; } = new();

    public TestServer Server => _site.Server;

    public IServiceProvider Services => _site.Services;

    /// <summary>Creates a site on which the account is a member of the household.</summary>
    public static EdgeOnlySite CreateWithMember(Guid account, Guid household)
    {
        var site = new EdgeOnlySite();
        site.AddMember(account, household);
        return site;
    }

    /// <summary>Finds the messages of one type the endpoints sent over the bus, oldest first.</summary>
    public List<T> FindSent<T>() =>
        [.. Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<T>()];

    public void AddMember(Guid account, Guid household)
    {
        _members.Add((account, household));
        Bus.WhenInvokedMessageOf<ResolveCaller>(asked =>
                asked.AccountId == account && asked.HouseholdId == household
            )
            .RespondWith(Result.Ok(new Caller(account, household)));
    }

    public void AddSuspendedMember(Guid account, Guid household)
    {
        _members.Add((account, household));
        Bus.WhenInvokedMessageOf<ResolveCaller>(asked =>
                asked.AccountId == account && asked.HouseholdId == household
            )
            .RespondWith(Result.Fail<Caller>(new HouseholdSuspended()));
    }

    public void DisableAccount(Guid account)
    {
        _disabled.Add(account);
        Bus.WhenInvokedMessageOf<CheckSignIn>(asked => asked.AccountId == account)
            .RespondWith(Result.Fail(new AccountDisabled()));
    }

    public void MakeInstanceAdmin(Guid account)
    {
        _admins.Add(account);
        Bus.WhenInvokedMessageOf<IsInstanceAdmin>(asked => asked.AccountId == account)
            .RespondWith(Result.Ok(true));
    }

    public HttpClient CreateClient(
        Guid? account = null,
        DateTimeOffset? signedInAt = null,
        bool followRedirects = true
    )
    {
        var client = _site.CreateClient(new() { AllowAutoRedirect = followRedirects });
        client.DefaultRequestHeaders.Add("X-KF-Request", "1");
        if (account is { } id)
            client.DefaultRequestHeaders.Add(TestAccountAuthentication.Header, id.ToString());
        if (signedInAt is { } at)
            client.DefaultRequestHeaders.Add(
                TestAccountAuthentication.SignedInAtHeader,
                at.ToString("O")
            );
        return client;
    }

    public void Dispose() => _site.Dispose();
}
