using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// A model gateway that calls no model and gives the answers a test scripts for the calls it picks out. An unscripted call finds the model
/// unavailable.
/// </summary>
public sealed class ScriptedModels : IModelGateway
{
    private readonly object _gate = new();
    private readonly List<(Func<ModelAsk, bool> When, Func<Type, object> Outcome)> _rules = [];
    private readonly List<ModelAsk> _asked = [];

    /// <summary>Whether this server says it has a provider of its own.</summary>
    public bool IsConfigured { get; set; } = true;

    public void AnswerKeyNotUsable(Func<ModelAsk, bool> when, HouseholdModelKeyFault fault) =>
        Add(when, type => Make(type, nameof(ModelOutcome<>.KeyNotUsable), fault));

    public void Answer<T>(Func<ModelAsk, bool> when, T value, ModelUsage usage) =>
        Add<T>(when, _ => ModelOutcome<T>.Answered(new ModelAnswer<T>(value, usage)));

    public void AnswerUnavailable(Func<ModelAsk, bool> when, string reason) =>
        Add(when, type => Make(type, nameof(ModelOutcome<>.Unavailable), reason));

    public void AnswerNonConforming(Func<ModelAsk, bool> when, string reason, ModelUsage usage) =>
        Add(when, type => Make(type, nameof(ModelOutcome<>.NonConforming), reason, usage));

    /// <summary>The calls the picker names, in the order they were made.</summary>
    public IReadOnlyList<ModelAsk> GetAsks(Func<ModelAsk, bool> about)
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
    ) =>
        Task.FromResult(
            Record<T>(new ModelAsk(capability, instructions, input, attachments, typeof(T)))
        );

    public Task<ModelOutcome<T>> AskWithHouseholdKeyAsync<T>(
        HouseholdModelKey key,
        ModelCapability capability,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Record<T>(
                new ModelAsk(capability, instructions, input, attachments, typeof(T))
                {
                    HouseholdKey = key,
                }
            )
        );

    private ModelOutcome<T> Record<T>(ModelAsk ask)
    {
        lock (_gate)
        {
            _asked.Add(ask);
            for (var i = _rules.Count - 1; i >= 0; i--)
                if (_rules[i].When(ask))
                    return (ModelOutcome<T>)_rules[i].Outcome(typeof(T));
        }

        return ModelOutcome<T>.Unavailable("no model is configured");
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
