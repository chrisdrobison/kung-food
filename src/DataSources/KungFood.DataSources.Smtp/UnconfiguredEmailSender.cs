using KungFood.Domain.Mail;
using KungFood.Repositories;

namespace KungFood.DataSources.Smtp;

// Stands in when no host is set, so a handler that asks for a sender still starts; the transport has already refused the request.
internal sealed class UnconfiguredEmailSender : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Configuration 'Smtp:Host' is not set.");
}
