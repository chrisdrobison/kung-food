using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Specs.Models;

// Answers from a script and remembers every request, so a spec can see that nothing was sent.
public sealed class FakeModelGateway : IModelGateway
{
    private readonly object _gate = new();
    private readonly List<(ModelCapability Capability, string Instructions, string Input)> _asked =
    [];
    private Func<Type, object> _script = _ =>
        throw new InvalidOperationException("The fake model gateway has no script.");

    public IReadOnlyList<(ModelCapability Capability, string Instructions, string Input)> Asked
    {
        get
        {
            lock (_gate)
                return [.. _asked];
        }
    }

    public void Answers<T>(T value, ModelUsage usage) =>
        _script = _ => ModelOutcome<T>.Answered(new ModelAnswer<T>(value, usage));

    public void IsUnavailable(string reason) =>
        _script = type =>
            typeof(ModelOutcome<>)
                .MakeGenericType(type)
                .GetMethod(nameof(ModelOutcome<>.Unavailable))!
                .Invoke(null, [reason])!;

    public void AnswersOutOfSchema(string reason, ModelUsage usage) =>
        _script = type =>
            typeof(ModelOutcome<>)
                .MakeGenericType(type)
                .GetMethod(nameof(ModelOutcome<>.NonConforming))!
                .Invoke(null, [reason, usage])!;

    public Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
            _asked.Add((capability, instructions, input));
        return Task.FromResult((ModelOutcome<T>)_script(typeof(T)));
    }
}
