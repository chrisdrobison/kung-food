using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KungFood.Application.Storage;

namespace KungFood.Web.Tests;

/// <summary>
/// The storage endpoint and nothing behind it (EdgeOnlySite). The totals are tested in KungFood.Integration.Tests/Storage.
/// </summary>
public class StorageOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly string Url = $"/api/households/{Household}/storage";

    [Test]
    public async Task A_member_reads_the_exact_bytes_the_household_has_stored()
    {
        using var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetStorageUsed>(q =>
                q.Caller.AccountId == Sam && q.Caller.HouseholdId == Household
            )
            .RespondWith(new StorageUsedSummary(5_000_000_000, 1_073_741_824));

        var response = await site.CreateClient(Sam).GetAsync(Url);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["bytes", "quotaBytes"]);
        await Assert.That(body.GetProperty("bytes").GetInt64()).IsEqualTo(5_000_000_000);
        await Assert.That(body.GetProperty("quotaBytes").GetInt64()).IsEqualTo(1_073_741_824);
    }

    [Test]
    public async Task A_household_with_no_limit_has_a_null_quota()
    {
        using var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetStorageUsed>()
            .RespondWith(new StorageUsedSummary(10, null));

        var response = await site.CreateClient(Sam).GetAsync(Url);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("quotaBytes").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task An_account_that_is_not_a_member_gets_a_404_before_the_bus()
    {
        using var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);

        var response = await site.CreateClient(Guid.NewGuid()).GetAsync(Url);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(site.Bus.Invoked.OfType<GetStorageUsed>()).IsEmpty();
    }
}
