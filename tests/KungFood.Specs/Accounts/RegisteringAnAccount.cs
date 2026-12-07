using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Accounts;

public class RegisteringAnAccount
{
    [Test]
    public async Task Starting_a_registration_with_a_new_email_is_accepted_and_names_the_account_to_create()
    {
        await using var system = await StartAsync();

        var started = await system.Send<Result<Account>>(new StartRegistration("Sam@Example.com ", " Sam Cook "));

        await Assert.That(started.IsSuccess).IsTrue();
        await Assert.That(started.Value.Email).IsEqualTo("sam@example.com");
        await Assert.That(started.Value.DisplayName).IsEqualTo("Sam Cook");
        await Assert.That(started.Value.Id).IsNotEqualTo(Guid.Empty);
        await Assert.That(system.Fake<InMemoryAccountRepository>().All).IsEmpty();
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("not-an-email")]
    [Arguments("two@@example.com")]
    [Arguments("sam@")]
    [Arguments("Sam <sam@example.com>")]
    public async Task Starting_a_registration_with_an_unusable_email_is_refused(string email)
    {
        await using var system = await StartAsync();

        var started = await system.Send<Result<Account>>(new StartRegistration(email, "Sam"));

        await Assert.That(started.HasError<EmailInvalid>()).IsTrue();
    }

    [Test]
    public async Task Starting_a_registration_without_a_display_name_is_refused()
    {
        await using var system = await StartAsync();

        var started = await system.Send<Result<Account>>(new StartRegistration("sam@example.com", "   "));

        await Assert.That(started.HasError<DisplayNameMissing>()).IsTrue();
    }

    [Test]
    public async Task Starting_a_registration_with_a_display_name_over_one_hundred_characters_is_refused()
    {
        await using var system = await StartAsync();

        var started = await system.Send<Result<Account>>(new StartRegistration("sam@example.com", new string('a', 101)));

        await Assert.That(started.HasError<DisplayNameTooLong>()).IsTrue();
    }

    [Test]
    public async Task Starting_a_registration_with_an_email_already_in_use_is_refused_whatever_its_case()
    {
        await using var system = await StartAsync();
        await system.Send<Result>(Register(Guid.NewGuid(), "sam@example.com", "Sam"));

        var started = await system.Send<Result<Account>>(new StartRegistration("SAM@example.com", "Another Sam"));

        await Assert.That(started.HasError<EmailTaken>()).IsTrue();
    }

    [Test]
    public async Task Registering_an_account_stores_it_with_the_cleaned_up_email_and_name()
    {
        await using var system = await StartAsync();
        var id = Guid.NewGuid();

        var created = await system.Send<Result>(Register(id, " Sam@Example.com", " Sam "));

        await Assert.That(created.IsSuccess).IsTrue();
        await Assert.That(system.Fake<InMemoryAccountRepository>().All).IsEquivalentTo([new Account(id, "sam@example.com", "Sam")]);
        await Assert.That(system.Fake<InMemoryAccountRepository>().AllPasskeys.Select(p => p.AccountId)).IsEquivalentTo([id]);
    }

    [Test]
    public async Task Registering_a_second_account_with_the_same_email_is_refused_and_keeps_the_first()
    {
        await using var system = await StartAsync();
        var first = Guid.NewGuid();
        await system.Send<Result>(Register(first, "sam@example.com", "Sam"));

        var created = await system.Send<Result>(Register(Guid.NewGuid(), "Sam@example.com", "Other"));

        await Assert.That(created.HasError<EmailTaken>()).IsTrue();
        await Assert.That(system.Fake<InMemoryAccountRepository>().All.Select(a => a.Id)).IsEquivalentTo([first]);
        await Assert.That(system.Fake<InMemoryAccountRepository>().AllPasskeys.Select(p => p.AccountId)).IsEquivalentTo([first]);
    }

    [Test]
    public async Task Registering_an_account_with_a_blank_display_name_is_refused()
    {
        await using var system = await StartAsync();

        var created = await system.Send<Result>(Register(Guid.NewGuid(), "sam@example.com", ""));

        await Assert.That(created.HasError<DisplayNameMissing>()).IsTrue();
        await Assert.That(system.Fake<InMemoryAccountRepository>().All).IsEmpty();
        await Assert.That(system.Fake<InMemoryAccountRepository>().AllPasskeys).IsEmpty();
    }

    [Test]
    public async Task Looking_up_an_account_returns_it_and_refuses_an_unknown_id()
    {
        await using var system = await StartAsync();
        var id = Guid.NewGuid();
        await system.Send<Result>(Register(id, "sam@example.com", "Sam"));

        var found = await system.Send<Result<Account>>(new GetAccount(id));
        var missing = await system.Send<Result<Account>>(new GetAccount(Guid.NewGuid()));

        await Assert.That(found.Value).IsEqualTo(new Account(id, "sam@example.com", "Sam"));
        await Assert.That(missing.HasError<NoSuchAccount>()).IsTrue();
    }

    private static RegisterAccount Register(Guid id, string email, string displayName) =>
        new(id, email, displayName, SamplePasskey.With([1, 2, 3]));

    private static Task<SpecSystem> StartAsync() =>
        SpecSystem.StartAsync(services =>
        {
            services.AddSingleton<InMemoryAccountRepository>();
            services.AddSingleton<IAccountRepository>(sp => sp.GetRequiredService<InMemoryAccountRepository>());
        });
}
