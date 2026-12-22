using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Contracts;
using KungFood.Domain.AccessTokens;

namespace KungFood.Web.Tests;

/// <summary>
/// The access token endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What a token
/// may do and how it is kept is tested in KungFood.Specs/Rules/AccessTokens and on Postgres in KungFood.Integration.Tests/AccessTokens.
/// </summary>
public class AccessTokensOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid TokenId = Guid.NewGuid();
    private static readonly DateTimeOffset Made = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Used = new(2026, 12, 8, 10, 30, 0, TimeSpan.Zero);
    private static readonly string Secret = AccessTokenRules.Prefix + new string('s', 43);
    private static readonly string Root = $"/api/households/{Household}/access-tokens";

    private static AccessToken CreateToken(
        string name,
        AccessTokenPermissions permissions = AccessTokenPermissions.ReadOnly,
        DateTimeOffset? lastUsedAt = null,
        DateTimeOffset? expiresAt = null
    ) => new(TokenId, Sam, Household, name, Made, lastUsedAt, permissions, expiresAt);

    [Test]
    public async Task A_member_with_no_tokens_lists_an_empty_array_with_a_200()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListAccessTokens>(q => q.Caller.HouseholdId == Household)
            .RespondWith(Result.Ok<IReadOnlyList<AccessToken>>([]));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("[]");
    }

    [Test]
    public async Task A_list_names_each_token_with_its_permissions_and_shows_the_last_use_only_when_there_is_one()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListAccessTokens>(q => q.Caller.AccountId == Sam)
            .RespondWith(
                Result.Ok<IReadOnlyList<AccessToken>>([
                    CreateToken("Shopper", AccessTokenPermissions.ChangeShoppingList),
                    CreateToken("Reader", lastUsedAt: Used),
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var listed = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(listed[0].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "name", "createdAt", "permissions"]);
        await Assert.That(listed[0].GetProperty("id").GetGuid()).IsEqualTo(TokenId);
        await Assert.That(listed[0].GetProperty("name").GetString()).IsEqualTo("Shopper");
        await Assert.That(listed[0].GetProperty("createdAt").GetDateTimeOffset()).IsEqualTo(Made);
        await Assert
            .That(listed[0].GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!))
            .IsEquivalentTo(["ChangeShoppingList"]);
        await Assert.That(listed[1].GetProperty("permissions").GetArrayLength()).IsEqualTo(0);
        await Assert.That(listed[1].GetProperty("lastUsedAt").GetDateTimeOffset()).IsEqualTo(Used);
    }

    [Test]
    public async Task Making_a_token_is_a_201_with_the_secret_and_no_permission_when_none_are_named()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateAccessToken>(c =>
                c.Caller.HouseholdId == Household
                && c.Name == "Claude Code on my laptop"
                && c.Permissions == AccessTokenPermissions.ReadOnly
            )
            .RespondWith(
                Result.Ok(new IssuedAccessToken(CreateToken("Claude Code on my laptop"), Secret))
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Root, new NewAccessToken("Claude Code on my laptop"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var made = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(made.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "name", "createdAt", "permissions", "secret"]);
        await Assert.That(made.GetProperty("id").GetGuid()).IsEqualTo(TokenId);
        await Assert
            .That(made.GetProperty("name").GetString())
            .IsEqualTo("Claude Code on my laptop");
        await Assert.That(made.GetProperty("createdAt").GetDateTimeOffset()).IsEqualTo(Made);
        await Assert.That(made.GetProperty("permissions").GetArrayLength()).IsEqualTo(0);
        await Assert.That(made.GetProperty("secret").GetString()).IsEqualTo(Secret);
    }

    [Test]
    public async Task Permissions_are_named_in_the_request_and_in_the_answer()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        const AccessTokenPermissions both =
            AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan;
        site.Bus.WhenInvokedMessageOf<CreateAccessToken>(c => c.Permissions == both)
            .RespondWith(Result.Ok(new IssuedAccessToken(CreateToken("Both", both), Secret)));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                Root,
                new NewAccessToken("Both", ["ChangeShoppingList", "ChangeWeekPlan"])
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var made = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(made.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!))
            .IsEquivalentTo(["ChangeShoppingList", "ChangeWeekPlan"]);
    }

    [Test]
    [Arguments("ChangeEverything")]
    [Arguments("ReadOnly")]
    [Arguments("1")]
    [Arguments("changeweekplan")]
    public async Task A_permission_nobody_defined_reaches_the_handler_as_an_undefined_value_and_a_refusal_is_a_400(
        string name
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateAccessToken>(c =>
                c.Permissions == (AccessTokenPermissions)(-1)
            )
            .RespondWith(Result.Fail<IssuedAccessToken>(new AccessTokenPermissionInvalid()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Root, new NewAccessToken("Odd", ["ChangeShoppingList", name]));

        await ExpectProblem(response, 400, "access-token-permission-invalid");
    }

    [Test]
    public async Task A_permission_named_twice_reaches_the_handler_as_an_undefined_value_and_a_refusal_is_a_400()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateAccessToken>(c =>
                c.Permissions == (AccessTokenPermissions)(-1)
            )
            .RespondWith(Result.Fail<IssuedAccessToken>(new AccessTokenPermissionInvalid()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                Root,
                new NewAccessToken("Twice", ["ChangeWeekPlan", "ChangeWeekPlan"])
            );

        await ExpectProblem(response, 400, "access-token-permission-invalid");
    }

    [Test]
    [Arguments(null, AccessTokenLifetime.Days90)]
    [Arguments("Days30", AccessTokenLifetime.Days30)]
    [Arguments("Days90", AccessTokenLifetime.Days90)]
    [Arguments("Year", AccessTokenLifetime.Year)]
    [Arguments("Never", AccessTokenLifetime.Never)]
    public async Task A_lifetime_is_named_in_the_request_and_is_ninety_days_when_left_out(
        string? name,
        AccessTokenLifetime expected
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateAccessToken>(c => c.Lifetime == expected)
            .RespondWith(Result.Ok(new IssuedAccessToken(CreateToken("Timed"), Secret)));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Root, new NewAccessToken("Timed", Lifetime: name));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    [Arguments("Forever")]
    [Arguments("days30")]
    [Arguments("30")]
    [Arguments("")]
    public async Task A_lifetime_nobody_defined_reaches_the_handler_as_an_undefined_value_and_a_refusal_is_a_400(
        string name
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateAccessToken>(c =>
                !AccessTokenRules.IsDefined(c.Lifetime)
            )
            .RespondWith(Result.Fail<IssuedAccessToken>(new AccessTokenLifetimeInvalid()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Root, new NewAccessToken("Odd", Lifetime: name));

        await ExpectProblem(response, 400, "access-token-lifetime-invalid");
    }

    [Test]
    public async Task The_expiry_is_in_a_list_and_an_answer_only_when_the_token_has_one()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var expires = Made.AddDays(30);
        site.Bus.WhenInvokedMessageOf<ListAccessTokens>(q => q.Caller.AccountId == Sam)
            .RespondWith(
                Result.Ok<IReadOnlyList<AccessToken>>([
                    CreateToken("Month", expiresAt: expires),
                    CreateToken("Forever"),
                ])
            );
        site.Bus.WhenInvokedMessageOf<CreateAccessToken>(c =>
                c.Lifetime == AccessTokenLifetime.Days30
            )
            .RespondWith(
                Result.Ok(new IssuedAccessToken(CreateToken("Month", expiresAt: expires), Secret))
            );

        var listed = (
            await (
                await site.CreateClient(Sam).GetAsync(Root)
            ).Content.ReadFromJsonAsync<JsonElement>()
        )
            .EnumerateArray()
            .ToList();
        var made = await (
            await site.CreateClient(Sam)
                .PostAsJsonAsync(Root, new NewAccessToken("Month", Lifetime: "Days30"))
        ).Content.ReadFromJsonAsync<JsonElement>();

        await Assert
            .That(listed[0].GetProperty("expiresAt").GetDateTimeOffset())
            .IsEqualTo(expires);
        await Assert.That(listed[1].TryGetProperty("expiresAt", out _)).IsFalse();
        await Assert.That(made.GetProperty("expiresAt").GetDateTimeOffset()).IsEqualTo(expires);
    }

    [Test]
    public async Task A_name_that_will_not_do_is_a_400_with_the_name_problem()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateAccessToken>(c => c.Name == "  ")
            .RespondWith(Result.Fail<IssuedAccessToken>(new AccessTokenNameInvalid()));

        var response = await site.CreateClient(Sam).PostAsJsonAsync(Root, new NewAccessToken("  "));

        await ExpectProblem(response, 400, "access-token-name-invalid");
    }

    [Test]
    public async Task A_member_with_ten_tokens_gets_a_409_with_the_limit_problem()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateAccessToken>(c => c.Caller.AccountId == Sam)
            .RespondWith(Result.Fail<IssuedAccessToken>(new AccessTokenLimitReached()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Root, new NewAccessToken("One too many"));

        await ExpectProblem(response, 409, "access-token-limit-reached");
    }

    [Test]
    public async Task Revoking_is_a_204_with_no_body()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RevokeAccessToken>(c =>
                c.Caller.HouseholdId == Household && c.TokenId == TokenId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}/{TokenId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("");
    }

    [Test]
    public async Task Revoking_a_token_the_member_does_not_have_is_a_404_with_the_no_such_token_problem()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RevokeAccessToken>(c => c.TokenId == TokenId)
            .RespondWith(Result.Fail(new NoSuchAccessToken()));

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}/{TokenId}");

        await ExpectProblem(response, 404, "no-such-access-token");
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_tokens(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await ExpectProblem(response, 404, "no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    public static IEnumerable<string> ListEndpoints() => ["List", "Make", "Revoke"];

    private static HttpRequestMessage BuildRequest(string endpoint) =>
        endpoint switch
        {
            "List" => new HttpRequestMessage(HttpMethod.Get, Root),
            "Make" => new HttpRequestMessage(HttpMethod.Post, Root)
            {
                Content = JsonContent.Create(new NewAccessToken("Laptop")),
            },
            "Revoke" => new HttpRequestMessage(HttpMethod.Delete, $"{Root}/{TokenId}"),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };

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
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(status);
    }
}
