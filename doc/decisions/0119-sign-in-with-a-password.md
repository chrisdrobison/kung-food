# 0119: A password is a third way in, hashed in the transport and locked after five wrong ones

Date: 2026-12-18. Status: accepted.

## Context

Issue 415. Passkeys ([ADR 0006](0006-identity-stays-in-the-transport.md)) and Google ([ADR 0015](0015-google-sign-in.md)) are the ways in. A person on a device with no passkey support, or who does not want Google, has none. A forgotten password is reset by an emailed link, which [ADR 0120](0120-password-reset-by-emailed-link.md) adds. [ADR 0074](0074-unlinking-google.md) says an account always keeps one way in; a password must count.

## Decision

1. **The password never leaves the transport.** `KungFood.Web/Auth/PasswordSecrets` hashes and verifies with Identity's `IPasswordHasher<SessionAccount>` (PBKDF2-HMAC-SHA512, `PasswordHasherOptions.IterationCount` 210,000). Messages carry only the hash, which the core stores as an opaque string. No password or its length is put in a message, a log line or an exception. We do not implement `IUserPasswordStore` or use `UserManager` or `PasswordSignInAsync`: they would put a password store and Identity's own lockout in the core's way, and the transport signs in with `SignInAsync` exactly as registration does.
2. **The length rule is `PasswordRules` in Domain, and the controller applies it.** A password has 12 to 128 characters, counted as typed (UTF-16 code units, as the browser counts), nothing trimmed, no rules about which characters. The core cannot see a password, so the controller calls `PasswordRules.IsAcceptable` before it hashes. This is the one rule a controller applies itself; every other decision (the lock, the last way in, the email) is a handler's.
3. **Endpoints**, all under `/api/auth`: `POST register/password`, `POST sign-in/password`, `PUT password`, `DELETE password`, and `GET sign-in-methods` gains `password`. Setting a first password needs the session alone, as linking Google does; changing one needs the current password, and a wrong one is a 403 that counts as a wrong password.
4. **One answer for a failed sign-in.** An unknown email, an account with no password and a wrong password are the same 401 `sign-in-failed`. An unknown email still costs one hash verification against a fixed hash, so the time does not say which it was. A `SuccessRehashNeeded` counts as a success and is not re-hashed.
5. **The lock.** Five wrong passwords in a row lock password sign-in for the account for 15 minutes (`password-locked`, 429). A right password during the lock is refused too. A right password outside a lock resets the count. After a lock has ended the count starts again from one. Passkey and Google sign-in are not affected. The count is incremented in one SQL statement and the lock set in the same transaction, so attempts at the same moment are all counted; the handler decides locked or not from the stored lock end and the clock (`TimeProvider`).
6. **Storage.** `AccountPasswords(AccountId, Hash, SetAt, WrongAttempts, LockedUntil)`, one row per account, cascading with the account. It holds no household data, so it has no household filter, like `AccountPasskeys`.
7. **The last way in counts the password.** Removing a password, a passkey or a Google login takes the same advisory lock (`sign-in-methods:<account id>`) and counts passkeys, external logins and password. `DELETE password` answers 404 `no-password` when there is none and 409 `last-sign-in-method` when it is the only way in.
8. **Registration** sends `StartRegistration` first for the cheap refusals, then checks the length, hashes, and sends `RegisterAccountWithPassword`, which stores the account, the password, the household and the membership in one transaction.

## Costs accepted

1. A stranger who knows an email can lock password sign-in for that account for 15 minutes by sending five wrong passwords. The other ways in keep working. A stranger can also read that an email has a password from the 429.
2. Someone who forgets a password resets it by an emailed link ([ADR 0120](0120-password-reset-by-emailed-link.md)), so the email address is the way back in.
3. The email is not verified, so anyone can register an address they do not own; this is already true of passkeys.
4. A password is not checked against breached or common passwords, a changed password does not sign out other sessions, and old hashes are not re-hashed when the iteration count changes.

## Not chosen

1. **The password through the bus**, hashed in a handler. It would put the secret in messages, where a log or a trace could carry it.
2. **Identity's password store and lockout.** The store means `UserManager` and a password column on Identity's terms in the core; its lockout counts per user in a way we would still have to store, and our rules (a right password during a lock is refused) differ.
3. **An Argon2 library.** A new dependency to review and keep current; PBKDF2 at 210,000 iterations is what the framework ships and is within current guidance.
4. **A per-IP rate limit.** It needs a trusted client address behind the proxy and a store for it, and does nothing against slow guessing across addresses. The per-account lock is the limit for now.

Added later: see [0183](0183-sign-in-at-the-set-table.md).
