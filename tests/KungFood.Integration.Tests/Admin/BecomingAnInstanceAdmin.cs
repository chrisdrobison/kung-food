using Aspire.Hosting.Testing;
using FluentResults;
using KungFood.Application.Admin;
using KungFood.DataSources.Postgres;
using KungFood.DataSources.Postgres.Admin;
using KungFood.Domain.Admin;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Accounts;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.Integration.Tests.Admin;

// Each test empties InstanceAdmins first and calls the account handler with the rule it wants; the shared host's own rule lets nobody
// become an admin, so no other test takes the empty table in between.
[NotInParallel("instance-admins")]
public class BecomingAnInstanceAdmin
{
    private static readonly FirstAdminRule Anyone = new("");

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task The_first_account_on_a_server_with_no_admin_becomes_one()
    {
        await NoAdminsAsync();

        var ana = await RegisterAsync(AccountScenes.NewEmail("ana"), Anyone);

        await Assert.That(await IsAdminAsync(ana)).IsTrue();
        await Assert.That(await CountAsync()).IsEqualTo(1);
    }

    [Test]
    public async Task An_account_created_while_an_admin_exists_is_not_an_admin()
    {
        await NoAdminsAsync();
        var ana = await RegisterAsync(AccountScenes.NewEmail("ana"), Anyone);

        var ben = await RegisterAsync(AccountScenes.NewEmail("ben"), Anyone);

        await Assert.That(await IsAdminAsync(ana)).IsTrue();
        await Assert.That(await IsAdminAsync(ben)).IsFalse();
    }

    [Test]
    public async Task With_a_first_admin_email_set_only_that_email_becomes_the_first_admin()
    {
        await NoAdminsAsync();
        var anaEmail = AccountScenes.NewEmail("ana");
        var rule = new FirstAdminRule(anaEmail.ToUpperInvariant());

        var ben = await RegisterAsync(AccountScenes.NewEmail("ben"), rule);
        var benWasAdmin = await IsAdminAsync(ben);
        var ana = await RegisterAsync(anaEmail, rule);

        await Assert.That(benWasAdmin).IsFalse();
        await Assert.That(await IsAdminAsync(ana)).IsTrue();
        await Assert.That(await IsAdminAsync(ben)).IsFalse();
    }

    [Test]
    public async Task Accounts_created_at_the_same_moment_make_exactly_one_admin()
    {
        await NoAdminsAsync();

        var created = await Task.WhenAll(
            Enumerable
                .Range(0, 6)
                .Select(_ => Task.Run(() => RegisterAsync(AccountScenes.NewEmail(), Anyone)))
        );

        var admins = new List<Guid>();
        foreach (var id in created)
            if (await IsAdminAsync(id))
                admins.Add(id);
        await Assert.That(admins.Count).IsEqualTo(1);
        await Assert.That(await CountAsync()).IsEqualTo(1);
    }

    [Test]
    public async Task Granting_admin_by_email_makes_an_existing_account_an_admin()
    {
        await NoAdminsAsync();
        var first = await RegisterAsync(AccountScenes.NewEmail("first"), Anyone);
        var email = AccountScenes.NewEmail("ana");
        var ana = await RegisterAsync(email, Anyone);

        var granted = await GrantAdminAsync(email);
        var again = await GrantAdminAsync(email);

        await Assert.That(await IsAdminAsync(first)).IsTrue();
        await Assert.That(granted).IsEqualTo((0, $"{email} is now an instance admin.\n"));
        await Assert.That(again).IsEqualTo((0, $"{email} is already an instance admin.\n"));
        await Assert.That(await IsAdminAsync(ana)).IsTrue();
        await Assert.That(await CountAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task Granting_admin_to_an_email_no_account_uses_changes_nothing_and_fails()
    {
        await NoAdminsAsync();
        var email = AccountScenes.NewEmail("nobody");

        var result = await GrantAdminAsync(email);

        await Assert.That(result).IsEqualTo((1, $"No account uses {email}.\n"));
        await Assert.That(await CountAsync()).IsEqualTo(0);
    }

    private async Task NoAdminsAsync()
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(admin, """DELETE FROM "InstanceAdmins" """);
    }

    private async Task<Guid> RegisterAsync(string email, FirstAdminRule rule)
    {
        var id = Guid.NewGuid();
        var registered = await App.Through<IServiceProvider, Result>(services =>
            AccountHandlers.Handle(
                AccountScenes.Register(id, email),
                services.GetRequiredService<IAccountRepository>(),
                services.GetRequiredService<IServerSettingsRepository>(),
                services.GetRequiredService<IInvitationRepository>(),
                services.GetRequiredService<ISignUpInviteRepository>(),
                rule,
                TimeProvider.System,
                CancellationToken.None
            )
        );
        await Assert.That(registered.IsSuccess).IsTrue();
        return id;
    }

    private async Task<bool> IsAdminAsync(Guid accountId) =>
        (await App.Send<Result<bool>>(new IsInstanceAdmin(accountId))).Value;

    private async Task<int> CountAsync() =>
        (await App.Send<Result<AdminOverviewSummary>>(new GetAdminOverview())).Value.InstanceAdmins;

    private async Task<(int ExitCode, string Output)> GrantAdminAsync(string email)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:kungfood"] =
            await App.System.App.GetConnectionStringAsync(Databases.AdminResource);
        builder.AddKungFoodPostgres();
        using var host = builder.Build();
        var output = new StringWriter { NewLine = "\n" };

        var exitCode = await host.GrantAdminAsync(email, output);

        return (exitCode, output.ToString());
    }
}
