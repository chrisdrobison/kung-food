using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Specs.Models;

// Answers from a script and remembers every request, so a spec can see that nothing was sent.
// An answer is kept per answer type, so one spec can script two jobs; a refusal applies to every type.
public sealed class FakeModelGateway : IModelGateway
{
    private readonly object _gate = new();
    private readonly List<(ModelCapability Capability, string Instructions, string Input)> _asked =
    [];
    private readonly List<IReadOnlyList<ModelAttachment>> _sent = [];
    private readonly Dictionary<Type, object> _answers = [];
    private Func<Type, object> _fallback = type =>
        throw new InvalidOperationException(
            $"The fake model gateway has no script for {type.Name}."
        );

    public IReadOnlyList<(ModelCapability Capability, string Instructions, string Input)> Asked
    {
        get
        {
            lock (_gate)
                return [.. _asked];
        }
    }

    public void Answers<T>(T value, ModelUsage usage)
    {
        lock (_gate)
            _answers[typeof(T)] = ModelOutcome<T>.Answered(new ModelAnswer<T>(value, usage));
    }

    public void IsUnavailable(string reason) => Refuses(nameof(ModelOutcome<>.Unavailable), reason);

    public void AnswersOutOfSchema(string reason, ModelUsage usage) =>
        Refuses(nameof(ModelOutcome<>.NonConforming), reason, usage);

    public Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        CancellationToken cancellationToken = default
    ) => AskAsync<T>(capability, instructions, input, [], cancellationToken);

    /// <summary>The files sent with each call that sent any, in order.</summary>
    public IReadOnlyList<IReadOnlyList<ModelAttachment>> Sent
    {
        get
        {
            lock (_gate)
                return [.. _sent];
        }
    }

    public Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
        {
            _asked.Add((capability, instructions, input));
            if (attachments.Count > 0)
                _sent.Add(attachments);
            return Task.FromResult(
                (ModelOutcome<T>)(
                    _answers.TryGetValue(typeof(T), out var answer) ? answer : _fallback(typeof(T))
                )
            );
        }
    }

    private void Refuses(string factory, params object[] arguments)
    {
        lock (_gate)
        {
            _answers.Clear();
            _fallback = type =>
                typeof(ModelOutcome<>)
                    .MakeGenericType(type)
                    .GetMethod(factory)!
                    .Invoke(null, arguments)!;
        }
    }
}
