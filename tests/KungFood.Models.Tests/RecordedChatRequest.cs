namespace KungFood.Models.Tests;

internal sealed record RecordedChatRequest(
    string Method,
    string Path,
    string Authorization,
    string Body
);
