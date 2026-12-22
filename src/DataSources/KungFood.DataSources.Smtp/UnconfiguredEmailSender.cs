using KungFood.Domain.Mail;
using KungFood.Repositories;

namespace KungFood.DataSources.Smtp;

/// <summary>The email sender used when no SMTP host is set; it sends nothing.</summary>
internal sealed class UnconfiguredEmailSender : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Configuration 'Smtp:Host' is not set.");
}
