using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using KungFood.Domain.Households;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KungFood.Web.Tests;

// A real SignalR client against the host, signed in as a test account, with the real access policy and handlers.
public class LiveShoppingListOverTheApi
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(750);

    private sealed record Notice(string Entity, long Version);

    private sealed class Scene : IAsyncDisposable
    {
        private readonly List<HubConnection> _connections = [];

        public Guid Ours { get; } = Guid.NewGuid();
        public Guid Theirs { get; } = Guid.NewGuid();
        public Guid Sam { get; } = Guid.NewGuid();
        public Guid Alex { get; } = Guid.NewGuid();
        public Guid Robin { get; } = Guid.NewGuid();
        public WebApplicationFactory<Program> Site { get; }

        public Scene()
        {
            var roster = new InMemoryHouseholdRepository();
            roster.Add(
                new Household(
                    Ours,
                    "Ours",
                    [
                        new Member(Sam, "Sam", HouseholdRole.Owner),
                        new Member(Alex, "Alex", HouseholdRole.Member),
                    ]
                )
            );
            roster.Add(
                new Household(Theirs, "Theirs", [new Member(Robin, "Robin", HouseholdRole.Owner)])
            );
            Site = new BuiltSite().WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IHouseholdRepository>();
                    services.AddSingleton<IHouseholdRepository>(roster);
                    services
                        .AddAuthentication()
                        .AddScheme<
                            Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,
                            TestAccountAuthentication
                        >(TestAccountAuthentication.Name, _ => { });
                    services.Configure<Microsoft.AspNetCore.Authentication.AuthenticationOptions>(
                        options =>
                        {
                            options.DefaultAuthenticateScheme = TestAccountAuthentication.Name;
                            options.DefaultChallengeScheme = TestAccountAuthentication.Name;
                        }
                    );
                })
            );
        }

        public HttpClient Client(Guid? account)
        {
            var client = Site.CreateClient();
            client.DefaultRequestHeaders.Add("X-KF-Request", "1");
            if (account is { } id)
                client.DefaultRequestHeaders.Add(TestAccountAuthentication.Header, id.ToString());
            return client;
        }

        public HubConnection Connection(Guid household, Guid? account)
        {
            var connection = new HubConnectionBuilder()
                .WithUrl(
                    new Uri(Site.Server.BaseAddress, $"/api/households/{household}/live"),
                    options =>
                    {
                        options.Transports = HttpTransportType.WebSockets;
                        options.SkipNegotiation = true;
                        options.WebSocketFactory = (context, cancellationToken) =>
                        {
                            var socket = Site.Server.CreateWebSocketClient();
                            socket.ConfigureRequest = request =>
                            {
                                if (account is { } id)
                                    request.Headers[TestAccountAuthentication.Header] =
                                        id.ToString();
                            };
                            return new ValueTask<System.Net.WebSockets.WebSocket>(
                                socket.ConnectAsync(context.Uri, cancellationToken)
                            );
                        };
                    }
                )
                .Build();
            _connections.Add(connection);
            return connection;
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var connection in _connections)
                await connection.DisposeAsync();
            Site.Dispose();
        }
    }

    private static Channel<Notice> Listen(HubConnection connection)
    {
        var notices = Channel.CreateUnbounded<Notice>();
        connection.On<JsonElement>("changed", notice =>
            notices.Writer.TryWrite(
                new Notice(
                    notice.GetProperty("entity").GetString()!,
                    notice.GetProperty("version").GetInt64()
                )
            )
        );
        return notices;
    }

    private static async Task<Notice> NextAsync(Channel<Notice> notices)
    {
        using var timeout = new CancellationTokenSource(Patience);
        return await notices.Reader.ReadAsync(timeout.Token);
    }

    private static async Task<bool> FailsToConnect(HubConnection connection)
    {
        try
        {
            await connection.StartAsync();
            return false;
        }
        catch (Exception)
        {
            return true;
        }
    }

    private static async Task<bool> NothingMoreAsync(Channel<Notice> notices)
    {
        await Task.Delay(Quiet);
        return !notices.Reader.TryPeek(out _);
    }

    private static Task<HttpResponseMessage> AddItem(
        HttpClient client,
        Guid household,
        string text
    ) => client.PostAsJsonAsync($"/api/households/{household}/shopping-list/items", new { text });

    [Test]
    public async Task A_member_connected_receives_a_notice_with_no_list_data_after_another_member_changes_the_list()
    {
        await using var scene = new Scene();
        var connection = scene.Connection(scene.Ours, scene.Sam);
        var notices = Listen(connection);
        await connection.StartAsync();

        var added = await AddItem(scene.Client(scene.Alex), scene.Ours, "oat milk");

        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var notice = await NextAsync(notices);
        await Assert.That(notice).IsEqualTo(new Notice("shopping-list", 1));
        var list = await scene
            .Client(scene.Sam)
            .GetFromJsonAsync<JsonElement>($"/api/households/{scene.Ours}/shopping-list");
        await Assert.That(list.GetProperty("version").GetInt64()).IsEqualTo(1);
    }

    [Test]
    public async Task Each_change_is_a_notice_with_the_next_version_in_order()
    {
        await using var scene = new Scene();
        var connection = scene.Connection(scene.Ours, scene.Sam);
        var notices = Listen(connection);
        await connection.StartAsync();
        var client = scene.Client(scene.Alex);

        await AddItem(client, scene.Ours, "oat milk");
        await AddItem(client, scene.Ours, "2 lemons");
        await client.DeleteAsync($"/api/households/{scene.Ours}/shopping-list/checked");

        await Assert.That((await NextAsync(notices)).Version).IsEqualTo(1);
        await Assert.That((await NextAsync(notices)).Version).IsEqualTo(2);
        await Assert.That((await NextAsync(notices)).Version).IsEqualTo(3);
    }

    [Test]
    public async Task A_member_of_another_household_connected_to_their_own_receives_nothing_when_our_list_changes()
    {
        await using var scene = new Scene();
        var theirs = scene.Connection(scene.Theirs, scene.Robin);
        var theirNotices = Listen(theirs);
        await theirs.StartAsync();

        await AddItem(scene.Client(scene.Sam), scene.Ours, "oat milk");
        await AddItem(scene.Client(scene.Sam), scene.Ours, "flour");

        await Assert.That(await NothingMoreAsync(theirNotices)).IsTrue();
        await AddItem(scene.Client(scene.Robin), scene.Theirs, "lemon");
        await Assert.That(await NextAsync(theirNotices)).IsEqualTo(new Notice("shopping-list", 1));
        await Assert.That(await NothingMoreAsync(theirNotices)).IsTrue();
    }

    [Test]
    public async Task A_member_of_another_household_cannot_connect_to_our_notices()
    {
        await using var scene = new Scene();
        var connection = scene.Connection(scene.Ours, scene.Robin);

        var refused = await FailsToConnect(connection);
        var response = await scene
            .Client(scene.Robin)
            .GetAsync($"/api/households/{scene.Ours}/live");

        await Assert.That(refused).IsTrue();
        await Assert.That(connection.State).IsEqualTo(HubConnectionState.Disconnected);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_signed_out_caller_cannot_connect()
    {
        await using var scene = new Scene();
        var connection = scene.Connection(scene.Ours, account: null);

        var refused = await FailsToConnect(connection);
        var response = await scene
            .Client(account: null)
            .GetAsync($"/api/households/{scene.Ours}/live");

        await Assert.That(refused).IsTrue();
        await Assert.That(connection.State).IsEqualTo(HubConnectionState.Disconnected);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }
}
