# 0152: Deleting a household: a durable job removes the blobs, then the rows and the Activity entry in one transaction, and an account left with none starts an empty household

Date: 2026-12-20. Status: accepted.

## Context

Issue 461, the eleventh slice of epic 450 ([the plan](../plans/11-instance-admin.md#deleting-a-household)), on [ADR 0136](0136-signing-in-again.md), [ADR 0137](0137-storage-ledger.md) and [ADR 0145](0145-admin-households-and-model-budgets.md). A suspended household may need to go for good: its rows, its files, and what it handed out. Removing a million objects and a tree of rows cannot be one request, and a failure part way must leave nothing that cannot be finished.

## Decision

1. **Asking is quick and refuses before it writes.** `DeleteHousehold` checks in order: a recent sign-in (`sign-in-again`), the household exists (`no-such-household`), it is suspended (`household-not-suspended`, 409), and the typed name is ordinally equal to its name (`household-name-mismatch`, 400). Then `Households.DeletingAt` is set by a conditional update and the job message goes out in the same transaction through Wolverine's outbox, as an archive restore's job does. The endpoint answers 202.
2. **Asking again restarts a job that gave up.** For a household already deleting, the ask changes nothing and sends the job again. Suspending or resuming a household being deleted answers `no-such-household`, so it cannot be resumed.
3. **The job (`DeleteHouseholdData`) does its work in this order, and any run may be the first or the last.** If the household row is gone, or is not marked as deleting, it does nothing and records nothing. Otherwise every blob under `households/{id}/` is removed by `IBlobStore.RemoveAllAsync`, through `HouseholdFiles`; then one transaction in the household's scope reads the member count and the ledger bytes, ends the OAuth grants made in the household, deletes the `Households` row and writes the `household-deleted` entry (target kind `household`, the id and name, details such as `3 members, 222,298,112 bytes freed`).
4. **The ledger rows are not removed while the blobs are.** They go with the household row, which every household table cascades from (cookbook shares in both directions, the activity marks and the rest), so a run after the blobs went still sees the full byte total for the entry, and a household that fails halfway still shows what it stored.
5. **Retries.** The job's chain retries with cooldowns, then reschedules at longer gaps, and has a one hour execution timeout, as the storage checks have. When all of that fails the message stops; the admin asks again.
6. **OAuth grants made in the household end with it.** They name the household in their properties, not by a foreign key, so the transaction finds and revokes them with their tokens. Access tokens, invitations, share links and the calendar feed are household tables and cascade.
7. **What is kept.** Accounts. Copies other households saved: their `CopiedFrom*` columns hold no foreign key, so a copy opens as before and its link to the original reads as gone. Comments members wrote on another household's shared cookbook and the versions they saved there: those rows belong to the other household.
8. **An account with no household starts one.** `POST /api/households` (`StartHouseholdIfNone`, signed in) answers the account's households, first starting an empty one it owns when it has none, under an advisory lock per account so two at once start one. The web app's household store calls it when the list is empty, instead of failing; the account is not left on a screen with nothing to open.
9. **A job already running when the household was suspended may leave an object.** An upload or an import that started before suspension can store a blob after `RemoveAllAsync` listed the prefix; its ledger row goes with the household row, so the next reconcile of the storage checks reports the object as unrecorded.

Added later: see [ADR 0157](0157-deleting-an-account.md): the job also carries the actor's email, and an account's deletion marks the households it was the only member of as suspended and deleting and sends the same job.
Added later: see [ADR 0158](0158-an-owner-deletes-their-household.md): an owner deletes their own household through the same job, with no suspension first, and the household list leaves out a household marked deleting.

## Costs accepted

1. Between the blobs going and the row going, the household is deleting but its ledger and rows still exist; nothing can open it, since it is suspended.
2. A stray object (decision 9) is reported, not removed.
3. The job holds no lock on the household; two runs at once (asking twice) both remove the blobs, and the second finds the row gone and records nothing.
4. Deleting a million-row household is one transaction.

## Not chosen

1. **Removing the ledger rows as blobs go.** A re-run would then report fewer bytes freed than the household held.
2. **Deleting the household row first and the blobs after.** A failure would leave objects under a prefix no row names, which only the reconcile could find.
3. **One request that deletes.** It would time out on a large household and leave it half gone with nothing to finish it.
4. **Starting the empty household at sign-in.** The sign-in paths do not know the household list; the web app asks for it right after, and an account that is not signed in to the web app (an access token) needs none.

## Checks

The rules and the scenarios of the issue: Integration tier on real Postgres and the emulator, through the real handlers; `RemoveAllAsync` in the blob contract both adapters run. The endpoints' shapes and the two problems: Web. The dialog, the row and the store: Vitest.
