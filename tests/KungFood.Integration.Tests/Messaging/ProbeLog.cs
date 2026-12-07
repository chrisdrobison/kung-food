namespace KungFood.Integration.Tests.Messaging;

public sealed class ProbeLog
{
    private readonly List<Guid> _handled = [];

    public IReadOnlyList<Guid> Handled
    {
        get
        {
            lock (_handled)
                return [.. _handled];
        }
    }

    public void Record(Guid id)
    {
        lock (_handled)
            _handled.Add(id);
    }
}
