---
title: Accounts
description: Listing, searching, promoting, disabling and deleting accounts.
---

# Accounts

**Accounts** lists every account on the server, newest first.

![The admin Accounts page](@site/screenshots/579-admin/accounts-desktop.webp)

Each row shows initials, the name with **Admin** or **Disabled** where applicable, the email, the households and when the person last signed in. Search matches part of an email or name, case-insensitively. Results are paginated at 50, and the search and page are kept in the URL.

Selecting a row opens the account in a panel, with its households and roles (each leads to the [household](households.md)), how it signs in (passkey, password, Google), the last sign-in and when it joined. The address keeps which account is open, so Back closes the panel.

![An account's panel](@site/screenshots/579-admin/account-panel-desktop.webp)

Accounts created before these times were kept show **Not recorded**. The join date stays that way; the last sign-in fills in at the next sign-in.

## Granting and revoking admin

Use **Make admin** or **Remove admin** in the account's panel. Both require confirmation and are recorded in [Activity](index.md#activity).

You can remove your own admin role if another admin exists. Removing the last admin is refused.

### Re-authentication

Both actions require a sign-in within the last 5 minutes; otherwise you're prompted to **Sign in again**. After a passkey or password, the action completes automatically. After Google, you return to the page and repeat the action. Google shows its account chooser but can't be forced to re-prompt for a password.

![Signing in again before making an admin](@site/screenshots/579-admin/sign-in-again-desktop.webp)

## Disabling an account

**Disable** in the account's panel takes one press, then a message with **Undo**. **Enable** undoes it later. Both are recorded in [Activity](index.md#activity).

A disabled account:

- can't sign in by any method; the sign-in page says the account is disabled (a wrong password still reports a wrong password);
- has its sessions ended on their next request;
- has its access tokens and OAuth connections refused.

Nothing is deleted, and re-enabling restores everything. The account's households keep working for other members, even if it was the only owner.

You can't disable your own account or the last enabled admin. Removing your own admin role is also refused if the only other admin is disabled.

An already-open page keeps receiving SignalR updates until it reconnects.

## Deleting an account

An account is deleted from its panel (**Delete for good**) by an admin, or by the person on their own **Your account** page, under **Delete your account**. Both type the account's email, ignoring capitals, then sign in again if their sign-in is more than 5 minutes old, as for [granting admin](#re-authentication). The dialog lists the households that go with the account, because it is their only member. It happens at once and there is no undo.

![The Delete your account section on the account page](@site/screenshots/464-delete-an-account/account-section-desktop.webp)

![A person deleting their own account](@site/screenshots/464-delete-an-account/delete-own-dialog-desktop.webp)

![An admin deleting an account](@site/screenshots/579-admin/delete-account-dialog-desktop.webp)

What happens, for the account and each household it belongs to:

- **Only member:** the household is suspended and deleted the way [deleting a household](households.md) does it, with its files.
- **Only owner, with other members:** the member who joined earliest becomes owner. Members from before join times were kept count as earliest.
- **Otherwise** the account just leaves the household.
- **Deleted with it:** passkeys, password, Google link, admin role, access tokens, OAuth connections, and any open session (on its next request).
- **Kept:** what it made in households that carry on (recipes, saved versions, comments, photos, cookbook entries, invitations). Where one names its author, it reads **A former member**.

The last enabled admin can't be deleted: it is refused with **The server needs at least one admin.** [Activity](index.md#activity) records the deletion, by the admin or by the person themself, with how many households were deleted, and one entry for each of those households.

