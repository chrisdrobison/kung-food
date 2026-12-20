# 0157: Deleting an account: one transaction settles each household it belonged to, ends its OAuth grants and deletes the row, and what it made stays with the households that carry on

Date: 2026-12-20. Status: accepted.

## Context

Issue 464, the fourteenth slice of epic 450 ([the plan](../plans/11-instance-admin.md#deleting-an-account)), on [ADR 0136](0136-signing-in-again.md), [ADR 0138](0138-session-checked-every-request.md), [ADR 0152](0152-deleting-a-household.md) and the owner roles of issue 466. A person may want their account gone, and an admin may need to remove one. The account belongs to households that other people use, and some of them would be left with no one.

## Decision

1. **Both ways are one command.** `DeleteAccount(ActorId, AccountId, Email, SignedInAt)` is sent by the person's own endpoint (`POST /api/auth/account/deletion`, signed in) and by the admin's (`POST /api/admin/accounts/{id}/deletion`, `InstanceAdmin` policy), body `{ email }`, 204. A preview, `GetAccountDeletionPreview`, answers the names of the households that go with the account (`GET /api/auth/account/deletion`, `GET /api/admin/accounts/{id}/deletion`).
2. **It refuses before it writes, in this order.** A recent sign-in (`sign-in-again`, as granting admin), the account exists (`no-such-account`), the typed email is the account's, trimmed and ignoring case (`account-email-mismatch`, 400), and the account is not the last enabled admin (`last-admin`, counted under the first-admin advisory lock as revoking counts it).
3. **Each household it belongs to is settled in the same transaction, in the household's scope, with its members locked.** Only member: marked suspended (when it is not already, keeping the earlier time) and deleting, and `DeleteHouseholdData` is sent through the outbox, as in ADR 0152; suspended too, so its public links, calendar feed and shares stop at once, and no `household-suspended` entry is written. Only owner among others: the other member who joined earliest becomes owner. Otherwise the account just leaves.
4. **Joined earliest is `HouseholdMembers.JoinedAt`.** It is set from the handler's `TimeProvider` wherever a member is added: a household's starting owner (the household's `CreatedAt`), an accepted invitation, and an account made by invitation. A null (a member from before it was kept) counts as earliest; ties go to the account whose `CreatedAt` is earlier (null first), then to the lower account id. Only the other members are considered.
5. **The account and what cascades from it go.** The `Accounts` row deletes its passkeys, external logins, password, password resets, admin role, memberships, access tokens and activity marks by their cascading foreign keys. `InstanceAdmins.GrantedBy` is set null. Every OpenIddict authorization and token whose subject is the account is revoked in the same transaction (`IOAuthConnectionRepository.EndOfAccountAsync`). Open sessions end on their next request, as `CheckSignIn` finds no account (ADR 0138); the own endpoint signs the cookie out in its answer.
6. **What it made stays.** Recipes, versions, comments, photos, cookbook entries, invitations and sign-up invites name their author by a bare id with no foreign key. Every read that turns that id into a name asks for the account and gets none, so the row is kept and its name is null; the web app says "A former member" for a comment's writer and a cookbook activity's person, and recipe history already did.
7. **One `account-deleted` entry** in Activity: the actor's id and email (the admin, or the person themself), target kind `account`, the account's id and email, details `1 household deleted` or `2 households deleted`, none when no household goes. Each household the job deletes gets its own `household-deleted` entry by the same actor.
8. **The job carries the actor's email.** `DeleteHouseholdData` gains `AdminEmail`, nullable so a job already in the outbox still reads and looks the email up as before. A person deleting their own account has no account when the job runs, so the entry would otherwise have no email.

## Costs accepted

1. The `household-deleted` entry of a household that went with its only member counts the members left when the job runs, which is none: `0 members, 12 bytes freed`.
2. Someone accepting an invitation to a household at the moment its only member is deleted may join a household that is already marked deleting; the job then removes it with them in it.
3. There is no grace period and no undo.
4. A live SignalR connection stays until it reconnects (ADR 0138).
5. The remaining members are not told that someone left or became owner.

## Not chosen

1. **Choosing the new owner in the dialog.** An owner can already make someone else owner first (issue 466); the rule above applies when they did not.
2. **A foreign key from authors to accounts with `SET NULL`.** It would add a column write to every table that names an author, to say what a missing account already says.
3. **A second command for the admin's way.** The two differ only in who is asking.
4. **Disabling instead.** It exists (ADR 0138); this is for removal.
5. **Counting the household's members in the command.** The job would then record a number from before the deletion, which a re-run could not reproduce.

## Checks

The scenarios of the issue, the earliest-member order, the foreign keys, the names read for authors, the OAuth revocation and the last-admin rule: Integration tier on real Postgres, through the real handlers. The email comparison: Specs. The four endpoints, the new problem and the own endpoint's sign-out: Web. The dialogs, the account page section, the row action, the Activity wording and "A former member": Vitest.
