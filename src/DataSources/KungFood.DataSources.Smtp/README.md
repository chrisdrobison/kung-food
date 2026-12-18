# KungFood.DataSources.Smtp

The email adapter over SMTP, with MailKit. In development it talks to the Mailpit container the AppHost starts.

## References

`Domain`, `Kitchen` and `Repositories` only. It never references `Application` (`DependencyRules`).

## Rules

1. `SmtpEmailSender` implements `IEmailSender` and sends plain text only. It is `internal sealed`.
2. `AddKungFoodSmtp` registers it and returns whether mail can be sent. With no `Smtp:Host` it registers a sender that throws and returns false, and the host tells the sign-in page there is no password reset; a host with no `Smtp:From` stops the host.
3. Nothing here logs a message's text, so a link in a mail never reaches a log ([ADR 0120](../../../doc/decisions/0120-password-reset-by-emailed-link.md)).

## Where things go

`SmtpEmailSender.cs` is the adapter, `SmtpOptions.cs` the settings, `SmtpServices.cs` the registration.

## Tests

The sender runs against Mailpit in `./build.ps1 Test-Integration`, which needs Docker.
