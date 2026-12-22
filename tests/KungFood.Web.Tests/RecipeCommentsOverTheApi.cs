using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.RecipeComments;
using KungFood.Application.Recipes;
using KungFood.Domain.RecipeComments;

namespace KungFood.Web.Tests;

/// <summary>
/// The comment endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What commenting does
/// is tested on Postgres, in KungFood.Integration.Tests/RecipeComments.
/// </summary>
public class RecipeCommentsOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid CookbookId = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly Guid CommentId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root = $"/api/households/{Household}";
    private static readonly string Shared =
        $"{Root}/shared-cookbooks/{CookbookId}/recipes/{RecipeId}/comments";
    private static readonly string Own =
        $"{Root}/cookbooks/{CookbookId}/recipes/{RecipeId}/comments";
    private static readonly string OfRecipe = $"{Root}/recipes/{RecipeId}/comments";

    private static RecipeCommentView CreateView(
        string text,
        bool canDelete,
        string? writer = "Sam",
        string? household = "Sam's"
    ) =>
        new(
            new RecipeComment(CommentId, CookbookId, RecipeId, text, Sam, Household, Day),
            writer,
            household,
            canDelete
        );

    [Test]
    public async Task Reading_the_comments_of_a_shared_recipe_is_a_200_where_a_name_that_is_gone_is_left_out()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListSharedRecipeComments>(q =>
                q.Caller.HouseholdId == Household
                && q.CookbookId == CookbookId
                && q.RecipeId == RecipeId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<RecipeCommentView>>([
                    CreateView("Lovely.", true),
                    CreateView("Gone.", false, null, null),
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync(Shared);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var items = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(items[0].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo([
                "id",
                "text",
                "writtenAt",
                "canDelete",
                "writerName",
                "householdName",
            ]);
        await Assert
            .That(items[1].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "text", "writtenAt", "canDelete"]);
        await Assert.That(items[0].GetProperty("text").GetString()).IsEqualTo("Lovely.");
        await Assert.That(items[0].GetProperty("canDelete").GetBoolean()).IsTrue();
        await Assert.That(items[0].GetProperty("writerName").GetString()).IsEqualTo("Sam");
        await Assert.That(items[0].GetProperty("writtenAt").GetDateTimeOffset()).IsEqualTo(Day);
    }

    [Test]
    public async Task Commenting_on_a_shared_recipe_sends_the_text_on_and_is_a_201_of_the_comment()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CommentOnSharedRecipe>(c =>
                c.Caller.HouseholdId == Household
                && c.Caller.AccountId == Sam
                && c.CookbookId == CookbookId
                && c.RecipeId == RecipeId
                && c.Text == "More salt."
            )
            .RespondWith(Result.Ok(CreateView("More salt.", true)));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Shared, new { text = "More salt." });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(created.GetProperty("id").GetGuid()).IsEqualTo(CommentId);
        await Assert.That(created.GetProperty("text").GetString()).IsEqualTo("More salt.");
        await Assert.That(created.GetProperty("householdName").GetString()).IsEqualTo("Sam's");
    }

    [Test]
    public async Task Deleting_a_comment_of_a_shared_recipe_is_a_204()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<DeleteSharedRecipeComment>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeId == RecipeId
                && c.CommentId == CommentId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync($"{Shared}/{CommentId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Reading_the_comments_on_a_recipe_is_a_200_with_one_part_for_each_cookbook()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListRecipeComments>(q =>
                q.Caller.HouseholdId == Household && q.RecipeId == RecipeId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<RecipeConversation>>([
                    new RecipeConversation(CookbookId, "Weeknights", [CreateView("Lovely.", true)]),
                    new RecipeConversation(Guid.NewGuid(), "Holidays", []),
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync(OfRecipe);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var parts = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert.That(parts[0].GetProperty("cookbookId").GetGuid()).IsEqualTo(CookbookId);
        await Assert.That(parts[0].GetProperty("cookbookName").GetString()).IsEqualTo("Weeknights");
        await Assert
            .That(parts[0].GetProperty("comments")[0].GetProperty("text").GetString())
            .IsEqualTo("Lovely.");
        await Assert.That(parts[1].GetProperty("comments").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task Commenting_on_the_households_own_recipe_is_a_201_of_the_comment()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CommentOnRecipe>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeId == RecipeId
                && c.Text == "Thanks."
            )
            .RespondWith(Result.Ok(CreateView("Thanks.", true)));

        var response = await site.CreateClient(Sam).PostAsJsonAsync(Own, new { text = "Thanks." });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(created.GetProperty("text").GetString()).IsEqualTo("Thanks.");
    }

    [Test]
    public async Task Deleting_a_comment_on_the_households_own_recipe_is_a_204()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<DeleteRecipeComment>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeId == RecipeId
                && c.CommentId == CommentId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync($"{Own}/{CommentId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [Arguments("ListSharedRecipeComments", "no-such-cookbook", 404, null, null)]
    [Arguments("ListSharedRecipeComments", "no-such-recipe", 404, null, null)]
    [Arguments(
        "CommentOnSharedRecipe",
        "comments-not-allowed",
        403,
        "Your household can read this cookbook, not comment on it.",
        null
    )]
    [Arguments("CommentOnSharedRecipe", "no-such-cookbook", 404, null, null)]
    [Arguments("CommentOnSharedRecipe", "no-such-recipe", 404, null, null)]
    [Arguments("CommentOnSharedRecipe", "comment-invalid", 400, "Write a comment first.", "blank")]
    [Arguments(
        "CommentOnSharedRecipe",
        "comment-invalid",
        400,
        "A comment can be up to 1000 characters.",
        "too-long"
    )]
    [Arguments(
        "DeleteSharedRecipeComment",
        "comment-not-yours",
        403,
        "Only the person who wrote a comment, or the household that has the cookbook, can delete it.",
        null
    )]
    [Arguments(
        "DeleteSharedRecipeComment",
        "no-such-comment",
        404,
        "There is no such comment.",
        null
    )]
    [Arguments("DeleteSharedRecipeComment", "no-such-cookbook", 404, null, null)]
    [Arguments("DeleteSharedRecipeComment", "no-such-recipe", 404, null, null)]
    [Arguments("ListRecipeComments", "no-such-recipe", 404, null, null)]
    [Arguments("CommentOnRecipe", "no-such-cookbook", 404, null, null)]
    [Arguments("CommentOnRecipe", "no-such-recipe", 404, null, null)]
    [Arguments("CommentOnRecipe", "comment-invalid", 400, "Write a comment first.", "blank")]
    [Arguments("DeleteRecipeComment", "no-such-comment", 404, null, null)]
    [Arguments("DeleteRecipeComment", "no-such-cookbook", 404, null, null)]
    [Arguments("DeleteRecipeComment", "no-such-recipe", 404, null, null)]
    public async Task Each_refusal_is_its_problem_with_its_status(
        string endpoint,
        string slug,
        int status,
        string? detail,
        string? reason
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        IError refusal = slug switch
        {
            "comments-not-allowed" => new CommentsNotAllowed(),
            "comment-not-yours" => new CommentNotYours(),
            "no-such-comment" => new NoSuchRecipeComment(),
            "no-such-cookbook" => new NoSuchCookbook(),
            "no-such-recipe" => new NoSuchRecipe(),
            _ => new RecipeCommentInvalid(
                reason == "blank" ? RecipeCommentProblem.Blank : RecipeCommentProblem.TooLong
            ),
        };
        switch (endpoint)
        {
            case "ListSharedRecipeComments":
                site.Bus.WhenInvokedMessageOf<ListSharedRecipeComments>()
                    .RespondWith(Result.Fail<IReadOnlyList<RecipeCommentView>>(refusal));
                break;
            case "CommentOnSharedRecipe":
                site.Bus.WhenInvokedMessageOf<CommentOnSharedRecipe>()
                    .RespondWith(Result.Fail<RecipeCommentView>(refusal));
                break;
            case "DeleteSharedRecipeComment":
                site.Bus.WhenInvokedMessageOf<DeleteSharedRecipeComment>()
                    .RespondWith(Result.Fail(refusal));
                break;
            case "ListRecipeComments":
                site.Bus.WhenInvokedMessageOf<ListRecipeComments>()
                    .RespondWith(Result.Fail<IReadOnlyList<RecipeConversation>>(refusal));
                break;
            case "CommentOnRecipe":
                site.Bus.WhenInvokedMessageOf<CommentOnRecipe>()
                    .RespondWith(Result.Fail<RecipeCommentView>(refusal));
                break;
            default:
                site.Bus.WhenInvokedMessageOf<DeleteRecipeComment>()
                    .RespondWith(Result.Fail(refusal));
                break;
        }

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        if (detail is not null)
            await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo(detail);
        if (reason is not null)
            await Assert.That(problem.GetProperty("reason").GetString()).IsEqualTo(reason);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_comment_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_comment_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    public static IEnumerable<string> ListEndpoints() =>
        [
            "ListSharedRecipeComments",
            "CommentOnSharedRecipe",
            "DeleteSharedRecipeComment",
            "ListRecipeComments",
            "CommentOnRecipe",
            "DeleteRecipeComment",
        ];

    private static HttpRequestMessage BuildRequest(string endpoint)
    {
        var (method, path, body) = endpoint switch
        {
            "ListSharedRecipeComments" => (HttpMethod.Get, Shared, null),
            "CommentOnSharedRecipe" => (HttpMethod.Post, Shared, (object?)new { text = "x" }),
            "DeleteSharedRecipeComment" => (HttpMethod.Delete, $"{Shared}/{CommentId}", null),
            "ListRecipeComments" => (HttpMethod.Get, OfRecipe, null),
            "CommentOnRecipe" => (HttpMethod.Post, Own, (object?)new { text = "x" }),
            _ => (HttpMethod.Delete, $"{Own}/{CommentId}", null),
        };
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return request;
    }
}
