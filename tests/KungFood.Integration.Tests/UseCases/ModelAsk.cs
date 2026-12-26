using KungFood.Domain.Models;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>One call to the model gateway, as the scripted gateway saw it, and how a test picks out the calls that are its own.</summary>
public sealed record ModelAsk(
    ModelCapability Capability,
    string Instructions,
    string Input,
    IReadOnlyList<ModelAttachment> Attachments,
    Type Answer
)
{
    /// <summary>The household's own key the call was made with, or null when the server's provider was asked.</summary>
    public HouseholdModelKey? HouseholdKey { get; init; }

    /// <summary>Calls whose text holds the phrase. A test uses a phrase no other test uses, such as a title it made up.</summary>
    public static Func<ModelAsk, bool> Mentioning(string phrase) =>
        ask => ask.Input.Contains(phrase, StringComparison.Ordinal);

    /// <summary>Calls that send this file.</summary>
    public static Func<ModelAsk, bool> Sending(byte[] file) =>
        ask => ask.Attachments.Any(a => a.Content.AsSpan().SequenceEqual(file));
}
