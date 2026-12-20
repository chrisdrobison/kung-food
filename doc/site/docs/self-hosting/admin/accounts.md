---
title: Accounts
description: Listing, searching, promoting, disabling and deleting accounts.
---

# Accounts

**Accounts** lists every account on the server, newest first.

![The admin Accounts page](@site/screenshots/452-admin-accounts/accounts-desktop.webp)

Each row shows the name, email, an **Admin** badge where applicable, and:

- **Joined** and **Last sign-in** dates.
- **Signs in with**: passkey, password and/or Google.
- **Households**: names only, with the account's role in each.

Search matches part of an email or name, case-insensitively. Results are paginated at 50, and the search and page are kept in the URL.

Accounts created before these timestamps were tracked show **Not recorded**. The join date stays that way; the last sign-in fills in at the next sign-in.

## Granting and revoking admin

Use **Make admin** or **Remove admin** in a row's menu. Both require confirmation and are recorded in [Activity](index.md#activity).

You can remove your own admin role if another admin exists. Removing the last admin is refused.

### Re-authentication

Both actions require a sign-in within the last 5 minutes; otherwise you're prompted to **Sign in again**. After a passkey or password, the action completes automatically. After Google, you return to the page and repeat the action. Google shows its account chooser but can't be forced to re-prompt for a password.

![Signing in again before making an admin](@site/screenshots/453-audit-log-grant-admin/sign-in-again-desktop.webp)

## Disabling an account

Use **Disable account** or **Enable account** in a row's menu. Disabling requires confirmation; enabling doesn't. Both are recorded in [Activity](index.md#activity).

![The Accounts page with a disabled account and its menu open](@site/screenshots/454-disable-account/accounts-desktop.webp)

A disabled account:

- can't sign in by any method; the sign-in page says the account is disabled (a wrong password still reports a wrong password);
- has its sessions ended on their next request;
- has its access tokens and OAuth connections refused.

Nothing is deleted, and re-enabling restores everything. The account's households keep working for other members, even if it was the only owner.

You can't disable your own account or the last enabled admin. Removing your own admin role is also refused if the only other admin is disabled.

An already-open page keeps receiving SignalR updates until it reconnects.

![The confirmation before disabling an account](@site/screenshots/454-disable-account/disable-dialog-desktop.webp)

## Deleting an account

An account is deleted from its row's menu (**Delete account**) by an admin, or by the person on their own **Your account** page, under **Delete your account**. Both type the account's email, ignoring capitals, then sign in again if their sign-in is more than 5 minutes old, as for [granting admin](#re-authentication). The dialog lists the households that go with the account, because it is their only member. It happens at once and there is no undo.

![The Delete your account section on the account page](@site/screenshots/464-delete-an-account/account-section-desktop.webp)

![A person deleting their own account](@site/screenshots/464-delete-an-account/delete-own-dialog-desktop.webp)

![An admin deleting an account from its row](@site/screenshots/464-delete-an-account/delete-admin-dialog-desktop.webp)

What happens, for the account and each household it belongs to:

- **Only member:** the household is suspended and deleted the way [deleting a household](households.md) does it, with its files.
- **Only owner, with other members:** the member who joined earliest becomes owner. Members from before join times were kept count as earliest.
- **Otherwise** the account just leaves the household.
- **Deleted with it:** passkeys, password, Google link, admin role, access tokens, OAuth connections, and any open session (on its next request).
- **Kept:** what it made in households that carry on (recipes, saved versions, comments, photos, cookbook entries, invitations). Where one names its author, it reads **A former member**.

The last enabled admin can't be deleted: it is refused with **The server needs at least one admin.** [Activity](index.md#activity) records one **Deleted account** entry, by the admin or by the person themself, with how many households were deleted, and one **Deleted household** entry for each of those.

