# Instance admin

Status: draft for review, 2026-12-19.

## What we are building

A back office for whoever runs a Kung Food server that more than one household uses. It controls who can get in and how much of the server's shared resources (model spend, blob storage) each household may use. It never shows a household's content.

The person who uses it is an **instance admin**: an account with authority over the whole server, above every household. A household **owner** keeps authority over one household only; the two roles do not mix.

## Principles

1. **Metadata and usage, never content.** An admin sees accounts, households, members, counts, storage bytes and model spend. An admin never sees a recipe, plan, shopping list, photo, comment or pantry item, and has no "open this household" button. Counts (recipes, photos) are shown; titles are not.
2. **Looks like a separate app.** `/admin` has its own layout, header and colour, and no link back into recipe screens except one "Back to Kung Food" link. It is a lazy-loaded route tree in the same SPA and deploy, so a household member's bundle does not carry it.
3. **Every admin action is recorded.** Who, what, which target, when. The record outlives the target (a deleted household's entry keeps its name and id).
4. **Hard to do by accident.** Destructive actions take more than one step; the last admin cannot remove themself; an admin cannot disable their own account.
5. **No bypass of household isolation.** Row-level security ([ADR 0013](../decisions/0013-row-level-security.md)) stays forced. Admin reads across households go through narrow, read-only policies, the same way invitations find their row ([ADR 0014](../decisions/0014-invitations.md)). Deleting a household runs inside that household's own scope.

## Decisions

### Who is an instance admin

1. **The first account created on a server with no instance admin becomes one.** The check and the grant happen in the transaction that creates the account, under a lock, so two first sign-ups at the same moment make one admin.
2. **An optional setting narrows it.** `Admin:FirstAdminEmail`: when set, only an account with that email becomes the first admin, so a stranger who signs up on a freshly deployed public server first gains nothing. Empty by default, which suits a self-hoster signing in on their own machine.
3. **Admins grant and revoke admin on other accounts.** Revoking is refused for the last admin.
4. **Lockout recovery is a migrator command.** `KungFood.Migrator grant-admin <email>` makes an existing account an admin. It needs database access, which is the proof of authority.
5. **Stored in its own table**, `InstanceAdmins` (account id, granted by, granted at), not a flag on `Accounts`. It is not household-scoped.

### The admin shell

1. **Web:** `/admin` routes with their own layout component. Pages: Overview, Accounts, Households, Sign-ups, Activity (the audit log). Feature code uses our `ui/` wrappers (hard rule 9).
2. **API:** controllers under `/api/admin/...` with a new `InstanceAdmin` authorization policy (hard rule 16). Its handler asks through the bus; the decision is in an interactor.
3. **A non-admin gets 404**, in the API and in the web app, so the back office's existence is not advertised.
4. **The account menu shows an "Admin" link** only to instance admins.
5. **Re-authentication for the gravest actions.** Deleting a household and granting or revoking admin need a sign-in within the last 5 minutes; otherwise the page asks for a passkey or password again (Google-only accounts go through Google with a forced prompt).

### Sign-ups

1. **Two modes: open and invite only.** An instance setting, open by default so the first person can sign up. Changed on the Sign-ups page.
2. **One rule for every way an account is created**: password sign-up, passkey registration and a first Google sign-in all go through the interactor that creates an account, and it checks the mode. When invite only, creating an account needs one of:
   1. a **sign-up invite** from an admin, which creates the account and a new household for it, or
   2. a **household invitation** ([ADR 0014](../decisions/0014-invitations.md)), which creates the account and joins it to that household. Owners can still add their own people when sign-ups are closed.
3. **Sign-up invites** are single-use secret tokens handled like household invitations: 256-bit, stored hashed, shown once, revocable, one refusal for unknown, used, expired or revoked. They expire after 14 days. An invite may be bound to an email; then only that email can use it. The admin copies the link; emailing it (through the mail sending password reset uses, [ADR 0120](../decisions/0120-password-reset-by-emailed-link.md)) is offered when mail is configured.
4. **The invite token survives the Google round trip**, carried in the sign-in state, so "Continue with Google" works from an invite link.
5. **Closed sign-up says so.** A visitor with no invitation sees "This server is invite only." on the sign-up screen, not a generic error.

### Disabling an account

1. **A disabled account cannot sign in by any method**, and its open sessions end on their next request: the cookie session is re-validated against the account, not only trusted until it expires.
2. **Its MCP access tokens and OAuth grants stop working** while disabled. They are kept, so enabling the account again restores them.
3. **Its households carry on.** Other members keep working. A household whose only owner is disabled still works; ownership transfer is not part of this epic.
4. **Refused for the admin's own account and for the last enabled admin.**

### Suspending a household

1. **A suspended household cannot be used by anyone.** Every household-scoped request for it is refused with one problem, `household-suspended`. Its members can still sign in and use their other households.
2. **A member whose household is suspended sees one sentence**, "This household is suspended by the server's admin.", in the household chooser and in place of the app when it is the only one.
3. **What it hands out stops answering**: share links, public cookbooks, cookbook shares to other households, the calendar feed, MCP calls for it. All answer as missing, not as suspended, to people outside it.
4. **Resuming restores everything.** Nothing is deleted by suspending.

### Model budget per household

1. **An admin sets a household's monthly built-in budget**, overriding the server default (`Models:MonthlyCapUsd`, [ADR 0023](../decisions/0023-model-gateway.md)). Clearing the override returns it to the default.
2. **A budget of $0 turns built-in AI off for the household.** `ModelBudget` already refuses everything at zero; the account page's usage row ([ADR 0075](../decisions/0075-model-usage-on-the-account-page.md)) says "AI is not included for this household." rather than "budget spent".
3. **A household's own provider key is a separate epic.** When it lands, a household with its own key is not held to the built-in budget, and a $0 budget becomes "bring your own key".
4. **The admin's Households list shows each household's spend this month against its budget**, read from the usage already recorded.

### Storage used and quotas

1. **Every stored blob is recorded with its size.** A ledger table, `StoredBlobs` (household, blob id, bytes, kind, stored at), written in the same use case that stores or removes the blob. One interactor service wraps `IBlobStore` and the ledger port; an architecture test keeps every other handler off `IBlobStore` directly.
2. **A one-off backfill** lists each household's prefix in the bucket (`households/{id}/`, [ADR 0008](../decisions/0008-s3-emulator-and-blob-keys.md)) to fill the ledger for blobs stored before it existed.
3. **A scheduled reconcile** compares the ledger with the bucket and reports drift and orphaned objects on the Overview page. It reports; it deletes nothing.
4. **A household sees its own use on `/account`**: one row, "Photos and files", for example "212 MB of 1 GB", or "212 MB" with no quota. Bytes are exact; rounding happens when shown (hard rule 4 in spirit).
5. **Quotas.** A server default (`Storage:HouseholdQuotaMb`, empty for no limit) and an admin override per household.
6. **At or over the quota, new uploads are refused** with `storage-quota-reached`; nothing stored is removed. Covered: recipe photos, file and photo imports, archive restores (refused before starting when the archive is larger than what is left). An import from a web page saves the recipe without its photo and says so.
7. **Removing photos frees space at once**, because the ledger row goes with the blob.

### Deleting a household

1. **Only a suspended household can be deleted.** Suspension is the reversible first step and gives members time to export from their account page.
2. **The confirmation is heavy and immediate.** The dialog states what goes (members, recipes, photos, bytes), the admin types the household's name exactly, and re-authenticates. Then it is deleted; there is no undo.
3. **Deleted:** every household-scoped row, every blob under its prefix, its invitations, share links, public cookbooks, cookbook shares (both directions), access tokens scoped to it, its ledger rows.
4. **Kept:** the accounts of its members, and copies (forks) other households saved, which already stand on their own ([ADR 0096](../decisions/0096-saving-a-copy-of-a-shared-recipe.md)); their link to the original reads as gone. An account left with no household starts a new empty one at its next sign-in, as a new account does.
5. **It runs as a durable background job** in that household's own row-level scope, marks the household as deleting first so nothing else writes, and is safe to run again after a failure (blobs are deleted in batches and retried). The admin sees "Deleting" until it finishes.
6. **The audit entry keeps** the household's id and name, the member count and the bytes freed.

### Lists

1. **Accounts:** email, display name, created, last sign-in, sign-in methods, households and role in each, admin, disabled. Search by email or name, paged. Needs `CreatedAt` and `LastSignInAt` on accounts (unknown for accounts made before this epic).
2. **Households:** name, owners' emails, member and eater counts, recipe and photo counts, storage used and quota, model spend and budget this month, created, suspended. Search by name or member email, sort by storage or spend, paged.
3. **Overview:** counts of accounts and households, sign-up mode, open sign-up invites, total storage, model spend this month across the server, reconcile drift.
4. **Activity:** the audit log, newest first, filterable by admin and by target.

### Documentation

1. **The documentation site gains an Admin section** under Self-hosting ([10](10-docs-site.md)), written for someone running a server for other households:
   1. `self-hosting/admin/index.md`: what an instance admin is, how the first one is made, `Admin:FirstAdminEmail`, the `grant-admin` command, the Overview and Activity pages.
   2. `self-hosting/admin/sign-ups.md`: open or invite only, sign-up invites, household invitations when closed.
   3. `self-hosting/admin/accounts.md`: the list, granting and revoking admin, signing in again, disabling.
   4. `self-hosting/admin/households.md`: the list, model budgets and $0, suspending, deleting.
   5. `self-hosting/admin/storage.md`: storage used, what members see on `/account`, quotas, the backfill and the reconcile.
2. **Every slice documents what it adds**, in the same pull request: its page in that section, with screenshots from `doc/screenshots`, and the configuration reference regenerated (`Generate-Config`) when it adds a setting. `Docs-Build` passes.

## Scenarios

### Bootstrap

- Given a server with no accounts, when Ana creates an account, then Ana is an instance admin and sees "Admin" in the account menu.
- Given a server with an instance admin, when Ben creates an account, then Ben is not an instance admin.
- Given `Admin:FirstAdminEmail` is `ana@example.com` and no admin exists, when Ben creates the first account, then Ben is not an admin; when Ana then creates an account, Ana is.
- Given two people create the first two accounts at the same moment, then exactly one is an admin.
- Given every admin has lost access, when the operator runs `grant-admin ana@example.com` against the database, then Ana is an admin.

### Shell and access

- Given Ben is not an admin, when Ben opens `/admin` or calls `/api/admin/accounts`, then he gets not found.
- Given Ana is an admin, when she opens `/admin`, then she sees the admin layout with no recipe navigation and a "Back to Kung Food" link.

### Sign-ups

- Given sign-ups are invite only, when a visitor without an invitation tries to create an account by password, passkey or Google, then it is refused and the screen says the server is invite only.
- Given sign-ups are invite only and an owner made a household invitation, when a new person opens it and creates an account, then the account is created and joins that household.
- Given an admin made a sign-up invite, when a new person uses it, then an account and a new household are created and the invite is used.
- Given a sign-up invite bound to `cy@example.com`, when someone signs up with another email, then it is refused.
- Given a used, revoked or expired sign-up invite, when anyone opens it, then they see the same "This invitation can't be used." message.
- Given a sign-up invite, when the person chooses "Continue with Google", then the account is created after the Google round trip.

### Accounts

- Given Ana is an admin, when she disables Ben, then Ben's open sessions end on their next request, his access tokens are refused, and he cannot sign in.
- Given Ben is disabled, when Ana enables him, then he can sign in and his access tokens work again.
- Given Ana is the only admin, when she tries to revoke her own admin or disable herself, then it is refused.
- Given Ana grants Ben admin, then she is asked to re-authenticate if her sign-in is older than 5 minutes, and the grant appears in Activity.

### Households

- Given a household is suspended, when a member opens it, then they see that it is suspended; their other households still work.
- Given a household is suspended, when anyone opens one of its share links, then it reads as not found.
- Given a household with a $3 budget override, when it has spent $3 this month, then its model calls are refused with `model-budget-spent`.
- Given a household with a $0 budget, when a member opens the account page, then the usage row says AI is not included.

### Storage

- Given a household stored 3 photos, when a member opens the account page, then it shows their total size with its quota.
- Given a household at its quota, when a member adds a recipe photo, then it is refused with `storage-quota-reached` and nothing is stored.
- Given a household at its quota, when a member imports a recipe from a web page with a photo, then the recipe is saved without the photo and the import says why.
- Given a household removes a photo, then its storage used drops by that photo's bytes.

### Deleting

- Given a household that is not suspended, when an admin tries to delete it, then it is refused.
- Given a suspended household, when the admin types its name exactly and re-authenticates, then it is deleted: its rows and blobs are gone, its members' accounts remain, and Activity keeps the entry.
- Given the deletion job fails halfway, when it runs again, then it finishes without error.
- Given a member whose only household was deleted, when they sign in, then they start a new empty household.

## Slices

Each slice is one pull request with its own ADR where it makes a choice, and documents what it adds on the documentation site (see Documentation above).

1. **Instance admin and the shell**: `InstanceAdmins`, first-account bootstrap with `Admin:FirstAdminEmail`, `grant-admin` command, `InstanceAdmin` policy, empty `/admin` layout, account menu link.
2. **Accounts list**: `CreatedAt`, `LastSignInAt`, the read-only list and search.
3. **Audit log, re-authentication, granting admin**: the `AdminActions` table, the Activity page, the recent-sign-in check, grant and revoke.
4. **Disabling accounts**: session re-validation, token refusal, enable again.
5. **Sign-up mode**: open or invite only, enforced in account creation; a household invitation creates an account.
6. **Sign-up invites**: create, list, revoke, email binding, Google round trip.
7. **Households list and budgets**: the narrow admin read policies, the list, per-household budget override, the $0 wording on the account page.
8. **Suspending households**.
9. **Storage ledger**: the wrapping service, ledger writes, backfill, reconcile, the account page row.
10. **Storage quotas**: default and override, refusals in every upload path, the admin columns.
11. **Deleting a household**: the job, the confirmation, blob prefix deletion.
12. **Overview page**: totals and reconcile drift.

Slices 1 then 3 come first; 2, 5, 7 and 9 can follow in any order; 4 needs 3; 6 needs 5; 8 needs 7; 10 needs 9; 11 needs 3, 8 and 9.

## Suggested additions

Not asked for; listed so they can be chosen or dropped.

1. **A server-wide monthly model spend ceiling**, so many households each under their own budget cannot add up to a bill the operator did not plan for. When reached, built-in AI pauses for everyone until the month ends. Small, high value on a hosted server. Proposed as slice 7b.
2. **Deleting an account**, by the admin and by the person themself, reusing slice 11's job for any household it solely owns. Expected of a hosted service.
3. **An owner deletes their own household**, the same job behind the owner's own heavy confirmation.
4. **Allowed email domains for open sign-up**, for a server shared by one family or company.
5. **A server announcement banner**, for planned downtime.

## Open questions

1. Should the server defaults (monthly budget, storage quota) move from configuration into the admin's settings, so changing them needs no redeploy? Recommended: yes, with the configuration value used only until an admin saves one.
2. What default storage quota, if any, suits a hosted server? Slice 9's ledger will show real sizes per photo to decide from.
3. Should an admin see a household's recipe and photo counts at all, or only storage and spend?
