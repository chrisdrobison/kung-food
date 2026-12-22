using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KungFood.Application.Models;

namespace KungFood.Web.Tests;

/// <summary>
/// The usage endpoint and nothing behind it (EdgeOnlySite). The spend, the cap and the month are tested in
/// KungFood.Integration.Tests/Models.
/// </summary>
public class ModelUsageOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly string Url = $"/api/households/{Household}/model-usage";
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private static EdgeOnlySite CreateSite()
    {
        var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);
        return site;
    }

    [Test]
    public async Task A_member_reads_what_the_household_spent_against_its_cap_and_when_the_month_ends()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<GetModelUsage>(q =>
                q.Caller.AccountId == Sam && q.Caller.HouseholdId == Household
            )
            .RespondWith(
                new ModelUsageSummary(
                    0.0001489m,
                    1.00m,
                    3,
                    Start,
                    Start.AddMonths(1),
                    true,
                    false,
                    false
                )
            );

        var response = await site.CreateClient(Sam).GetAsync(Url);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo([
                "modelConfigured",
                "budgetSpent",
                "serverPaused",
                "spentUsd",
                "capUsd",
                "calls",
                "resetsAt",
            ]);
        await Assert.That(body.GetProperty("modelConfigured").GetBoolean()).IsTrue();
        await Assert.That(body.GetProperty("budgetSpent").GetBoolean()).IsFalse();
        await Assert.That(body.GetProperty("serverPaused").GetBoolean()).IsFalse();
        await Assert.That(body.GetProperty("spentUsd").GetDecimal()).IsEqualTo(0.0001489m);
        await Assert.That(body.GetProperty("capUsd").GetDecimal()).IsEqualTo(1.00m);
        await Assert.That(body.GetProperty("calls").GetInt32()).IsEqualTo(3);
        await Assert
            .That(body.GetProperty("resetsAt").GetDateTimeOffset())
            .IsEqualTo(Start.AddMonths(1));
    }

    [Test]
    public async Task A_signed_out_request_is_refused_before_the_bus()
    {
        using var site = CreateSite();

        var response = await site.CreateClient().GetAsync(Url);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task An_account_that_is_not_a_member_gets_a_404_before_the_bus()
    {
        using var site = CreateSite();

        var response = await site.CreateClient(Guid.NewGuid()).GetAsync(Url);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(site.Bus.Invoked.OfType<GetModelUsage>()).IsEmpty();
    }
}
