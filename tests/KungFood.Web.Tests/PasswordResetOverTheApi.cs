using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Contracts;
using KungFood.Web.Auth;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The password reset endpoints and what they answer for each refusal; the rules behind them are tested on Postgres and Mailpit, and the
/// whole journey in KungFood.Integration.Tests/Passwords.
/// </summary>
public class PasswordResetOverTheApi
{
    private const string Token = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ-";
    private const string Fresh = "a brand new password";

    [Test]
    public async Task Asking_for_a_link_is_a_202_and_sends_the_email_with_the_address_of_the_reset_page()
    {
        using var site = new EdgeOnlySite(sendsEmail: true);
        site.Bus.WhenInvokedMessageOf<RequestPasswordReset>(_ => true).RespondWith(Result.Ok());

        var response = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/password/reset/request",
                new PasswordResetRequest("Ana@Example.com")
            );

        var sent = FindSent<RequestPasswordReset>(site).Single();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(sent.Email).IsEqualTo("Ana@Example.com");
        await Assert
            .That(sent.PageAddress)
            .IsEqualTo($"{StubbedWebRootSite.Origin}/reset-password");
    }

    [Test]
    public async Task Asking_on_a_server_that_sends_no_email_is_a_404_with_its_problem_and_sends_nothing()
    {
        using var site = new EdgeOnlySite();

        var response = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/password/reset/request",
                new PasswordResetRequest("ana@example.com")
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("email-not-configured"));
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task The_providers_say_whether_the_server_can_email_a_reset(bool sendsEmail)
    {
        using var site = new EdgeOnlySite(sendsEmail);

        var providers = await site.CreateClient()
            .GetFromJsonAsync<JsonElement>("/api/auth/providers");

        await Assert
            .That(providers.GetProperty("passwordReset").GetBoolean())
            .IsEqualTo(sendsEmail);
    }

    [Test]
    public async Task Resetting_with_a_good_token_is_a_204_and_sends_the_token_with_only_a_hash_of_the_password()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<ResetPassword>(_ => true).RespondWith(Result.Ok());

        var response = await ResetPasswordAsync(site, Token, Fresh);

        var sent = FindSent<ResetPassword>(site).Single();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(response.Headers.Contains("Set-Cookie")).IsFalse();
        await Assert.That(sent.Token).IsEqualTo(Token);
        await Assert.That(sent.PasswordHash).IsNotEqualTo(Fresh);
        await Assert
            .That(
                site.Services.GetRequiredService<PasswordHashing>()
                    .Matches(sent.PasswordHash, Fresh)
            )
            .IsTrue();
    }

    [Test]
    [Arguments(11)]
    [Arguments(129)]
    public async Task Resetting_to_a_password_out_of_bounds_is_a_400_and_does_not_touch_the_link(
        int length
    )
    {
        using var site = new EdgeOnlySite();

        var response = await ResetPasswordAsync(site, Token, new string('a', length));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("password-invalid"));
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task A_link_that_does_not_work_is_a_404_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<ResetPassword>(_ => true)
            .RespondWith(Result.Fail(new PasswordResetNotUsable()));

        var response = await ResetPasswordAsync(site, Token, Fresh);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("password-reset-not-usable"));
    }

    [Test]
    public async Task A_host_with_no_sender_address_stops_the_server_starting()
    {
        using var site = new StubbedWebRootSite().WithWebHostBuilder(builder =>
            builder.UseSetting("Smtp:Host", "mail.example.test")
        );

        await Assert.That(() => site.CreateClient()).Throws<InvalidOperationException>();
    }

    private static IEnumerable<T> FindSent<T>(EdgeOnlySite site) =>
        site.Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<T>();

    private static string BuildProblemUrn(string slug) => $"urn:kungfood:problem:{slug}";

    private static async Task<string?> ReadProblemTypeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString();

    private static Task<HttpResponseMessage> ResetPasswordAsync(
        EdgeOnlySite site,
        string token,
        string password
    ) =>
        site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/password/reset",
                new PasswordResetCompletion(token, password)
            );
}
