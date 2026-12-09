using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Imports;

/// <summary>Either the text taken out of an uploaded file or the reason it could not be.</summary>
public sealed record DocumentTextOutcome
{
    private DocumentTextOutcome(string? text, ImportFailure? failure)
    {
        Text = text;
        Failure = failure;
    }

    public string? Text { get; }

    public ImportFailure? Failure { get; }

    [MemberNotNullWhen(true, nameof(Failure))]
    [MemberNotNullWhen(false, nameof(Text))]
    public bool IsFailed => Failure is not null;

    public static DocumentTextOutcome Read(string text) => new(text, null);

    public static DocumentTextOutcome Failed(ImportFailure failure) => new(null, failure);
}
