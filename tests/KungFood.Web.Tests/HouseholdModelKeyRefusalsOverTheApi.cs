using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Models;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Models;

namespace KungFood.Web.Tests;

/// <summary>
/// The problem a model call answers when the household's own key cannot be used. Every endpoint that asks a model maps it the same way, so
/// one of them stands for all.
/// </summary>
public class HouseholdModelKeyRefusalsOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();

    [Test]
    [Arguments(
        HouseholdModelKeyFault.NeedsSavingAgain,
        "needs-saving-again",
        "can no longer be opened"
    )]
    [Arguments(HouseholdModelKeyFault.Refused, "refused", "refused the call")]
    [Arguments(
        HouseholdModelKeyFault.OutOfCredit,
        "out-of-credit",
        "out of credit or at a spending limit"
    )]
    [Arguments(
        HouseholdModelKeyFault.NotFound,
        "not-found",
        "could not use the model or the address"
    )]
    [Arguments(
        HouseholdModelKeyFault.AddressNotPublic,
        "address-not-public",
        "is not a public one"
    )]
    public async Task A_key_that_cannot_be_used_is_its_problem_with_the_reason(
        HouseholdModelKeyFault fault,
        string reason,
        string phrase
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SuggestCookbookSections>(_ => true)
            .RespondWith(
                Result.Fail<IReadOnlyList<SuggestedSection>>(new HouseholdModelKeyNotUsable(fault))
            );
        var client = site.CreateClient(Sam);

        var response = await client.PostAsync(
            $"/api/households/{Household}/cookbooks/{Guid.NewGuid()}/section-suggestions",
            null
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:household-model-key-not-usable");
        await Assert.That(problem.GetProperty("reason").GetString()).IsEqualTo(reason);
        await Assert.That(problem.GetProperty("detail").GetString()).Contains(phrase);
    }
}
