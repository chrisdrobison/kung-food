using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Invitations;
using KungFood.Domain.Admin;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The sign-up invite endpoints and nothing behind them (EdgeOnlySite). The rules are tested on Postgres in
/// KungFood.Integration.Tests/Admin.
/// </summary>
public class SignUpInvitesOverTheApi
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();
    private static readonly DateTimeOffset Made = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task An_admin_lists_the_open_invites_in_the_wire_shape_and_learns_whether_mail_can_go(
        bool sendsEmail
    )
    {
        using var site = new EdgeOnlySite(sendsEmail: sendsEmail);
        site.MakeInstanceAdmin(Ana);
        var id = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ListSignUpInvites>()
            .RespondWith(
                Result.Ok<IReadOnlyList<OpenSignUpInvite>>([
                    new OpenSignUpInvite(id, "cy@example.test", "Ana", Made, Made.AddDays(14)),
                ])
            );

        var response = await site.CreateClient(Ana).GetAsync("/api/admin/sign-up-invites");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var invite = body.GetProperty("invites").EnumerateArray().Single();
        await Assert.That(body.GetProperty("canEmail").GetBoolean()).IsEqualTo(sendsEmail);
        await Assert
            .That(invite.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "email", "madeBy", "createdAt", "expiresAt"]);
        await Assert.That(invite.GetProperty("id").GetGuid()).IsEqualTo(id);
        await Assert.That(invite.GetProperty("email").GetString()).IsEqualTo("cy@example.test");
        await Assert.That(invite.GetProperty("madeBy").GetString()).IsEqualTo("Ana");
        await Assert
            .That(invite.GetProperty("expiresAt").GetDateTimeOffset())
            .IsEqualTo(Made.AddDays(14));
    }

    [Test]
    public async Task Making_an_invite_is_a_201_with_its_token_and_the_message_names_the_admin_the_email_and_the_register_page()
    {
        using var site = new EdgeOnlySite(sendsEmail: true);
        site.MakeInstanceAdmin(Ana);
        var id = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<CreateSignUpInvite>()
            .RespondWith(
                Result.Ok(new CreateSignUpInviteResult(id, "a-token", Made.AddDays(14), true))
            );

        var response = await site.CreateClient(Ana)
            .PostAsJsonAsync(
                "/api/admin/sign-up-invites",
                new { email = "cy@example.test", sendEmail = true }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "token", "expiresAt", "emailed"]);
        await Assert.That(body.GetProperty("id").GetGuid()).IsEqualTo(id);
        await Assert.That(body.GetProperty("token").GetString()).IsEqualTo("a-token");
        await Assert.That(body.GetProperty("emailed").GetBoolean()).IsTrue();
        await Assert
            .That(FindSent<CreateSignUpInvite>(site))
            .IsEquivalentTo([
                new CreateSignUpInvite(
                    Ana,
                    "cy@example.test",
                    true,
                    $"{StubbedWebRootSite.Origin}/register"
                ),
            ]);
    }

    [Test]
    public async Task Asking_to_email_the_link_on_a_server_that_sends_no_email_is_a_400_and_nothing_is_made()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);

        var response = await site.CreateClient(Ana)
            .PostAsJsonAsync(
                "/api/admin/sign-up-invites",
                new { email = "cy@example.test", sendEmail = true }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await ReadProblemSlugAsync(response))
            .IsEqualTo("sign-up-invite-not-emailable");
        await Assert.That(FindSent<CreateSignUpInvite>(site)).IsEmpty();
    }

    [Test]
    [Arguments(typeof(EmailInvalid), 400, "email-invalid")]
    [Arguments(typeof(SignUpInviteNotEmailable), 400, "sign-up-invite-not-emailable")]
    public async Task A_refused_invite_is_answered_with_its_status_and_problem(
        Type error,
        int status,
        string slug
    )
    {
        using var site = new EdgeOnlySite(sendsEmail: true);
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<CreateSignUpInvite>()
            .RespondWith(
                Result.Fail<CreateSignUpInviteResult>((IError)Activator.CreateInstance(error)!)
            );

        var response = await site.CreateClient(Ana)
            .PostAsJsonAsync(
                "/api/admin/sign-up-invites",
                new { email = "not an email", sendEmail = false }
            );

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert.That(await ReadProblemSlugAsync(response)).IsEqualTo(slug);
    }

    [Test]
    public async Task Revoking_an_invite_is_a_204_and_an_unknown_one_is_a_404_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var open = Guid.NewGuid();
        var unknown = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<RevokeSignUpInvite>(asked => asked.InviteId == unknown)
            .RespondWith(Result.Fail(new NoSuchSignUpInvite()));
        site.Bus.WhenInvokedMessageOf<RevokeSignUpInvite>(asked => asked.InviteId == open)
            .RespondWith(Result.Ok());

        var revoked = await site.CreateClient(Ana)
            .DeleteAsync($"/api/admin/sign-up-invites/{open}");
        var missing = await site.CreateClient(Ana)
            .DeleteAsync($"/api/admin/sign-up-invites/{unknown}");

        await Assert.That(revoked.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(await ReadProblemSlugAsync(missing))
            .IsEqualTo("sign-up-invite-not-found");
        await Assert
            .That(FindSent<RevokeSignUpInvite>(site))
            .IsEquivalentTo([
                new RevokeSignUpInvite(Ana, open),
                new RevokeSignUpInvite(Ana, unknown),
            ]);
    }

    [Test]
    public async Task An_account_that_is_not_an_admin_gets_404_from_every_route_and_nothing_is_asked()
    {
        using var site = new EdgeOnlySite();
        var client = site.CreateClient(Ben);
        var id = Guid.NewGuid();

        var list = await client.GetAsync("/api/admin/sign-up-invites");
        var make = await client.PostAsJsonAsync(
            "/api/admin/sign-up-invites",
            new { email = (string?)null, sendEmail = false }
        );
        var revoke = await client.DeleteAsync($"/api/admin/sign-up-invites/{id}");

        await Assert.That(list.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(make.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(revoke.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(FindSent<ListSignUpInvites>(site)).IsEmpty();
        await Assert.That(FindSent<CreateSignUpInvite>(site)).IsEmpty();
        await Assert.That(FindSent<RevokeSignUpInvite>(site)).IsEmpty();
    }

    [Test]
    public async Task Anyone_can_check_a_token_which_is_a_204_when_it_works_and_the_same_404_when_it_does_not()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<CheckSignUpInvite>(asked => asked.Token == "good")
            .RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<CheckSignUpInvite>(asked => asked.Token != "good")
            .RespondWith(Result.Fail(new InvitationNotUsable()));

        var good = await site.CreateClient()
            .PostAsJsonAsync("/api/auth/sign-up-invites/check", new { token = "good" });
        var bad = await site.CreateClient()
            .PostAsJsonAsync("/api/auth/sign-up-invites/check", new { token = "bad" });

        await Assert.That(good.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(bad.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await ReadProblemSlugAsync(bad)).IsEqualTo("invitation-not-usable");
        await Assert
            .That(FindSent<CheckSignUpInvite>(site).Select(c => c.Token!))
            .IsEquivalentTo(["good", "bad"]);
    }

    private static async Task<string?> ReadProblemSlugAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("type")
            .GetString()!
            .Replace("urn:kungfood:problem:", "");

    private static List<T> FindSent<T>(EdgeOnlySite site) =>
        [.. site.Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<T>()];
}
