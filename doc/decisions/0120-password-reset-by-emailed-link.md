# 0120: A forgotten password is reset by an emailed link, sent over SMTP, with Mailpit catching mail in development

Date: 2026-12-18. Status: accepted.

## Context

Issue 421, built with issue 415 ([ADR 0118](0118-sign-in-with-a-password.md)). A person who forgets a password has no way back in. The fix is a link by email, and the app has never sent email. It needs a way to send one, a way to run and test that without sending real mail, and a token that follows [ADR 0014](0014-invitations.md).

## Decision

1. **Sending is a port and a data source.** `IEmailSender` in `KungFood.Repositories` takes a plain-text `EmailMessage` (to, subject, text) from `KungFood.Domain`. Its adapter is `KungFood.DataSources.Smtp`, `internal sealed`, over SMTP with MailKit, registered by `AddKungFoodSmtp` ([ADR 0006](0006-identity-stays-in-the-transport.md): only `Program.cs` names a data source). It sends plain text only and opens one connection per message.
2. **Settings** are `SmtpOptions`, section `Smtp` ([ADR 0117](0117-configuration-reference-generated-from-settings-classes.md)): `Host`, `Port` (default 587), `Username`, `Password` (secret), `From`, `RequireTls` (default true: STARTTLS, or TLS on connect for port 465; false is for a local catcher and sends in the clear).
3. **Without `Smtp:Host` the app starts and sends nothing.** `AddKungFoodSmtp` returns false, registers a sender that throws, and `GET /api/auth/providers` says `passwordReset: false` the way it says `google: false` ([ADR 0015](0015-google-sign-in.md)). The sign-in page then shows no link, and the request endpoint answers 404 `email-not-configured`. A host with no usable `From` stops the host.
4. **Mailpit runs in the AppHost** as a plain container (`axllent/mailpit`, a pinned tag) with `AddContainer`, as the S3 stand-in runs ([ADR 0008](0008-s3-emulator-and-blob-keys.md)): an SMTP endpoint on 1025 and an HTTP endpoint on 8025 for the inbox and its REST API, healthy at `/readyz`. The API waits for it and is given the four `Smtp__` settings. Its inbox is a link on the resource in the Aspire dashboard. Tests read mail over the REST API, by the recipient address each test invents, and never clear the inbox, so tests run side by side. The handler hands the message to the server before it answers, so a test that finds no mail right after the answer, with a control mail already received, has shown a mail that was not sent.
5. **The token** is the invitation token ([ADR 0014](0014-invitations.md)): 32 random bytes as 43 base64url characters, only its SHA-256 stored, single use, good for 30 minutes (`PasswordResetRules.Lifetime`). Table `PasswordResets` (`Id`, `AccountId`, `TokenHash` unique, `CreatedAt`, `ExpiresAt`, `UsedAt`), cascading with the account, no household column. Text that is not 43 URL-safe characters is refused before the database is asked. An unknown, expired, used and replaced token are the same 404 `password-reset-not-usable`.
6. **Claiming and setting are one transaction.** `UseAsync` finds the row by hash, claims it with `UPDATE ... WHERE UsedAt IS NULL AND ExpiresAt > now`, and only if one row changed writes the password (hash, `SetAt`, wrong-password count 0, no lock). A second request with the token waits on the row lock and matches nothing.
7. **Asking again replaces the link.** One transaction, under an advisory lock on the account, counts the account's requests in the last 60 minutes, refuses a fourth (`PasswordResetRules.MaxRequests`, `Window`), marks the account's earlier unused links spent, drops rows older than the window and keeps the new one. A refused request sends no mail, voids nothing and still answers 202.
8. **One answer for a known and an unknown email.** The request endpoint answers 202 whichever it is, and for a refused request and a failed send. A failed send is logged as a warning with the account and the kind of exception, never the address, link, token or the exception's own text, and is not retried.
9. **The token is in the URL fragment.** The link is `<public origin>/reset-password#<token>`. The transport builds the page address from `PublicOrigin` and the handler adds the fragment, so the token is never sent to a server or written to an access log. The page reads it, keeps it in memory and removes it from the address bar.
10. **Any account may reset,** with or without a password, so this is also the way back in after a lost passkey. A reset does not sign anyone in and does not touch passkeys or Google links.
11. **The length rule is the transport's** as in ADR 0118: `POST password/reset` checks `PasswordRules.IsAcceptable` first (400 `password-invalid`, the link unspent), hashes with `PasswordSecrets` and sends `ResetPassword(Token, PasswordHash)`.

## Costs accepted

1. The email is not verified at registration. Someone who registered an address they do not own keeps any passkey, Google link and open session on that account after the address's owner resets its password. Verifying addresses is a later slice.
2. A reset does not sign out other sessions.
3. A mail that fails to send is not retried and there is no queue. The person asks again; the limit allows three in an hour.
4. Timing is not hidden: a known email takes longer to answer than an unknown one. Registration already says whether an email is taken.
5. There is no limit by network address, so one address can ask for links for many accounts.
6. Mail is plain text and there is no template system. Invitations and notices do not send mail.

## Not chosen

1. **A hosted test inbox such as Mailtrap or Ethereal.** A quota, an account, and tests that depend on someone else's service being up.
2. **The community Aspire Mailpit package** (`CommunityToolkit.Aspire.Hosting.MailPit`). Its newest stable release was 13.1.1 against our Aspire 17.0.1, and a plain container matches how the S3 stand-in runs.
3. **`System.Net.Mail.SmtpClient`.** Microsoft marks it not recommended for new code.
4. **A provider's HTTP API.** It ties a self-hosted app to one vendor; every provider offers SMTP.
5. **Signing the person in on reset.** The link would then be a way in as strong as a password, in a mailbox; the person signs in with the new password instead.
