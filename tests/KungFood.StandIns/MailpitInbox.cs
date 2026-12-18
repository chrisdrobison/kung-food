using System.Net.Http.Json;
using System.Text.Json;

namespace KungFood.StandIns;

// Reads the Mailpit the AppHost starts, over its REST API. Tests invent a recipient address and look for mail to it, so
// they never clear the inbox and run side by side.
public sealed class MailpitInbox(Uri address) : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http = new() { BaseAddress = address };

    /// <summary>A recipient address no other test uses.</summary>
    public static string NewAddress(string name = "ana") =>
        $"{name}-{Guid.NewGuid():N}@example.test";

    /// <summary>Every message to the address now in the inbox, oldest first.</summary>
    public async Task<IReadOnlyList<ReceivedMail>> MailTo(
        string recipient,
        CancellationToken cancellationToken = default
    )
    {
        var found = await _http.GetFromJsonAsync<SearchAnswer>(
            $"api/v1/search?query={Uri.EscapeDataString($"to:\"{recipient}\"")}&limit=50",
            Json,
            cancellationToken
        );
        var mail = new List<ReceivedMail>();
        foreach (var summary in found?.Messages ?? [])
        {
            var message = await _http.GetFromJsonAsync<MessageAnswer>(
                $"api/v1/message/{Uri.EscapeDataString(summary.Id)}",
                Json,
                cancellationToken
            );
            mail.Add(
                new ReceivedMail(
                    summary.Id,
                    [.. message!.To.Select(to => to.Address)],
                    message.Subject,
                    message.Text.Replace("\r\n", "\n")
                )
            );
        }

        mail.Reverse();
        return mail;
    }

    /// <summary>Waits until the address has at least <paramref name="count"/> messages, then returns all of them.</summary>
    public async Task<IReadOnlyList<ReceivedMail>> WaitForMailTo(
        string recipient,
        int count = 1,
        TimeSpan? timeout = null
    )
    {
        using var give = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(15));
        try
        {
            while (true)
            {
                var mail = await MailTo(recipient, give.Token);
                if (mail.Count >= count)
                    return mail;
                await Task.Delay(100, give.Token);
            }
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException($"No {count} message(s) reached {recipient} in time.");
        }
    }

    public void Dispose() => _http.Dispose();

    private sealed record SearchAnswer(List<Summary>? Messages);

    private sealed record Summary(string Id);

    private sealed record MessageAnswer(List<Mailbox> To, string Subject, string Text);

    private sealed record Mailbox(string Address);
}
