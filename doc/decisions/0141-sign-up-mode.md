# 0141: Sign-up mode: one setting, one check where an account is created

Date: 2026-12-19. Status: accepted.

## Context

Issue 455, the fifth slice of epic 450 ([the plan](../plans/11-instance-admin.md#sign-ups)). A server open to the public needs its admin to close sign-ups, and a closed server must still let an owner add their own people ([ADR 0014](0014-invitations.md), [0140](0140-invitation-links-in-the-web-app.md)). Until now a new account always started a household of its own, whatever invitation its owner held.

## Decision

1. **`ServerSettings` is one row of typed columns.** `Id` is a smallint kept at 1 by a check, so a second row cannot exist; `SignUpMode` is text, `open` or `invite-only`, checked. No row means every default (open), so a server that never chose is open and the first person can sign up. It is not household-scoped, like `InstanceAdmins`. Later settings add columns, not rows. The port is `IServerSettingsRepository`.
2. **One check, in `AccountHandlers`, before anything is written.** Every message that creates an account carries an optional invitation token: `StartRegistration`, `RegisterAccount`, `RegisterAccountWithPassword`, `SignInWithExternalLogin`. A token that is not usable is refused with `invitation-not-usable` whatever the mode; no token on an invite-only server is refused with `sign-ups-closed` (403); anything else goes on. `StartRegistration` runs the same check, so a passkey is never made for an account that will be refused, and `RegisterAccount` runs it again because the mode can change between the two calls. An existing account signing in with Google ignores the token; the check sits after the email-in-use refusal so a person who has an account is told to sign in the way they did before, not that the server is closed.
3. **An invited account joins; it does not start a household.** The repository's `RegisterAsync` takes a `FirstHousehold`: one the account starts, or the hash of the invitation it joins by. For a join it finds the household from the hash (one of the few reads that ignore the household filter), then, in the account's transaction, claims the invitation first, adds the account and its Member row, and grants the first admin if it may. A lost race or an email already in use leaves nothing behind, so one invitation creates one account. It answers `Registered`, `EmailTaken` or `InvitationNotUsable`. This holds in open mode too.
4. **Accepting again is harmless.** `AcceptAsync` also finds an invitation the same account used, and answers its household while the account still belongs. The join page's Join after a Google sign-in already joined therefore succeeds. A different account is still refused.
5. **The token travels where no address holds it.** The passkey's `register/begin` and the password registration take it in the body; `register/finish` takes it in the `X-KF-Invitation` header, because its body is the browser's credential. For Google, `POST /api/auth/google/sign-in` takes a form with `returnUrl` and `invitation` and puts the token in the authentication properties (`Items`), which travel in the provider's protected state; the callback reads it from the external login info and passes it to `SignInWithExternalLogin`. The `GET` stays for people with no invitation. A refusal at the callback redirects to `/sign-in?problem=sign-ups-closed` or `?problem=invitation-not-usable`, as other Google refusals do.
6. **The form post is exempt from the `X-KF-Request` header.** A browser form cannot send it, and the post only starts a redirect to Google, so the one path `POST /api/auth/google/sign-in` is let through.
7. **The setting has an admin page and an audit entry.** `GET` and `PUT /api/admin/sign-ups` (`InstanceAdmin` policy, no recent sign-in needed). A change writes an `AdminActions` entry in the same transaction under its own advisory lock: action `sign-ups-closed` or `sign-ups-opened`, target kind `server`, target id `Guid.Empty`, target name `Sign-ups`. Saving the mode the server already has changes and records nothing. The anonymous `GET /api/auth/sign-ups` answers `{ inviteOnly }` for the sign-up screen.

## Costs accepted

1. The token is in the provider's state parameter, protected by data protection, and in the form's request body to our own server. It is in no address of ours and no log line.
2. A person who opens an invitation on an invite-only server and whose token has since been used or revoked sees the sign-up refusal, not a form: the screen cannot tell the token is dead until the server answers.
3. A server whose mode cannot be read shows the sign-up form; the server still refuses what it must.
4. Another site can post the Google form with a token of its own. A person with no account who then finishes Google's screens gets an account in that household and sees its name on arrival; an existing account ignores the token.

## Not chosen

1. **A check in each controller.** Four doors would drift. The rule is the interactor's.
2. **Starting a household for an invited account and moving it.** It would leave an empty household behind and two writes where one will do.
3. **The token in the Google `GET`'s query.** It would reach access logs and the browser's history, which [ADR 0140](0140-invitation-links-in-the-web-app.md) keeps it out of.
4. **One settings row per setting.** Typed columns cannot hold a wrong type or a missing setting, and a read is one row.

Added later: see [0144](0144-sign-up-invites.md).

Added later: see [0183](0183-sign-in-at-the-set-table.md).
