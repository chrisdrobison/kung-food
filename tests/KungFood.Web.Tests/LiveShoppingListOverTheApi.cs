using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using KungFood.Domain.Live;
using KungFood.Repositories;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Web.Tests;

// A real SignalR client against the host with nothing behind the bus (EdgeOnlySite): the notice is sent through the real SignalR notices.
// That a change to the list sends one is tested on Postgres, in KungFood.Integration.Tests/Shopping.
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
        public Guid Robin { get; } = Guid.NewGuid();
        public EdgeOnlySite Site { get; } = new();

        public Scene()
        {
            Site.Member(Sam, Ours);
            Site.Member(Robin, Theirs);
        }

        public Task TellAsync(
            Guid household,
            long version,
            LiveEntity entity = LiveEntity.ShoppingList
        ) =>
            Site
                .Services.GetRequiredService<IHouseholdNotices>()
                .ChangedAsync(household, entity, version);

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

    private static Channel<JsonElement> Listen(HubConnection connection)
    {
        var notices = Channel.CreateUnbounded<JsonElement>();
        connection.On<JsonElement>("changed", notice => notices.Writer.TryWrite(notice));
        return notices;
    }

    private static async Task<Notice> NextAsync(Channel<JsonElement> notices)
    {
        using var timeout = new CancellationTokenSource(Patience);
        var notice = await notices.Reader.ReadAsync(timeout.Token);
        return new Notice(
            notice.GetProperty("entity").GetString()!,
            notice.GetProperty("version").GetInt64()
        );
    }

    // StartAsync returns before the hub has joined the group; the hub answers a call, even to a method it does not have, only after.
    private static async Task JoinAsync(HubConnection connection)
    {
        await connection.StartAsync();
        await Assert
            .That(async () => await connection.InvokeAsync("NoSuchMethod"))
            .Throws<HubException>();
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

    private static async Task<bool> NothingMoreAsync(Channel<JsonElement> notices)
    {
        await Task.Delay(Quiet);
        return !notices.Reader.TryPeek(out _);
    }

    [Test]
    public async Task A_member_connected_receives_a_notice_of_the_entity_and_its_version_and_no_list_data()
    {
        await using var scene = new Scene();
        var connection = scene.Connection(scene.Ours, scene.Sam);
        var notices = Listen(connection);
        await JoinAsync(connection);

        await scene.TellAsync(scene.Ours, 1);

        using var timeout = new CancellationTokenSource(Patience);
        var notice = await notices.Reader.ReadAsync(timeout.Token);
        await Assert
            .That(notice.GetRawText())
            .IsEqualTo("""{"entity":"shopping-list","version":1}""");
    }

    [Test]
    public async Task A_pantry_notice_is_named_pantry()
    {
        await using var scene = new Scene();
        var connection = scene.Connection(scene.Ours, scene.Sam);
        var notices = Listen(connection);
        await JoinAsync(connection);

        await scene.TellAsync(scene.Ours, 5, LiveEntity.Pantry);

        using var timeout = new CancellationTokenSource(Patience);
        var notice = await notices.Reader.ReadAsync(timeout.Token);
        await Assert.That(notice.GetRawText()).IsEqualTo("""{"entity":"pantry","version":5}""");
    }

    [Test]
    public async Task Each_notice_arrives_with_its_version_in_the_order_it_was_sent()
    {
        await using var scene = new Scene();
        var connection = scene.Connection(scene.Ours, scene.Sam);
        var notices = Listen(connection);
        await JoinAsync(connection);

        await scene.TellAsync(scene.Ours, 1);
        await scene.TellAsync(scene.Ours, 2);
        await scene.TellAsync(scene.Ours, 3);

        await Assert.That((await NextAsync(notices)).Version).IsEqualTo(1);
        await Assert.That((await NextAsync(notices)).Version).IsEqualTo(2);
        await Assert.That((await NextAsync(notices)).Version).IsEqualTo(3);
    }

    [Test]
    public async Task A_member_of_another_household_connected_to_their_own_receives_nothing_when_our_household_is_told()
    {
        await using var scene = new Scene();
        var theirs = scene.Connection(scene.Theirs, scene.Robin);
        var theirNotices = Listen(theirs);
        await JoinAsync(theirs);

        await scene.TellAsync(scene.Ours, 1);
        await scene.TellAsync(scene.Ours, 2);

        await Assert.That(await NothingMoreAsync(theirNotices)).IsTrue();
        await scene.TellAsync(scene.Theirs, 1);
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
            .Site.Client(scene.Robin)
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
        var response = await scene.Site.Client().GetAsync($"/api/households/{scene.Ours}/live");

        await Assert.That(refused).IsTrue();
        await Assert.That(connection.State).IsEqualTo(HubConnectionState.Disconnected);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }
}
