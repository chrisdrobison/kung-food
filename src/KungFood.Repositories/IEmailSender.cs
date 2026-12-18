using KungFood.Domain.Mail;

namespace KungFood.Repositories;

/// <summary>Sends plain-text email. It throws when the mail could not be handed on.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
