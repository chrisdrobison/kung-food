using KungFood.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MimeKit;

namespace KungFood.DataSources.Smtp;

/// <summary>Registers the email sender over the <c>Smtp</c> section.</summary>
public static class SmtpServices
{
    /// <summary>
    /// True when a host is set and mail can be sent. With no host the site starts and sends nothing;
    /// a host with no usable <c>From</c> is a mistake and fails startup.
    /// </summary>
    public static bool AddKungFoodSmtp(this IHostApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(SmtpOptions.Section).Get<SmtpOptions>()
            ?? new SmtpOptions();
        if (string.IsNullOrWhiteSpace(options.Host))
        {
            builder.Services.AddSingleton<IEmailSender, UnconfiguredEmailSender>();
            return false;
        }

        if (
            string.IsNullOrWhiteSpace(options.From) || !MailboxAddress.TryParse(options.From, out _)
        )
            throw new InvalidOperationException(
                "Configuration 'Smtp:From' must be an address when 'Smtp:Host' is set."
            );

        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
        return true;
    }
}
