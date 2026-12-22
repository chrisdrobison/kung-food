using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Households;
using KungFood.Application.OAuth;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.OAuth;

namespace KungFood.Web.Tests;

/// <summary>
/// The consent endpoints and the server's metadata document, with each answer a handler can give stubbed at the bus (EdgeOnlySite). The
/// code flow itself is tested on the real system in KungFood.Integration.Tests/OAuth; the rules of a document and a scope in
/// KungFood.Specs/Rules/OAuth.
/// </summary>
public class OAuthOverTheApi
{
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Household = Guid.NewGuid();
    private const string ClientId = "https://claude.ai/oauth/client.json";
    private const string Redirect = "https://claude.ai/api/mcp/auth_callback";
    private const string Query =
        "response_type=code&client_id=https%3A%2F%2Fclaude.ai%2Foauth%2Fclient.json&redirect_uri=https%3A%2F%2Fclaude.ai%2Fapi%2Fmcp%2Fauth_callback&state=s";

    private static string ConsentUrl =>
        $"/api/oauth/consent?clientId={Uri.EscapeDataString(ClientId)}&redirectUri={Uri.EscapeDataString(Redirect)}&scope=plan%3Awrite";

    private static EdgeOnlySite CreateSite() => new();

    private static async Task ExpectProblem(HttpResponseMessage response, int status, string slug)
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    [Test]
    public async Task The_consent_details_name_who_asks_where_the_answer_goes_what_was_asked_for_and_the_households()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<GetOAuthConsent>(q =>
                q.AccountId == Sam
                && q.ClientId == ClientId
                && q.RedirectUri == Redirect
                && q.Scope == "plan:write"
            )
            .RespondWith(
                Result.Ok(
                    new OAuthConsent(
                        "claude.ai",
                        "Claude",
                        "claude.ai",
                        false,
                        AccessTokenPermissions.ChangeWeekPlan
                            | AccessTokenPermissions.ChangeCookLog,
                        [new OAuthHouseholdChoice(Household, "Home")]
                    )
                )
            );

        var response = await site.CreateClient(Sam).GetAsync(ConsentUrl);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("clientHost").GetString()).IsEqualTo("claude.ai");
        await Assert.That(body.GetProperty("clientName").GetString()).IsEqualTo("Claude");
        await Assert.That(body.GetProperty("redirectHost").GetString()).IsEqualTo("claude.ai");
        await Assert.That(body.GetProperty("onlyLoopbackRedirects").GetBoolean()).IsFalse();
        await Assert
            .That(body.GetProperty("requested").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["ChangeWeekPlan", "ChangeCookLog"]);
        var households = body.GetProperty("households").EnumerateArray().Single();
        await Assert.That(households.GetProperty("id").GetGuid()).IsEqualTo(Household);
        await Assert.That(households.GetProperty("name").GetString()).IsEqualTo("Home");
    }

    [Test]
    public async Task A_client_the_server_does_not_accept_is_a_400_with_the_oauth_client_not_accepted_problem()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<GetOAuthConsent>(_ => true)
            .RespondWith(Result.Fail<OAuthConsent>(new OAuthClientNotAccepted("gone")));

        await ExpectProblem(
            await site.CreateClient(Sam).GetAsync(ConsentUrl),
            400,
            "oauth-client-not-accepted"
        );
    }

    [Test]
    public async Task Allowing_is_a_204_that_sets_a_short_lived_cookie_only_the_authorization_endpoint_receives()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<DecideOAuthConsent>(c =>
                c.AccountId == Sam
                && c.ClientId == ClientId
                && c.RedirectUri == Redirect
                && c.Allow
                && c.HouseholdId == Household
                && c.Permissions
                    == (
                        AccessTokenPermissions.ChangeWeekPlan | AccessTokenPermissions.ChangeRecipes
                    )
            )
            .RespondWith(
                Result.Ok(
                    new OAuthDecision(
                        true,
                        Household,
                        AccessTokenPermissions.ChangeWeekPlan
                            | AccessTokenPermissions.ChangeRecipes,
                        ["plan:write", "recipes:write"]
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                "/api/oauth/consent",
                new
                {
                    query = Query,
                    allow = true,
                    householdId = Household,
                    permissions = new[] { "ChangeWeekPlan", "ChangeRecipes" },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var cookie = response
            .Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("kf.oauth-consent="));
        await Assert.That(cookie).Contains("path=/oauth/authorize");
        await Assert.That(cookie).Contains("httponly");
        await Assert.That(cookie).Contains("secure");
        await Assert.That(cookie).Contains("samesite=lax");
        await Assert.That(cookie).Contains("max-age=120");
    }

    [Test]
    public async Task Denying_is_a_204_with_the_same_kind_of_cookie()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<DecideOAuthConsent>(c => !c.Allow)
            .RespondWith(Result.Ok(OAuthDecision.Denied));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync("/api/oauth/consent", new { query = Query, allow = false });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(
                response.Headers.GetValues("Set-Cookie").Any(c => c.StartsWith("kf.oauth-consent="))
            )
            .IsTrue();
    }

    [Test]
    public async Task A_household_the_member_is_not_in_is_a_404_and_no_cookie_is_set()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<DecideOAuthConsent>(_ => true)
            .RespondWith(Result.Fail<OAuthDecision>(new NoSuchHousehold()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                "/api/oauth/consent",
                new
                {
                    query = Query,
                    allow = true,
                    householdId = Household,
                }
            );

        await ExpectProblem(response, 404, "no-such-household");
        await Assert.That(response.Headers.Contains("Set-Cookie")).IsFalse();
    }

    [Test]
    public async Task A_permission_that_is_not_one_of_the_four_is_refused_with_the_permission_invalid_problem()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<DecideOAuthConsent>(c => (int)c.Permissions == -1)
            .RespondWith(Result.Fail<OAuthDecision>(new AccessTokenPermissionInvalid()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                "/api/oauth/consent",
                new
                {
                    query = Query,
                    allow = true,
                    householdId = Household,
                    permissions = new[] { "DeleteEverything" },
                }
            );

        await ExpectProblem(response, 400, "access-token-permission-invalid");
        await Assert.That(response.Headers.Contains("Set-Cookie")).IsFalse();
    }

    [Test]
    public async Task A_query_that_names_no_client_or_redirect_is_a_400_and_reaches_no_handler()
    {
        using var site = CreateSite();

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                "/api/oauth/consent",
                new
                {
                    query = "response_type=code",
                    allow = true,
                    householdId = Household,
                }
            );

        await ExpectProblem(response, 400, "oauth-client-not-accepted");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Both_consent_endpoints_refuse_a_signed_out_request_and_the_answer_needs_the_request_header()
    {
        using var site = CreateSite();

        var get = await site.CreateClient().GetAsync(ConsentUrl);
        var post = await site.CreateClient()
            .PostAsJsonAsync("/api/oauth/consent", new { query = Query, allow = false });
        var noHeader = site.CreateClient(Sam);
        noHeader.DefaultRequestHeaders.Remove("X-KF-Request");
        var forged = await noHeader.PostAsJsonAsync(
            "/api/oauth/consent",
            new { query = Query, allow = false }
        );

        await Assert.That(get.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(post.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(forged.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(0);
    }

    [Test]
    public async Task The_server_metadata_says_clients_are_known_by_a_document_use_no_secret_and_prove_possession_with_s256()
    {
        using var site = CreateSite();

        var response = await site.CreateClient()
            .GetAsync("/.well-known/oauth-authorization-server");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var meta = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(meta.GetProperty("issuer").GetString())
            .IsEqualTo(StubbedWebRootSite.Origin + "/");
        await Assert
            .That(meta.GetProperty("authorization_endpoint").GetString())
            .IsEqualTo($"{StubbedWebRootSite.Origin}/oauth/authorize");
        await Assert
            .That(meta.GetProperty("token_endpoint").GetString())
            .IsEqualTo($"{StubbedWebRootSite.Origin}/oauth/token");
        await Assert
            .That(meta.GetProperty("client_id_metadata_document_supported").GetBoolean())
            .IsTrue();
        await Assert
            .That(
                meta.GetProperty("token_endpoint_auth_methods_supported")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["none"]);
        await Assert
            .That(
                meta.GetProperty("code_challenge_methods_supported")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["S256"]);
        await Assert
            .That(
                meta.GetProperty("response_types_supported")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["code"]);
        await Assert
            .That(
                meta.GetProperty("grant_types_supported")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["authorization_code", "refresh_token"]);
        await Assert
            .That(meta.GetProperty("authorization_response_iss_parameter_supported").GetBoolean())
            .IsTrue();
        await Assert.That(meta.TryGetProperty("registration_endpoint", out _)).IsFalse();
        await Assert.That(meta.TryGetProperty("jwks_uri", out _)).IsFalse();
    }

    [Test]
    [Arguments("/.well-known/oauth-protected-resource/mcp")]
    [Arguments("/.well-known/oauth-protected-resource")]
    public async Task The_protected_resource_document_names_mcp_on_the_public_origin_and_the_one_authorization_server_the_metadata_names(
        string path
    )
    {
        using var site = CreateSite();
        var client = site.CreateClient();

        var response = await client.GetAsync(path);
        var server = await (
            await client.GetAsync("/.well-known/oauth-authorization-server")
        ).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/json");
        var meta = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(client.BaseAddress!.Host)
            .IsNotEqualTo(new Uri(StubbedWebRootSite.Origin).Host);
        await Assert
            .That(meta.GetProperty("resource").GetString())
            .IsEqualTo(StubbedWebRootSite.Origin + "/mcp");
        await Assert
            .That(
                meta.GetProperty("authorization_servers")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo([server.GetProperty("issuer").GetString()!]);
        await Assert
            .That(
                meta.GetProperty("bearer_methods_supported")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["header"]);
        await Assert
            .That(meta.GetProperty("scopes_supported").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["shopping:write", "plan:write", "recipes:write", "cooklog:write"]);
    }

    [Test]
    public async Task The_connections_are_the_members_own_with_the_client_host_what_it_may_do_and_the_household()
    {
        using var site = CreateSite();
        var id = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ListOAuthConnections>(q => q.AccountId == Sam)
            .RespondWith(
                Result.Ok<IReadOnlyList<OAuthConnectionWithHousehold>>([
                    new OAuthConnectionWithHousehold(
                        new OAuthConnection(
                            id,
                            ClientId,
                            "Claude",
                            Household,
                            AccessTokenPermissions.ChangeShoppingList
                                | AccessTokenPermissions.ChangeCookLog,
                            new DateTimeOffset(2026, 12, 15, 9, 30, 0, TimeSpan.Zero)
                        ),
                        "Home"
                    ),
                    new OAuthConnectionWithHousehold(
                        new OAuthConnection(
                            Guid.NewGuid(),
                            "https://chatgpt.com/oauth/client.json",
                            "ChatGPT",
                            Guid.NewGuid(),
                            AccessTokenPermissions.ReadOnly,
                            new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero)
                        ),
                        null
                    ),
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync("/api/oauth/connections");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var rows = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert.That(rows.Count).IsEqualTo(2);
        await Assert.That(rows[0].GetProperty("id").GetGuid()).IsEqualTo(id);
        await Assert.That(rows[0].GetProperty("clientHost").GetString()).IsEqualTo("claude.ai");
        await Assert.That(rows[0].GetProperty("clientName").GetString()).IsEqualTo("Claude");
        await Assert.That(rows[0].GetProperty("householdId").GetGuid()).IsEqualTo(Household);
        await Assert.That(rows[0].GetProperty("householdName").GetString()).IsEqualTo("Home");
        await Assert
            .That(rows[0].GetProperty("permissions").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["ChangeShoppingList", "ChangeCookLog"]);
        await Assert
            .That(rows[0].GetProperty("createdAt").GetDateTimeOffset())
            .IsEqualTo(new DateTimeOffset(2026, 12, 15, 9, 30, 0, TimeSpan.Zero));
        await Assert.That(rows[1].TryGetProperty("householdName", out _)).IsFalse();
        await Assert.That(rows[1].GetProperty("permissions").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task Ending_a_connection_is_a_204_and_one_the_member_does_not_have_is_a_404_problem()
    {
        using var site = CreateSite();
        var mine = Guid.NewGuid();
        var theirs = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<EndOAuthConnection>(c =>
                c.AccountId == Sam && c.ConnectionId == mine
            )
            .RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<EndOAuthConnection>(c => c.ConnectionId == theirs)
            .RespondWith(Result.Fail(new NoSuchOAuthConnection()));

        var ended = await site.CreateClient(Sam).DeleteAsync($"/api/oauth/connections/{mine}");
        var missing = await site.CreateClient(Sam).DeleteAsync($"/api/oauth/connections/{theirs}");

        await Assert.That(ended.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await ExpectProblem(missing, 404, "no-such-oauth-connection");
    }

    [Test]
    public async Task The_connections_need_a_signed_in_member_and_a_write_needs_the_request_header()
    {
        using var site = CreateSite();
        var id = Guid.NewGuid();
        var noHeader = site.CreateClient(Sam);
        noHeader.DefaultRequestHeaders.Remove("X-KF-Request");

        var list = await site.CreateClient().GetAsync("/api/oauth/connections");
        var end = await site.CreateClient().DeleteAsync($"/api/oauth/connections/{id}");
        var forged = await noHeader.DeleteAsync($"/api/oauth/connections/{id}");

        await Assert.That(list.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(end.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(forged.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(0);
    }
}
