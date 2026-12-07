using Wolverine;
using Wolverine.Attributes;

namespace KungFood.Integration.Tests.Messaging;

[WolverineHandler]
public static class ProbeHandlers
{
    public static async Task Handle(PlaceProbe command, ProbeDbContext db, IMessageBus bus)
    {
        db.Probes.Add(new ProbeRow { Id = command.Id });
        await db.SaveChangesAsync();
        await bus.PublishAsync(new ProbePlaced(command.Id));

        if (command.FailAfterPublishing)
            throw new InvalidOperationException("The handler failed after publishing.");
    }

    public static void Handle(ProbePlaced message, ProbeLog log) => log.Record(message.Id);
}
