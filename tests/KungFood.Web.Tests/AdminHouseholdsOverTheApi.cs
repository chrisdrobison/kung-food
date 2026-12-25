using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Domain.Admin;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The admin households, budget and settings endpoints and nothing behind them (EdgeOnlySite). The rules are tested on Postgres in
/// KungFood.Integration.Tests/Admin.
/// </summary>
public class AdminHouseholdsOverTheApi
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();
    private static readonly DateTimeOffset Made = new(2026, 3, 3, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task An_admin_lists_households_in_the_wire_shape_and_the_query_reaches_the_message()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var id = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ListAdminHouseholds>()
            .RespondWith(
                Result.Ok(
                    new AdminHouseholdPage(
                        [
                            new AdminHousehold(
                                id,
                                "Alder",
                                ["ana@example.test"],
                                2,
                                3,
                                41,
                                12,
                                0.42m,
                                1m,
                                false,
                                Made,
                                true,
                                false,
                                212_000_000,
                                null,
                                true,
                                2m,
                                536_870_912
                            ),
                        ],
                        1,
                        2,
                        50
                    )
                )
            );

        var response = await site.CreateClient(Ana)
            .GetAsync("/api/admin/households?search=alder&sort=spend&page=2");
        var byStorage = await site.CreateClient(Ana).GetAsync("/api/admin/households?sort=storage");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["households", "total", "page", "pageSize"]);
        var row = body.GetProperty("households").EnumerateArray().Single();
        await Assert
            .That(row.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo([
                "id",
                "name",
                "ownerEmails",
                "memberCount",
                "eaterCount",
                "recipeCount",
                "recipePhotoCount",
                "spentUsd",
                "budgetUsd",
                "hasOwnBudget",
                "createdAt",
                "suspended",
                "deleting",
                "storageUsedBytes",
                "storageQuotaBytes",
                "hasOwnStorageQuota",
                "budgetUse",
                "storageUse",
                "defaultBudgetUsd",
                "defaultStorageQuotaBytes",
            ]);
        await Assert.That(row.GetProperty("budgetUse").GetString()).IsEqualTo("fine");
        await Assert.That(row.GetProperty("storageUse").GetString()).IsEqualTo("fine");
        await Assert.That(row.GetProperty("defaultBudgetUsd").GetDecimal()).IsEqualTo(2m);
        await Assert
            .That(row.GetProperty("defaultStorageQuotaBytes").GetInt64())
            .IsEqualTo(536_870_912);
        await Assert.That(row.GetProperty("suspended").GetBoolean()).IsTrue();
        await Assert.That(row.GetProperty("storageUsedBytes").GetInt64()).IsEqualTo(212_000_000);
        await Assert
            .That(row.GetProperty("storageQuotaBytes").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert.That(row.GetProperty("spentUsd").GetDecimal()).IsEqualTo(0.42m);
        await Assert.That(row.GetProperty("createdAt").GetDateTimeOffset()).IsEqualTo(Made);
        await Assert
            .That(site.FindSent<ListAdminHouseholds>())
            .IsEquivalentTo([
                new ListAdminHouseholds("alder", AdminHouseholdSort.Spend, 2),
                new ListAdminHouseholds(null, AdminHouseholdSort.Storage, 1),
            ]);
        await Assert.That(byStorage.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task One_household_is_read_by_id_and_unknown_to_an_admin_or_asked_by_anyone_else_is_a_404()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var known = Guid.NewGuid();
        var unknown = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<GetAdminHousehold>(asked => asked.Id == known)
            .RespondWith(
                Result.Ok(
                    new AdminHousehold(
                        known,
                        "Alder",
                        [],
                        1,
                        1,
                        0,
                        0,
                        1m,
                        1m,
                        false,
                        Made,
                        false,
                        false,
                        0,
                        null,
                        false,
                        1m,
                        null
                    )
                )
            );
        site.Bus.WhenInvokedMessageOf<GetAdminHousehold>(asked => asked.Id == unknown)
            .RespondWith(Result.Fail<AdminHousehold>(new NoSuchHousehold()));

        var found = await site.CreateClient(Ana).GetAsync($"/api/admin/households/{known}");
        var missing = await site.CreateClient(Ana).GetAsync($"/api/admin/households/{unknown}");
        var refused = await site.CreateClient(Ben).GetAsync($"/api/admin/households/{known}");

        await Assert.That(found.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await found.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("id").GetGuid()).IsEqualTo(known);
        await Assert.That(body.GetProperty("budgetUse").GetString()).IsEqualTo("reached");
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await ReadProblemSlugAsync(missing)).IsEqualTo("no-such-household");
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(site.FindSent<GetAdminHousehold>())
            .IsEquivalentTo([new GetAdminHousehold(known), new GetAdminHousehold(unknown)]);
    }

    [Test]
    public async Task Without_a_sort_households_are_listed_newest_first()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<ListAdminHouseholds>()
            .RespondWith(Result.Ok(new AdminHouseholdPage([], 0, 1, 50)));

        await site.CreateClient(Ana).GetAsync("/api/admin/households");

        await Assert
            .That(site.FindSent<ListAdminHouseholds>())
            .IsEquivalentTo([new ListAdminHouseholds(null, AdminHouseholdSort.Newest, 1)]);
    }

    [Test]
    public async Task Putting_a_budget_is_a_204_and_the_message_names_the_admin_the_household_and_the_amount()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var id = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<SetHouseholdModelBudget>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana)
            .PutAsJsonAsync($"/api/admin/households/{id}/budget", new { usd = 2.5m });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(site.FindSent<SetHouseholdModelBudget>())
            .IsEquivalentTo([new SetHouseholdModelBudget(Ana, id, 2.5m)]);
    }

    [Test]
    public async Task Deleting_a_budget_is_a_204_and_the_message_carries_no_amount_and_an_unknown_household_is_a_404_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var known = Guid.NewGuid();
        var unknown = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<SetHouseholdModelBudget>(asked => asked.HouseholdId == known)
            .RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<SetHouseholdModelBudget>(asked =>
                asked.HouseholdId == unknown
            )
            .RespondWith(Result.Fail(new NoSuchHousehold()));

        var cleared = await site.CreateClient(Ana)
            .DeleteAsync($"/api/admin/households/{known}/budget");
        var missing = await site.CreateClient(Ana)
            .DeleteAsync($"/api/admin/households/{unknown}/budget");

        await Assert.That(cleared.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await ReadProblemSlugAsync(missing)).IsEqualTo("no-such-household");
        await Assert
            .That(site.FindSent<SetHouseholdModelBudget>())
            .IsEquivalentTo([
                new SetHouseholdModelBudget(Ana, known, null),
                new SetHouseholdModelBudget(Ana, unknown, null),
            ]);
    }

    [Test]
    public async Task Suspending_and_resuming_are_204s_and_each_message_names_the_admin_and_the_household_and_an_unknown_household_is_a_404_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var known = Guid.NewGuid();
        var unknown = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<SuspendHousehold>(asked => asked.HouseholdId == known)
            .RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<ResumeHousehold>(asked => asked.HouseholdId == known)
            .RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<SuspendHousehold>(asked => asked.HouseholdId == unknown)
            .RespondWith(Result.Fail(new NoSuchHousehold()));
        site.Bus.WhenInvokedMessageOf<ResumeHousehold>(asked => asked.HouseholdId == unknown)
            .RespondWith(Result.Fail(new NoSuchHousehold()));

        var suspended = await site.CreateClient(Ana)
            .PutAsync($"/api/admin/households/{known}/suspended", null);
        var resumed = await site.CreateClient(Ana)
            .DeleteAsync($"/api/admin/households/{known}/suspended");
        var missing = await site.CreateClient(Ana)
            .PutAsync($"/api/admin/households/{unknown}/suspended", null);

        await Assert.That(suspended.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(resumed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await ReadProblemSlugAsync(missing)).IsEqualTo("no-such-household");
        await Assert
            .That(site.FindSent<SuspendHousehold>())
            .IsEquivalentTo([new SuspendHousehold(Ana, known), new SuspendHousehold(Ana, unknown)]);
        await Assert
            .That(site.FindSent<ResumeHousehold>())
            .IsEquivalentTo([new ResumeHousehold(Ana, known)]);
    }

    [Test]
    public async Task An_amount_that_is_not_a_budget_is_a_400_with_its_problem_for_a_household_and_for_the_default()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<SetHouseholdModelBudget>()
            .RespondWith(Result.Fail(new BudgetInvalid()));
        site.Bus.WhenInvokedMessageOf<SetServerSettings>()
            .RespondWith(Result.Fail(new BudgetInvalid()));

        var household = await site.CreateClient(Ana)
            .PutAsJsonAsync($"/api/admin/households/{Guid.NewGuid()}/budget", new { usd = -1m });
        var settings = await site.CreateClient(Ana)
            .PutAsJsonAsync(
                "/api/admin/settings",
                new { modelBudgetUsd = 10000.01m, storageQuotaMb = (int?)null }
            );

        foreach (var response in new[] { household, settings })
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
            await Assert
                .That(response.Content.Headers.ContentType?.MediaType)
                .IsEqualTo("application/problem+json");
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            await Assert
                .That(problem.GetProperty("type").GetString())
                .IsEqualTo("urn:kungfood:problem:budget-invalid");
            await Assert
                .That(problem.GetProperty("detail").GetString())
                .IsEqualTo("A budget is from $0 to $10,000, in whole cents.");
        }
    }

    [Test]
    public async Task Reading_the_settings_is_a_200_and_putting_them_is_a_204_with_the_amount_in_the_message()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<GetServerSettings>()
            .RespondWith(Result.Ok(new ServerSettingsSummary(1.5m, 1024, 20m)));
        site.Bus.WhenInvokedMessageOf<SetServerSettings>().RespondWith(Result.Ok());

        var read = await site.CreateClient(Ana).GetAsync("/api/admin/settings");
        var saved = await site.CreateClient(Ana)
            .PutAsJsonAsync(
                "/api/admin/settings",
                new
                {
                    modelBudgetUsd = 2m,
                    storageQuotaMb = (int?)null,
                    modelCeilingUsd = (decimal?)null,
                }
            );

        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await read.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["modelBudgetUsd", "storageQuotaMb", "modelCeilingUsd"]);
        await Assert.That(body.GetProperty("modelBudgetUsd").GetDecimal()).IsEqualTo(1.5m);
        await Assert.That(body.GetProperty("storageQuotaMb").GetInt32()).IsEqualTo(1024);
        await Assert.That(body.GetProperty("modelCeilingUsd").GetDecimal()).IsEqualTo(20m);
        await Assert.That(saved.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(site.FindSent<SetServerSettings>())
            .IsEquivalentTo([new SetServerSettings(Ana, 2m, null, null)]);
    }

    [Test]
    public async Task Putting_and_deleting_a_storage_quota_are_204s_and_each_message_names_the_admin_the_household_and_the_amount()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var id = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<SetHouseholdStorageQuota>().RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<ClearHouseholdStorageQuota>().RespondWith(Result.Ok());

        var set = await site.CreateClient(Ana)
            .PutAsJsonAsync($"/api/admin/households/{id}/storage-quota", new { mb = 2048 });
        var noLimit = await site.CreateClient(Ana)
            .PutAsJsonAsync($"/api/admin/households/{id}/storage-quota", new { mb = (int?)null });
        var cleared = await site.CreateClient(Ana)
            .DeleteAsync($"/api/admin/households/{id}/storage-quota");

        foreach (var response in new[] { set, noLimit, cleared })
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(site.FindSent<SetHouseholdStorageQuota>())
            .IsEquivalentTo([
                new SetHouseholdStorageQuota(Ana, id, 2048),
                new SetHouseholdStorageQuota(Ana, id, null),
            ]);
        await Assert
            .That(site.FindSent<ClearHouseholdStorageQuota>())
            .IsEquivalentTo([new ClearHouseholdStorageQuota(Ana, id)]);
    }

    [Test]
    public async Task An_unknown_household_is_a_404_and_an_amount_that_is_not_a_quota_is_a_400_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var unknown = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<SetHouseholdStorageQuota>(asked =>
                asked.HouseholdId == unknown
            )
            .RespondWith(Result.Fail(new NoSuchHousehold()));
        site.Bus.WhenInvokedMessageOf<SetHouseholdStorageQuota>(asked =>
                asked.HouseholdId != unknown
            )
            .RespondWith(Result.Fail(new StorageQuotaInvalid()));

        var missing = await site.CreateClient(Ana)
            .PutAsJsonAsync($"/api/admin/households/{unknown}/storage-quota", new { mb = 5 });
        var invalid = await site.CreateClient(Ana)
            .PutAsJsonAsync(
                $"/api/admin/households/{Guid.NewGuid()}/storage-quota",
                new { mb = 0 }
            );

        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await ReadProblemSlugAsync(missing)).IsEqualTo("no-such-household");
        await Assert.That(invalid.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var problem = await invalid.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:storage-quota-invalid");
        await Assert
            .That(problem.GetProperty("title").GetString())
            .IsEqualTo("That is not a storage quota");
    }

    [Test]
    public async Task An_account_that_is_not_an_admin_gets_404_from_every_route_and_nothing_is_asked()
    {
        using var site = new EdgeOnlySite();
        var client = site.CreateClient(Ben);
        var id = Guid.NewGuid();

        var list = await client.GetAsync("/api/admin/households");
        var put = await client.PutAsJsonAsync(
            $"/api/admin/households/{id}/budget",
            new { usd = 1m }
        );
        var delete = await client.DeleteAsync($"/api/admin/households/{id}/budget");
        var suspend = await client.PutAsync($"/api/admin/households/{id}/suspended", null);
        var deletion = await client.PostAsJsonAsync(
            $"/api/admin/households/{id}/deletion",
            new { name = "Alder" }
        );
        var resume = await client.DeleteAsync($"/api/admin/households/{id}/suspended");
        var read = await client.GetAsync("/api/admin/settings");
        var save = await client.PutAsJsonAsync(
            "/api/admin/settings",
            new { modelBudgetUsd = 1m, storageQuotaMb = (int?)null }
        );
        var quota = await client.PutAsJsonAsync(
            $"/api/admin/households/{id}/storage-quota",
            new { mb = 5 }
        );
        var unquota = await client.DeleteAsync($"/api/admin/households/{id}/storage-quota");

        foreach (
            var response in new[]
            {
                list,
                put,
                delete,
                suspend,
                resume,
                deletion,
                read,
                save,
                quota,
                unquota,
            }
        )
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(site.FindSent<ListAdminHouseholds>()).IsEmpty();
        await Assert.That(site.FindSent<SetHouseholdModelBudget>()).IsEmpty();
        await Assert.That(site.FindSent<SuspendHousehold>()).IsEmpty();
        await Assert.That(site.FindSent<ResumeHousehold>()).IsEmpty();
        await Assert.That(site.FindSent<DeleteSuspendedHousehold>()).IsEmpty();
        await Assert.That(site.FindSent<GetServerSettings>()).IsEmpty();
        await Assert.That(site.FindSent<SetServerSettings>()).IsEmpty();
        await Assert.That(site.FindSent<SetHouseholdStorageQuota>()).IsEmpty();
        await Assert.That(site.FindSent<ClearHouseholdStorageQuota>()).IsEmpty();
    }

    private static async Task<string?> ReadProblemSlugAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("type")
            .GetString()!
            .Replace("urn:kungfood:problem:", "");
}
