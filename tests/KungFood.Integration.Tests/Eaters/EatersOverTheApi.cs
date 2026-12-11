using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using Npgsql;

namespace KungFood.Integration.Tests.Eaters;

public class EatersOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_child_added_to_the_household_appears_without_an_account()
    {
        using var browser = NewBrowser();
        var sam = await Register(browser, "Sam Cook");
        var household = await HouseholdOf(browser);

        var added = await browser.Post(
            $"/api/households/{household}/eaters",
            new { name = "Robin", dietaryFlags = new[] { "NutFree", "Vegetarian" } }
        );
        var listed = await Eaters(browser, household);

        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var robin = (await added.Content.ReadFromJsonAsync<EaterBody>())!;
        await Assert
            .That(added.Headers.Location?.AbsolutePath)
            .IsEqualTo($"/api/households/{household}/eaters/{robin.Id}");
        await Assert.That(robin.HasLogin).IsFalse();
        await Assert.That(listed.Select(e => e.Name)).IsEquivalentTo(["Sam Cook", "Robin"]);
        await Assert
            .That(listed.Single(e => e.Id == robin.Id).DietaryFlags)
            .IsEquivalentTo(["Vegetarian", "NutFree"]);
        await Assert
            .That(await Count("SELECT count(*) FROM \"Accounts\" WHERE \"DisplayName\" = 'Robin'"))
            .IsEqualTo(0);
        await Assert.That(listed.Single(e => e.Id == sam.Id).HasLogin).IsTrue();
    }

    [Test]
    public async Task A_member_who_joins_is_listed_as_an_eater()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        var alex = await Register(alexsBrowser, "Alex");
        var household = await HouseholdOf(samsBrowser);

        var invitation = await samsBrowser.Post($"/api/households/{household}/invitations");
        var token = (await invitation.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("token")
            .GetString();
        await alexsBrowser.Post("/api/invitations/accept", new { token });
        var listed = await Eaters(samsBrowser, household);

        var joined = listed.Single(e => e.Id == alex.Id);
        await Assert.That(joined.Name).IsEqualTo("Alex");
        await Assert.That(joined.HasLogin).IsTrue();
    }

    [Test]
    public async Task An_eater_is_read_changed_and_removed()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var robin = await Add(browser, household, "Robin", "NutFree");

        var changed = await browser.Put(
            $"/api/households/{household}/eaters/{robin.Id}",
            new { name = "Robyn", dietaryFlags = new[] { "DairyFree" } }
        );
        var read = await browser.Get($"/api/households/{household}/eaters/{robin.Id}");
        var removed = await browser.Delete($"/api/households/{household}/eaters/{robin.Id}");
        var readAgain = await browser.Get($"/api/households/{household}/eaters/{robin.Id}");

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = (await read.Content.ReadFromJsonAsync<EaterBody>())!;
        await Assert.That(body.Name).IsEqualTo("Robyn");
        await Assert.That(body.DietaryFlags).IsEquivalentTo(["DairyFree"]);
        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertProblem(readAgain, HttpStatusCode.NotFound, "no-such-eater");
    }

    [Test]
    public async Task A_member_keeps_flags_but_cannot_be_renamed_or_removed_as_an_eater()
    {
        using var browser = NewBrowser();
        var sam = await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var flagged = await browser.Put(
            $"/api/households/{household}/eaters/{sam.Id}",
            new { name = "Sam", dietaryFlags = new[] { "GlutenFree" } }
        );
        var renamed = await browser.Put(
            $"/api/households/{household}/eaters/{sam.Id}",
            new { name = "Someone else", dietaryFlags = Array.Empty<string>() }
        );
        var removed = await browser.Delete($"/api/households/{household}/eaters/{sam.Id}");
        var listed = await Eaters(browser, household);

        await Assert.That(flagged.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await AssertProblem(renamed, HttpStatusCode.Conflict, "eater-is-a-member");
        await AssertProblem(removed, HttpStatusCode.Conflict, "eater-is-a-member");
        await Assert.That(listed.Single().DietaryFlags).IsEquivalentTo(["GlutenFree"]);
    }

    [Test]
    public async Task A_bad_name_is_refused()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var blank = await browser.Post(
            $"/api/households/{household}/eaters",
            new { name = " ", dietaryFlags = Array.Empty<string>() }
        );
        var tooLong = await browser.Post(
            $"/api/households/{household}/eaters",
            new { name = new string('r', 101) }
        );
        var unknownFlag = await browser.Post(
            $"/api/households/{household}/eaters",
            new { name = "Robin", dietaryFlags = new[] { "Sugarless" } }
        );

        await AssertProblem(blank, HttpStatusCode.BadRequest, "eater-name-missing");
        await AssertProblem(tooLong, HttpStatusCode.BadRequest, "eater-name-too-long");
        await Assert.That(unknownFlag.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That((await Eaters(browser, household)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Another_household_cannot_see_or_change_an_eater()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var samsHousehold = await HouseholdOf(samsBrowser);
        var alexsHousehold = await HouseholdOf(alexsBrowser);
        var robin = await Add(samsBrowser, samsHousehold, "Robin", "NutFree");

        var listSamsAsAlex = await alexsBrowser.Get($"/api/households/{samsHousehold}/eaters");
        var readFromSams = await alexsBrowser.Get(
            $"/api/households/{samsHousehold}/eaters/{robin.Id}"
        );
        var addToSams = await alexsBrowser.Post(
            $"/api/households/{samsHousehold}/eaters",
            new { name = "Intruder" }
        );
        var changeInSams = await alexsBrowser.Put(
            $"/api/households/{samsHousehold}/eaters/{robin.Id}",
            new { name = "Changed" }
        );
        var removeFromSams = await alexsBrowser.Delete(
            $"/api/households/{samsHousehold}/eaters/{robin.Id}"
        );
        var readThroughOwn = await alexsBrowser.Get(
            $"/api/households/{alexsHousehold}/eaters/{robin.Id}"
        );
        var changeThroughOwn = await alexsBrowser.Put(
            $"/api/households/{alexsHousehold}/eaters/{robin.Id}",
            new { name = "Changed" }
        );
        var removeThroughOwn = await alexsBrowser.Delete(
            $"/api/households/{alexsHousehold}/eaters/{robin.Id}"
        );
        var missing = await alexsBrowser.Get(
            $"/api/households/{alexsHousehold}/eaters/{Guid.NewGuid()}"
        );

        foreach (
            var response in new[]
            {
                listSamsAsAlex,
                readFromSams,
                addToSams,
                changeInSams,
                removeFromSams,
            }
        )
            await AssertProblem(response, HttpStatusCode.NotFound, "no-such-household");
        foreach (
            var response in new[] { readThroughOwn, changeThroughOwn, removeThroughOwn, missing }
        )
            await AssertProblem(response, HttpStatusCode.NotFound, "no-such-eater");
        var stillThere = (await Eaters(samsBrowser, samsHousehold)).Single(e => e.Id == robin.Id);
        await Assert.That(stillThere.Name).IsEqualTo("Robin");
        await Assert.That(stillThere.DietaryFlags).IsEquivalentTo(["NutFree"]);
        await Assert
            .That((await Eaters(alexsBrowser, alexsHousehold)).Select(e => e.Name))
            .IsEquivalentTo(["Alex"]);
    }

    [Test]
    public async Task The_foods_an_eater_does_not_eat_are_kept_listed_replaced_and_found_by_search()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var robin = await Add(browser, household, "Robin");
        var url = $"/api/households/{household}/eaters/{robin.Id}/foods";

        var found = await browser.Get($"/api/households/{household}/foods?q=scallion");
        var set = await browser.Put(
            url,
            new
            {
                foods = new[]
                {
                    new { food = "green-onion", kind = "Avoids" },
                    new { food = "peanut", kind = "Allergy" },
                },
            }
        );
        var listed = await Eaters(browser, household);

        await Assert.That(found.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(
                (await found.Content.ReadFromJsonAsync<List<JsonElement>>())!.Select(f =>
                    f.GetProperty("id").GetString()
                )
            )
            .Contains("green-onion");
        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(listed.Single(e => e.Id == robin.Id).Foods!.Select(f => (f.Food, f.Name, f.Kind)))
            .IsEquivalentTo([
                ("peanut", "Peanut", "Allergy"),
                ("green-onion", "Green onion", "Avoids"),
            ]);

        var cleared = await browser.Put(url, new { foods = Array.Empty<object>() });

        await Assert.That(cleared.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That((await Eaters(browser, household)).Single(e => e.Id == robin.Id).Foods)
            .IsEmpty();
    }

    [Test]
    public async Task A_list_with_an_unknown_food_a_repeat_or_too_many_is_refused_and_nothing_changes()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var robin = await Add(browser, household, "Robin");
        var url = $"/api/households/{household}/eaters/{robin.Id}/foods";
        await browser.Put(url, new { foods = new[] { new { food = "peanut", kind = "Allergy" } } });

        var unknown = await browser.Put(
            url,
            new { foods = new[] { new { food = "not-a-food", kind = "Avoids" } } }
        );
        var twice = await browser.Put(
            url,
            new
            {
                foods = new[]
                {
                    new { food = "mushroom", kind = "Avoids" },
                    new { food = "mushroom", kind = "Allergy" },
                },
            }
        );
        var tooMany = await browser.Put(
            url,
            new
            {
                foods = Enumerable
                    .Range(0, 51)
                    .Select(i => new { food = $"f{i}", kind = "Avoids" }),
            }
        );
        var badKind = await browser.Put(
            url,
            new { foods = new[] { new { food = "mushroom", kind = "Dislikes" } } }
        );

        await AssertProblem(unknown, HttpStatusCode.BadRequest, "eater-foods-invalid");
        await AssertProblem(twice, HttpStatusCode.BadRequest, "eater-foods-invalid");
        await AssertProblem(tooMany, HttpStatusCode.BadRequest, "eater-foods-invalid");
        await Assert.That(badKind.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(
                (await Eaters(browser, household))
                    .Single(e => e.Id == robin.Id)
                    .Foods!.Single()
                    .Food
            )
            .IsEqualTo("peanut");
    }

    [Test]
    public async Task Another_household_cannot_set_or_see_the_foods_an_eater_does_not_eat()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var samsHousehold = await HouseholdOf(samsBrowser);
        var alexsHousehold = await HouseholdOf(alexsBrowser);
        var robin = await Add(samsBrowser, samsHousehold, "Robin");
        await samsBrowser.Put(
            $"/api/households/{samsHousehold}/eaters/{robin.Id}/foods",
            new { foods = new[] { new { food = "peanut", kind = "Allergy" } } }
        );

        var intoSams = await alexsBrowser.Put(
            $"/api/households/{samsHousehold}/eaters/{robin.Id}/foods",
            new { foods = Array.Empty<object>() }
        );
        var throughOwn = await alexsBrowser.Put(
            $"/api/households/{alexsHousehold}/eaters/{robin.Id}/foods",
            new { foods = Array.Empty<object>() }
        );
        var searchSams = await alexsBrowser.Get($"/api/households/{samsHousehold}/foods?q=peanut");

        await AssertProblem(intoSams, HttpStatusCode.NotFound, "no-such-household");
        await AssertProblem(throughOwn, HttpStatusCode.NotFound, "no-such-eater");
        await AssertProblem(searchSams, HttpStatusCode.NotFound, "no-such-household");
        await Assert
            .That(
                (await Eaters(samsBrowser, samsHousehold))
                    .Single(e => e.Id == robin.Id)
                    .Foods!.Count
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task A_signed_out_request_for_eaters_is_refused()
    {
        using var browser = NewBrowser();

        var list = await browser.Get($"/api/households/{Guid.NewGuid()}/eaters");
        var add = await browser.Post(
            $"/api/households/{Guid.NewGuid()}/eaters",
            new { name = "Robin" }
        );

        await Assert.That(list.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(add.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static async Task AssertProblem(
        HttpResponseMessage response,
        HttpStatusCode status,
        string slug
    )
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    private static async Task<Guid> HouseholdOf(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private static async Task<List<EaterBody>> Eaters(Browser browser, Guid household)
    {
        var response = await browser.Get($"/api/households/{household}/eaters");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<EaterBody>>())!;
    }

    private static async Task<EaterBody> Add(
        Browser browser,
        Guid household,
        string name,
        params string[] flags
    )
    {
        var response = await browser.Post(
            $"/api/households/{household}/eaters",
            new { name, dietaryFlags = flags }
        );
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<EaterBody>())!;
    }

    private async Task<long> Count(string sql) => Convert.ToInt64(await Scalar(sql));

    private async Task<object?> Scalar(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return await command.ExecuteScalarAsync();
    }

    private Browser NewBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static async Task<AccountBody> Register(Browser browser, string displayName)
    {
        var passkey = new SoftwareAuthenticator();
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new
            {
                email = $"{displayName.ToLowerInvariant().Replace(' ', '.')}.{Guid.NewGuid():N}@example.com",
                displayName,
            }
        );
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(await begin.Content.ReadAsStringAsync(), browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await finish.Content.ReadFromJsonAsync<AccountBody>())!;
    }
}
