using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The model gateway of the use-case system: no model is called. A test scripts an answer for the calls it picks out (<see cref="ModelAsk.Mentioning"/>,
/// <see cref="ModelAsk.Sending"/>), so tests that share the system never answer each other's calls. A call nothing was scripted for finds
/// the model unavailable, as when none is configured.
/// </summary>
public sealed class ScriptedModels : IModelGateway
{
    private readonly object _gate = new();
    private readonly List<(Func<ModelAsk, bool> When, Func<Type, object> Outcome)> _rules = [];
    private readonly List<ModelAsk> _asked = [];

    public bool IsConfigured => true;

    public void Answer<T>(Func<ModelAsk, bool> when, T value, ModelUsage usage) =>
        Add<T>(when, _ => ModelOutcome<T>.Answered(new ModelAnswer<T>(value, usage)));

    public void Unavailable(Func<ModelAsk, bool> when, string reason) =>
        Add(when, type => Make(type, nameof(ModelOutcome<>.Unavailable), reason));

    public void NonConforming(Func<ModelAsk, bool> when, string reason, ModelUsage usage) =>
        Add(when, type => Make(type, nameof(ModelOutcome<>.NonConforming), reason, usage));

    /// <summary>The calls the picker names, in the order they were made.</summary>
    public IReadOnlyList<ModelAsk> Asked(Func<ModelAsk, bool> about)
    {
        lock (_gate)
            return [.. _asked.Where(about)];
    }

    public Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        CancellationToken cancellationToken = default
    ) => AskAsync<T>(capability, instructions, input, [], cancellationToken);

    public Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken = default
    )
    {
        var ask = new ModelAsk(capability, instructions, input, attachments, typeof(T));
        lock (_gate)
        {
            _asked.Add(ask);
            for (var i = _rules.Count - 1; i >= 0; i--)
                if (_rules[i].When(ask))
                    return Task.FromResult((ModelOutcome<T>)_rules[i].Outcome(typeof(T)));
        }

        return Task.FromResult(ModelOutcome<T>.Unavailable("no model is configured"));
    }

    private void Add<T>(Func<ModelAsk, bool> when, Func<Type, object> outcome)
    {
        lock (_gate)
            _rules.Add((ask => ask.Answer == typeof(T) && when(ask), outcome));
    }

    private void Add(Func<ModelAsk, bool> when, Func<Type, object> outcome)
    {
        lock (_gate)
            _rules.Add((when, outcome));
    }

    private static object Make(Type answer, string factory, params object[] arguments) =>
        typeof(ModelOutcome<>).MakeGenericType(answer).GetMethod(factory)!.Invoke(null, arguments)!;
}
