# 0074: A Google sign-in can be unlinked, and an account always keeps one way in

Date: 2026-12-14. Status: accepted.

## Context

Issue 307. [ADR 0015](0015-google-sign-in.md) linked Google to an account and left unlinking for later, naming the rule to add: an account keeps at least one way to sign in. A person who linked the wrong Google identity could not undo it. Out of scope: deleting an account, other providers, and a screen for removing a passkey.

## Decision

1. **`UnlinkExternalLogin(accountId, provider, subject)`** removes a login from the account that sends it. The endpoint is `DELETE /api/auth/external-logins/{provider}/{subject}`, answering 204, behind the `SignedIn` policy; the account is the session's own, never a parameter. The sign-in methods now list each login's `subject`, which is the account's own provider identifier and names the login to remove.
2. **The rule is in the handler, the count in the adapter.** The handler turns the repository's `SignInMethodRemoval` (`Removed`, `NotFound`, `WouldLeaveNone`) into success, `NoSuchExternalLogin` (404, `no-such-external-login`) or `LastSignInMethod` (409, `last-sign-in-method`). A login that belongs to another account, or to nobody, is `NotFound` either way, so the answer does not reveal other accounts. The last way in is passkeys plus external logins equal to one. (Added later: the count includes a password, see [ADR 0115](0115-sign-in-with-a-password.md).)
3. **No race.** Every removal of a passkey or a login for an account runs in one transaction that first takes `pg_advisory_xact_lock(hashtextextended('sign-in-methods:<account id>', 0))`, then checks the login exists, counts the account's passkeys and logins and deletes. Two removals for one account queue on the lock, so the second counts after the first has committed and is refused if it would leave none; accounts do not wait on each other. The advisory lock is used rather than a row lock because it needs no row to exist and matches the access-token limit's lock ([ADR 0061](0061-mcp-server-with-access-tokens.md)).
4. **Passkey removal follows the same rule.** `RemovePasskey` has no endpoint yet, but it shares the lock and now refuses the account's last way in with `LastSignInMethod`, so a future passkey screen cannot undo the guarantee beside an unlink.
5. **`/account`.** Each linked Google sign-in has a "Remove" button and a confirmation ("You will no longer be able to sign in with this Google account."). When it is the only way in there is no button, only "It is your only way to sign in." (Added later: a password beside it is a way in, see [ADR 0115](0115-sign-in-with-a-password.md).) Offline the button gives way to "Removing needs a connection."; nothing is queued. A refusal from the server is shown in the page's own words from the problem's detail.

## Costs accepted and limits

1. The subject is in the request path and so in server access logs; it identifies the account to Google only, and only the account's own session can use it.
2. Removing a Google link does not sign out sessions already made with it.
3. Someone whose only way in is Google cannot leave Google without first adding a passkey; adding a passkey after registration is not built.
