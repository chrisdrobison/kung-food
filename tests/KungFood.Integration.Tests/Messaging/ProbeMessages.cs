using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace KungFood.Integration.Tests.Messaging;

public record PlaceProbe(Guid Id, bool FailAfterPublishing);

public record ProbePlaced(Guid Id);

public class ProbeRow
{
    public Guid Id { get; set; }
}

public class ProbeDbContext(DbContextOptions<ProbeDbContext> options) : DbContext(options)
{
    public const string Schema = "wolverine_check";

    public DbSet<ProbeRow> Probes => Set<ProbeRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<ProbeRow>().ToTable("probes", Schema);
}

public sealed class ProbeLog
{
    private readonly List<Guid> _handled = [];

    public IReadOnlyList<Guid> Handled
    {
        get { lock (_handled) return [.. _handled]; }
    }

    public void Record(Guid id)
    {
        lock (_handled) _handled.Add(id);
    }
}

public static class PlaceProbeHandler
{
    public static async Task Handle(PlaceProbe command, ProbeDbContext db, IMessageBus bus)
    {
        db.Probes.Add(new ProbeRow { Id = command.Id });
        await db.SaveChangesAsync();
        await bus.PublishAsync(new ProbePlaced(command.Id));

        if (command.FailAfterPublishing)
            throw new InvalidOperationException("The handler failed after publishing.");
    }
}

public static class ProbePlacedHandler
{
    public static void Handle(ProbePlaced message, ProbeLog log) => log.Record(message.Id);
}
