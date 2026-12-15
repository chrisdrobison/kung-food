using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using Npgsql;

namespace KungFood.Integration.Tests.OAuth;

// Slice B of [ADR 0080](../../../doc/decisions/0080-oauth-authorization-server.md): the token a client got at /oauth/token opens /mcp, and the member can end it on /account.
// The rules of OpenIddict itself (audience, expiry, rotation) are not tested again; these are the places where our code decides.
public class SigningInToMcp
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private Uri Web => System.App.GetEndpoint("web", "http");

    private OAuthRequest NewRequest(string? clientId = null) =>
        new(
            clientId
                ?? System.Clients.Serve(
                    Guid.NewGuid().ToString("N"),
                    [OAuthRequest.Redirect, "http://127.0.0.1/cb"]
                ),
            Web.GetLeftPart(UriPartial.Authority)
        );

    private async Task<JsonElement> GetJsonAsync(string urlOrPath)
    {
        using var http = new HttpClient { BaseAddress = Web };
        var response = await http.GetAsync(urlOrPath);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<List<JsonElement>> ConnectionsAsync(OAuthPerson person)
    {
        var response = await person.Browser.Get("/api/oauth/connections");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return [.. (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray()];
    }

    [Test]
    public async Task A_client_follows_the_401_to_the_documents_signs_the_member_in_and_uses_the_household_s_tools()
    {
        using var person = await OAuthPerson.RegisterAsync(System);

        var refused = await McpWire.ListToolsAsync(Web, null);
        var challenge = refused.Response.Headers.WwwAuthenticate.ToString();
        await Assert.That(challenge).StartsWith("Bearer resource_metadata=\"");
        var documentUrl = challenge.Split('"')[1];
        var resource = await GetJsonAsync(documentUrl);
        var server = await GetJsonAsync(
            resource.GetProperty("authorization_servers")[0].GetString()!.TrimEnd('/')
                + "/.well-known/oauth-authorization-server"
        );
        var request = NewRequest();
        var (access, _) = await OAuthFlow.ConnectAsync(person, request, "ChangeShoppingList");
        var tools = await McpWire.ListToolsAsync(Web, access);
        var call = await McpWire.CallAsync(Web, access, "get_shopping_list");

        await Assert.That(refused.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(challenge).StartsWith("Bearer resource_metadata=\"");
        await Assert
            .That(resource.GetProperty("resource").GetString())
            .IsEqualTo(person.Browser.Origin + "/mcp");
        await Assert
            .That(resource.GetProperty("authorization_servers").GetArrayLength())
            .IsEqualTo(1);
        await Assert
            .That(server.GetProperty("issuer").GetString())
            .IsEqualTo(resource.GetProperty("authorization_servers")[0].GetString());
        await Assert.That(request.Resource).IsEqualTo(resource.GetProperty("resource").GetString());
        await Assert.That(tools.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(tools.ToolNames).Contains("search_recipes");
        await Assert.That(tools.ToolNames).Contains("update_shopping_list");
        await Assert.That(call.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(call.Refused).IsFalse();
    }

    [Test]
    public async Task A_grant_without_a_permission_does_not_list_that_tool_and_a_call_to_it_is_refused()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var (access, _) = await OAuthFlow.ConnectAsync(person, NewRequest(), "ChangeWeekPlan");

        var tools = await McpWire.ListToolsAsync(Web, access);
        var call = await McpWire.CallAsync(Web, access, "update_shopping_list");

        await Assert.That(tools.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(tools.ToolNames).Contains("commit_week_plan");
        await Assert.That(tools.ToolNames).DoesNotContain("update_shopping_list");
        await Assert.That(call.Refused).IsTrue();
    }

    [Test]
    public async Task A_connection_ended_on_the_account_page_is_a_401_at_once_and_its_refresh_is_refused()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = NewRequest();
        var (access, refresh) = await OAuthFlow.ConnectAsync(person, request);
        var before = await McpWire.ListToolsAsync(Web, access);
        var connection = (await ConnectionsAsync(person)).Single();

        var ended = await person.Browser.Delete(
            $"/api/oauth/connections/{connection.GetProperty("id").GetGuid()}"
        );

        await Assert.That(before.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(ended.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var after = await McpWire.ListToolsAsync(Web, access);
        await Assert.That(after.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        var refreshed = await person.Browser.Post(
            "/oauth/token",
            request.RefreshForm(refresh),
            withRequestHeader: false
        );
        await Assert.That(refreshed.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await OAuthRequest.JsonOf(refreshed)).GetProperty("error").GetString())
            .IsEqualTo("invalid_grant");
        await Assert.That(await ConnectionsAsync(person)).IsEmpty();
    }

    [Test]
    public async Task A_member_who_left_the_household_is_a_401()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var (access, _) = await OAuthFlow.ConnectAsync(person, NewRequest());
        await LeaveAsync(person.Household);

        var answer = await McpWire.ListToolsAsync(Web, access);

        await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_oauth_token_opens_nothing_but_mcp_and_a_hand_made_token_still_opens_it()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var (access, _) = await OAuthFlow.ConnectAsync(person, NewRequest());
        var made = await person.Browser.Post(
            $"/api/households/{person.Household}/access-tokens",
            new
            {
                name = "Laptop",
                permissions = Array.Empty<string>(),
                lifetime = "Days30",
            }
        );
        var handMade = (await made.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("secret")
            .GetString()!;
        using var api = new HttpClient { BaseAddress = Web };
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/households/{person.Household}/recipes"
        );
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {access}");

        var onApi = await api.SendAsync(request);
        var oauthAtMcp = await McpWire.ListToolsAsync(Web, access);
        var handMadeAtMcp = await McpWire.ListToolsAsync(Web, handMade);

        await Assert.That(onApi.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(oauthAtMcp.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(handMadeAtMcp.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(handMadeAtMcp.ToolNames).Contains("search_recipes");
    }

    [Test]
    public async Task Allowing_the_same_client_in_the_same_household_again_leaves_one_connection_and_ends_the_earlier_one()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var first = NewRequest();
        var (earlier, _) = await OAuthFlow.ConnectAsync(person, first);
        var second = NewRequest(first.ClientId);
        var (later, _) = await OAuthFlow.ConnectAsync(person, second, "ChangeWeekPlan");

        var connections = await ConnectionsAsync(person);

        await Assert.That(connections.Count).IsEqualTo(1);
        await Assert
            .That(
                connections[0]
                    .GetProperty("permissions")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["ChangeWeekPlan"]);
        await Assert
            .That((await McpWire.ListToolsAsync(Web, earlier)).Response.StatusCode)
            .IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That((await McpWire.ListToolsAsync(Web, later)).Response.StatusCode)
            .IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_connection_names_the_client_s_host_and_name_the_household_and_what_it_may_do_and_is_the_member_s_alone()
    {
        using var sam = await OAuthPerson.RegisterAsync(System, "Sam");
        using var kim = await OAuthPerson.RegisterAsync(System, "Kim");
        var request = NewRequest();
        await OAuthFlow.ConnectAsync(sam, request, "ChangeShoppingList", "ChangeCookLog");

        var mine = (await ConnectionsAsync(sam)).Single();
        var theirs = await ConnectionsAsync(kim);
        var cannotEnd = await kim.Browser.Delete(
            $"/api/oauth/connections/{mine.GetProperty("id").GetGuid()}"
        );

        await Assert
            .That(mine.GetProperty("clientHost").GetString())
            .IsEqualTo(new Uri(request.ClientId).Host);
        await Assert.That(mine.GetProperty("clientName").GetString()).IsNotEmpty();
        await Assert.That(mine.GetProperty("householdId").GetGuid()).IsEqualTo(sam.Household);
        await Assert.That(mine.GetProperty("householdName").GetString()).IsNotEmpty();
        await Assert
            .That(mine.GetProperty("permissions").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["ChangeShoppingList", "ChangeCookLog"]);
        await Assert
            .That(mine.GetProperty("createdAt").GetDateTimeOffset())
            .IsGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
        await Assert.That(theirs).IsEmpty();
        await Assert.That(cannotEnd.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That((await ConnectionsAsync(sam)).Count).IsEqualTo(1);
    }

    private async Task LeaveAsync(Guid household)
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "DELETE FROM \"HouseholdMembers\" WHERE \"HouseholdId\" = @household",
            connection
        );
        command.Parameters.AddWithValue("household", household);
        await Assert.That(await command.ExecuteNonQueryAsync()).IsEqualTo(1);
    }
}
