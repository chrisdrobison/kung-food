# 0158: An owner deletes their household: one command checks in order and, in one transaction, marks it suspended and deleting and tells each other member, then the admin's job removes it

Date: 2026-12-20. Status: accepted.

## Context

Issue 465, the fifteenth slice of epic 450 ([the plan](../plans/11-instance-admin.md#an-owner-deletes-their-own-household)), on [ADR 0152](0152-deleting-a-household.md) and [ADR 0157](0157-deleting-an-account.md). A household's owner may want it gone without asking the server's admin, and the other members must find out rather than see it vanish.

## Decision

1. **One command, in the household.** `DeleteOwnHousehold(Caller, Name, SignedInAt)` is sent by `POST /api/households/{householdId}/deletion` (`HouseholdMember` policy), body `{ name }`, 202. A preview, `GetHouseholdDeletionPreview`, answers `{ name, members, recipes, photos, bytes }` (`GET .../deletion`); `bytes` is the storage ledger's sum. A member who is not an owner gets `owner-only` (403) from both.
2. **It refuses before it writes, in this order.** A recent sign-in (`sign-in-again`, as ADR 0152), the caller is an owner (`owner-only`), the typed name is the household's, ordinal (`household-name-mismatch`, 400). No suspension step comes first: the household need not be suspended.
3. **One transaction, with the members locked.** The household is marked suspended and deleting, each keeping an earlier time, as an account's deletion does (ADR 0157), with no `household-suspended` entry; a `HouseholdDeletionNotices` row is written for every member but the owner; and `DeleteHouseholdData(id, ownerId, ownerEmail)` goes out through the outbox. The job is unchanged and writes `household-deleted` with the owner as the actor. The write answers false, and writes nothing, when the owner stopped being one meanwhile.
4. **Asking again is safe.** For a household already deleting the answer is 202, the job is sent again and no second notice is written, because notices are written only by the call that finds it not yet deleting. Over HTTP the household is suspended by then, so the policy answers `household-suspended` first; the repeat matters to the handler's own callers.
5. **Members move on at once.** `GET /api/households` and the start-if-none of `POST /api/households` leave out households marked deleting, so the web app reads the list again after the 202, moves to another household or starts an empty one.
6. **Notices belong to the account.** `HouseholdDeletionNotices` (id, account, household name, deleted by, deleted at) cascades from `Accounts` and has no household, which is gone. "Deleted by" is the owner's display name when they have one, else their email, as of the asking. `GET /api/households/deletion-notices` (`SignedIn`) lists the account's own, newest first; `DELETE .../{id}` answers 204 and removes the notice only when it is the account's own, and answers 204 for any other.
7. **The web app tells them in the shell.** Each notice is a caution alert, "{Household} was deleted by {owner}.", with **Dismiss**, on every signed-in page. The owner has none.

## Costs accepted

1. A member sees the notice only on their next visit (when the shell loads); a page already open learns when its next request is refused.
2. Someone accepting an invitation at the moment the household is marked deleting may join it; the job removes it with them in it, and they get no notice.
3. An owner cannot delete a household an admin has suspended, because the policy refuses a suspended household's members; the admin deletes it.
4. There is no grace period and no undo, and the notice does not say why.

## Not chosen

1. **Suspending first, as the admin must.** The owner has no way to resume, so the step would only delay.
2. **A notice for the owner too.** They were there.
3. **A second job.** The job needs only the actor, which it already carries.
4. **Telling members by email or push.** Out of this slice; the shell reaches everyone who comes back.
5. **Keeping the notice in the household.** It is deleted with the household.

## Checks

The scenarios of the issue, the notices written and dismissed, the order of refusals, asking again and the households list that leaves out a deleting household: Integration tier on real Postgres, through the real handlers. The four endpoints' shapes and the refusals' problems: Web. The section, dialog and notices: Vitest.
