using KungFood.Domain.Mail;
using KungFood.Repositories;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace KungFood.DataSources.Smtp;

internal sealed class SmtpEmailSender(SmtpOptions options) : IEmailSender
{
    private const int TlsOnConnectPort = 465;
    private const int TimeoutMilliseconds = 10_000;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var mime = new MimeMessage();
        mime.From.Add(MailboxAddress.Parse(options.From!));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new TextPart("plain") { Text = message.Text };

        using var client = new SmtpClient { Timeout = TimeoutMilliseconds };
        await client.ConnectAsync(options.Host!, options.Port, ChooseSecurity(), cancellationToken);
        if (!string.IsNullOrEmpty(options.Username))
            await client.AuthenticateAsync(
                options.Username,
                options.Password ?? "",
                cancellationToken
            );

        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    private SecureSocketOptions ChooseSecurity() =>
        !options.RequireTls ? SecureSocketOptions.None
        : options.Port == TlsOnConnectPort ? SecureSocketOptions.SslOnConnect
        : SecureSocketOptions.StartTls;
}
