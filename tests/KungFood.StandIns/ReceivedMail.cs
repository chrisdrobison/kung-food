using System.Text.RegularExpressions;

namespace KungFood.StandIns;

/// <summary>A message Mailpit holds.</summary>
/// <param name="Text">The plain-text body, with line breaks as <c>\n</c>.</param>
public sealed partial record ReceivedMail(string Id, string[] To, string Subject, string Text)
{
    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex MatchAddress();

    /// <summary>The first web address in the text, as a mail client would make it a link.</summary>
    public string FindFirstLink() =>
        MatchAddress().Match(Text) is { Success: true } found
            ? found.Value
            : throw new InvalidOperationException($"The mail has no link: {Text}");
}
