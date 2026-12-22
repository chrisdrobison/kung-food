using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Invitations;
using KungFood.Integration.Tests.Passkeys;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace KungFood.Integration.Tests.Recipes;

public class LiveShoppingListOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_change_by_one_member_reaches_another_member_of_the_household_who_reads_the_same_version()
    {
        using var samsBrowser = CreateBrowser();
        using var alexsBrowser = CreateBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var household = await GetHouseholdIdAsync(samsBrowser);
        var invitation = await samsBrowser.Post($"/api/households/{household}/invitations");
        var token = (await invitation.Content.ReadFromJsonAsync<InvitationBody>())!.Token;
        var accepted = await alexsBrowser.Post("/api/invitations/accept", new { token });
        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var url = $"/api/households/{household}/shopping-list";
        var notices = Channel.CreateUnbounded<JsonElement>();
        await using var alexsConnection = Connect(alexsBrowser, household, notices);
        await alexsConnection.StartAsync();

        var added = await samsBrowser.Post($"{url}/items", new { text = "oat milk" });

        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var sent = (await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var notice = await notices.Reader.ReadAsync(timeout.Token);
        await Assert.That(notice.GetProperty("entity").GetString()).IsEqualTo("shopping-list");
        await Assert.That(notice.GetProperty("version").GetInt64()).IsEqualTo(sent.GetInt64());
        var read = await (await alexsBrowser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(read.GetProperty("version").GetInt64())
            .IsEqualTo(notice.GetProperty("version").GetInt64());
    }

    private HubConnection Connect(Browser browser, Guid household, Channel<JsonElement> notices)
    {
        var address = System.App.GetEndpoint("web", "http");
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(address, $"/api/households/{household}/live"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                options.Cookies = new global::System.Net.CookieContainer();
                foreach (var (name, value) in browser.Cookies)
                    options.Cookies.Add(new Cookie(name, value, "/", address.Host));
            })
            .Build();
        connection.On<JsonElement>("changed", notice => notices.Writer.TryWrite(notice));
        return connection;
    }

    private static async Task<Guid> GetHouseholdIdAsync(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private Browser CreateBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static async Task Register(Browser browser, string displayName)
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
    }
}
