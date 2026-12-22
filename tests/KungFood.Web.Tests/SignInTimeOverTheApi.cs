using System.Net.Http.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Contracts;
using KungFood.Domain.Accounts;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// Every sign-in goes through the application cookie, so one method stands for all of them: the cookie's own event sends RecordSignIn. What
/// the command stores is tested in KungFood.Integration.Tests/Admin.
/// </summary>
public class SignInTimeOverTheApi
{
    private static readonly Guid Sam = Guid.NewGuid();

    [Test]
    public async Task Signing_the_session_in_sends_RecordSignIn_for_the_account()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<StartRegistration>(_ => true)
            .RespondWith(Result.Ok(new Account(Sam, "sam@example.com", "Sam")));
        site.Bus.WhenInvokedMessageOf<RegisterAccountWithPassword>(_ => true)
            .RespondWith(Result.Ok());

        await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/password",
                new PasswordRegistration("sam@example.com", "Sam", "correct horse battery")
            );

        await Assert
            .That(site.Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<RecordSignIn>())
            .IsEquivalentTo([new RecordSignIn(Sam)]);
    }
}
