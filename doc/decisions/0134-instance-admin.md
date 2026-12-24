# 0134: Instance admin

Date: 2026-12-19. Status: accepted.

## Context

Issue 451, the first slice of epic 450 ([the plan](../plans/11-instance-admin.md)). A server many households use needs someone with authority over the whole server, above every household, who never sees a household's content. This record covers who that person is, how the first one is made and how a lockout is mended. It also covers how the back office stays out of sight of everyone else.

## Decision

1. **A table of its own.** `InstanceAdmins` holds the account id (the key, deleted with the account), who granted it (empty for the first admin and for `grant-admin`) and when. It is not household-scoped ([ADR 0065](0065-household-scoping-without-row-level-security.md)) and is not a flag on `Accounts`, so the account row says nothing of the server's authority.
2. **The first account becomes the first admin, under a lock.** The interactor that creates an account (passkey, password, first Google sign-in) decides whether it *may* be the first admin and passes that to the repository. The repository, in the account's own transaction, takes `pg_advisory_xact_lock` on a fixed key and inserts the admin only when `InstanceAdmins` is empty. Two first sign-ups at once wait on the lock in turn, so exactly one becomes admin.
3. **`Admin:FirstAdminEmail`.** When set, only an account with that email (ignoring case) may become the first admin, so a stranger who signs up first on a fresh public server gains nothing. Empty by default. `FirstAdminRule` in the domain holds the comparison.
4. **`grant-admin` is the way back in.** `KungFood.Migrator grant-admin <email>` makes an existing account an admin with no granter and does not run migrations. Database access is the proof of authority, so it needs no second check. It answers `<email> is now an instance admin.`, `<email> is already an instance admin.` (exit 0) or `No account uses <email>.` (exit 1).
5. **One policy, 404 for everyone else.** `InstanceAdmin` is an authorization policy whose handler asks the bus (`IsInstanceAdmin`) ([hard rule 16](../../CLAUDE.md#hard-rules)). A request it refuses, signed in or not, gets the API's ordinary 404 problem, not 401 or 403, so the back office does not advertise itself. The web app does the same: `/admin` shows the not-found page at the same address to anyone who is not an admin, and so does an unknown path.
6. **Its own layout and chunk.** `/admin` is one lazy route tree with its own layout, so a household member's bundle does not carry it. `GET /api/auth/me` says `isInstanceAdmin`, which is what shows the Admin link (the sidebar's bottom section on a wide screen, and `/account`).

## Not decided here

Granting and revoking admin from the back office, the audit log and every list and action of the epic are later slices. The last admin cannot yet be revoked because nothing revokes.

## Checks

Making the first admin, the email setting, two at once and `grant-admin`: Integration tier on real Postgres. The 404 and the `me` field: Web tier. The Admin link and the not-found page at `/admin`: Vitest.

Added later: see [0136](0136-signing-in-again.md) for signing in again, and issue 453 for granting and revoking admin; see [0138](0138-session-checked-every-request.md) for how a disabled account's sessions end.

Added later: see [0186](0186-admin-in-blue-with-what-needs-a-look-first.md): the admin pages are blue with bars of their own, and the overview names the households that need a look.
