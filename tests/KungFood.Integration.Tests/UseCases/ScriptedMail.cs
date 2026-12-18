using System.Collections.Concurrent;
using KungFood.Domain.Mail;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The email port of the use-case system: the real SMTP sender, which fails for the addresses a test names, since no mail server
/// can be made to refuse on cue. Each test invents its own addresses, so tests that share the system never share a failure.
/// </summary>
public sealed class ScriptedMail(IEmailSender inner) : IEmailSender
{
    private readonly ConcurrentDictionary<string, bool> _refused = new();

    public void RefuseMailTo(string address) => _refused[address] = true;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
        _refused.ContainsKey(message.To)
            ? throw new InvalidOperationException("The mail server refused the message.")
            : inner.SendAsync(message, cancellationToken);
}
