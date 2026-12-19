using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.Web.OAuth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;

namespace KungFood.Web.Tests;

// The API host with nothing behind it: Wolverine's own test bus answers each message with what the test told it to,
// so a request runs the route, the access policy, the binding and the mapping to HTTP, and no handler or repository.
internal sealed class EdgeOnlySite : IDisposable
{
    private readonly WebApplicationFactory<Program> _site;
    private readonly List<(Guid Account, Guid Household)> _members = [];
    private readonly List<Guid> _admins = [];

    public EdgeOnlySite(bool sendsEmail = false, bool importsFromDrive = false)
    {
        Bus.WhenInvokedMessageOf<ResolveCaller>(asked =>
                !_members.Contains((asked.AccountId, asked.HouseholdId))
            )
            .RespondWith(Result.Fail<Caller>(new NoSuchHousehold()));
        Bus.WhenInvokedMessageOf<IsInstanceAdmin>(asked => !_admins.Contains(asked.AccountId))
            .RespondWith(Result.Ok(false));
        Bus.WhenInvokedMessageOf<RecordSignIn>().RespondWith(Result.Ok());
        _site = new BuiltSite().WithWebHostBuilder(builder =>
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

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IMessageBus>();
                services.RemoveAll<IOAuthAccessTokens>();
                services.AddSingleton<IOAuthAccessTokens, NoOAuthAccessTokens>();
                services.AddSingleton<IMessageBus>(Bus);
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

    public void Member(Guid account, Guid household)
    {
        _members.Add((account, household));
        Bus.WhenInvokedMessageOf<ResolveCaller>(asked =>
                asked.AccountId == account && asked.HouseholdId == household
            )
            .RespondWith(Result.Ok(new Caller(account, household)));
    }

    public void InstanceAdmin(Guid account)
    {
        _admins.Add(account);
        Bus.WhenInvokedMessageOf<IsInstanceAdmin>(asked => asked.AccountId == account)
            .RespondWith(Result.Ok(true));
    }

    public HttpClient Client(Guid? account = null)
    {
        var client = _site.CreateClient();
        client.DefaultRequestHeaders.Add("X-KF-Request", "1");
        if (account is { } id)
            client.DefaultRequestHeaders.Add(TestAccountAuthentication.Header, id.ToString());
        return client;
    }

    public void Dispose() => _site.Dispose();
}
