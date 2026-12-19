using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Admin;

// The database is shared, so every test names its accounts with a token of its own and searches by it.
[NotInParallel("instance-admins")]
public class ListingAccounts
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Each_account_is_listed_with_its_households_and_roles_its_sign_in_methods_and_whether_it_is_an_admin()
    {
        var token = Token();
        var created = new DateTimeOffset(2026, 12, 1, 10, 30, 0, TimeSpan.Zero);
        App.Clock.Set(created);
        var ana = await SignedUp.RegisterAsync(App, $"Ana {token}");
        await MakeAdminAsync(ana.AccountId);
        var ben = Guid.NewGuid();
        await App.Send<Result>(
            new RegisterAccountWithPassword(
                ben,
                AccountScenes.NewEmail("ben"),
                $"Ben {token}",
                "hash"
            )
        );
        await App.Send<Result>(new LinkExternalLogin(ben, "google", AccountScenes.NewSubject()));
        var invitation = await ana.InviteAsync(App);
        await App.Send<Result<Household>>(new AcceptInvitation(ben, invitation.Token));
        var cy = await SignedUp.RegisterAsync(App, $"Cy {token}");
        await App.Send<Result>(new SetPassword(cy.AccountId, "hash"));
        await App.Send<Result>(
            new LinkExternalLogin(cy.AccountId, "google", AccountScenes.NewSubject())
        );

        var page = await ListAsync(token);

        var listed = page.Accounts.ToDictionary(a => a.Id);
        await Assert.That(page.Total).IsEqualTo(3);
        await Assert.That(listed[ana.AccountId].IsInstanceAdmin).IsTrue();
        await Assert.That(listed[ana.AccountId].CreatedAt).IsEqualTo(created);
        await Assert.That(listed[ana.AccountId].LastSignInAt).IsNull();
        await Assert
            .That(listed[ana.AccountId].SignInMethods)
            .IsEquivalentTo([SignInMethod.Passkey]);
        await Assert
            .That(listed[ana.AccountId].Households.Select(h => (h.Id, h.Role)))
            .IsEquivalentTo([(ana.Caller.HouseholdId, HouseholdRole.Owner)]);
        await Assert.That(listed[ben].IsInstanceAdmin).IsFalse();
        await Assert
            .That(listed[ben].SignInMethods)
            .IsEquivalentTo([SignInMethod.Password, SignInMethod.Google]);
        var benHouseholds = listed[ben].Households;
        await Assert
            .That(benHouseholds.Select(h => h.Role))
            .IsEquivalentTo([HouseholdRole.Owner, HouseholdRole.Member]);
        await Assert.That(benHouseholds[1].Id).IsEqualTo(ana.Caller.HouseholdId);
        await Assert.That(benHouseholds[1].Name).IsEqualTo($"Ana {token}'s household");
        await Assert
            .That(listed[cy.AccountId].SignInMethods)
            .IsEquivalentTo([SignInMethod.Passkey, SignInMethod.Password, SignInMethod.Google]);
    }

    [Test]
    public async Task Search_matches_part_of_an_email_or_a_display_name_ignoring_case()
    {
        var token = Token();
        var byName = await App.Registered(AccountScenes.NewEmail("plain"), $"Zed {token}");
        var byEmail = await App.Registered($"Sam-{token}@example.test", "Plain");
        await App.Registered(AccountScenes.NewEmail("other"), "Other");

        var found = await ListAsync($"  {token.ToUpperInvariant()} ");

        await Assert.That(found.Total).IsEqualTo(2);
        await Assert.That(found.Accounts.Select(a => a.Id)).IsEquivalentTo([byName, byEmail]);
    }

    [Test]
    [Arguments("a_b", "axb")]
    [Arguments("100%", "100x")]
    [Arguments("c\\d", "cd")]
    public async Task Search_reads_percent_underscore_and_backslash_literally(
        string literal,
        string lookalike
    )
    {
        var token = Token();
        var wanted = await App.Registered(AccountScenes.NewEmail(), $"{literal} {token}");
        await App.Registered(AccountScenes.NewEmail(), $"{lookalike} {token}");

        var found = await ListAsync($"{literal} {token}");

        await Assert.That(found.Accounts.Select(a => a.Id)).IsEquivalentTo([wanted]);
    }

    [Test]
    public async Task Fifty_accounts_make_a_page_and_the_rest_the_next_one_and_a_page_past_the_end_is_empty()
    {
        var token = Token();
        foreach (var n in Enumerable.Range(0, 51))
            await App.Registered(AccountScenes.NewEmail($"n{n:D2}"), $"Many {token}");

        var first = await ListAsync(token, 1);
        var second = await ListAsync(token, 2);
        var zero = await ListAsync(token, 0);
        var past = await ListAsync(token, 3);

        await Assert.That(first.Accounts.Count).IsEqualTo(50);
        await Assert.That(first.Total).IsEqualTo(51);
        await Assert.That(first.PageSize).IsEqualTo(50);
        await Assert.That(second.Accounts.Count).IsEqualTo(1);
        await Assert.That(second.Page).IsEqualTo(2);
        await Assert
            .That(first.Accounts.Select(a => a.Id).Contains(second.Accounts.Single().Id))
            .IsFalse();
        await Assert.That(zero.Page).IsEqualTo(1);
        await Assert
            .That(zero.Accounts.Select(a => a.Id))
            .IsEquivalentTo(first.Accounts.Select(a => a.Id));
        await Assert.That(past.Accounts).IsEmpty();
        await Assert.That(past.Total).IsEqualTo(51);
    }

    [Test]
    public async Task Accounts_are_listed_newest_first_then_unknown_creation_times_then_by_email()
    {
        var token = Token();
        var start = new DateTimeOffset(2026, 11, 1, 8, 0, 0, TimeSpan.Zero);
        App.Clock.Set(start);
        var older = await App.Registered(AccountScenes.NewEmail("older"), $"Older {token}");
        App.Clock.Set(start.AddDays(2));
        var newerB = await App.Registered($"b-{token}@example.test", $"Newer {token}");
        var newerA = await App.Registered($"a-{token}@example.test", $"Newer {token}");
        var unknown = await App.Registered(AccountScenes.NewEmail("unknown"), $"Unknown {token}");
        await ForgetTimesAsync(unknown);

        var found = await ListAsync(token);

        await Assert
            .That(found.Accounts.Select(a => a.Id))
            .IsEquivalentTo([newerA, newerB, older, unknown], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Signing_in_sets_the_last_sign_in_each_time()
    {
        var token = Token();
        var ben = await App.Registered(AccountScenes.NewEmail("ben"), $"Ben {token}");
        var first = new DateTimeOffset(2026, 12, 3, 9, 15, 0, TimeSpan.Zero);
        App.Clock.Set(first);

        await App.Send<Result>(new RecordSignIn(ben));
        var afterFirst = (await ListAsync(token)).Accounts.Single().LastSignInAt;
        App.Clock.Set(first.AddHours(5));
        await App.Send<Result>(new RecordSignIn(ben));
        var afterSecond = (await ListAsync(token)).Accounts.Single().LastSignInAt;

        await Assert.That(afterFirst).IsEqualTo(first);
        await Assert.That(afterSecond).IsEqualTo(first.AddHours(5));
    }

    [Test]
    public async Task An_account_made_before_the_times_were_kept_has_none_until_it_next_signs_in()
    {
        var token = Token();
        var ben = await App.Registered(AccountScenes.NewEmail("ben"), $"Ben {token}");
        await ForgetTimesAsync(ben);

        var before = (await ListAsync(token)).Accounts.Single();
        var signedIn = new DateTimeOffset(2026, 12, 4, 7, 0, 0, TimeSpan.Zero);
        App.Clock.Set(signedIn);
        await App.Send<Result>(new RecordSignIn(ben));
        var after = (await ListAsync(token)).Accounts.Single();

        await Assert.That(before.CreatedAt).IsNull();
        await Assert.That(before.LastSignInAt).IsNull();
        await Assert.That(after.CreatedAt).IsNull();
        await Assert.That(after.LastSignInAt).IsEqualTo(signedIn);
    }

    private static string Token() => Guid.NewGuid().ToString("N");

    private async Task<AdminAccountPage> ListAsync(string search, int page = 1) =>
        (await App.Send<Result<AdminAccountPage>>(new ListAdminAccounts(search, page))).Value;

    private async Task MakeAdminAsync(Guid accountId)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            """INSERT INTO "InstanceAdmins" ("AccountId", "GrantedAt") VALUES (@id, now())""",
            ("id", accountId)
        );
    }

    private async Task ForgetTimesAsync(Guid accountId)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            """UPDATE "Accounts" SET "CreatedAt" = NULL, "LastSignInAt" = NULL WHERE "Id" = @id""",
            ("id", accountId)
        );
    }
}
