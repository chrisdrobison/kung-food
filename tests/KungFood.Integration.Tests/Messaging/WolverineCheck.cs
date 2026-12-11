using Aspire.Hosting.Testing;
using KungFood.Application.RecipePhotos;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Wolverine;
using Wolverine.Tracking;

namespace KungFood.Integration.Tests.Messaging;

[NotInParallel]
public class WolverineCheck
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_successful_command_commits_its_data_and_runs_the_follow_up_message()
    {
        var connectionString = await Prepare();
        await using var messaging = await MessagingHost.Start(connectionString);
        var id = Guid.NewGuid();

        var session = await messaging
            .Host.TrackActivity()
            .Timeout(Timeout)
            .ExecuteAndWaitAsync(bus => bus.InvokeAsync(new PlaceProbe(id, false)));

        await Assert.That(await RowExists(connectionString, id)).IsTrue();
        await Assert.That(messaging.Log.Handled).IsEquivalentTo([id]);
        await Assert.That(session.Executed.MessagesOf<ProbePlaced>().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task A_command_that_throws_after_publishing_persists_neither_its_data_nor_its_follow_up_message()
    {
        var connectionString = await Prepare();
        await using var messaging = await MessagingHost.Start(connectionString);
        var failed = Guid.NewGuid();
        var sentinel = Guid.NewGuid();

        await messaging
            .Host.TrackActivity()
            .Timeout(Timeout)
            .DoNotAssertOnExceptionsDetected()
            .ExecuteAndWaitAsync(
                async Task (bus) =>
                {
                    try
                    {
                        await bus.InvokeAsync(new PlaceProbe(failed, true));
                    }
                    catch (InvalidOperationException) { }
                }
            );
        var storedEnvelopes = await StoredEnvelopeCount(connectionString);
        await messaging
            .Host.TrackActivity()
            .Timeout(Timeout)
            .ExecuteAndWaitAsync(bus => bus.InvokeAsync(new PlaceProbe(sentinel, false)));

        await Assert.That(await RowExists(connectionString, failed)).IsFalse();
        await Assert.That(storedEnvelopes).IsEqualTo(0);
        await Assert.That(messaging.Log.Handled).IsEquivalentTo([sentinel]);
    }

    [Test]
    public async Task A_follow_up_message_stored_before_a_host_restart_is_handled_after_the_restart()
    {
        var connectionString = await Prepare();
        var id = Guid.NewGuid();
        await using (var first = await MessagingHost.Start(connectionString))
        {
            await first
                .Host.Services.GetRequiredService<IMessageBus>()
                .ScheduleAsync(new ProbePlaced(id), TimeSpan.FromSeconds(8));
            await Assert.That(await StoredEnvelopeCount(connectionString)).IsEqualTo(1);
            await Assert.That(first.Log.Handled).IsEmpty();
        }

        await using var second = await MessagingHost.Start(connectionString);
        await WaitUntil(() => second.Log.Handled.Contains(id));

        await Assert.That(second.Log.Handled).IsEquivalentTo([id]);
    }

    [Test]
    public async Task A_photo_whose_sizes_were_being_made_when_the_host_stopped_is_made_after_the_restart()
    {
        var connectionString = await Prepare();
        var caller = new Caller(Guid.NewGuid(), Guid.NewGuid());
        var photos = new InMemoryRecipePhotoRepository(EveryRecipeExists.Create());
        var blobs = new InMemoryBlobStore();
        var photo = new RecipePhoto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            await blobs.StoreAsync(caller.HouseholdId, new Blob([1, 2, 3], "image/jpeg")),
            ImageFormat.Jpeg,
            400,
            300,
            RecipePhotoState.Processing,
            caller.AccountId,
            DateTimeOffset.UnixEpoch
        );
        await photos.ReplaceAsync(caller.HouseholdId, photo);
        Action<IServiceCollection> With(IImageProcessor images) =>
            services =>
            {
                services.AddSingleton<IRecipePhotoRepository>(photos);
                services.AddSingleton<IBlobStore>(blobs);
                services.AddSingleton(images);
            };

        var held = new HeldImageProcessor(held: true);
        await using (var first = await MessagingHost.Start(connectionString, With(held)))
        {
            await first
                .Host.Services.GetRequiredService<IMessageBus>()
                .PublishAsync(new MakePhotoVariants(caller, photo.RecipeId, photo.Id));
            await held.Started.WaitAsync(Timeout);
        }

        await using var second = await MessagingHost.Start(
            connectionString,
            With(new HeldImageProcessor(held: false))
        );
        RecipePhoto? Kept() =>
            photos.FindAsync(caller.HouseholdId, photo.RecipeId).GetAwaiter().GetResult();
        await WaitUntil(() => Kept()!.State != RecipePhotoState.Processing);

        await Assert.That(Kept()!.State).IsEqualTo(RecipePhotoState.Ready);
    }

    [Test]
    public async Task Starting_without_the_message_storage_tables_fails_instead_of_creating_them()
    {
        var connectionString = (await System.App.GetConnectionStringAsync("kungfood"))!;
        await MessagingHost.DropSchema(connectionString);

        Func<Task> start = async () => await MessagingHost.Start(connectionString);

        await Assert.That(start).Throws<AggregateException>();
        await Assert
            .That(
                await Scalar(
                    connectionString,
                    $"SELECT count(*) FROM information_schema.tables WHERE table_schema = '{ProbeDbContext.Schema}'"
                )
            )
            .IsEqualTo(0);
    }

    private async Task<string> Prepare()
    {
        var connectionString = (await System.App.GetConnectionStringAsync("kungfood"))!;
        await MessagingHost.PrepareSchema(connectionString);
        return connectionString;
    }

    private static async Task<bool> RowExists(string connectionString, Guid id) =>
        await Scalar(
            connectionString,
            $"SELECT count(*) FROM {ProbeDbContext.Schema}.probes WHERE \"Id\" = '{id}'"
        ) == 1;

    private static Task<long> StoredEnvelopeCount(string connectionString) =>
        Scalar(
            connectionString,
            $"""
            SELECT (SELECT count(*) FROM {ProbeDbContext.Schema}.wolverine_incoming_envelopes)
                 + (SELECT count(*) FROM {ProbeDbContext.Schema}.wolverine_outgoing_envelopes)
            """
        );

    private static async Task<long> Scalar(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var cts = new CancellationTokenSource(Timeout);
        while (!condition())
            await Task.Delay(100, cts.Token);
    }
}
