using System.Net;
using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using LiveAccessTokensController = KungFood.Web.Controllers.AccessTokensController;

namespace KungFood.Web.Tests;

// The real controller and handlers behind the API host, with the tokens held in memory.
public class AccessTokensOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();

    [Test]
    public async Task A_member_with_no_tokens_lists_none()
    {
        using var site = new BuiltSite();

        var listed = await Tokens(site).List(Household, CancellationToken.None);

        await Assert.That(StatusOf(listed)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(ValueOf(listed)).IsEmpty();
    }

    [Test]
    public async Task Making_a_token_is_a_201_with_the_secret_once_and_the_list_after_it_never_holds_the_secret()
    {
        using var site = new BuiltSite();

        var made = await Tokens(site)
            .Make(
                Household,
                new NewAccessToken("Claude Code on my laptop"),
                CancellationToken.None
            );

        var token = ValueOf(made);
        var listed = ValueOf(await Tokens(site).List(Household, CancellationToken.None));
        await Assert.That(StatusOf(made)).IsEqualTo(StatusCodes.Status201Created);
        await Assert.That(token.Secret).StartsWith("kf_");
        await Assert.That(token.Secret.Length).IsEqualTo(46);
        await Assert.That(token.Name).IsEqualTo("Claude Code on my laptop");
        await Assert.That(listed.Single().Id).IsEqualTo(token.Id);
        await Assert.That(listed.Single().LastUsedAt).IsNull();
        await Assert.That(JsonSerializer.Serialize(listed, Json)).DoesNotContain(token.Secret);
        await Assert.That(JsonSerializer.Serialize(listed, Json)).DoesNotContain("lastUsedAt");
    }

    [Test]
    public async Task A_token_is_read_only_unless_given_permissions_and_the_list_names_them()
    {
        using var site = new BuiltSite();

        var plain = ValueOf(
            await Tokens(site).Make(Household, new NewAccessToken("Reader"), CancellationToken.None)
        );
        var shopper = ValueOf(
            await Tokens(site)
                .Make(
                    Household,
                    new NewAccessToken("Shopper", ["ChangeShoppingList"]),
                    CancellationToken.None
                )
        );
        var both = ValueOf(
            await Tokens(site)
                .Make(
                    Household,
                    new NewAccessToken("Both", ["ChangeShoppingList", "ChangeWeekPlan"]),
                    CancellationToken.None
                )
        );

        var listed = ValueOf(await Tokens(site).List(Household, CancellationToken.None));
        await Assert.That(plain.Permissions).IsEmpty();
        await Assert.That(shopper.Permissions).IsEquivalentTo(["ChangeShoppingList"]);
        await Assert
            .That(both.Permissions)
            .IsEquivalentTo(["ChangeShoppingList", "ChangeWeekPlan"]);
        await Assert.That(listed.Single(t => t.Id == plain.Id).Permissions).IsEmpty();
        await Assert
            .That(listed.Single(t => t.Id == both.Id).Permissions)
            .IsEquivalentTo(["ChangeShoppingList", "ChangeWeekPlan"]);
        await Assert
            .That(JsonSerializer.Serialize(listed.Single(t => t.Id == shopper.Id), Json))
            .Contains("\"permissions\":[\"ChangeShoppingList\"]");
    }

    [Test]
    [Arguments("ChangeEverything")]
    [Arguments("ReadOnly")]
    [Arguments("1")]
    [Arguments("changeweekplan")]
    public async Task A_permission_nobody_defined_is_a_400_and_makes_no_token(string name)
    {
        using var site = new BuiltSite();

        var made = await Tokens(site)
            .Make(
                Household,
                new NewAccessToken("Odd", ["ChangeShoppingList", name]),
                CancellationToken.None
            );

        await Assert.That(StatusOf(made)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(made).Type)
            .IsEqualTo("urn:kungfood:problem:access-token-permission-invalid");
        await Assert
            .That(ValueOf(await Tokens(site).List(Household, CancellationToken.None)))
            .IsEmpty();
    }

    [Test]
    public async Task A_permission_named_twice_is_a_400()
    {
        using var site = new BuiltSite();

        var made = await Tokens(site)
            .Make(
                Household,
                new NewAccessToken("Twice", ["ChangeWeekPlan", "ChangeWeekPlan"]),
                CancellationToken.None
            );

        await Assert.That(StatusOf(made)).IsEqualTo(StatusCodes.Status400BadRequest);
    }

    [Test]
    public async Task A_name_that_is_blank_is_a_400_and_the_eleventh_token_is_a_409()
    {
        using var site = new BuiltSite();
        var blank = await Tokens(site)
            .Make(Household, new NewAccessToken("  "), CancellationToken.None);
        for (var i = 0; i < 10; i++)
            await Tokens(site)
                .Make(Household, new NewAccessToken($"Token {i}"), CancellationToken.None);

        var eleventh = await Tokens(site)
            .Make(Household, new NewAccessToken("One too many"), CancellationToken.None);

        await Assert.That(StatusOf(blank)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(blank).Type)
            .IsEqualTo("urn:kungfood:problem:access-token-name-invalid");
        await Assert.That(StatusOf(eleventh)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(eleventh).Type)
            .IsEqualTo("urn:kungfood:problem:access-token-limit-reached");
    }

    [Test]
    public async Task Revoking_is_a_204_the_second_time_a_404_and_the_token_is_gone_from_the_list()
    {
        using var site = new BuiltSite();
        var token = ValueOf(
            await Tokens(site).Make(Household, new NewAccessToken("Laptop"), CancellationToken.None)
        );

        var first = await Tokens(site).Revoke(Household, token.Id, CancellationToken.None);
        var second = await Tokens(site).Revoke(Household, token.Id, CancellationToken.None);

        await Assert.That(first).IsTypeOf<NoContentResult>();
        await Assert
            .That(((ObjectResult)second).StatusCode)
            .IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ValueOf(await Tokens(site).List(Household, CancellationToken.None)))
            .IsEmpty();
    }

    [Test]
    public async Task The_endpoints_refuse_a_request_that_is_not_signed_in()
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync($"/api/households/{Household}/access-tokens");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static LiveAccessTokensController Tokens(WebApplicationFactory<Program> site)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, Household)));
        return new LiveAccessTokensController(
            http.RequestServices.GetRequiredService<IMessageBus>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static ProblemDetails ProblemOf<T>(ActionResult<T> result) =>
        (ProblemDetails)((ObjectResult)result.Result!).Value!;

    private static T ValueOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).Value is ProblemDetails problem
            ? throw new InvalidOperationException($"{problem.Status}: {problem.Detail}")
            : (T)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
