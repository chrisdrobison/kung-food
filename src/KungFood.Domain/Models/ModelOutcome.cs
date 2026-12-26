using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Models;

/// <summary>
/// What a model call came to: a conforming answer, the model being unavailable or the household's key not usable (nothing was used),
/// or an answer that did not fit its schema (tokens were still used).
/// </summary>
public sealed record ModelOutcome<T>
{
    private ModelOutcome(
        ModelOutcomeKind kind,
        ModelAnswer<T>? answer,
        ModelUsage? usage,
        string? reason,
        HouseholdModelKeyFault? fault = null
    )
    {
        Kind = kind;
        Answer = answer;
        Usage = usage;
        Reason = reason;
        Fault = fault;
    }

    public ModelOutcomeKind Kind { get; }

    public ModelAnswer<T>? Answer { get; }

    /// <summary>Why the household's own key could not be used, or null.</summary>
    public HouseholdModelKeyFault? Fault { get; }

    /// <summary>What was used. Null when no model answered.</summary>
    public ModelUsage? Usage { get; }

    /// <summary>Why the model was unavailable, or what was wrong with the answer.</summary>
    public string? Reason { get; }

    [MemberNotNullWhen(true, nameof(Answer), nameof(Usage))]
    public bool IsAnswered => Kind == ModelOutcomeKind.Answered;

    public static ModelOutcome<T> Answered(ModelAnswer<T> answer) =>
        new(ModelOutcomeKind.Answered, answer, answer.Usage, null);

    public static ModelOutcome<T> Unavailable(string reason) =>
        new(ModelOutcomeKind.Unavailable, null, null, reason);

    public static ModelOutcome<T> KeyNotUsable(HouseholdModelKeyFault fault) =>
        new(ModelOutcomeKind.KeyNotUsable, null, null, null, fault);

    public static ModelOutcome<T> NonConforming(string reason, ModelUsage usage) =>
        new(ModelOutcomeKind.NonConforming, null, usage, reason);
}
