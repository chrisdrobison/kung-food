using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Invitations;
using KungFood.Application.Models;
using KungFood.Contracts;
using KungFood.Domain.Models;
using HouseholdModelProvider = KungFood.Domain.Models.HouseholdModelProvider;

namespace KungFood.Web.Tests;

/// <summary>
/// The model key endpoints and nothing behind them (EdgeOnlySite). What each provider takes is tested in KungFood.Specs/Rules/Models, and
/// keeping the key on Postgres in KungFood.Integration.Tests/Models.
/// </summary>
public class HouseholdModelKeyOverTheApi
{
    private const string Key = "test-key-not-real";

    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly string Url = $"/api/households/{Household}/model-key";
    private static readonly DateTimeOffset SavedAt = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly SavedHouseholdModelKey Saved = new(
        HouseholdModelProvider.Bedrock,
        "us-east-1",
        null,
        null,
        true,
        SavedAt,
        false
    );
    private const string SavedBody =
        """{"key":{"provider":"Bedrock","region":"us-east-1","address":null,"model":null,"hasKey":true,"savedAt":"2026-12-20T09:00:00+00:00","needsSavingAgain":false}}""";

    [Test]
    public async Task Reading_answers_what_is_kept_and_has_no_key_in_it()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetHouseholdModelKey>(q =>
                q.Caller.AccountId == Sam && q.Caller.HouseholdId == Household
            )
            .RespondWith(Result.Ok<SavedHouseholdModelKey?>(Saved));

        var response = await site.CreateClient(Sam).GetAsync(Url);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(SavedBody);
    }

    [Test]
    public async Task Reading_with_none_kept_is_a_200_of_null()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetHouseholdModelKey>(_ => true)
            .RespondWith(Result.Ok<SavedHouseholdModelKey?>(null));

        var response = await site.CreateClient(Sam).GetAsync(Url);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("""{"key":null}""");
    }

    [Test]
    public async Task Saving_sends_the_parts_and_answers_what_is_now_kept()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SaveHouseholdModelKey>(c =>
                c.Caller.AccountId == Sam
                && c.Caller.HouseholdId == Household
                && c.Provider == HouseholdModelProvider.Bedrock
                && c.Key == new ModelKeySecret(Key)
                && c.Region == "us-east-1"
                && c.Address == null
                && c.Model == null
            )
            .RespondWith(Result.Ok(Saved));

        var response = await SendSaveAsync(
            site,
            $$"""{"provider":"Bedrock","key":"{{Key}}","region":"us-east-1"}"""
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(SavedBody);
    }

    [Test]
    public async Task Saving_sends_the_model_and_answers_it()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SaveHouseholdModelKey>(c => c.Model == "some/model")
            .RespondWith(
                Result.Ok(
                    Saved with
                    {
                        Provider = HouseholdModelProvider.OpenAI,
                        Model = "some/model",
                    }
                )
            );

        var response = await SendSaveAsync(
            site,
            $$"""{"provider":"OpenAI","key":"{{Key}}","model":"some/model"}"""
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .Contains("\"model\":\"some/model\"");
    }

    [Test]
    [Arguments("""{"key":"test-key-not-real"}""")]
    [Arguments("""{"provider":"Elsewhere","key":"test-key-not-real"}""")]
    [Arguments("""{"provider":9,"key":"test-key-not-real"}""")]
    public async Task A_missing_or_unknown_provider_is_a_400_that_asks_nothing_of_the_key(
        string body
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await SendSaveAsync(site, body);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await response.Content.ReadAsStringAsync()).DoesNotContain(Key);
        await Assert.That(site.FindSent<SaveHouseholdModelKey>()).IsEmpty();
    }

    [Test]
    [Arguments(ModelKeyField.Key, ModelKeyProblemReason.Missing, "key", "missing")]
    [Arguments(ModelKeyField.Region, ModelKeyProblemReason.NotUsed, "region", "not-used")]
    [Arguments(ModelKeyField.Address, ModelKeyProblemReason.TooLong, "address", "too-long")]
    [Arguments(ModelKeyField.Key, ModelKeyProblemReason.Malformed, "key", "malformed")]
    [Arguments(ModelKeyField.Model, ModelKeyProblemReason.Missing, "model", "missing")]
    [Arguments(ModelKeyField.Address, ModelKeyProblemReason.NotPublic, "address", "not-public")]
    public async Task A_key_that_cannot_be_kept_is_its_problem_with_the_field_and_the_reason(
        ModelKeyField field,
        ModelKeyProblemReason reason,
        string fieldCode,
        string reasonCode
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SaveHouseholdModelKey>(_ => true)
            .RespondWith(Result.Fail<SavedHouseholdModelKey>(new ModelKeyInvalid(field, reason)));

        var response = await SendSaveAsync(site, $$"""{"provider":"OpenAI","key":"{{Key}}"}""");

        var problem = await ReadProblemAsync(response, 400, "model-key-invalid");
        await Assert.That(problem.GetProperty("field").GetString()).IsEqualTo(fieldCode);
        await Assert.That(problem.GetProperty("reason").GetString()).IsEqualTo(reasonCode);
        await Assert.That(problem.GetRawText()).DoesNotContain(Key);
    }

    [Test]
    public async Task Removing_is_a_204_with_no_body()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RemoveHouseholdModelKey>(c =>
                c.Caller.HouseholdId == Household
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync(Url);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("");
    }

    [Test]
    public async Task A_member_who_is_not_an_owner_gets_owner_only()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RemoveHouseholdModelKey>(_ => true)
            .RespondWith(Result.Fail(new NotAnOwner()));

        var response = await site.CreateClient(Sam).DeleteAsync(Url);

        await ReadProblemAsync(response, 403, "owner-only");
    }

    [Test]
    public async Task An_account_that_is_not_a_member_gets_a_404_before_the_bus_reads_a_key()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Guid.NewGuid()).GetAsync(Url);

        await ReadProblemAsync(response, 404, "no-such-household");
        await Assert.That(site.FindSent<GetHouseholdModelKey>()).IsEmpty();
    }

    [Test]
    public async Task The_request_does_not_print_the_key()
    {
        var request = new HouseholdModelKeySave(Contracts.HouseholdModelProvider.OpenAI, Key);

        await Assert.That(request.ToString()).DoesNotContain(Key);
    }

    private static Task<HttpResponseMessage> SendSaveAsync(EdgeOnlySite site, string body) =>
        site.CreateClient(Sam)
            .PutAsync(Url, new StringContent(body, Encoding.UTF8, "application/json"));

    private static async Task<JsonElement> ReadProblemAsync(
        HttpResponseMessage response,
        int status,
        string slug
    )
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        return problem;
    }
}
