using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Images;

/// <summary>Either the result of working on an image or the reason it was refused.</summary>
public sealed record ImageOutcome<T>
{
    private ImageOutcome(T? value, ImageRefusal? refusal)
    {
        Value = value;
        Refusal = refusal;
    }

    public T? Value { get; }

    public ImageRefusal? Refusal { get; }

    [MemberNotNullWhen(true, nameof(Refusal))]
    [MemberNotNullWhen(false, nameof(Value))]
    public bool IsRefused => Refusal is not null;

    public static ImageOutcome<T> Succeeded(T value) => new(value, null);

    public static ImageOutcome<T> Refused(ImageRefusal refusal) => new(default, refusal);
}
