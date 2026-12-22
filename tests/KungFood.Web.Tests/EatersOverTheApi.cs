using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Households;
using KungFood.Contracts;
using KungFood.Domain.Eaters;
using ContractFlag = KungFood.Contracts.DietaryFlag;
using DomainFlag = KungFood.Domain.Eaters.DietaryFlag;

namespace KungFood.Web.Tests;

/// <summary>
/// The eater endpoints and nothing behind them (EdgeOnlySite); the foods an eater does not eat have their own file's worth of wire shape in
/// FoodsAnEaterDoesNotEatOverTheApi. What an eater is, and how a name and flags are kept, is tested in KungFood.Specs/Rules/Eaters and on
/// Postgres in KungFood.Integration.Tests/Eaters.
/// </summary>
public class EatersOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid EaterId = Guid.NewGuid();
    private static readonly string Root = $"/api/households/{Household}/eaters";

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_eater_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task Replacing_an_eater_answers_the_eater_as_changed()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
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

        var response = await site.CreateClient(Sam)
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
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<UpdateEater>(c => c.EaterId == EaterId)
            .RespondWith(
                Result.Fail<Eater>(
                    refusal == "missing" ? new EaterNameMissing() : new EaterNameTooLong(100)
                )
            );

        var response = await site.CreateClient(Sam)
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

    [Test]
    public async Task Listing_eaters_is_a_200_in_the_handlers_order_with_who_has_a_login()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListEaters>(q =>
                q.Caller.AccountId == Sam && q.Caller.HouseholdId == Household
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<Eater>>([
                    new Eater(Sam, "Sam", Sam, []),
                    CreateRobin(DomainFlag.Vegetarian),
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""[{"id":"{{Sam}}","name":"Sam","hasLogin":true,"dietaryFlags":[],"foods":[]},{"id":"{{EaterId}}","name":"Robin","hasLogin":false,"dietaryFlags":["Vegetarian"],"foods":[]}]"""
            );
    }

    [Test]
    public async Task Reading_an_eater_asks_for_the_eater_in_the_route_and_answers_it()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetEater>(q =>
                q.EaterId == EaterId && q.Caller.HouseholdId == Household
            )
            .RespondWith(Result.Ok(CreateRobin(DomainFlag.Halal)));

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{EaterId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"id":"{{EaterId}}","name":"Robin","hasLogin":false,"dietaryFlags":["Halal"],"foods":[]}"""
            );
    }

    [Test]
    public async Task Adding_an_eater_is_a_201_at_the_new_eaters_address_and_sends_the_name_and_flags()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddEater>()
            .RespondWith(Result.Ok(CreateRobin(DomainFlag.NutFree, DomainFlag.Vegetarian)));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                Root,
                new NewEater("Robin", [ContractFlag.NutFree, ContractFlag.Vegetarian])
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(response.Headers.Location?.AbsolutePath).IsEqualTo($"{Root}/{EaterId}");
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"id":"{{EaterId}}","name":"Robin","hasLogin":false,"dietaryFlags":["NutFree","Vegetarian"],"foods":[]}"""
            );
        var sent = site.FindSent<AddEater>().Single();
        await Assert.That(sent.Caller.AccountId).IsEqualTo(Sam);
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(Household);
        await Assert.That(sent.Name).IsEqualTo("Robin");
        await Assert
            .That(sent.DietaryFlags)
            .IsEquivalentTo([DomainFlag.NutFree, DomainFlag.Vegetarian]);
    }

    [Test]
    [MethodDataSource(nameof(ListEveryFlag))]
    public async Task Each_dietary_flag_is_sent_as_the_domain_flag_of_the_same_name(
        ContractFlag flag
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddEater>().RespondWith(Result.Ok(CreateRobin()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Root, new NewEater("Robin", [flag]));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(site.FindSent<AddEater>().Single().DietaryFlags.Select(f => f.ToString()))
            .IsEquivalentTo([flag.ToString()]);
    }

    [Test]
    public async Task A_dietary_flag_nobody_defined_is_a_400_and_sends_nothing()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .PostAsync(
                Root,
                new StringContent(
                    """{"name":"Robin","dietaryFlags":["Sugarless"]}""",
                    System.Text.Encoding.UTF8,
                    "application/json"
                )
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.FindSent<AddEater>()).IsEmpty();
    }

    [Test]
    [Arguments("POST")]
    [Arguments("PUT")]
    public async Task A_request_with_no_name_or_flags_sends_an_empty_name_and_no_flags(
        string method
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddEater>().RespondWith(Result.Ok(CreateRobin()));
        site.Bus.WhenInvokedMessageOf<UpdateEater>().RespondWith(Result.Ok(CreateRobin()));
        var request = new HttpRequestMessage(
            new HttpMethod(method),
            method == "POST" ? Root : $"{Root}/{EaterId}"
        )
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
        };

        await site.CreateClient(Sam).SendAsync(request);

        var (name, flags) =
            method == "POST"
                ? (
                    site.FindSent<AddEater>().Single().Name,
                    site.FindSent<AddEater>().Single().DietaryFlags
                )
                : (
                    site.FindSent<UpdateEater>().Single().Name,
                    site.FindSent<UpdateEater>().Single().DietaryFlags
                );
        await Assert.That(name).IsEqualTo("");
        await Assert.That(flags).IsEmpty();
    }

    [Test]
    public async Task Replacing_an_eater_sends_the_route_eater_the_name_and_the_flags()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<UpdateEater>().RespondWith(Result.Ok(CreateRobin()));

        await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/{EaterId}",
                new EaterChanges("Robyn", [ContractFlag.Kosher, ContractFlag.EggFree])
            );

        var sent = site.FindSent<UpdateEater>().Single();
        await Assert.That(sent.Caller.AccountId).IsEqualTo(Sam);
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(Household);
        await Assert.That(sent.EaterId).IsEqualTo(EaterId);
        await Assert.That(sent.Name).IsEqualTo("Robyn");
        await Assert
            .That(sent.DietaryFlags)
            .IsEquivalentTo([DomainFlag.Kosher, DomainFlag.EggFree]);
    }

    [Test]
    public async Task A_name_the_handler_refuses_on_an_add_is_a_400_with_its_problem()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddEater>()
            .RespondWith(Result.Fail<Eater>(new EaterNameTooLong(100)));

        var response = await site.CreateClient(Sam).PostAsJsonAsync(Root, new NewEater("x", []));

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That((int)response.StatusCode).IsEqualTo(400);
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:eater-name-too-long");
        await Assert
            .That(problem.GetProperty("detail").GetString())
            .IsEqualTo("An eater's name is at most 100 characters.");
    }

    [Test]
    [Arguments("Put")]
    [Arguments("Delete")]
    public async Task Renaming_or_removing_a_member_as_an_eater_is_a_409_with_its_problem(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<UpdateEater>()
            .RespondWith(Result.Fail<Eater>(new EaterIsAMember()));
        site.Bus.WhenInvokedMessageOf<RemoveEater>().RespondWith(Result.Fail(new EaterIsAMember()));

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await AssertProblem(response, 409, "eater-is-a-member");
    }

    [Test]
    [Arguments("Get")]
    [Arguments("Put")]
    [Arguments("Delete")]
    public async Task An_eater_the_household_does_not_have_is_a_404_with_its_problem(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetEater>()
            .RespondWith(Result.Fail<Eater>(new NoSuchEater()));
        site.Bus.WhenInvokedMessageOf<UpdateEater>()
            .RespondWith(Result.Fail<Eater>(new NoSuchEater()));
        site.Bus.WhenInvokedMessageOf<RemoveEater>().RespondWith(Result.Fail(new NoSuchEater()));

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await AssertProblem(response, 404, "no-such-eater");
    }

    [Test]
    public async Task A_household_the_handler_cannot_find_is_a_404_with_its_problem()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListEaters>()
            .RespondWith(Result.Fail<IReadOnlyList<Eater>>(new NoSuchHousehold()));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await AssertProblem(response, 404, "no-such-household");
    }

    [Test]
    public async Task Removing_an_eater_is_a_204_with_no_body_and_sends_the_route_eater()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RemoveEater>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}/{EaterId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("");
        var sent = site.FindSent<RemoveEater>().Single();
        await Assert.That(sent.EaterId).IsEqualTo(EaterId);
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(Household);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_eater_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_eaters(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await AssertProblem(response, 404, "no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
        await Assert
            .That(((Wolverine.Envelope)site.Bus.Invoked.Single()).Message)
            .IsTypeOf<ResolveCaller>();
    }

    public static IEnumerable<ContractFlag> ListEveryFlag() => Enum.GetValues<ContractFlag>();

    private static Eater CreateRobin(params DomainFlag[] flags) =>
        new(EaterId, "Robin", null, flags);

    private static async Task AssertProblem(HttpResponseMessage response, int status, string slug)
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    public static IEnumerable<string> ListEndpoints() =>
        ["List", "Add", "Get", "Put", "PutFoods", "Delete"];

    private static HttpRequestMessage BuildRequest(string endpoint) =>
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
