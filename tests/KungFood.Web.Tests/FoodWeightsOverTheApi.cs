using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Foods;
using KungFood.Domain.Foods;

namespace KungFood.Web.Tests;

/// <summary>
/// The household weight endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What a
/// weight does is in KungFood.Specs/Rules/Foods and, on Postgres, KungFood.Integration.Tests/Foods.
/// </summary>
public class FoodWeightsOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly string Root = $"/api/households/{Household}/foods/flour/weights";

    private static HttpRequestMessage BuildPutRequest(string body) =>
        new(HttpMethod.Put, Root)
        {
            Content = new StringContent(body, MediaTypeHeaderValue.Parse("application/json")),
        };

    private static T FindSent<T>(EdgeOnlySite site) =>
        site.Bus.Invoked.OfType<Wolverine.Envelope>().Select(e => e.Message).OfType<T>().Single();

    [Test]
    public async Task Setting_a_weight_sends_it_and_answers_the_weight_as_kept()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetHouseholdFoodWeight>()
            .RespondWith(Result.Ok(new HouseholdFoodWeight("flour", "cup", "sifted", 120)));

        var response = await site.CreateClient(Sam)
            .SendAsync(
                BuildPutRequest("""{"measure":"cup","preparation":"sifted","grams":"120"}""")
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                """{"foodId":"flour","measure":"cup","preparation":"sifted","grams":"120"}"""
            );
        var sent = FindSent<SetHouseholdFoodWeight>(site);
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(Household);
        await Assert.That(sent.Caller.AccountId).IsEqualTo(Sam);
        await Assert.That(sent.FoodId).IsEqualTo("flour");
        await Assert.That(sent.Measure).IsEqualTo("cup");
        await Assert.That(sent.Preparation).IsEqualTo("sifted");
        await Assert.That(sent.Grams).IsEqualTo("120");
    }

    [Test]
    public async Task A_tenth_of_a_gram_is_answered_as_a_plain_decimal()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetHouseholdFoodWeight>()
            .RespondWith(Result.Ok(new HouseholdFoodWeight("flour", "tbsp", null, new(15, 2))));

        var response = await site.CreateClient(Sam)
            .SendAsync(BuildPutRequest("""{"measure":"tbsp","grams":"7.5"}"""));

        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("grams")
                    .GetString()
            )
            .IsEqualTo("7.5");
    }

    [Test]
    [Arguments("no-such-food", 404)]
    [Arguments("household-weight-invalid", 400)]
    [Arguments("household-weight-out-of-range", 400)]
    public async Task Each_refusal_of_setting_a_weight_is_its_problem_with_its_status(
        string slug,
        int status
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetHouseholdFoodWeight>()
            .RespondWith(Result.Fail<HouseholdFoodWeight>(CreateRefusal(slug)));

        var response = await site.CreateClient(Sam)
            .SendAsync(BuildPutRequest("""{"measure":"cup","grams":"1250"}"""));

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

    [Test]
    public async Task Removing_a_weight_sends_the_measure_and_preparation_and_answers_204()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RemoveHouseholdFoodWeight>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .DeleteAsync($"{Root}?measure=cup&preparation=sifted");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var sent = FindSent<RemoveHouseholdFoodWeight>(site);
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(Household);
        await Assert.That(sent.FoodId).IsEqualTo("flour");
        await Assert.That(sent.Measure).IsEqualTo("cup");
        await Assert.That(sent.Preparation).IsEqualTo("sifted");
    }

    [Test]
    public async Task Removing_a_weight_of_an_unknown_measure_is_a_400_problem()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RemoveHouseholdFoodWeight>()
            .RespondWith(Result.Fail(new HouseholdFoodWeightInvalid()));

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}?measure=pinch");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo("urn:kungfood:problem:household-weight-invalid");
    }

    [Test]
    public async Task Both_endpoints_refuse_a_signed_out_request()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var put = await site.CreateClient()
            .SendAsync(BuildPutRequest("""{"measure":"cup","grams":"120"}"""));
        var delete = await site.CreateClient().DeleteAsync($"{Root}?measure=cup");

        await Assert.That(put.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(delete.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static IError CreateRefusal(string slug) =>
        slug switch
        {
            "no-such-food" => new NoSuchFood(),
            "household-weight-invalid" => new HouseholdFoodWeightInvalid(),
            _ => new HouseholdFoodWeightOutOfRange(),
        };
}
