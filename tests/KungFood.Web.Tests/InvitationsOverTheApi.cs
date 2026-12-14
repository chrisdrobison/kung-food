using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KungFood.Application.Invitations;

namespace KungFood.Web.Tests;

// The invitation endpoints a household's owners use, and nothing behind them (EdgeOnlySite).
// What an invitation does is tested on Postgres in KungFood.Integration.Tests/Invitations, and the full journey over the real API there too.
public class InvitationsOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly string Root = $"/api/households/{Household}/invitations";

    [Test]
    [MethodDataSource(nameof(SignedOutRequests))]
    public async Task Every_invitation_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = new EdgeOnlySite();
        site.Member(Sam, Household);

        var response = await site.Client().SendAsync(Request(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    public static IEnumerable<string> SignedOutRequests() => ["Create", "List", "Revoke", "Accept"];

    private static HttpRequestMessage Request(string endpoint) =>
        endpoint switch
        {
            "Create" => new HttpRequestMessage(HttpMethod.Post, Root),
            "List" => new HttpRequestMessage(HttpMethod.Get, Root),
            "Accept" => new HttpRequestMessage(HttpMethod.Post, "/api/invitations/accept")
            {
                Content = JsonContent.Create(new { token = "x" }),
            },
            "Revoke" => new HttpRequestMessage(HttpMethod.Delete, $"{Root}/{Guid.NewGuid()}"),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
}
