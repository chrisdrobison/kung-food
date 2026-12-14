using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Contracts;
using KungFood.Domain.Eaters;

namespace KungFood.Web.Tests;

// The eater endpoints and nothing behind them (EdgeOnlySite); the foods an eater does not eat have their own file's worth of wire shape in FoodsAnEaterDoesNotEatOverTheApi.
// What an eater is, and how a name and flags are kept, is tested in KungFood.Specs/Rules/Eaters and on Postgres in KungFood.Integration.Tests/Eaters.
public class EatersOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid EaterId = Guid.NewGuid();
    private static readonly string Root = $"/api/households/{Household}/eaters";

    private static EdgeOnlySite Site()
    {
        var site = new EdgeOnlySite();
        site.Member(Sam, Household);
        return site;
    }

    [Test]
    [MethodDataSource(nameof(Endpoints))]
    public async Task Every_eater_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = Site();

        var response = await site.Client().SendAsync(Request(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task Replacing_an_eater_answers_the_eater_as_changed()
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<UpdateEater>(c => c.EaterId == EaterId && c.Name == "Robin")
            .RespondWith(
                Result.Ok(
                    new Eater(
                        EaterId,
                        "Robin",
                        Sam,
                        [
                            KungFood.Domain.Eaters.DietaryFlag.Vegan,
                            KungFood.Domain.Eaters.DietaryFlag.NutFree,
                        ]
                    )
                )
            );

        var response = await site.Client(Sam)
            .PutAsJsonAsync(
                $"{Root}/{EaterId}",
                new EaterChanges(
                    "Robin",
                    [KungFood.Contracts.DietaryFlag.Vegan, KungFood.Contracts.DietaryFlag.NutFree]
                )
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "name", "hasLogin", "dietaryFlags", "foods"]);
        await Assert.That(body.GetProperty("id").GetGuid()).IsEqualTo(EaterId);
        await Assert.That(body.GetProperty("name").GetString()).IsEqualTo("Robin");
        await Assert.That(body.GetProperty("hasLogin").GetBoolean()).IsTrue();
        await Assert.That(body.GetProperty("dietaryFlags").GetArrayLength()).IsEqualTo(2);
        await Assert.That(body.GetProperty("foods").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    [Arguments("missing", "eater-name-missing")]
    [Arguments("too-long", "eater-name-too-long")]
    public async Task A_name_the_handler_refuses_on_a_replace_is_a_400_with_its_problem(
        string refusal,
        string slug
    )
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<UpdateEater>(c => c.EaterId == EaterId)
            .RespondWith(
                Result.Fail<Eater>(
                    refusal == "missing" ? new EaterNameMissing() : new EaterNameTooLong(100)
                )
            );

        var response = await site.Client(Sam)
            .PutAsJsonAsync($"{Root}/{EaterId}", new EaterChanges(" ", []));

        await Assert.That((int)response.StatusCode).IsEqualTo(400);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    public static IEnumerable<string> Endpoints() =>
        ["List", "Add", "Get", "Put", "PutFoods", "Delete"];

    private static HttpRequestMessage Request(string endpoint) =>
        endpoint switch
        {
            "List" => new HttpRequestMessage(HttpMethod.Get, Root),
            "Add" => new HttpRequestMessage(HttpMethod.Post, Root)
            {
                Content = JsonContent.Create(new EaterChanges("Robin", [])),
            },
            "Get" => new HttpRequestMessage(HttpMethod.Get, $"{Root}/{EaterId}"),
            "Put" => new HttpRequestMessage(HttpMethod.Put, $"{Root}/{EaterId}")
            {
                Content = JsonContent.Create(new EaterChanges("Robin", [])),
            },
            "PutFoods" => new HttpRequestMessage(HttpMethod.Put, $"{Root}/{EaterId}/foods")
            {
                Content = JsonContent.Create(new EaterFoodsChanges([])),
            },
            "Delete" => new HttpRequestMessage(HttpMethod.Delete, $"{Root}/{EaterId}"),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
}
