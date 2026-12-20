# Invitations

An owner invites someone to a household with a link; the person who opens it joins as a Member. Decisions: [ADR 0014](../../../doc/decisions/0014-invitations.md) (the token, the refusal, single use), [ADR 0140](../../../doc/decisions/0140-invitation-links-in-the-web-app.md) (the links in the web app), [ADR 0141](../../../doc/decisions/0141-sign-up-mode.md) (creating an account with one).

## Rules

1. Creating, listing and revoking need the caller to be an owner of the household (`NotAnOwner`). Accepting needs no `Caller`: the token names the household, and accepting is what makes the account a member.
2. An unknown, expired, used or revoked token is one refusal, `InvitationNotUsable`, wherever it is met: accepting, and creating an account.
3. An account that already belongs to the household keeps its role and leaves the invitation open. An account that used the invitation and still belongs is answered its household again, as success, so Join after a Google sign-in that already joined is harmless. Any other account is refused once the invitation is used.
4. **Registering with a token joins; it does not start a household.** `StartRegistration`, `RegisterAccount`, `RegisterAccountWithPassword` and `SignInWithExternalLogin` take an optional token. A usable token makes the new account a Member of that household and it owns none of its own, in open mode too; no token starts a household the account owns. `RegisterAsync` uses the invitation in the same transaction as the account, so one invitation creates one account, and a refusal writes nothing. An existing account signing in with Google ignores the token.
5. The same check refuses before anything is written: a token that is not usable is `InvitationNotUsable` whatever the mode; no token on an invite-only server is `SignUpsClosed` (problem `sign-ups-closed`). `StartRegistration` makes the check without using the invitation, and `RegisterAccount` makes it again.
6. A token travels in a body, a form or the `X-KF-Invitation` header, never in an address. Google's form post puts it in the authentication properties, and the callback reads it from there.
