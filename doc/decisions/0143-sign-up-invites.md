# 0143: Sign-up invites: one token field, a third `FirstHousehold` case, the email refusal

Date: 2026-12-20. Status: accepted.

## Context

Issue 456, the sixth slice of epic 450 ([the plan](../plans/11-instance-admin.md#slices)), on [ADR 0141](0141-sign-up-mode.md). On an invite-only server only a household invitation could create an account, and that account joins the owner's household. An admin needs to let in a person who starts a household of their own, with a link that works once, may be tied to one email, and can be withdrawn.

## Decision

1. **`SignUpInvites` is a table, not household-scoped**, like `InstanceAdmins` and `ServerSettings`: `Id`, `TokenHash` (unique), `Email` (nullable, cleaned as account emails are), `CreatedBy`, `CreatedAt`, `ExpiresAt`, `UsedAt`, `UsedBy`, `RevokedAt`. The token is as [ADR 0014](0014-invitations.md): 32 random bytes, 43 characters, only the SHA-256 stored, returned once, single use, 14 days. The port is `ISignUpInviteRepository`.
2. **One token field.** The messages and doors that create an account already carry an optional token (`StartRegistration`, `RegisterAccount`, `RegisterAccountWithPassword`, `SignInWithExternalLogin`; the body, the `X-KF-Invitation` header, the Google form field `invitation`). The same field carries a sign-up invite. `AccountHandlers` looks the hash up as a household invitation first, then as a sign-up invite; no new field, header or form input, and nothing in the web app's Google form changes but which token it sends. Unknown, used, expired and revoked are the same 404 `invitation-not-usable`, as for a household invitation.
3. **A third `FirstHousehold` case.** `FirstHousehold` is now one the account starts, one it starts while claiming a sign-up invite, or the one an invitation opens. `RegisterAsync` claims with one `UPDATE ... WHERE TokenHash = h AND UsedAt IS NULL AND RevokedAt IS NULL AND ExpiresAt > now AND (Email IS NULL OR Email = email)` before it adds the account, in the account's transaction; zero rows answers `InvitationNotUsable` and keeps nothing. The row lock makes a second claim wait and match nothing, so one invite creates one account under a race.
4. **An invite bound to an email refuses another with 403 `invitation-for-another-email`.** The handler checks before anything is written, so a passkey is never made for an account that will be refused, and the claim checks again. Unlike an unusable token this is said aloud, because the person holds the token. The email is the one given: Google's is verified, a typed one is not, as [ADR 0120](0120-password-reset-by-emailed-link.md) accepted for reset links. The web app keeps the token on this refusal so the person can try the right address, and the sign-in page names it for a Google refusal (`?problem=invitation-for-another-email`). An existing account signing in with Google ignores the token, as for household invitations.
5. **A check endpoint tells the sign-up screen whether to show its form.** `POST /api/auth/sign-up-invites/check` is anonymous and answers 204 or 404 `invitation-not-usable`. It says nothing about the bound email. It is a `POST` with the token in the body so no address, access log or history holds it ([ADR 0140](0140-invitation-links-in-the-web-app.md)).
6. **Admin routes and audit.** `GET`, `POST` and `DELETE /api/admin/sign-up-invites` under the `InstanceAdmin` policy, no recent sign-in needed. Making and revoking write an `AdminActions` entry in the same transaction (`sign-up-invite-made`, `sign-up-invite-revoked`; target kind `sign-up-invite`, target id the invite's id, target name its email or `Anyone`). Using an invite is not an admin action and writes none. The list is open invites only, oldest first.
7. **Email is offered, not required.** When mail is configured and the invite is bound to an email, the admin may have the link sent through `IEmailSender` while making it, since the token is never stored. The transport passes `<PublicOrigin>/register`, and the handler adds `#<token>`. A failed send keeps the invite, answers `emailed: false` and logs a warning with the kind of failure and the invite's id, never the address or the link. `sendEmail` without an email, or on a server that sends none, is 400 `sign-up-invite-not-emailable`.
8. **The link is `<origin>/register#<token>`.** The register page moves the token into `sessionStorage` (`kungfood.sign-up-invite`, a second instance of the household invitation's helper), takes it out of the address and asks the check endpoint. Registration and Google send the household invitation if one is pending, else the sign-up invite.

## Costs accepted

1. The token is in the email and in the admin's clipboard, and is shown once. Resending needs a new invite; the token is not kept.
2. A typed email is not verified, so an invite bound to `cy@example.com` can be used by anyone who holds the link and types that address. The binding keeps a forwarded link from creating an account for another address; the link remains the secret.
3. A person whose invite has been used or withdrawn learns that at the register page or at the end of the form, never which of the four it was.
4. Two reads of the same table, household invitations first, then sign-up invites, for every registration that has a token.

## Not chosen

1. **A field of its own for the sign-up token.** Four doors, a header and a form field would each grow another, and the web app would choose between them.
2. **Claiming in a separate write after the account.** A failure between the two would leave an account made and the invite open, or the reverse.
3. **Keeping the token to resend the email.** A stored token is a stored credential; a new invite costs one click.
4. **Saying nothing about the email.** A refusal that looks like an unusable token sends the person to ask for a new link they cannot use either.
5. **The check endpoint answering the bound email.** It would hand an email address to anyone holding a token.
