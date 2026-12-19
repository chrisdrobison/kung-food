using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Admin;

namespace KungFood.Web.Tests;

// The admin endpoints and nothing behind them (EdgeOnlySite). Who is an instance admin is tested in KungFood.Integration.Tests/Admin.
public class AdminOverTheApi
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();

    [Test]
    public async Task An_instance_admin_reads_the_overview()
    {
        using var site = new EdgeOnlySite();
        site.InstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<GetAdminOverview>()
            .RespondWith(Result.Ok(new AdminOverviewSummary(3)));

        var response = await site.Client(Ana).GetAsync("/api/admin/overview");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["instanceAdmins"]);
        await Assert.That(body.GetProperty("instanceAdmins").GetInt32()).IsEqualTo(3);
    }

    [Test]
    public async Task A_signed_in_account_that_is_not_an_admin_gets_a_404_with_the_usual_problem_and_nothing_is_read()
    {
        using var site = new EdgeOnlySite();

        var response = await site.Client(Ben).GetAsync("/api/admin/overview");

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

        var response = await site.Client().GetAsync("/api/admin/overview");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(0);
    }
}
