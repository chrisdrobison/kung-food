using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Admin;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Domain.Storage;
using TUnit.Assertions.Enums;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The admin endpoints and nothing behind them (EdgeOnlySite). Who is an instance admin is tested in KungFood.Integration.Tests/Admin.
/// </summary>
public class AdminOverTheApi
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();

    [Test]
    public async Task An_instance_admin_reads_the_overview()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<GetAdminOverview>()
            .RespondWith(
                Result.Ok(
                    new AdminOverviewSummary(
                        12,
                        1,
                        3,
                        5,
                        2,
                        SignUpMode.InviteOnly,
                        4,
                        3_000,
                        3.5m,
                        new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
                        3.5m,
                        new StorageCheck(
                            StorageCheckKind.Reconcile,
                            new DateTimeOffset(2026, 12, 20, 14, 5, 0, TimeSpan.Zero),
                            100,
                            0,
                            4,
                            12_000,
                            1,
                            2_000
                        ),
                        new HouseholdsToCheck(
                            [new HouseholdUse(Ben, "Hill house", true, 4.5m, 5m, 100, null)],
                            11
                        )
                    )
                )
            );

        var response = await site.CreateClient(Ana).GetAsync("/api/admin/overview");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo([
                "accounts",
                "disabledAccounts",
                "instanceAdmins",
                "households",
                "suspendedHouseholds",
                "signUpMode",
                "openSignUpInvites",
                "storageUsedBytes",
                "spendUsd",
                "spendMonthStart",
                "modelCeilingUsd",
                "storageCheck",
                "modelCeilingUse",
                "householdsToCheck",
                "householdsToCheckTotal",
            ]);
        await Assert.That(body.GetProperty("modelCeilingUse").GetString()).IsEqualTo("reached");
        await Assert.That(body.GetProperty("householdsToCheckTotal").GetInt32()).IsEqualTo(11);
        var household = body.GetProperty("householdsToCheck").EnumerateArray().Single();
        await Assert
            .That(household.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo([
                "id",
                "name",
                "suspended",
                "spentUsd",
                "budgetUsd",
                "budgetUse",
                "storageUsedBytes",
                "storageQuotaBytes",
                "storageUse",
            ]);
        await Assert.That(household.GetProperty("budgetUse").GetString()).IsEqualTo("close");
        await Assert.That(household.GetProperty("storageUse").GetString()).IsEqualTo("fine");
        await Assert.That(body.GetProperty("accounts").GetInt32()).IsEqualTo(12);
        await Assert.That(body.GetProperty("disabledAccounts").GetInt32()).IsEqualTo(1);
        await Assert.That(body.GetProperty("instanceAdmins").GetInt32()).IsEqualTo(3);
        await Assert.That(body.GetProperty("households").GetInt32()).IsEqualTo(5);
        await Assert.That(body.GetProperty("suspendedHouseholds").GetInt32()).IsEqualTo(2);
        await Assert.That(body.GetProperty("signUpMode").GetString()).IsEqualTo("inviteOnly");
        await Assert.That(body.GetProperty("openSignUpInvites").GetInt32()).IsEqualTo(4);
        await Assert.That(body.GetProperty("storageUsedBytes").GetInt64()).IsEqualTo(3_000);
        await Assert.That(body.GetProperty("spendUsd").GetDecimal()).IsEqualTo(3.5m);
        await Assert
            .That(body.GetProperty("spendMonthStart").GetDateTimeOffset())
            .IsEqualTo(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        await Assert.That(body.GetProperty("modelCeilingUsd").GetDecimal()).IsEqualTo(3.5m);
        var check = body.GetProperty("storageCheck");
        await Assert.That(check.GetProperty("unrecordedCount").GetInt32()).IsEqualTo(4);
        await Assert.That(check.GetProperty("unrecordedBytes").GetInt64()).IsEqualTo(12_000);
        await Assert.That(check.GetProperty("missingCount").GetInt32()).IsEqualTo(1);
        await Assert.That(check.GetProperty("missingBytes").GetInt64()).IsEqualTo(2_000);
    }

    [Test]
    public async Task An_instance_admin_lists_accounts_by_search_and_page_in_the_wire_shape()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var household = new AdminAccountHousehold(
            Guid.NewGuid(),
            "Hill house",
            HouseholdRole.Member
        );
        var created = new DateTimeOffset(2026, 12, 1, 10, 30, 0, TimeSpan.Zero);
        site.Bus.WhenInvokedMessageOf<ListAdminAccounts>()
            .RespondWith(
                Result.Ok(
                    new AdminAccountPage(
                        [
                            new AdminAccount(
                                Ben,
                                "ben@example.test",
                                "Ben",
                                created,
                                null,
                                [SignInMethod.Passkey, SignInMethod.Google],
                                [household],
                                false,
                                true
                            ),
                        ],
                        51,
                        2,
                        50
                    )
                )
            );

        var response = await site.CreateClient(Ana)
            .GetAsync("/api/admin/accounts?search=ben&page=2");
        await site.CreateClient(Ana).GetAsync("/api/admin/accounts");

        var asked = site
            .Bus.Invoked.OfType<Envelope>()
            .Select(e => e.Message)
            .OfType<ListAdminAccounts>()
            .ToList();
        await Assert
            .That(asked)
            .IsEquivalentTo([new ListAdminAccounts("ben", 2), new ListAdminAccounts(null, 1)]);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["accounts", "total", "page", "pageSize"]);
        await Assert.That(body.GetProperty("total").GetInt32()).IsEqualTo(51);
        await Assert.That(body.GetProperty("page").GetInt32()).IsEqualTo(2);
        await Assert.That(body.GetProperty("pageSize").GetInt32()).IsEqualTo(50);
        var account = body.GetProperty("accounts").EnumerateArray().Single();
        await Assert
            .That(account.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo([
                "id",
                "email",
                "displayName",
                "createdAt",
                "lastSignInAt",
                "signInMethods",
                "households",
                "isInstanceAdmin",
                "isDisabled",
            ]);
        await Assert.That(account.GetProperty("isDisabled").GetBoolean()).IsTrue();
        await Assert.That(account.GetProperty("createdAt").GetDateTimeOffset()).IsEqualTo(created);
        await Assert
            .That(account.GetProperty("lastSignInAt").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(account.GetProperty("signInMethods").EnumerateArray().Select(m => m.GetString()!))
            .IsEquivalentTo(["passkey", "google"], CollectionOrdering.Matching);
        var listed = account.GetProperty("households").EnumerateArray().Single();
        await Assert.That(listed.GetProperty("id").GetGuid()).IsEqualTo(household.Id);
        await Assert.That(listed.GetProperty("name").GetString()).IsEqualTo("Hill house");
        await Assert.That(listed.GetProperty("role").GetString()).IsEqualTo("Member");
    }

    [Test]
    public async Task A_signed_in_account_that_is_not_an_admin_cannot_list_accounts_and_nothing_is_read()
    {
        using var site = new EdgeOnlySite();

        var response = await site.CreateClient(Ben).GetAsync("/api/admin/accounts");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(
                site.Bus.Invoked.OfType<Envelope>()
                    .Select(e => e.Message)
                    .OfType<ListAdminAccounts>()
            )
            .IsEmpty();
    }

    [Test]
    public async Task A_signed_in_account_that_is_not_an_admin_gets_a_404_with_the_usual_problem_and_nothing_is_read()
    {
        using var site = new EdgeOnlySite();

        var response = await site.CreateClient(Ben).GetAsync("/api/admin/overview");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_signed_out_request_gets_the_same_404_and_asks_nothing()
    {
        using var site = new EdgeOnlySite();

        var response = await site.CreateClient().GetAsync("/api/admin/overview");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(0);
    }
}
